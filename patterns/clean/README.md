# Clean / hexagonal

The sixth pattern in The Stacks: the same library API, with the dependency rule pointing
inward. Domain and application code know nothing about HTTP or persistence; minimal APIs
and EF Core are adapters at the edge.

- **Slug:** `clean`
- **Port:** `5086`
- **Database:** `StacksClean` (SQLite file, `StacksClean.db`)
- **Solution:** `TheStacks.Clean.slnx`

## Shape

```text
             ┌──────────────────────────────┐
  HTTP  ────▶│ TheStacks.Clean.Web          │  minimal API, error middleware
             │  binds requests, maps errors │
             └──────────────┬───────────────┘
                            │ calls
             ┌──────────────▼───────────────┐
             │ TheStacks.Clean.Application  │  explicit use cases + ports
             │  GetBooks, BorrowBook, ...   │
             └──────────────┬───────────────┘
                            │ depends on
             ┌──────────────▼───────────────┐
             │ TheStacks.Clean.Domain       │  entities, value objects, rules
             └──────────────────────────────┘
                            ▲
                            │ implements ports
             ┌──────────────┴───────────────┐
             │ TheStacks.Clean.Infrastructure│  EF Core SQLite, seed, clock
             └──────────────────────────────┘
```

| Project | Owns | References |
| --- | --- | --- |
| `src/TheStacks.Clean.Domain` | `Book`, `Member`, `Loan`, `LibraryPolicy`, `RuleViolationException` | nothing |
| `src/TheStacks.Clean.Application` | use cases, ports, DTOs/read models | Domain |
| `src/TheStacks.Clean.Infrastructure` | `LibraryDbContext`, EF repositories, unit of work, SQLite bootstrap and seed | Application, Domain |
| `src/TheStacks.Clean.Web` | minimal API endpoints, DI composition, exception-to-HTTP mapping | Application, Infrastructure |
| `tests/TheStacks.Clean.Tests` | use-case unit tests, HTTP/integration tests, dependency-rule test | all of the above |

The dependency rule is enforced by a test that reflects over the Domain and Application
assemblies: neither may reference EF Core, ASP.NET Core, `Microsoft.Data.Sqlite`, or a
SQL client.

## Where the rules live

- **Domain entities** keep local invariants: a book cannot be borrowed twice, an inactive
  member cannot borrow, and a loan can only be returned once. `Loan` calculates the
  overdue days and fine. `LibraryPolicy` is a value object (`14`, `3`, `0.50`).
- **Application use cases** own the flow and the cross-entity rules: `BorrowBook` checks
  member, book, the active-loan limit, and unpaid fines in the contract's order; it also
  opens the write transaction. `ReturnBook` and `PayFines` are transactional too.
  `GetBooks`, `GetMembers` and `GetLoans` are query use cases over ports.
- **Adapters** only translate: the web adapter binds JSON and maps exceptions to the
  contract's status codes; the infrastructure adapter maps entities, joins and the
  SQLite file.

Ports live in `Application/Abstractions`: `IBookRepository`, `IMemberRepository`,
`ILoanRepository`, `IUnitOfWork`, and `IClock`. The use cases have no `DbContext` and no
`HttpContext`.

## SQLite persistence

The app uses `Microsoft.EntityFrameworkCore.Sqlite`, `UseSqlite`, `EnsureCreatedAsync`,
and an idempotent seed. The database is never dropped.

The default file is the app's data directory:

```text
<app base directory>/data/StacksClean.db
```

Connection resolution:

1. `ConnectionStrings:StacksClean` from configuration,
2. `STACKS_CONNECTION_STRING` from the environment,
3. the default file above.

A configured value may be a full SQLite connection string or a file path:

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/stacks-clean.db;Default Timeout=30;Foreign Keys=True"
dotnet run --project patterns/clean/src/TheStacks.Clean.Web
```

### Concurrency

Every write transaction is started with SQLite's `BEGIN IMMEDIATE` (via
`SqliteConnection.BeginTransaction(..., deferred: false)`). `BorrowBook` opens that
transaction before its first read, so a second concurrent borrow waits for the first to
commit, then sees the book unavailable and returns the contract's 400. A filtered unique
index, `UX_Loans_ActiveBook`, guards the same rule at the storage layer:

```sql
CREATE UNIQUE INDEX "UX_Loans_ActiveBook"
ON "Loans" ("BookId")
WHERE "ReturnedAt" IS NULL;
```

`EfUnitOfWork` translates a duplicate-active-loan constraint failure into
`Book is already on loan.` so a race still produces the documented response.

## API

The API matches [`docs/CONTRACT.md`](../../docs/CONTRACT.md):

| Method | Route |
| --- | --- |
| GET | `/` |
| GET | `/api/meta` |
| GET | `/api/health` |
| GET | `/api/books` |
| GET | `/api/members` |
| GET | `/api/loans` (optional `?memberId=`) |
| POST | `/api/loans` |
| POST | `/api/loans/{loanId}/return` |
| POST | `/api/members/{memberId}/pay-fines` |

Success payloads are PascalCase (`PropertyNamingPolicy = null`). Business-rule failures
are 400, not-found is 404, malformed JSON is 400 `Invalid request body.`, and unexpected
failures are 500 `An unexpected error occurred.`.

## Run

```bash
dotnet run --project patterns/clean/src/TheStacks.Clean.Web
# http://localhost:5086
```

```bash
curl -s localhost:5086/api/health
curl -s localhost:5086/api/books
curl -s localhost:5086/api/members
curl -s -X POST localhost:5086/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5086/api/loans/1/return
curl -s -X POST localhost:5086/api/members/1/pay-fines
```

## Test

```bash
dotnet test patterns/clean/TheStacks.Clean.slnx
```

The integration tests start one in-process web host over a temporary SQLite file in the
system temp directory. No Docker, no SQL Server, and no Testcontainers. Rows created by
each test use unique member emails and book ISBNs. The suite covers the contract's
required scenarios, concurrent borrowing for one book, the PascalCase JSON shape, and the
dependency rule itself.
