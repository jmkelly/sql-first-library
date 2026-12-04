# The Stacks

One library demo. Ten architectures. The same catalogue, the same lending rules, the
same API — only the seams move.

The Stacks is a deliberately small library console: members borrow books, return them,
and pay late fines. It is also a comparison lab. Every backend under `patterns/` serves
the identical contract and the same eight books and three members. The hub at
`http://localhost:5080` lets you switch between them without changing the page.

```text
browser (one shared catalogue UI)
        |
        v
hub :5080  ──  /proxy/{slug}/...  ──>  pattern backend :5081…5090
                                         |
                                         +── SQL-first: SQLite triggers and SQL views
                                         +── Dapper: explicit SQL, C# rules
                                         +── EF Core: tracked entities, LINQ
                                         +── Layered: controllers → services → repositories
                                         +── Vertical slice: one feature, one folder
                                         +── Clean: domain + use cases + ports
                                         +── Tactical DDD: aggregates and invariants
                                         +── CQRS: write model + read view
                                         +── Event sourcing: event log + projections
                                         +── Modular monolith: bounded contexts, one process
```

## The patterns

| Pattern | Folder | What the folder demonstrates |
| --- | --- | --- |
| **SQL-first** | [`patterns/sql-first`](patterns/sql-first) | Fat database, thin app. Triggers and SQL views own the rules; C# binds ids and passes JSON through. |
| **Dapper** | [`patterns/dapper`](patterns/dapper) | Micro-ORM. Hand-written SQL stays visible; a transaction-script service owns the rules. |
| **EF Core** | [`patterns/ef-core`](patterns/ef-core) | ORM-first. Tracked entities and LINQ, with a small service over the model. |
| **Layered** | [`patterns/layered`](patterns/layered) | Classic N-tier. Controllers, application service, repositories. |
| **Vertical slice** | [`patterns/vertical-slice`](patterns/vertical-slice) | Feature folders. Each request owns its handler and data access. |
| **Clean / hexagonal** | [`patterns/clean`](patterns/clean) | Dependency rule inward. Domain and use cases with replaceable adapters. |
| **Tactical DDD** | [`patterns/ddd`](patterns/ddd) | Aggregates, value objects and domain events. Invariants live on the model. |
| **CQRS** | [`patterns/cqrs`](patterns/cqrs) | Commands through the write model, queries through a denormalised read view. |
| **Event sourcing** | [`patterns/event-sourcing`](patterns/event-sourcing) | Append-only event streams, rehydrated aggregates, disposable projections. |
| **Modular monolith** | [`patterns/modular-monolith`](patterns/modular-monolith) | Bounded contexts with their own schemas, one deployable process. |

The detailed comparison — where the rules, reads and writes live — is in
[`docs/PATTERNS.md`](docs/PATTERNS.md). The shared behaviour contract is in
[`docs/CONTRACT.md`](docs/CONTRACT.md).

## Screenshots

The same catalogue, with the pattern selector in the masthead. The screenshot state has
Ada's returned-late fine and Grace's overdue loan, exactly as the demo seed describes.

| Desktop | Dark mode |
| --- | --- |
| [![Desktop UI in light mode](docs/screenshots/desktop-light.png)](docs/screenshots/desktop-light.png) | [![Desktop UI in dark mode](docs/screenshots/desktop-dark.png)](docs/screenshots/desktop-dark.png) |

<p align="center">
  <a href="docs/screenshots/mobile-light.png">
    <img src="docs/screenshots/mobile-light.png" alt="Mobile UI in light mode" width="320">
  </a>
</p>

## Why one demo

A library is small enough to hold in your head and rich enough to expose real seams:
eligibility, loan limits, due dates, fines, payment, concurrency and reporting. Keeping
the UI, seed data and API fixed means the differences you see are architectural, not
cosmetic.

The rules are identical in every folder:

- an active member with fewer than three active loans and no fines may borrow;
- borrowing sets a 14-day due date and takes the book off the shelf;
- returning assesses `days late × $0.50` and puts the book back;
- paying fines clears the member's balance;
- an unpaid fine blocks new borrowing;
- two active loans for the same book are impossible.

## Run all ten

No Docker and no database server. Each backend owns a SQLite file.

