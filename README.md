# sql-first-library

A deliberately small C# demo of a **thin app tier over a fat database**.

Library lending is the excuse: members borrow books, return them, and pay late fines.
Every rule about who may borrow, when a loan is due, and what a return costs lives in
T-SQL. The C# app routes HTTP, binds parameters, and maps database errors to status codes.
It has no ORM, no query builder, and no business logic.

```text
browser (one static HTML page)
        |
        v
ASP.NET Core minimal API  ──  binds ids, maps SqlException -> HTTP
        |
        v
Microsoft.Data.SqlClient  ──  EXEC dbo.usp_* (inline SQL, parameters only)
        |
        v
SQL Server 2022 test container (Testcontainers, started on demand)
        |
        +-- tables, constraints, indexes
        +-- dbo.fn_OutstandingFineBalance
        +-- dbo.usp_GetBooks / usp_GetMembers / usp_GetLoans
        +-- dbo.usp_BorrowBook / usp_ReturnBook / usp_PayMemberFines
```

## Screenshots

Screenshot state: Ada has an unpaid `$3.50` fine from a late return, Grace has two active
loans (one three days overdue), and four of the eight books are on the shelf. The bootstrap
seeds the eight books and three members; the five loans are created through the API, with two
loans back-dated in SQL so the ledger shows an overdue return and an outstanding fine.

| Desktop | Dark mode |
| --- | --- |
| [![Desktop UI in light mode](docs/screenshots/desktop-light.png)](docs/screenshots/desktop-light.png) | [![Desktop UI in dark mode](docs/screenshots/desktop-dark.png)](docs/screenshots/desktop-dark.png) |

<p align="center">
  <a href="docs/screenshots/mobile-light.png">
    <img src="docs/screenshots/mobile-light.png" alt="Mobile UI in light mode" width="320">
  </a>
</p>

## Hard constraints

1. **No ORM, micro-ORM, or query builder.** Only `Microsoft.Data.SqlClient`.
2. **Runtime data access is stored procedures only.** The C# contains `EXEC dbo.usp_*`
   statements; it never selects, inserts, updates, or deletes a table.
3. **Business rules live in the database.** Due dates, loan limits, fine rates, eligibility,
   and fine payment are decided by T-SQL, not C#.
4. **The app tier stays thin.** The procs return JSON; the API writes that JSON out.
   Do not add DTOs that mirror the result sets.
5. **Schema and procs are inlined SQL.** They live in
   `src/SqlFirstLibrary.Web/Data/DatabaseBootstrapper.cs` as a C# raw string. The only
   direct DDL/DML in the app is that bootstrap.
6. **The demo runs with one command.** `dotnet run` starts SQL Server 2022 in a
   Testcontainers container if no connection string is configured.

## Layout

```text
SqlFirstLibrary.slnx
PRODUCT.md                       UI point of view + design references
DESIGN.md                        UI tokens, type and component rules
docs/screenshots/                rendered UI evidence
src/SqlFirstLibrary.Web/
  Program.cs                     app startup, endpoint mapping, error mapping
  Data/DatabaseBootstrapper.cs   inlined schema + function + procs + seed (done)
  Data/DatabaseHost.cs           Testcontainers lifecycle + bootstrap (done)
  Data/LibraryRepository.cs      ADO.NET calls to the procs (EXEC only)
  wwwroot/index.html             single-page UI (vanilla JS/CSS)
tests/SqlFirstLibrary.Tests/
  MsSqlFixture.cs                one container per test run
  LibraryRepositoryTests.cs      business-rule integration tests
```

## Domain

| Table | Purpose |
| --- | --- |
| `dbo.Members` | `MemberId`, `FullName`, `Email`, `IsActive`, `JoinedAt` |
| `dbo.Books` | `BookId`, `Title`, `Author`, `Isbn`, `IsAvailable` |
| `dbo.Loans` | `LoanId`, `MemberId`, `BookId`, `BorrowedAt`, `DueAt`, `ReturnedAt`, `FineAmount`, `FinePaid` |
| `dbo.LibrarySettings` | single row: `LoanPeriodDays = 14`, `MaxActiveLoans = 3`, `DailyFineRate = 0.50` |

Seed data: 8 books and 3 members (Ada and Grace active, Alan inactive).

### Business rules (implemented in SQL)

- A member may borrow only if they exist, are active, have fewer than `MaxActiveLoans`
  active loans, have no outstanding fines, and the book is available.
- Borrowing sets `DueAt = now + LoanPeriodDays` and marks the book unavailable.
- Returning sets `ReturnedAt`, marks the book available, and assesses
  `DaysLate * DailyFineRate` (UTC days past due).
- A zero fine is recorded as already paid.
- `usp_PayMemberFines` marks all outstanding fines for a member paid and returns the total.
- Borrowing is serialized with `UPDLOCK, HOLDLOCK`; a filtered unique index prevents two
  active loans for the same book.
