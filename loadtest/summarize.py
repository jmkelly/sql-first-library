#!/usr/bin/env python3
"""Summarize the Locust CSV files produced by loadtest/run.sh."""

from __future__ import annotations

import csv
import re
import statistics
import sys
from dataclasses import dataclass, field
from pathlib import Path

STATS_RE = re.compile(r"^(read|write|mixed)__(.+)__r(\d+)_stats\.csv$")


@dataclass
class Sample:
    scenario: str
    slug: str
    rep: int
    requests: int
    failures: int
    cycles: int
    rps: float
    mean_ms: float
    p50_ms: float
    p95_ms: float
    p99_ms: float
    max_ms: float


@dataclass
class Group:
    scenario: str
    slug: str
    samples: list[Sample] = field(default_factory=list)

    @property
    def reps(self) -> int:
        return len(self.samples)

    @property
    def requests(self) -> int:
        return sum(sample.requests for sample in self.samples)

    @property
    def failures(self) -> int:
        return sum(sample.failures for sample in self.samples)

    @property
    def cycles(self) -> int:
        return sum(sample.cycles for sample in self.samples)

    def median(self, attribute: str) -> float:
        return float(statistics.median(getattr(sample, attribute) for sample in self.samples))

    @property
    def rps(self) -> float:
        return self.median("rps")

    @property
    def mean_ms(self) -> float:
        return self.median("mean_ms")

    @property
    def p50_ms(self) -> float:
        return self.median("p50_ms")

    @property
    def p95_ms(self) -> float:
        return self.median("p95_ms")

    @property
    def p99_ms(self) -> float:
        return self.median("p99_ms")

    @property
    def max_ms(self) -> float:
        return self.median("max_ms")


@dataclass
class Failure:
    scenario: str
    slug: str
    rep: int
    method: str
    name: str
    error: str
    occurrences: int


def number(row: dict[str, str], key: str, default: float = 0.0) -> float:
    value = row.get(key)
    if value is None or value == "":
        return default
    try:
        return float(value)
    except ValueError:
        return default


def read_metadata(results: Path) -> dict[str, str]:
    metadata: dict[str, str] = {}
    path = results / "metadata.txt"
    if not path.exists():
        return metadata
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        if "=" in line:
            key, value = line.split("=", 1)
            metadata[key] = value
    return metadata


def parse_stats(path: Path, scenario: str, slug: str, rep: int) -> Sample | None:
    with path.open(newline="", encoding="utf-8") as handle:
        rows = list(csv.DictReader(handle))
    aggregated = next((row for row in rows if row.get("Name") == "Aggregated"), None)
    if aggregated is None:
        return None

    cycles = sum(
        int(number(row, "Request Count"))
        for row in rows
        if "[borrow]" in (row.get("Name") or "")
    )
    return Sample(
        scenario=scenario,
        slug=slug,
        rep=rep,
        requests=int(number(aggregated, "Request Count")),
        failures=int(number(aggregated, "Failure Count")),
        cycles=cycles,
        rps=number(aggregated, "Requests/s"),
        mean_ms=number(aggregated, "Average Response Time"),
        p50_ms=number(aggregated, "50%"),
        p95_ms=number(aggregated, "95%"),
        p99_ms=number(aggregated, "99%"),
        max_ms=number(aggregated, "100%"),
    )


def parse_failures(results: Path) -> list[Failure]:
    failures: list[Failure] = []
    for path in sorted(results.glob("*_failures.csv")):
        match = STATS_RE.match(path.name.replace("_failures.csv", "_stats.csv"))
        if not match:
            continue
        scenario, slug, rep = match.group(1), match.group(2), int(match.group(3))
        with path.open(newline="", encoding="utf-8") as handle:
            for row in csv.DictReader(handle):
                error = (row.get("Error") or "").strip()
                if not error:
                    continue
                failures.append(
                    Failure(
                        scenario=scenario,
                        slug=slug,
                        rep=rep,
                        method=row.get("Method") or "—",
                        name=row.get("Name") or "—",
                        error=error,
                        occurrences=int(number(row, "Occurrences", 1)),
                    )
                )

    for path in sorted(results.glob("*_exceptions.csv")):
        match = STATS_RE.match(path.name.replace("_exceptions.csv", "_stats.csv"))
        if not match:
            continue
        scenario, slug, rep = match.group(1), match.group(2), int(match.group(3))
        with path.open(newline="", encoding="utf-8") as handle:
            for row in csv.DictReader(handle):
                message = (row.get("Message") or "").strip()
                if not message:
                    continue
                failures.append(
                    Failure(
                        scenario=scenario,
                        slug=slug,
                        rep=rep,
                        method="—",
                        name="exception",
                        error=message,
                        occurrences=int(number(row, "Count", 1)),
                    )
                )
    return failures


