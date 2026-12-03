# Modular monolith

A single deployable library API built from three bounded contexts. Catalogue, Membership
and Lending each own their persistence and expose a narrow in-process contract; the web
project is the composition root. This is the "small countries" pattern: one process, firm
boundaries.

- **Port:** 5090
- **Database:** SQLite file `StacksModularMonolith.db`
- **Default location:** `data/StacksModularMonolith.db` under the app's output directory
- **Pattern slug:** `modular-monolith`

## Modules

| Project | Owns | Tables | Public contract |
| --- | --- | --- | --- |
| `TheStacks.ModularMonolith.Catalog` | Books and shelf availability | `CatalogBooks` | `ICatalogModule` |
| `TheStacks.ModularMonolith.Membership` | Members and active status | `MembershipMembers` | `IMembershipModule` |
| `TheStacks.ModularMonolith.Lending` | Loans, due dates, fines and policy | `LendingLoans`, `LendingLibrarySettings` | `ILendingModule` |
| `TheStacks.ModularMonolith.Web` | HTTP, composition, bootstrap | — | composition root |

Each module project keeps its `DbContext` and entities `internal`. The only public
surface is the contract (`ICatalogModule`, `IMembershipModule`, `ILendingModule`) plus
its registration and initialisation extension. No module reads another module's tables;
the shared read responses are assembled in `Web/Composition/LibraryQueries.cs` from
contract calls.

SQLite has no schemas, so module ownership is expressed with table prefixes instead of
`catalog.*`, `membership.*` and `lending.*`.

## Rules and boundaries

- Lending checks eligibility through `IMembershipModule` and reserves/releases a book
  through `ICatalogModule`. It writes only `LendingLoans`.
- Membership owns member records. Lending owns the loan ledger and fines.
- `GET /api/members` composes membership rows with lending summaries (active loans and
  outstanding fines).
- `GET /api/loans` composes lending loans with member and book names through the
  membership and catalogue contracts.
- Borrowing is concurrency-safe in three layers:
  1. the catalogue reservation is a conditional `UPDATE ... WHERE IsAvailable = 1`;
  2. Lending starts `BEGIN IMMEDIATE` (Microsoft.Data.Sqlite
     `BeginTransaction(deferred: false)`) before checking the member's active loans and
     inserting the loan, serialising lending writers;
  3. a partial unique index,
     `UX_LendingLoans_ActiveBook ON LendingLoans(BookId) WHERE ReturnedAt IS NULL`,
     makes two active loans for one book impossible.
- Borrowing sets `DueAt` to 14 UTC days ahead. Returning assesses whole UTC days late at
  $0.50/day; a zero fine is recorded as paid. Paying fines clears every returned unpaid
  fine for the member.

## Database bootstrap

All three contexts share one SQLite file. EF Core's `EnsureCreated` is a database-wide
check, so calling it from three `DbContext`s would let the first context create the file
and the later contexts silently skip their tables. Each module instead runs an explicit
`CREATE TABLE IF NOT EXISTS` script for only its own tables and indexes, then seeds its
own reference data idempotently:

- Catalogue seeds the eight books.
- Membership seeds Ada, Grace and Alan.
- Lending seeds the single policy row (14 days, 3 loans, $0.50/day).

The database is never dropped on startup.

## Connection resolution

1. `ConnectionStrings:StacksModularMonolith` (an SQLite connection string).
2. `STACKS_CONNECTION_STRING` when it looks like a SQLite connection string or a bare
   file path.
3. Otherwise `data/StacksModularMonolith.db` under `AppContext.BaseDirectory`.

Example:

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/the-stacks-mm.db"
dotnet run --project patterns/modular-monolith/src/TheStacks.ModularMonolith.Web
```

## Run

```bash
dotnet run --project patterns/modular-monolith/src/TheStacks.ModularMonolith.Web
# API on http://localhost:5090
```

No Docker, SQL Server or test container is required. SQLite ships in the process.

## Test

```bash
dotnet test patterns/modular-monolith/TheStacks.ModularMonolith.slnx
```

The test fixture creates a temporary SQLite file, starts the API in-process with
`WebApplicationFactory`, runs the HTTP tests, and deletes the file afterwards. Tests use
unique members and books and do not touch the development database.

## Endpoints

- `GET /`
- `GET /api/meta`
- `GET /api/health`
- `GET /api/books`
- `GET /api/members`
- `GET /api/loans` (optional `?memberId=`)
- `POST /api/loans` — `{ "memberId": 1, "bookId": 1 }`
- `POST /api/loans/{loanId}/return`
- `POST /api/members/{memberId}/pay-fines`

Success JSON is PascalCase (`BookId`, `Title`, `ActiveLoans`, ...); errors are
`{ "error": "..." }`. The exact messages and status codes are in
[`docs/CONTRACT.md`](../../docs/CONTRACT.md).

## Verify by hand

```bash
curl -s localhost:5090/api/health
curl -s localhost:5090/api/books
curl -s localhost:5090/api/members
curl -s -X POST localhost:5090/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5090/api/loans/1/return
curl -s -X POST localhost:5090/api/members/1/pay-fines
```