- Error numbers: `50001` = business-rule violation (HTTP 400), `50002` = not found (HTTP 404).

## API contract

All success responses are the JSON produced by the proc (`application/json`), not reshaped
by C#. Errors are `{ "error": "<message from SQL>" }`; malformed JSON bodies return
`400` with `{ "error": "Invalid request body." }`.

| Method | Route | Proc | Success |
| --- | --- | --- | --- |
| GET | `/api/books` | `dbo.usp_GetBooks` | 200, JSON array |
| GET | `/api/members` | `dbo.usp_GetMembers` | 200, JSON array |
| GET | `/api/loans?memberId=1` | `dbo.usp_GetLoans @MemberId` | 200, JSON array; omit `memberId` for all |
| POST | `/api/loans` body `{ "memberId": 1, "bookId": 2 }` | `dbo.usp_BorrowBook` | 201, JSON object |
| POST | `/api/loans/{loanId}/return` | `dbo.usp_ReturnBook` | 200, JSON object |
| POST | `/api/members/{memberId}/pay-fines` | `dbo.usp_PayMemberFines` | 200, JSON object |
| GET | `/api/health` | none | 200, `{ "status": "ok", "database": "LibraryDb" }` |
| GET | `/` | none | static `wwwroot/index.html` |

`LibraryRepository` should expose:

```csharp
Task<string> GetBooksAsync(CancellationToken ct = default);
Task<string> GetMembersAsync(CancellationToken ct = default);
Task<string> GetLoansAsync(int? memberId, CancellationToken ct = default);
Task<string> BorrowBookAsync(int memberId, int bookId, CancellationToken ct = default);
Task<string> ReturnBookAsync(int loanId, CancellationToken ct = default);
Task<string> PayMemberFinesAsync(int memberId, CancellationToken ct = default);
```

Each method opens a `SqlConnection` from `DatabaseHost.ConnectionString`, uses
`CommandType.Text` with inline `EXEC dbo.usp_... @Param` SQL, binds `SqlParameter`s, and
returns the scalar JSON string (`"[]"` if a list proc returns null).

## UI

One `wwwroot/index.html`, no build step, no CDN:

- reading-room green masthead with a stack mark, product name and live SQL Server status;
- catalogue card in the hero with the live database, ruled schema facts and a stamped connection;
- metric strip for books on the shelf, active loans, active members and outstanding fines;
- catalogue grid: title/author/availability, member selector, Borrow action; on-loan cards show
  the due date or lateness instead of an action;
- member register: active loans, next due date, outstanding fines and Pay fines;
- loan ledger: active and returned, All/Active/Returned filters, overdue stamp, Return action;
- toast/banner for API errors (shows the SQL error message);
- responsive and readable in light/dark mode, with a compact catalogue list on phones.

The visual system is documented in [PRODUCT.md](PRODUCT.md) and [DESIGN.md](DESIGN.md). The seed is
the green glass of a reading-room lamp; oxblood is reserved for overdue loans and unpaid fines.

## Run

Docker must be available. First run pulls `mcr.microsoft.com/mssql/server:2022-latest`
if it is not already local.

```bash
dotnet run --project src/SqlFirstLibrary.Web
# http://localhost:5080
```

Use an existing SQL Server instead of a container:

```bash
export LIBRARY_CONNECTION_STRING="Server=localhost,1433;User Id=sa;Password=Your_password123;TrustServerCertificate=True"
dotnet run --project src/SqlFirstLibrary.Web
```

The bootstrap creates `LibraryDb` and is idempotent.

## Test

```bash
dotnet test
```

`MsSqlFixture` starts **one** SQL Server container for the test run, bootstraps the same
database, and exposes the connection string. Tests call `LibraryRepository` and assert on
the returned JSON. Arrange extra members/books with direct SQL in the fixture helper; the
repository under test must only use procs.

Cover at least:

- borrow happy path: loan JSON, book becomes unavailable;
- second borrow of the same book fails with `50001`;
- inactive member fails with `50001`;
- fourth active loan fails with `50001`;
- overdue return produces `DaysLate` and `FineAmount` (arrange by moving **both**
  `BorrowedAt` and `DueAt` into the past with direct SQL; the
  `DueAt > BorrowedAt` check constraint must hold);
- unpaid fine blocks borrowing; paying fines clears it and borrowing succeeds;
- unknown member/book/loan returns `50002`.

## Definition of done

- [x] `dotnet build` passes with no warnings.
- [x] `dotnet test` passes against a real SQL Server container.
- [x] `dotnet run` serves the UI at `http://localhost:5080`.
- [x] Every runtime SQL statement is an `EXEC dbo.usp_*` call.
- [x] Business rules are only in `DatabaseBootstrapper.cs` SQL.
- [x] README and `AGENTS.md` stay accurate.
