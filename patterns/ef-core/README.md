# EF Core pattern

The ORM-first entry in The Stacks comparison lab. EF Core maps four simple
tables, tracks the entities, translates LINQ, and a small service applies the
lending rules. SQLite keeps the demo a single self-contained file.

- **Port:** 5083
- **Database:** `StacksEfCore.db` under `App_Data/`
- **Family:** ORM-first
- **Source:** `patterns/ef-core`

## What this folder demonstrates

- An anemic model: `Book`, `Member`, `Loan` and `LibrarySetting` are entities
  with public setters and no domain behavior. This is deliberately the CRUD end
  of the spectrum, not the tactical DDD folder.
- `LibraryDbContext` owns the mapping, relationships and the partial unique
  index on active loans.
- Reads use LINQ and `AsNoTracking()`; the service projects straight into the
  API response shapes.
- Writes load tracked entities, change them, and call `SaveChanges()` inside a
  SQLite transaction.
- SQLite has no native decimal type, so money columns use a `decimal`/`double`
  value converter. That keeps `SUM(FineAmount)` translatable while the API
  still exposes decimal amounts.

## Lending rules and concurrency

`LibraryService` checks, in contract order:

1. the member exists and is active;
2. the book exists and is available;
3. the member has fewer than three active loans;
4. the member has no returned, unpaid fines.

Borrowing opens an explicit SQLite **`BEGIN IMMEDIATE`** transaction
(`SqliteConnection.BeginTransaction(deferred: false)`), which takes the write
lock before any reads. Concurrent borrowers therefore serialise instead of both
seeing a free book. A partial unique index
(`UX_Loans_ActiveBook ON Loans(BookId) WHERE ReturnedAt IS NULL`) makes two
active loans for one book impossible even if the application check is raced;
the resulting constraint error maps to 400 `Book is already on loan.`.

Returning locks the write path, assesses whole UTC days late at `$0.50/day`,
marks a zero fine paid, and puts the book back on the shelf. Paying fines marks
every returned unpaid fine paid and returns the total.

## Run

```bash
dotnet run --project src/TheStacks.EfCore.Web
# API on http://localhost:5083
```

By default the app creates `App_Data/StacksEfCore.db` under its content root
(created on first start, reused on later starts). Set
`ConnectionStrings:StacksEfCore` in configuration, or use the equivalent
environment variable `ConnectionStrings__StacksEfCore`, to point at another
SQLite file.

On start-up the app calls `EnsureCreatedAsync`, creates the model tables if the
file already exists but is empty, ensures the partial indexes, and inserts the
eight books, three members and library settings idempotently. The database file
is never deleted or recreated.

```bash
export ConnectionStrings__StacksEfCore='Data Source=/tmp/StacksEfCore.db;Foreign Keys=True'
dotnet run --project src/TheStacks.EfCore.Web
```

## Test

The integration tests start `WebApplicationFactory<Program>` against a unique
temporary SQLite file, then delete the file when the fixture shuts down. No
Docker or SQL Server is involved. Tests share that file and isolate rows with
unique members and books.

```bash
dotnet test TheStacks.EfCore.slnx
```

Coverage includes borrow/return/pay happy paths, due dates, the active-loan
limit, inactive members, overdue and on-time fines, unpaid-fine blocking,
unknown ids, loan filtering, malformed JSON, duplicate returns, concurrent
borrows of one book, and the PascalCase response names.

## API

| Method | Route | Result |
| --- | --- | --- |
| GET | `/` | pattern slug and hub link |
| GET | `/api/meta` | standalone metadata |
| GET | `/api/health` | status, database, pattern |
| GET | `/api/books` | books ordered by title |
| GET | `/api/members` | members ordered by name, with loan/fine totals |
| GET | `/api/loans?memberId=1` | loans newest first, optionally by member |
| POST | `/api/loans` | 201 with loan id and due date |
| POST | `/api/loans/{id}/return` | 200 with days late and fine |
| POST | `/api/members/{id}/pay-fines` | 200 with amount paid |

Success DTOs are serialized with `PropertyNamingPolicy = null`, so their names
are PascalCase exactly as `docs/CONTRACT.md` requires. Metadata and health use
the contract's lowercase keys. Rule violations are 400, missing rows 404,
malformed JSON 400 `Invalid request body.`, and unexpected failures 500
`An unexpected error occurred.`; every error body is `{ "error": "..." }`.

## Layout

```text
src/TheStacks.EfCore.Web/
  Program.cs                 minimal API, JSON options, error mapping, DI
  Contracts/                 PascalCase response DTOs
  Data/
    LibraryDbContext.cs      entities, mappings, partial unique index
    DatabaseInitializer.cs   EnsureCreated + idempotent seed/indexes
    DatabaseHost.cs          SQLite path and connection string
  Models/                    anemic entities with public setters
  Services/
    LibraryService.cs        LINQ reads and BEGIN IMMEDIATE writes
    LibraryException.cs      rule/missing-row status and message
tests/TheStacks.EfCore.Tests/
  SqliteFixture.cs           temporary file + WebApplicationFactory fixture
  LibraryApiTests.cs         contract integration tests
```
