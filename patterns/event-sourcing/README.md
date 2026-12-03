# Event sourcing

The event log is the system of record. A loan is rebuilt by replaying its
stream; the catalogue, member register and loan ledger are projections that can
be deleted and rebuilt from `Events`. This folder is the event-sourcing entry in
The Stacks architecture comparison.

## Shape

```text
patterns/event-sourcing/
├── TheStacks.EventSourcing.slnx
├── src/
│   ├── TheStacks.EventSourcing.Domain/          Loan aggregate, events, value objects
│   ├── TheStacks.EventSourcing.Infrastructure/  SQLite event store, projections, seed
│   └── TheStacks.EventSourcing.Web/             Minimal API and error mapping
└── tests/
    └── TheStacks.EventSourcing.Tests/           Unit + SQLite integration tests
```

The domain has no database or ASP.NET references. The web project binds HTTP;
the infrastructure project owns the SQLite adapter.

## The event log

`Events` is append-only:

| Column | Meaning |
| --- | --- |
| `GlobalPosition` | `INTEGER PRIMARY KEY AUTOINCREMENT`; stable replay order |
| `StreamId` | aggregate identity, e.g. `loan-1`, `book-3`, `member-2` |
| `StreamVersion` | 1-based version inside the stream; unique with `StreamId` |
| `EventType` | stable type name, e.g. `LoanBorrowed` |
| `Payload` | JSON with a stable `$type` discriminator |
| `OccurredAt` | ISO 8601 UTC text |

Loan events:

- `LoanBorrowed(member, book, borrowedAt, dueAt)`
- `LoanReturned(returnedAt, daysLate, fineAmount)`
- `LoanFinePaid(paidAt)`

The loan id is carried by the stream (`loan-<id>`), not repeated in every
payload. `Loan` rehydrates only from its stream. Returning twice is rejected by
the aggregate; the fine is assessed in the domain.

Catalogue and membership are also seeded as events (`BookAdded`,
`MemberRegistered`), so a complete projection rebuild restores the whole demo
from the log. Seeding is idempotent: if a seed stream already has an event it is
left alone.

## Projections

The API reads only these tables:

- `Books` — catalogue and availability
- `Members` — register and activity flag
- `Loans` — one row per loan, including return and fine fields

Every command appends the event and applies the projection in the same
`BEGIN IMMEDIATE` SQLite transaction. `ProjectionRebuilder` deletes the three
read tables and replays `Events` in `GlobalPosition` order. Startup always runs
that rebuild, and tests use the same path after truncating the read tables.

Because projections are disposable, no loan table update is the primary write:
the event append is the source of truth.

## Concurrency

- Every write transaction is `BEGIN IMMEDIATE`, so SQLite serialises writers.
- The event append checks the expected stream version, and
  `UX_Events_StreamVersion` makes two events at the same version impossible.
- `UX_Loans_ActiveBook` is a partial unique index on
  `Loans(BookId) WHERE ReturnedAt IS NULL`. Two active loans for one book are
  impossible even if two requests race.
- `LoanIds`, `MemberIds` and `BookIds` allocate `INTEGER PRIMARY KEY` values with
  `last_insert_rowid()`. Loan ids start at 1; test member/book allocations start
  above the seed ids.

## Database file

The default file is:

```text
<app output directory>/data/StacksEventSourcing.db
```

Override it with a path or a full SQLite connection string:

```bash
export ConnectionStrings__StacksEventSourcing="/tmp/stacks-event-sourcing.db"
```

or, for a complete connection string:

```bash
export ConnectionStrings__StacksEventSourcing="Data Source=/tmp/stacks-event-sourcing.db;Cache=Shared"
```

The file is created when missing and never dropped on startup. WAL mode is
enabled, foreign keys are on, and the schema uses plain SQLite tables (no
schemas, no server).

`GET /api/health` reports `"database": "StacksEventSourcing"`; the file on disk is
`StacksEventSourcing.db`.

## Run

```bash
dotnet run --project patterns/event-sourcing/src/TheStacks.EventSourcing.Web
# API on http://localhost:5089
```

Exercise it:

```bash
curl -s localhost:5089/api/health
curl -s localhost:5089/api/books
curl -s localhost:5089/api/members
curl -s -X POST localhost:5089/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:5089/api/loans/1/return
curl -s -X POST localhost:5089/api/members/1/pay-fines
```

To exercise overdue behaviour, the tests use a controllable clock. The demo API
itself uses the system clock; the append-only log deliberately offers no way to
edit a loan's due date after the fact.

## Test

```bash
dotnet test patterns/event-sourcing/TheStacks.EventSourcing.slnx
```

Tests use a temporary SQLite file per run, not Docker and not a server. The
suite covers aggregate rehydration, version conflicts, the contract writes and
errors, PascalCase JSON, unique active loans under concurrent requests, and a
projection truncate-and-rebuild that asserts the public reads still match.

## Contract notes

- Success JSON is PascalCase (`BookId`, `FullName`, `DaysOverdue`, ...).
- Errors are `{ "error": "<message>" }`; rule violations are 400, misses are 404.
- Malformed JSON is 400 `Invalid request body.`.
- The database is `StacksEventSourcing.db`; the port is 5089.