def fmt_int(value: int) -> str:
    return f"{value:,}"


def fmt_float(value: float, digits: int = 1) -> str:
    return f"{value:,.{digits}f}"


def table_for(groups: list[Group], scenario: str, users: dict[str, str], results: Path) -> list[str]:
    rows = sorted(groups, key=lambda group: group.rps, reverse=True)
    if not rows:
        return []
    best = max(group.rps for group in rows)
    lines = [
        f"### {scenario.title()} scenario",
        "",
        "| Pattern | Users | Requests | Failures | Cycles | RPS | Mean ms | p50 ms | p95 ms | p99 ms | vs best |",
        "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |",
    ]
    for group in rows:
        first_rep = min(sample.rep for sample in group.samples)
        html = f"{scenario}__{group.slug}__r{first_rep}.html"
        label = f"[{group.slug}]({html})" if (results / html).exists() else group.slug
        cycles = fmt_int(group.cycles) if scenario != "read" else "—"
        ratio = group.rps / best if best > 0 else 0.0
        lines.append(
            "| "
            f"{label} | {users.get(scenario, '—')} | {fmt_int(group.requests)} | "
            f"{fmt_int(group.failures)} | {cycles} | {fmt_float(group.rps)} | "
            f"{fmt_float(group.mean_ms, 2)} | {fmt_float(group.p50_ms, 2)} | "
            f"{fmt_float(group.p95_ms, 2)} | {fmt_float(group.p99_ms, 2)} | "
            f"{ratio:.2f}x |"
        )
    lines.append("")
    return lines