```bash
./scripts/run-all.sh
# open http://localhost:5080
```

The script starts every pattern backend on its port, then the hub. Use the pattern
selector in the masthead to switch backends. The UI reloads the library through the hub
proxy, so there is no CORS and no second frontend to maintain.

Stop the app processes:

```bash
./scripts/stop-all.sh
```

Logs land in `.run/<slug>.log`. SQLite files land in each app's data folder; apps that honor `STACKS_DB_DIR` use `.run/data`.

### Run one pattern on its own

Every folder is a standalone .NET solution. If no connection string is configured, the
app creates its SQLite file under its output `data` folder.

```bash
dotnet run --project patterns/ddd/src/TheStacks.Ddd.Web
# API on http://localhost:5087
```

Point one app at a specific file:

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/stacks-ddd.db"
dotnet run --project patterns/ddd/src/TheStacks.Ddd.Web
```

Each pattern's README has its own run and test commands.

## Compare performance

`loadtest/` drives the same Locust workload against every backend and writes a
comparison report. It publishes each pattern in Release, gives it a fresh SQLite
file and measures one pattern at a time.

```bash
./loadtest/run.sh --stop-demo
# read loadtest/results/<timestamp>/summary.md
```

Two scenarios are measured: a read-only mix of the four routes the UI uses, and
a borrow/return write loop. The hub is deliberately not in the path. See
[`loadtest/README.md`](loadtest/README.md) for the workload, options and the
fair-comparison caveats.

## Develop

Each pattern is deliberately independent: its own solution, projects, SQLite file, tests
and package choices. Do not add cross-pattern project references. The shared pieces are
the UI/hub, the contract, the seed rules, and the disposable SQLite test file.

```bash
dotnet build patterns/sql-first/TheStacks.SqlFirst.slnx
dotnet test  patterns/sql-first/TheStacks.SqlFirst.slnx
```

Run everything:

```bash
dotnet test TheStacks.slnx
# or, with the hub smoke checks:
./scripts/verify.sh
```

The root solution runs 261 tests across the ten patterns and the hub. The verification
script also builds the hub and runs each pattern solution against temporary SQLite
files. No Docker, no server, no Testcontainers.

## Layout

```text
TheStacks.slnx                     hub, shared, and every pattern
hub/TheStacks.Hub/                 shared UI + /api/patterns + /proxy/{slug}/...
shared/TheStacks.Testing/          disposable SQLite file for pattern tests
patterns/sql-first/                each folder is a standalone solution
patterns/dapper/
patterns/ef-core/
patterns/layered/
patterns/vertical-slice/
patterns/clean/
patterns/ddd/
patterns/cqrs/
patterns/event-sourcing/
patterns/modular-monolith/
docs/CONTRACT.md                   exact API, JSON, errors and seed data
docs/PATTERNS.md                   what each pattern demonstrates
docs/screenshots/                  shared UI evidence
PRODUCT.md                         product point of view and copy
DESIGN.md                          design tokens and component rules
scripts/                           run-all, stop-all, verify
loadtest/                          Locust comparison harness and reports
```

## The shared UI

One `wwwroot/index.html`, no build step, no CDN. It is intentionally the same page in
every mode: reading-room green masthead, catalogue card, metric strip, catalogue grid,
member register and loan ledger. The pattern selector changes the copy and the API base;
the layout and design system stay put.

The UI reads `/api/patterns` from the hub for each pattern's headline, rules, schema,
data-access summary, code sample and ledger note. The live database name comes from the
selected backend's `/api/health`.

The visual system is documented in [PRODUCT.md](PRODUCT.md) and [DESIGN.md](DESIGN.md).

## Definition of done

- [x] The hub serves the shared UI and proxies all ten pattern slugs.
- [x] SQL-first keeps its lending rules in SQLite triggers and SQL views.
- [x] Every pattern folder builds as its own solution.
- [x] Every pattern passes its integration tests against a real SQLite file.
- [x] Every pattern returns the exact contract, including PascalCase JSON and errors.
- [x] `./scripts/run-all.sh` starts the lab and the pattern selector switches cleanly.
- [x] README, `AGENTS.md`, `docs/CONTRACT.md` and `docs/PATTERNS.md` stay accurate.
