# Vertical slice

One request, one folder. Each feature in this pattern owns its route, request and
response shape, validation, transaction and SQL. There is no shared repository layer
and no shared application service to trace through.

## Layout

```text
src/TheStacks.VerticalSlice.Web/
  Features/
    Catalogue/GetBooks.cs       GET /api/books
    Members/GetMembers.cs       GET /api/members
    Members/PayFines.cs         POST /api/members/{memberId}/pay-fines
    Loans/GetLoans.cs           GET /api/loans[?memberId=]
    Loans/BorrowBook.cs         POST /api/loans
    Loans/ReturnBook.cs         POST /api/loans/{loanId}/return
  Infrastructure/
    DatabaseBootstrapper.cs     schema + idempotent seed
    DatabaseHost.cs             SQLite file location and lifecycle
    SqliteConnectionFactory.cs  shared connection factory
    ApiException.cs             typed 400/404 failures
    ApiExceptionMiddleware.cs   contract error shape
tests/TheStacks.VerticalSlice.Tests/
```

Shared infrastructure stops at the database file, connection factory, bootstrap and
error middleware. A feature's query, mapping and rules stay in its own file. Borrow
owns its `BEGIN IMMEDIATE` transaction; Return owns fine assessment; PayFines owns
payment; GetLoans owns its optional member filter.

## Database

The app uses a local SQLite file, not a server:

```text
<app binary>/data/StacksVerticalSlice.db
```

It is created if missing and seeded idempotently; the app never deletes it on start.
`STACKS_DB_DIR` moves the default file, and a SQLite connection string in
`ConnectionStrings:StacksVerticalSlice` or `STACKS_CONNECTION_STRING` takes priority.
The test suite points that setting at a temporary file, so tests need no Docker and
never touch the developer database.

The filtered unique index `UX_Loans_ActiveBook` makes two active loans for the same
book impossible. Borrow runs in `BEGIN IMMEDIATE`, so one writer owns the database
before the availability, loan-limit and fine checks run.

## Run

```bash
dotnet run --project patterns/vertical-slice/src/TheStacks.VerticalSlice.Web
# API on http://localhost:5085
```

From this folder:

```bash
dotnet run --project src/TheStacks.VerticalSlice.Web
curl -s localhost:5085/api/health
curl -s localhost:5085/api/books
curl -s localhost:5085/api/members
curl -s -X POST localhost:5085/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5085/api/loans/1/return
curl -s -X POST localhost:5085/api/members/1/pay-fines
```

## Test

```bash
dotnet test TheStacks.VerticalSlice.slnx
```

The integration suite starts the real API through `WebApplicationFactory` over a
temporary SQLite file under `/tmp`. It covers the borrow happy path, concurrency,
inactive members, the three-loan limit, overdue and on-time returns, unpaid fines and
payment, unknown ids, loan filtering, seed data, PascalCase JSON and malformed bodies.

The shared contract is in [`../../docs/CONTRACT.md`](../../docs/CONTRACT.md). The
patterns comparison is in [`../../docs/PATTERNS.md`](../../docs/PATTERNS.md).
