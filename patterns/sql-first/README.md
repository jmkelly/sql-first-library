# SQL-first

The reference pattern: a thin app tier over a database that owns the rules.

Every lending rule lives in SQLite SQL. SQLite has no stored procedures, so this edition
uses triggers for eligibility and state transitions, named SQL commands for the writes,
and views that project the API JSON. `LibraryRepository` binds ids, runs the SQL, and
returns the JSON unchanged. The app maps rule errors to `400` and missing records to
`404`; it does not re-check a rule in C#.

```text
HTTP  ->  minimal API  ->  LibraryRepository  ->  SQLite triggers + views
             |                                        |
             +-- bind ids, map errors                 +-- rules, transactions, JSON
```

## Layout

```text
TheStacks.SqlFirst.slnx
src/TheStacks.SqlFirst.Web/
  Program.cs                     routes, health/meta, error middleware
  Data/Schema.sql                tables, triggers, views, seed
  Data/DatabaseBootstrapper.cs   embedded schema loader
  Data/DatabaseHost.cs           SQLite file resolution
  Data/LibraryRepository.cs      named SQL commands and JSON reads
tests/TheStacks.SqlFirst.Tests/
  LibraryFixture.cs              one temporary SQLite file for the run
  LibraryRepositoryTests.cs      business-rule integration tests
  ApiTests.cs                    HTTP contract tests
```

## Database

| Object | Job |
| --- | --- |
| `Members` | member identity and active flag |
| `Books` | catalogue and shelf state |
| `Loans` | borrow/return ledger and fine |
| `LibrarySettings` | 14 days, 3 loans, $0.50/day |
| `trg_Loans_BorrowRules` | existence, active, limit and fine checks |
| `trg_Loans_BorrowBook` | marks the book unavailable |
| `trg_Loans_ReturnRules` | rejects a second return |
| `trg_Loans_ReturnFine` | assesses `days late × $0.50`, marks paid, releases the book |
| `vw_BooksJson` | catalogue JSON, ordered by title |
| `vw_MembersJson` | members plus active-loan count and fine balance |
| `vw_Loans` | one loan row with its JSON object |
| `vw_LoansJson` | all loans as a JSON array |

Borrowing inserts one row. A `BEFORE INSERT` trigger validates the request and raises
the contract message on failure. An `AFTER INSERT` trigger marks the book unavailable.
The filtered unique index `UX_Loans_ActiveBook` is the backstop against two active
loans for one book.

Returning updates `ReturnedAt`. An `AFTER UPDATE` trigger computes the fine from the
date difference, sets `FinePaid`, and releases the book. Paying fines is a small
transaction that sums the unpaid returned fines, marks them paid, and returns the
total.

## Run

The folder is API-only; the shared UI runs from the hub.

```bash
dotnet run --project src/TheStacks.SqlFirst.Web
# http://localhost:5081
```

No configuration needed. The app creates `StacksSqlFirst.db` under its output `data`
folder. To choose a file:

```bash
export STACKS_CONNECTION_STRING="Data Source=/tmp/stacks-sqlfirst.db"
dotnet run --project src/TheStacks.SqlFirst.Web
```

## Test

```bash
dotnet test TheStacks.SqlFirst.slnx
```

The fixture creates a temporary SQLite file, applies `Schema.sql`, and deletes the file
after the run. Tests create unique members and books so repeated runs do not collide.

## Trade-off

The database is the product: one place to inspect the rules, one file for all clients,
and a naturally small app tier. SQLite gives the demo zero infrastructure and fast
tests. The cost is that C# tooling cannot see the triggers, the JSON views are SQLite
specific, and SQLite has no stored procedures. That is the bet this pattern makes.
