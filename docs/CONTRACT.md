# Shared behaviour contract

Every backend in `patterns/` implements the same library demo behind the same API.
The architecture is the variable; the contract is not.

The hub at `http://localhost:5080` proxies `/proxy/{slug}/...` to the backend on its
assigned port. The browser never talks to a pattern directly.

## Domain

Seed data is created idempotently on first start. Do not recreate or drop the SQLite
file on every run.

### Library settings

| Setting | Value |
| --- | --- |
| `LoanPeriodDays` | 14 |
| `MaxActiveLoans` | 3 |
| `DailyFineRate` | 0.50 |

### Books (8)

| Title | Author | ISBN |
| --- | --- | --- |
| The Pragmatic Programmer | Andrew Hunt & David Thomas | 978-0201616224 |
| Designing Data-Intensive Applications | Martin Kleppmann | 978-1449373320 |
| Clean Code | Robert C. Martin | 978-0132350884 |
| The Mythical Man-Month | Frederick P. Brooks Jr. | 978-0201835953 |
| Refactoring | Martin Fowler | 978-0134757599 |
| Working Effectively with Legacy Code | Michael C. Feathers | 978-0131177055 |
| Domain-Driven Design | Eric Evans | 978-0321125217 |
| SQL Server Query Tuning and Optimization | Benjamin Nevarez | 978-1803242620 |

All start on the shelf (`IsAvailable = true`).

### Members (3)

| Name | Email | Active |
| --- | --- | --- |
| Ada Lovelace | ada@example.com | yes |
| Grace Hopper | grace@example.com | yes |
| Alan Turing | alan@example.com | no |

### Lending rules

1. Borrow only when the member exists, is active, has fewer than 3 active loans, has no
   outstanding fines, and the book exists and is available.
2. Borrow sets `DueAt = now + 14 days` (UTC) and marks the book unavailable.
3. A member may never have two active loans for the same book, even under concurrent
   requests.
4. Return sets `ReturnedAt = now`, marks the book available, and assesses
   `DaysLate * 0.50`, where `DaysLate` is whole UTC days past `DueAt` (0 when on time).
5. A zero fine is recorded as paid. A positive fine starts unpaid.
6. Paying fines marks every returned, unpaid fine for that member as paid and returns
   the total paid.
7. An unpaid fine blocks new borrowing until it is paid.
8. Unknown member, book, or loan is a 404. A rule violation is a 400.

## API

All success responses are `application/json`. Error responses are
`{ "error": "<message>" }`.

Property names are **PascalCase**, exactly as listed. ASP.NET defaults to camelCase:
configure `JsonSerializerOptions.PropertyNamingPolicy = null`, or annotate every DTO
with `[JsonPropertyName]`. This is not optional; the shared UI reads these names.

Dates are ISO 8601 UTC. A trailing `Z` is preferred; the UI also accepts no offset.

### Metadata

| Method | Route | Response |
| --- | --- | --- |
| GET | `/` | `{ "pattern": "<slug>", "hub": "http://localhost:5080/?pattern=<slug>" }` |
| GET | `/api/meta` | `{ "slug", "name", "family", "port", "tagline", "database", "source" }` |
| GET | `/api/health` | `{ "status": "ok", "database": "<db>", "pattern": "<slug>" }` |

`/api/meta` and `/api/health` are for standalone use. The hub has its own catalogue.

### Reads

| Method | Route | Response |
| --- | --- | --- |
| GET | `/api/books` | array of `Book` |
| GET | `/api/members` | array of `Member` |
| GET | `/api/loans` | array of `Loan` |
| GET | `/api/loans?memberId=1` | array of `Loan`, filtered |

`Book`:

```json
{ "BookId": 1, "Title": "…", "Author": "…", "Isbn": "…", "IsAvailable": true }
```

Order by `Title`.

`Member`:

```json
{
  "MemberId": 1,
  "FullName": "Ada Lovelace",
  "Email": "ada@example.com",
  "IsActive": true,
  "JoinedAt": "2026-12-03T12:00:00Z",
  "ActiveLoans": 2,
  "OutstandingFines": 3.50
}
```

Order by `FullName`. `OutstandingFines` is the sum of returned, unpaid fines.

`Loan`:

```json
{
  "LoanId": 1,
  "MemberId": 1,
  "MemberName": "Ada Lovelace",
  "BookId": 1,
  "BookTitle": "The Pragmatic Programmer",
  "BorrowedAt": "2026-12-03T12:00:00Z",
  "DueAt": "2026-12-17T12:00:00Z",
  "ReturnedAt": null,
  "FineAmount": 0.00,
  "FinePaid": false,
  "DaysOverdue": 0
}
```

