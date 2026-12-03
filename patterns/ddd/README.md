# Tactical DDD

The rich-domain counterpoint to the EF Core pattern. `Member`, `Book` and `Loan` are
aggregates; strongly typed ids and value objects make the language explicit; the
invariants are methods on the model. EF Core 10 persists whole aggregates to SQLite and
the application layer only orchestrates.

The API implements the shared contract in
[`docs/CONTRACT.md`](../../docs/CONTRACT.md): slug `ddd`, port `5087`, database
`StacksDdd`, and PascalCase success JSON.

## Layout

```text
src/
  TheStacks.Ddd.Domain/          aggregates, value objects, domain events, ports
  TheStacks.Ddd.Infrastructure/  EF Core mappings, repositories, queries, seeding,
                                 unit of work and the in-process event dispatcher
  TheStacks.Ddd.Web/             minimal API, composition, error middleware
tests/
  TheStacks.Ddd.Tests/           fast aggregate tests + HTTP tests on SQLite
```

## The model

| Type | What it owns |
| --- | --- |
| `Member` | Active status, the three-active-loan limit, and unpaid fines block borrowing. |
| `Book` | Availability. It cannot be borrowed twice. |
| `Loan` | Its due date, lateness, fine assessment, and paid/unpaid state. |
| `MemberId`, `BookId`, `LoanId` | Strongly typed identities instead of loose integers. |
| `Money`, `DueDate` | Fine arithmetic and whole-UTC-day lateness. |
| `LibraryPolicy` | Loan period (14 days), loan limit (3) and daily fine rate (0.50). |

`Member`, `Book` and `Loan` record `BookBorrowed`, `BookReturned` and `FinesPaid`
domain events. `LibraryUnitOfWork` saves the aggregates, commits the transaction, then
dispatches the recorded events in process. There is no broker.

Repositories persist whole aggregates and never expose `IQueryable`. The read side uses
`ILibraryQueries`, which returns purpose-shaped views for the API.

## Concurrency and persistence

Borrow runs inside a serializable SQLite transaction. The EF Core SQLite provider opens
it with `BEGIN IMMEDIATE`, so only one writer can hold the database at a time. The loan
table also has a filtered unique index, `UX_Loans_ActiveBook`, on `BookId` where
`ReturnedAt IS NULL`. Two active loans for the same book are therefore impossible even
if two requests race.

The schema is created with `EnsureCreatedAsync`; seeding is idempotent and the database
is never dropped on startup. The app keeps its file at:

```text
src/TheStacks.Ddd.Web/App_Data/StacksDdd.db
```

Override it with a configuration connection string, for example:

```bash
export ConnectionStrings__StacksDdd="Data Source=/tmp/stacks-ddd.db"
```

No Docker or SQL Server is required.

## Run

```bash
dotnet run --project src/TheStacks.Ddd.Web
# http://localhost:5087
```

```bash
curl -s localhost:5087/api/health
curl -s localhost:5087/api/books
curl -s localhost:5087/api/members
curl -s -X POST localhost:5087/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5087/api/loans/1/return
curl -s -X POST localhost:5087/api/members/1/pay-fines
```

## Test

```bash
dotnet test TheStacks.Ddd.slnx
```

The unit tests exercise the aggregates and domain events with no database. The
integration tests start the real web application against a temporary SQLite file, so
they need no Docker and leave no database behind.