def main() -> int:
    if len(sys.argv) != 2:
        raise SystemExit("usage: summarize.py <results-directory>")

    results = Path(sys.argv[1]).resolve()
    if not results.is_dir():
        raise SystemExit(f"not a directory: {results}")

    metadata = read_metadata(results)
    samples: list[Sample] = []
    for path in sorted(results.glob("*_stats.csv")):
        match = STATS_RE.match(path.name)
        if not match:
            continue
        scenario, slug, rep = match.group(1), match.group(2), int(match.group(3))
        sample = parse_stats(path, scenario, slug, rep)
        if sample is not None:
            samples.append(sample)

    groups: dict[tuple[str, str], Group] = {}
    for sample in samples:
        groups.setdefault((sample.scenario, sample.slug), Group(sample.scenario, sample.slug)).samples.append(sample)

    failures = parse_failures(results)

    scenarios = [value for value in metadata.get("scenarios", "").split(",") if value]
    if not scenarios:
        order = {"read": 0, "write": 1, "mixed": 2}
        scenarios = sorted({sample.scenario for sample in samples}, key=lambda name: order.get(name, 99))
    patterns = [value for value in metadata.get("patterns", "").split(",") if value]
    repeat = int(metadata.get("repeat", "1") or "1")

    missing: list[tuple[str, str, int]] = []
    if patterns:
        found = {(sample.scenario, sample.slug, sample.rep) for sample in samples}
        for scenario in scenarios:
            for slug in patterns:
                for rep in range(1, repeat + 1):
                    if (scenario, slug, rep) not in found:
                        missing.append((scenario, slug, rep))

    users = {
        "read": metadata.get("read_users", "—"),
        "write": metadata.get("write_users", "—"),
        "mixed": str(
            int(metadata.get("read_users", "0") or 0) + int(metadata.get("write_users", "0") or 0)
        )
        if metadata.get("read_users") and metadata.get("write_users")
        else "—",
    }

    lines = [
        "# The Stacks load test",
        "",
        f"- **Started:** {metadata.get('started_utc', 'n/a')}",
        f"- **Finished:** {metadata.get('finished_utc', 'n/a')}",
        f"- **Host:** {metadata.get('host', 'n/a')} ({metadata.get('cpus', '?')} CPUs)",
        f"- **CPU:** {metadata.get('cpu', 'n/a')}",
        f"- **Kernel:** {metadata.get('kernel', 'n/a')}",
        f"- **.NET:** {metadata.get('dotnet', 'n/a')}",
        f"- **Locust:** {metadata.get('locust', 'n/a')}",
        f"- **Command:** `{metadata.get('command', 'n/a')}`",
        f"- **Scenarios:** {', '.join(scenarios)}",
    ]
    if "read" in scenarios:
        lines.append(
            f"- **Read users:** {metadata.get('read_users', 'n/a')} "
            f"(think time {metadata.get('read_wait_ms', '0')} ms)"
        )
    if "write" in scenarios:
        lines.append(
            f"- **Write users:** {metadata.get('write_users', 'n/a')} "
            f"(wait {metadata.get('writer_wait_ms', '0')} ms between borrow/return cycles)"
        )
    lines.extend(
        [
            f"- **Measured run:** {metadata.get('run_time', 'n/a')} "
            f"after a {metadata.get('warmup_time', 'n/a')} warm-up, "
            f"{repeat} repetition(s)",
            "- **Target:** direct pattern backends on 127.0.0.1; the hub proxy is not included",
            "",
            "RPS is Locust's aggregate HTTP request rate. The read scenario serves the four routes",
            "the shared UI uses against the seed database. The write scenario runs borrow -> return",
            "cycles, so its requests are two per cycle and `Cycles` is the borrow count. `vs best`",
            "is this pattern's RPS divided by the best RPS in the same scenario.",
            "",
            "A single writer with a 50 ms wait is paced by the workload; compare its latency. Use",
            "four writers with `--writer-wait-ms 0` to compare write capacity. With more than one",
            "repetition, Requests/Failures/Cycles are totals across repetitions and RPS/latency are",
            "medians.",
            "",
        ]
    )

    for scenario in scenarios:
        scenario_groups = [group for (name, _), group in groups.items() if name == scenario]
        lines.extend(table_for(scenario_groups, scenario, users, results))

    lines.append("## Failures and exceptions")
    lines.append("")
    if failures:
        lines.append("| Scenario | Pattern | Rep | Method | Name | Error | Occurrences |")
        lines.append("| --- | --- | ---: | --- | --- | --- | ---: |")
        for failure in failures:
            error = failure.error.replace("|", "\\|").replace("\n", " ")
            lines.append(
                f"| {failure.scenario} | {failure.slug} | {failure.rep} | {failure.method} | "
                f"{failure.name} | {error} | {fmt_int(failure.occurrences)} |"
            )
    else:
        lines.append("No request failures or exceptions were recorded.")
    lines.append("")

    lines.append("## Missing runs")
    lines.append("")
    if missing:
        lines.append("| Scenario | Pattern | Rep |")
        lines.append("| --- | --- | ---: |")
        for scenario, slug, rep in missing:
            lines.append(f"| {scenario} | {slug} | {rep} |")
    else:
        lines.append("Every expected run produced a Locust stats file.")
    lines.append("")

    lines.append("## Raw data")
    lines.append("")
    lines.append(
        "Per run: `<scenario>__<pattern>__r<N>_stats.csv`, `_failures.csv`, `_exceptions.csv`, "
        "`.locust.log`, `.server.log` and `.html` in this directory."
    )
    lines.append("")

    markdown = "\n".join(lines)
    (results / "summary.md").write_text(markdown, encoding="utf-8")

    summary_rows = []
    for scenario in scenarios:
        scenario_groups = [group for (name, _), group in groups.items() if name == scenario]
        best = max((group.rps for group in scenario_groups), default=0.0)
        for group in sorted(scenario_groups, key=lambda item: item.rps, reverse=True):
            summary_rows.append(
                {
                    "scenario": scenario,
                    "pattern": group.slug,
                    "users": users.get(scenario, ""),
                    "reps": group.reps,
                    "requests": group.requests,
                    "failures": group.failures,
                    "cycles": group.cycles if scenario != "read" else "",
                    "rps": f"{group.rps:.3f}",
                    "mean_ms": f"{group.mean_ms:.3f}",
                    "p50_ms": f"{group.p50_ms:.3f}",
                    "p95_ms": f"{group.p95_ms:.3f}",
                    "p99_ms": f"{group.p99_ms:.3f}",
                    "max_ms": f"{group.max_ms:.3f}",
                    "vs_best": f"{(group.rps / best if best else 0):.3f}",
                }
            )

    csv_path = results / "summary.csv"
    fieldnames = [
        "scenario",
        "pattern",
        "users",
        "reps",
        "requests",
        "failures",
        "cycles",
        "rps",
        "mean_ms",
        "p50_ms",
        "p95_ms",
        "p99_ms",
        "max_ms",
        "vs_best",
    ]
    with csv_path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames)
        writer.writeheader()
        writer.writerows(summary_rows)

    print(markdown)
    print(f"Wrote {results / 'summary.md'} and {csv_path}")

    return 1 if failures or missing else 0


if __name__ == "__main__":
    raise SystemExit(main())
