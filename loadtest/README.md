# Load test

A repeatable Locust benchmark for the ten pattern backends. It publishes each
pattern in Release, starts it on its own port with a fresh SQLite file, drives
the same workload, and writes a comparison report.

The point is to compare the architectures, not the hub. The hub proxy is not in
the path.

## Quick start

```bash
./loadtest/run.sh --stop-demo
```

That runs both scenarios against all ten patterns and writes:

```text
loadtest/results/<UTC timestamp>/summary.md
loadtest/results/<UTC timestamp>/summary.csv
```

The quick start passes `--stop-demo` because ten extra .NET processes and their
SQLite files add CPU and memory contention. The load test uses the patterns'
documented ports (5081-5090) by default. To run beside the demo, pass
`--port-base 16080`; the numbers will be noisier, but the two sets of processes
will not collide. After a `--stop-demo` run, restart the demo with
`./scripts/run-all.sh`.

A smaller first run:

```bash
./loadtest/run.sh --patterns sql-first,dapper --users 8 --run-time 10s
```

## What it measures

Each pattern gets the same seed database and one of two focused workloads:

| Scenario | Users | Workload |
| --- | ---: | --- |
| `read` | 16 readers | `GET /api/books`, `/api/members`, `/api/loans`, `/api/loans?memberId=1` with the same 5:3:3:2 mix as the shared UI |
| `write` | 1 writer | Borrow book -> return the new loan, repeated; each writer owns a different member/book pair |

The read scenario is the main architectural comparison: SQL-first projects JSON
views, Dapper maps rows, EF Core materialises tracked entities, and so on. The
default write scenario compares the borrow/return transaction paths at a gentle,
fixed rate. Because one writer waits 50 ms between cycles, its RPS is paced by
the workload; compare its latency, not its throughput.

For a write-capacity comparison, run four writers with no wait:

```bash
./loadtest/run.sh --scenario write --writers 4 --writer-wait-ms 0 --repeat 3
```

That mode drives four writers into SQLite's single-writer lock. It is a stress
test, and it is expected to expose `database is locked` in implementations that
do not serialize a read-then-write path. The summary reports those as failures
rather than hiding them.

There is deliberately no default mixed read/write run. Every borrow appends a
returned loan row, so an unfiltered `GET /api/loans` payload grows during the
run. A faster pattern would end up reading more data than a slower one, which
defeats the comparison. If you want a mixed run anyway, set both
`STACKS_READERS` and `STACKS_WRITERS` when invoking Locust directly and treat
the result as a stress test rather than a clean comparison.

Each scenario gets a fresh SQLite file. The runner passes the connection string
through `ConnectionStrings__*`, `STACKS_CONNECTION_STRING` and, for CQRS,
`Database__Path`, then verifies the seed with `preflight.py` before measuring.

### Measurement

- Release publish (`dotnet publish -c Release`).
- One pattern at a time on `127.0.0.1:5081`-`5090` (override with
  `--port-base`).
- A warm-up run followed by the measured run.
- Locust runs headless with `--stop-timeout 5` so in-flight writes are not
  cancelled at the end of a run.
- Raw results: Locust CSV, failure/exception CSV, server log, Locust log and an
  HTML report per run.
- `--repeat N` restarts the app and repeats the whole scenario; the summary
  reports the median RPS and latency across repetitions.

## Options

```text
--scenario read|write|both   default: both
--users N                    readers in the read scenario (default: 16)
--writers N                  writers in the write scenario, max 6 (default: 1)
--run-time DURATION          measured duration (default: 15s)
--warmup-time DURATION       warm-up duration (default: 3s)
--spawn-rate N               Locust spawn rate (default: --users)
--repeat N                   repetitions, median reported (default: 1)
--read-wait-ms N             think time between reader tasks (default: 0)
--writer-wait-ms N           wait between borrow/return cycles (default: 50)
--patterns LIST              comma-separated slugs (default: all ten)
--no-build                   reuse the last Release publish
--port-base N                first test port minus one (default: 5080; 16080 runs beside the demo)
--stop-demo                  stop the demo first
--keep-data                  keep temporary SQLite files
--results-dir DIR            write results somewhere else
```

Run `./loadtest/run.sh --help` for the same list.

## Reading the report

`summary.md` has one table per scenario:

- **RPS** is Locust's aggregate HTTP request rate. The write table counts both
  the borrow and the return request, so `Cycles` is the borrow count and
  `Requests = Cycles * 2`.
- **p50 / p95 / p99** are Locust's response-time percentiles in milliseconds.
- **vs best** is this pattern's RPS divided by the best RPS in the same
  scenario. It is a quick relative view, not a statistical test.
- **Failures** should be zero for the default read and write runs. Any failure
  or exception is listed below the tables. A non-zero count in the four-writer
  capacity mode is a real finding, not a harness error.

The HTML files are Locust's own reports and include charts and per-endpoint
breakdowns.

## Fair comparison checklist

This is a small lab, not a benchmark rig. For numbers worth quoting:

- Stop the demo and any other CPU-heavy work (`--stop-demo`).
- Run on AC power and a stable CPU governor; avoid a hot or throttled machine.
- Use `--repeat 3` or more and compare medians.
- Keep the same `--users`, `--run-time` and Locust version.
- Treat differences under roughly 10% as noise on a laptop.
- If RPS stops scaling when you raise `--users`, Locust or the host is the
  bottleneck, not the pattern.
- Remember that SQLite serialises writers: the write scenario measures the
  app's transaction shape plus SQLite's single-writer lock, not a server
  database's concurrency.

The runner records CPU, kernel, .NET, Locust and workload settings in
`metadata.txt` next to the report.

## Requirements

- .NET 10 SDK.
- Python 3.10+.
- Optional `uv`; without it the script falls back to `python3 -m venv` and
  `pip`.

The first run creates `loadtest/.venv` and installs Locust 2.48.0. The virtual
environment, publish output and results are ignored by git.

## Running Locust by hand

Start a pattern on a test port with a fresh database, then point Locust at it:

```bash
STACKS_DB_DIR=/tmp/stacks-manual \
  dotnet run --project patterns/dapper/src/TheStacks.Dapper.Web \
  --no-launch-profile --urls http://127.0.0.1:16082

loadtest/.venv/bin/locust -f loadtest/locustfile.py \
  --host http://127.0.0.1:16082 \
  --users 16 --spawn-rate 16
```

Open `http://localhost:8089` for the Locust UI. The same environment variables
control the mix:

```text
STACKS_READERS=16 STACKS_WRITERS=0   # read-only
STACKS_READERS=0  STACKS_WRITERS=1   # write-only
STACKS_READERS=16 STACKS_WRITERS=1   # stress mix (not a clean comparison)
```

## Files

```text
loadtest/run.sh          orchestration: publish, start, warm up, measure, summarize
loadtest/locustfile.py   reader and writer workloads
loadtest/preflight.py    seed/PascalCase checks before a run
loadtest/summarize.py    CSV -> summary.md / summary.csv
loadtest/requirements.txt
loadtest/.publish/       Release publish output (ignored)
loadtest/.venv/          Locust environment (ignored)
loadtest/results/        timestamped results (ignored)
```
