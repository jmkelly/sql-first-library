# CQRS

The same library demo with the read and write paths deliberately separated.

- **Commands** (`BorrowBook`, `ReturnBook`, `PayFines`) load a write aggregate,
  let the aggregate apply the rule, and persist through EF Core.
- **Queries** (`GetBooks`, `GetMembers`, `GetLoans`) never touch the write model.
  They go through Dapper and read the projection views `read_BookView`,
  `read_MemberView` and `read_LoanView`.

There is no message broker and no eventual-consistency window. The views are
ordinary SQLite views over the same write tables, so a command is visible to the
next query as soon as it commits. The split is architectural: the read model is
shaped for the page and cannot accidentally load or mutate an aggregate.

## Layout

| Project | Responsibility |
| --- | --- |
| `TheStacks.Cqrs.Domain` | `Member`, `Book`, `Loan`, `LibraryPolicy`. No EF Core or ASP.NET references. |
| `TheStacks.Cqrs.Application` | Commands, queries, handlers, the hand-rolled dispatcher, repository/read-model ports. |
| `TheStacks.Cqrs.Infrastructure` | EF Core write context and repositories, Dapper read model, SQLite bootstrap and seed. |
| `TheStacks.Cqrs.Web` | Minimal API adapters, dispatcher wiring, error middleware. |
| `TheStacks.Cqrs.Tests` | Aggregate unit tests plus HTTP/integration tests against a temporary SQLite file. |

## Write model

`Loan` owns the due date and the late-fine rule. `Book` owns availability.
`Member` owns membership status, the active-loan limit and the unpaid-fine rule.
The command handlers only coordinate: load, ask the aggregate, save.

Commands open a transaction with `BEGIN IMMEDIATE` through
`Microsoft.Data.Sqlite` before their first read. SQLite has a single writer, so
this serializes eligibility checks, the active-loan count and the insert. A
partial unique index (`UX_Loans_ActiveBook` on `BookId WHERE ReturnedAt IS NULL`)
is the database backstop for rule 3; a duplicate-key race is translated back to
`Book is already on loan.` rather than leaking a 500.

## Read model

SQLite has no user-defined schemas, so the schema-qualified `read.BookView`
names become `read_BookView`, `read_MemberView` and `read_LoanView`. The prefix
does the same job: these are projection views, and the Dapper SQL in
`ReadViewSql` only ever references them.

`read_MemberView` computes `ActiveLoans` and `OutstandingFines`; `read_LoanView`
joins the member and book names and computes `DaysOverdue`. The API's JSON
shapes come straight from these views. `ReadViewSql` is public so the tests can
assert that every query targets a view rather than a write table.

## Database

The app uses SQLite, not a server. The default file is:

```text
patterns/cqrs/src/TheStacks.Cqrs.Web/data/StacksCqrs.db
```

Create or point it elsewhere with `Database:Path` (or the
`Database__Path` environment variable):

```bash
Database__Path=/tmp/stacks-cqrs.db \
  dotnet run --project patterns/cqrs/src/TheStacks.Cqrs.Web
```

Startup calls `EnsureCreatedAsync`, refreshes the three views, and seeds the
eight books and three members only when those tables are empty. It never drops
the database.

## API

The contract is in [`docs/CONTRACT.md`](../../docs/CONTRACT.md). This pattern
serves it on **port 5088**:

```text
GET  /
GET  /api/meta
GET  /api/health
GET  /api/books
GET  /api/members
GET  /api/loans[?memberId=]
POST /api/loans
POST /api/loans/{loanId}/return
POST /api/members/{memberId}/pay-fines
```

Success JSON is PascalCase (`PropertyNamingPolicy = null`). Errors are
`{ "error": "<exact contract message>" }` with 400 for rule violations, 404 for
missing entities, 400 for malformed JSON and 500 for anything unexpected.

## Run

```bash
dotnet run --project patterns/cqrs/src/TheStacks.Cqrs.Web
# http://localhost:5088
```

Or build and run the solution:

```bash
dotnet build patterns/cqrs/TheStacks.Cqrs.slnx
dotnet run --project patterns/cqrs/src/TheStacks.Cqrs.Web
```

## Test

```bash
dotnet test patterns/cqrs/TheStacks.Cqrs.slnx
```

No Docker or SQL Server is required. The test fixture gives each run its own
temporary SQLite file, starts the real web application against it, and deletes
the file afterwards. Tests create unique members and books, so they can share
one database without interfering.

The suite covers every item in the contract's "Required tests", plus a
double-borrow concurrency test and tests that prove the reads come from the
`read_*` views and are immediately consistent with writes.
