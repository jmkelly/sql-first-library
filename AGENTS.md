# Agent notes

Read `README.md` first. This repo is a deliberate architecture demo, not a normal app.

## Non-negotiables

- No ORM, micro-ORM, or query builder. Use `Microsoft.Data.SqlClient` directly.
- Runtime data access is stored procedures only: inline `EXEC dbo.usp_*` SQL with
  `SqlParameter`s. No table access from C#.
- Business rules stay in the T-SQL in
  `src/SqlFirstLibrary.Web/Data/DatabaseBootstrapper.cs`. Do not move eligibility,
  due-date, loan-limit, or fine logic into C#.
- Procs return JSON. The API writes that JSON out; do not reshape it into DTOs.
- Keep the app tier thin: bind, call, map `SqlException` 50001 -> 400 and 50002 -> 404.
- The demo must start SQL Server on demand through `DatabaseHost`/Testcontainers when no
  connection string is configured.

## Current state

The solution, package references, container host, inlined schema/function/procs/seed, and
this spec exist. Your job is the remaining implementation:

1. `Data/LibraryRepository.cs` with the six methods listed in the README.
2. `Program.cs` endpoint mapping and SQL error handling.
3. `wwwroot/index.html` single-page UI.
4. `tests/SqlFirstLibrary.Tests` fixture and integration tests.

Do not rewrite the database bootstrap unless you find a real SQL bug; if you change it,
keep it idempotent and re-run the tests.

## Verify before reporting done

```bash
dotnet build
dotnet test
dotnet run --project src/SqlFirstLibrary.Web
```

Then exercise the API, for example:

```bash
curl -s localhost:5080/api/books
curl -s localhost:5080/api/members
curl -s -X POST localhost:5080/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5080/api/loans/1/return
curl -s -X POST localhost:5080/api/members/1/pay-fines
```

Stop the app afterwards. Report what passed, the test count, and any deviations from the
spec.