Order by `BorrowedAt` descending. `ReturnedAt` may be omitted instead of `null` when
the loan is active (the SQL-first `FOR JSON` output omits it); the UI accepts both.
`DaysOverdue` is whole UTC days past `DueAt` for active loans, otherwise `0`.

### Writes

| Method | Route | Body | Success |
| --- | --- | --- | --- |
| POST | `/api/loans` | `{ "memberId": 1, "bookId": 2 }` | `201` + `{ "LoanId", "MemberId", "BookId", "DueAt" }` |
| POST | `/api/loans/{loanId}/return` | none | `200` + `{ "LoanId", "DaysLate", "FineAmount", "ReturnedAt" }` |
| POST | `/api/members/{memberId}/pay-fines` | none | `200` + `{ "MemberId", "AmountPaid" }` |

Request bodies are case-insensitive in ASP.NET model binding. Keep the documented
camelCase names in examples.

### Errors

| Situation | Status | `error` |
| --- | --- | --- |
| Inactive member | 400 | `Member is inactive.` |
| Book already on loan | 400 | `Book is already on loan.` |
| Fourth active loan | 400 | `Member has reached the active loan limit.` |
| Member has unpaid fines | 400 | `Member has unpaid fines.` |
| Return an already returned loan | 400 | `Loan has already been returned.` |
| Unknown member | 404 | `Member not found.` |
| Unknown book | 404 | `Book not found.` |
| Unknown loan | 404 | `Loan not found.` |
| Malformed JSON body | 400 | `Invalid request body.` |
| Unexpected failure | 500 | `An unexpected error occurred.` |

The exact messages matter: the shared UI displays them verbatim.

## Database ownership

Each pattern owns its SQLite file. Never read another pattern's database.

| Pattern | Slug | Port | SQLite file |
| --- | --- | --- | --- |
| SQL-first | `sql-first` | 5081 | `StacksSqlFirst.db` |
| Dapper | `dapper` | 5082 | `StacksDapper.db` |
| EF Core | `ef-core` | 5083 | `StacksEfCore.db` |
| Layered | `layered` | 5084 | `StacksLayered.db` |
| Vertical slice | `vertical-slice` | 5085 | `StacksVerticalSlice.db` |
| Clean / hexagonal | `clean` | 5086 | `StacksClean.db` |
| Tactical DDD | `ddd` | 5087 | `StacksDdd.db` |
| CQRS | `cqrs` | 5088 | `StacksCqrs.db` |
| Event sourcing | `event-sourcing` | 5089 | `StacksEventSourcing.db` |
| Modular monolith | `modular-monolith` | 5090 | `StacksModularMonolith.db` |

Connection resolution:

1. `ConnectionStrings:<DatabaseName>` from configuration, or
2. `STACKS_CONNECTION_STRING` from the environment (a SQLite connection string), or
3. a file named `<DatabaseName>.db` under `STACKS_DB_DIR`, or the app's `data` folder.

SQLite has no server and no Docker dependency. The file and schema must be created if
missing and seeded idempotently. Do not drop it on startup; the demo is expected to
survive restarts. Use `PRAGMA foreign_keys = ON` and `busy_timeout` on each connection.
Writes that check lending rules use `BEGIN IMMEDIATE` or an equivalent serialized
transaction.

## Required tests

Each pattern needs an integration test project that runs against a real SQLite file and
covers at least:

- borrow happy path: 201 shape, due date ~14 days, book now unavailable;
- second borrow of the same book: 400 `Book is already on loan.`;
- inactive member: 400 `Member is inactive.`;
- fourth active loan: 400 `Member has reached the active loan limit.`;
- overdue return: `DaysLate` and `FineAmount` (arrange the due date in the past);
- on-time return: zero fine, recorded as paid;
- unpaid fine blocks borrowing; paying clears it and borrowing succeeds;
- unknown member, book and loan: 404 with the documented messages;
- `GET /api/loans` filters by `memberId` and returns `[]` for a member with no loans;
- JSON property names are PascalCase.

Use `shared/TheStacks.Testing/SqliteFixture.cs` for a disposable temporary SQLite
file. Tests may insert fixture rows directly, but the application under test must go
through its normal data path. No Docker, no database server, no Testcontainers.

## Package policy

`Directory.Packages.props` owns package versions centrally. Add `<PackageReference>`s
without a `Version` attribute. The lab uses `Microsoft.Data.Sqlite`,
`Microsoft.EntityFrameworkCore.Sqlite` and Dapper. If a pattern genuinely needs a
package not listed there, add the version to `Directory.Packages.props` as part of the
cross-cutting change, not inside the pattern folder.
