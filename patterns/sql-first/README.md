# SQL-first

The reference pattern: a thin app tier over a fat database.

Every lending rule lives in T-SQL. `LibraryRepository` binds parameters, executes one
stored procedure and returns the procedure's JSON unchanged. The API maps SQL error
`50001` to `400` and `50002` to `404`; it does not reshape the payload or re-check a
rule in C#.

```text
HTTP  ->  minimal API  ->  LibraryRepository  ->  EXEC dbo.usp_*  ->  SQL Server 2022
             |                                        |
             +-- bind ids, map errors                 +-- rules, transactions, JSON
```

## Layout

```text
TheStacks.SqlFirst.slnx
src/TheStacks.SqlFirst.Web/
  Program.cs                     routes, health/meta, error middleware
  Data/DatabaseBootstrapper.cs   schema, function, six procs, seed
  Data/DatabaseHost.cs           configured server or Testcontainers
  Data/LibraryRepository.cs      inline EXEC calls only
tests/TheStacks.SqlFirst.Tests/
  MsSqlFixture.cs                one SQL Server for the run
  LibraryRepositoryTests.cs      business-rule integration tests
```

## Database

| Object | Job |
| --- | --- |
| `dbo.Members` | member identity and active flag |
| `dbo.Books` | catalogue and shelf state |
| `dbo.Loans` | borrow/return ledger and fine |
| `dbo.LibrarySettings` | 14 days, 3 loans, $0.50/day |
| `dbo.fn_OutstandingFineBalance` | unpaid returned fines for a member |
| `dbo.usp_GetBooks` | catalogue JSON, ordered by title |
| `dbo.usp_GetMembers` | members plus active-loan count and fine balance |
| `dbo.usp_GetLoans` | ledger JSON, optional member filter |
| `dbo.usp_BorrowBook` | eligibility, limit, fine block, 14-day due date |
| `dbo.usp_ReturnBook` | return, shelf state, `days late × $0.50` |
| `dbo.usp_PayMemberFines` | mark returned unpaid fines paid, return total |

Borrowing takes `UPDLOCK, HOLDLOCK` locks on the member, book and active-loan set. A
filtered unique index (`BookId WHERE ReturnedAt IS NULL`) is the backstop against two
active loans for one book.

The procs assign `FOR JSON` output to `nvarchar(max)` before selecting it. A bare
`FOR JSON` procedure result is truncated at 2033 characters by SqlClient; the local
variable preserves the full payload.

## Run

The folder is API-only; the shared UI runs from the hub.

```bash
dotnet run --project src/TheStacks.SqlFirst.Web
# http://localhost:5081
```

No connection string: Testcontainers starts SQL Server 2022 and creates `StacksSqlFirst`.
With a server:

```bash
export STACKS_CONNECTION_STRING="Server=localhost,1433;User Id=sa;Password=Stacks_demo_2026!;TrustServerCertificate=True;Encrypt=False"
dotnet run --project src/TheStacks.SqlFirst.Web
```

## Test

```bash
dotnet test TheStacks.SqlFirst.slnx
```

The fixture reuses `STACKS_TEST_CONNECTION_STRING` when set, otherwise it starts one
Testcontainers SQL Server. Tests create unique members and books so they survive a
persistent compose database.

## Trade-off

The database is the product: one place to inspect every rule, one deployment for all
clients, and a naturally small app tier. The cost is that C# tooling, types and tests
cannot see the rules, and schema/proc changes need SQL review and a database migration
path. That is the bet this pattern makes.
