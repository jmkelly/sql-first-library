# Dapper

The micro-ORM pattern for The Stacks. The SQL stays visible in C#, a
transaction-script service owns the lending rules, and Dapper maps rows to
records. The backend is the same library API as every other pattern; only the
seams differ.

## What this folder demonstrates

| Concern | Where it lives |
| --- | --- |
| HTTP routes and JSON | `src/TheStacks.Dapper.Web/Program.cs` |
| Lending rules, clock, due dates, fine arithmetic | `Domain/LendingService.cs` |
| Hand-written SQL and row mapping | `Data/LibraryRepository.cs` |
| Schema, seed, filtered unique index | `Data/DatabaseBootstrapper.cs` |
| Database file resolution | `Data/DatabaseHost.cs` |

There is no ORM, no query builder, no stored procedure and no database server.
Every runtime read and write is an explicit SQLite statement in the repository.
The service composes those statements into one transaction and makes the
business decisions in C#.

## Write path

`LendingService` uses a transaction script:

1. open a SQLite connection;
2. `BEGIN IMMEDIATE` (`BeginTransaction(deferred: false)`) to take the write
   lock before evaluating any rule;
3. read the settings, member, book, active-loan count and unpaid-fine balance;
4. apply the rules in C#;
5. insert the loan or update the return, update the book's availability, and
   commit.

SQLite has no row-level lock hints; `BEGIN IMMEDIATE` is the serialisation
point. `PRAGMA busy_timeout = 5000` lets a second writer wait for the current
one instead of failing with `SQLITE_BUSY`. The schema also has the partial
unique index

```sql
CREATE UNIQUE INDEX UX_Loans_ActiveBook
    ON Loans(BookId) WHERE ReturnedAt IS NULL;
```

so two active loans for the same book are impossible even if a writer bypasses
the service. A unique-constraint failure is mapped back to
`Book is already on loan.`.

## Read path

Dapper maps hand-written `SELECT`s into positional records. `GET /api/loans`
returns `LoanRow`s from the repository; the service projects `DaysOverdue` in
C# so the date rule is not hidden in SQL. `GET /api/members` computes
`ActiveLoans` and `OutstandingFines` in the query because they are read-only
projections.

Success JSON is PascalCase (`BookId`, `Title`, `DueAt`, ...): the app sets
`JsonSerializerOptions.PropertyNamingPolicy = null`. Errors are
`{ "error": "<message>" }` with the exact contract messages.

## Database

The default database is a SQLite file:

```text
<content root>/data/StacksDapper.db
```

When run from this folder with `dotnet run`, that is
`src/TheStacks.Dapper.Web/data/StacksDapper.db`. The file is created if missing
and seeded idempotently; it is never dropped on startup. The data directory is
gitignored.

Connection resolution:

1. `ConnectionStrings:StacksDapper` from configuration;
2. `STACKS_CONNECTION_STRING` (a SQLite connection string);
3. `data/StacksDapper.db` under the content root.

The app enables WAL journaling, foreign keys and a 5-second busy timeout.

## Run

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/StacksDapper.db"
dotnet run --project patterns/dapper/src/TheStacks.Dapper.Web
# API on http://localhost:5082
```

Without the environment variable it uses the in-folder `data/StacksDapper.db`.

## Test

Tests use a fresh temporary SQLite file per run. They need no SQL Server, no
Docker and no `STACKS_TEST_CONNECTION_STRING`.

```bash
dotnet test patterns/dapper/TheStacks.Dapper.slnx
```

The suite covers the borrow happy path, PascalCase JSON, duplicate-book and
loan-limit errors, inactive members, overdue and on-time returns, the unpaid
fine block and payment, unknown ids, loan filtering, malformed JSON, metadata,
and concurrent borrows of one book.

## The trade-off

Explicit SQL plus records is fast, predictable and easy to debug: the query is
right there, and Dapper does only mapping. The cost is manual work that an ORM
would do for you — every column, join and insert is maintained by hand, there
is no change tracking, and schema changes do not surface as compile errors.
The transaction-script service is also a natural gathering point: as lending
rules grow, `LendingService` can turn into a long procedural hotspot. That is
the comparison this folder is making. EF Core is the shortcut; tactical DDD is
the alternative when the rules deserve a model.
