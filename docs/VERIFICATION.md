# Verification record

Run on 2026-12-03 against the merged `main` with SQLite only.

## Build and tests

```bash
dotnet build TheStacks.slnx --nologo
dotnet test  TheStacks.slnx --nologo
```

- Build: 39 projects, 0 warnings, 0 errors.
- Tests: 11 test projects, **261 passed**, 0 failed, 0 skipped.
- Per pattern: SQL-first 18, Dapper 19, EF Core 17, Layered 29, Vertical slice 19,
  Clean 38, Tactical DDD 27, CQRS 35, Event sourcing 34, Modular monolith 21.
- Hub: 4.

## Live lab

```bash
./scripts/run-all.sh
```

All ten backends and the hub answered on ports 5080 through 5090.

```bash
./scripts/smoke.sh
```

Every slug answered `/health`, `/books`, `/members` and `/loans` through the hub proxy.
Every slug returned `404` for an unknown loan.

```bash
./scripts/ui-smoke.sh
```

Every slug rendered the shared catalogue with 8 books, 3 members, the expected database
name and headline, 10 pattern options and a live connection.

The masthead selector was also exercised with a real browser. Switching to Dapper,
Tactical DDD, Event sourcing and Modular monolith updated the headline, database name,
library rows and `?pattern=` URL.

## Screenshots

`docs/screenshots/desktop-light.png`, `desktop-dark.png` and `mobile-light.png` were
regenerated from the running hub with the SQL-first demo state:

- 4 of 8 books on the shelf.
- 4 active loans and 1 returned loan.
- Ada has a `$3.50` unpaid fine from a 7-day-late return.
- Grace has one loan 3 days overdue.

## SQLite check

The merged tree contains no `Microsoft.Data.SqlClient`, `SqlServer`, Testcontainers or
Docker dependency in the app and test projects. SQLite files are created on demand and
ignored by Git. The SQL-first pattern uses SQLite triggers and JSON views because SQLite
has no stored procedures.
