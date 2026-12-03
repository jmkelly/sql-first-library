# Layered / N-tier

The classic enterprise arrangement: **controllers -> application service ->
repository interfaces -> EF Core repositories**. Each layer has one job, and the
dependencies only point one way.

This is one backend in [The Stacks](../../README.md) comparison lab. It serves the
same API, seed data and lending rules as every other pattern; only the seams move.

- Port: `5084`
- Database: `StacksLayered.db` (SQLite, under the app's `data` directory)
- Pattern slug: `layered`
- Family: N-tier

## Layers

```text
TheStacks.Layered.Web
  MVC controllers, DI composition, exception middleware
        |
        v
TheStacks.Layered.Application
  ILibraryService, DTOs, repository ports, unit-of-work port, lending rules
        |
        v
TheStacks.Layered.Domain
  Plain entities and enums; no EF Core, no ASP.NET
        ^
        |
TheStacks.Layered.Infrastructure
  EF Core DbContext, repository implementations, SQLite bootstrap and seed
```

| Project | Owns |
| --- | --- |
| `src/TheStacks.Layered.Domain` | `Book`, `Member`, `Loan`, `LibrarySettings`, `LoanState`. No framework references. |
| `src/TheStacks.Layered.Application` | `ILibraryService` and `LibraryService`, DTOs, `I*Repository`, `IUnitOfWork`, business-rule and not-found exceptions. No EF Core. |
| `src/TheStacks.Layered.Infrastructure` | `LibraryDbContext`, EF Core repository implementations, `IUnitOfWork` over SQLite, `EnsureCreated` + idempotent seed. |
| `src/TheStacks.Layered.Web` | `BooksController`, `MembersController`, `LoansController`, metadata controller, error middleware, JSON and DI wiring. |
| `tests/TheStacks.Layered.Tests` | HTTP contract tests, application-service tests, controller delegation tests and composition checks. |

The controllers only depend on `ILibraryService`. They never see `DbContext`, EF
Core, repositories, SQL or SQLite.

## Request flow

```text
POST /api/loans
  -> LoansController.Borrow
  -> ILibraryService.BorrowAsync
  -> IMemberRepository / IBookRepository / ILoanRepository
  -> EfMemberRepository / EfBookRepository / EfLoanRepository
  -> LibraryDbContext (EF Core, SQLite)
```

Reads follow the same path: `GET /api/books` goes through the controller, the
application service, the repository interface and the EF implementation.

The application service owns the rules:

1. the member exists and is active;
2. the book exists and is available;
3. the member has fewer than three active loans;
4. the member has no outstanding fines;
5. borrowing is due in 14 days and takes the book off the shelf;
6. returning assesses whole days late times `$0.50`, marks zero fines paid, and
   puts the book back;
7. paying fines clears every returned unpaid fine and returns the total;
8. unknown ids are 404, rule violations are 400, and the messages are the exact
   strings in [`docs/CONTRACT.md`](../../docs/CONTRACT.md).

## Concurrency

Two active loans for the same book are impossible:

- every write use case starts a **`BEGIN IMMEDIATE`** transaction (a serialized
  SQLite write transaction) before it checks availability or counts loans;
- the model creates a **filtered unique index**:
  `CREATE UNIQUE INDEX UX_Loans_ActiveBook ON Loans(BookId) WHERE ReturnedAt IS NULL`;
- `EfUnitOfWork` translates a SQLite unique-constraint failure on that index into
  the contract's `Book is already on loan.` rule error.

The integration suite includes a concurrent-borrow test that fires two requests at
the same book and asserts exactly one 201, one 400, and one active loan row.

## Run

From this folder:

```bash
dotnet run --project src/TheStacks.Layered.Web
# API on http://localhost:5084
```

The first start creates `data/StacksLayered.db` beside the built app and seeds the
eight books, three members and lending settings. Restarts reuse the file; the app
never drops the database.

To choose another SQLite file:

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/StacksLayered.db"
dotnet run --project src/TheStacks.Layered.Web
```

`ConnectionStrings:StacksLayered` in configuration takes precedence over the
environment variable. If neither is set, the app uses its own `data/StacksLayered.db`.

## Test

```bash
dotnet test TheStacks.Layered.slnx
```

Tests use a temporary SQLite file (unique per run) and delete it afterwards. No
Docker or external database server is required.

The suite covers every item in the contract's required-tests list:

- borrow happy path, 201 shape, due date and unavailable book;
- second borrow of the same book, inactive member and the fourth loan limit;
- overdue and on-time returns, fines and paid state;
- unpaid fines blocking borrowing and payment clearing them;
- unknown member, book and loan (404 with exact messages);
- loan filtering by member and `[]` for a member with no loans;
- PascalCase JSON properties;
- malformed JSON -> `400 {"error":"Invalid request body."}`;
- concurrent borrows of one book;
- service-level rules, controller-to-service delegation and DI composition.

## API

| Method | Route | Result |
| --- | --- | --- |
| GET | `/` | `{ "pattern": "layered", "hub": "..." }` |
| GET | `/api/meta` | pattern metadata |
| GET | `/api/health` | `{ "status": "ok", "database": "StacksLayered", "pattern": "layered" }` |
| GET | `/api/books` | books, ordered by title |
| GET | `/api/members` | members with active-loan and fine totals |
| GET | `/api/loans?memberId=1` | loans, newest first, optionally filtered |
| POST | `/api/loans` | 201 `{ LoanId, MemberId, BookId, DueAt }` |
| POST | `/api/loans/{loanId}/return` | 200 `{ LoanId, DaysLate, FineAmount, ReturnedAt }` |
| POST | `/api/members/{memberId}/pay-fines` | 200 `{ MemberId, AmountPaid }` |

Success DTOs are PascalCase (`PropertyNamingPolicy = null`). Metadata and error
bodies keep their documented lowercase keys.

## Why this pattern

Reach for layered architecture when the team already thinks in controllers,
services and repositories, and the domain is not the hard part. It is deliberately
the baseline the other patterns argue with: every request crosses explicit layer
boundaries, which is easy to navigate but adds ceremony as the rules grow.
