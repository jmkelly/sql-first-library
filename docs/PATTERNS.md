# The ten patterns

The same catalogue, the same lending rules, the same API. Only the seams move.

| Pattern | Folder | Family | Where the rules live | Write path | Read path |
| --- | --- | --- | --- | --- | --- |
| SQL-first | `patterns/sql-first` | Fat database | SQLite triggers + SQL commands | `INSERT INTO Loans ... RETURNING` | JSON views |
| Dapper | `patterns/dapper` | Micro-ORM | Transaction-script service | handwritten `INSERT` in a transaction | handwritten `SELECT` mapped by Dapper |
| EF Core | `patterns/ef-core` | ORM-first | Service over tracked entities | `DbContext` + `SaveChanges` | LINQ + `AsNoTracking` |
| Layered | `patterns/layered` | N-tier | Application service | controller → service → repository | controller → service → repository |
| Vertical slice | `patterns/vertical-slice` | Feature folders | Feature handler | Borrow slice owns its transaction | GetLoans slice owns its query |
| Clean | `patterns/clean` | Ports and adapters | Domain + use cases | web adapter → use case → port | web adapter → query port |
| Tactical DDD | `patterns/ddd` | Rich domain | Aggregates and value objects | aggregate method + repository | repository over aggregates |
| CQRS | `patterns/cqrs` | Command/query split | Write aggregate | command → aggregate → EF Core | query → Dapper read view |
| Event sourcing | `patterns/event-sourcing` | Event log | Aggregate rebuilt from events | append events | projection tables |
| Modular monolith | `patterns/modular-monolith` | Bounded contexts | Module domain | module contract → module write | module contract → module read |

## What each one is for

### SQL-first

The database is the product. Eligibility, due dates, limits, fines and payment live in
SQLite triggers and named SQL commands. The C# binds ids, runs the SQL, and returns the
JSON that SQLite projects from views. SQLite has no stored procedures, so this folder
uses triggers where a server database would use procs. It is still the fat-database reference for
every other folder.

**Reach for it when:** the data is the invariant, the team is SQL-strong, and multiple
clients need the same rules.

### Dapper

SQL stays visible, but it lives in C#. A transaction-script service enforces the rules
and a repository maps rows to records. No ORM, no stored procedures, no query builder.

**Reach for it when:** you want explicit SQL and predictable performance without
handing the model to an ORM.

### EF Core

The fastest route from tables to a working C# model. `DbContext` tracks entities, LINQ
translates queries, and a small service applies the rules. This is deliberately the
anemic/CRUD end of the spectrum.

**Reach for it when:** the schema is simple and developer throughput matters more than
a hand-shaped domain.

### Layered

The classic enterprise arrangement: controllers, an application service, repository
interfaces, and an EF Core implementation behind them. It is the baseline the other
patterns argue with.

**Reach for it when:** the team already thinks in controllers and services and the
domain is not the hard part.

### Vertical slice

Each feature owns its request, handler, validation and data access. There is no shared
repository layer; Catalogue, Members, Borrow, Return and PayFines are separate folders.

**Reach for it when:** you want changes to stay local and you are tired of tracing a
request through five projects.

### Clean / hexagonal

The dependency rule points inward. Domain and application projects have no HTTP or SQL
references; EF Core and minimal APIs are adapters at the edge. Use cases are explicit.

**Reach for it when:** the domain must outlive the framework, or you need to swap
delivery and persistence independently.

### Tactical DDD

Aggregates, entities, value objects and domain events. `Member`, `Book` and `Loan` guard
their own invariants; the repository persists whole aggregates. This is the rich-model
counterpoint to the EF Core folder.

**Reach for it when:** the rules are genuinely complex and the language of the domain
is worth modelling.

### CQRS

Commands go through a rich write model; queries bypass it and read a denormalised view.
There is no broker and no eventual consistency in this demo — the split is a design
choice, not a distributed system.

**Reach for it when:** reads and writes have different shapes, or the read side needs
to evolve independently.

### Event sourcing

Every change is an event in an append-only stream. The aggregate rehydrates from its
stream; catalogue and ledger tables are projections that can be rebuilt. The event log
is the source of truth.

**Reach for it when:** history is a first-class requirement, or you need auditable
state and temporal queries.

### Modular monolith

Strategic DDD without the network: Catalogue, Membership and Lending are modules with
their own schemas and contracts, deployed together in one process. Boundaries are real
even though deployment is simple.

**Reach for it when:** you want bounded contexts but do not yet need independent
services.

## Choosing between them

| If the hard part is… | Start with | Then consider |
| --- | --- | --- |
| the rules themselves, and SQL is the team's strength | SQL-first | keep the procs, add contract tests |
| explicit SQL and predictable queries without an ORM | Dapper | vertical slices if the feature count grows |
| getting a working model quickly | EF Core | layered or clean if the app grows |
| request tracing through many layers | Vertical slice | clean if the domain needs protecting |
| the domain outliving the framework | Clean | tactical DDD for the model itself |
| complex invariants and a shared language | Tactical DDD | CQRS when reads diverge |
| read/write shapes pulling apart | CQRS | event sourcing if history matters |
| audit, history and rebuildable state | Event sourcing | CQRS for the read side |
| bounded contexts without distributed operations | Modular monolith | split a module out only when it earns it |

None of these is a maturity ladder. SQL-first is not "less advanced" than DDD, and DDD
is not free. The point of the lab is to make the trade visible before you pay for it.

## Deliberately shared

- The static UI and its design system (`hub/TheStacks.Hub/wwwroot`).
- The API and error contract (`docs/CONTRACT.md`).
- The seed data and domain rules.
- The disposable SQLite test file (`shared/TheStacks.Testing`).
- The hub proxy and pattern catalogue.

## Deliberately not shared

- Domain models, data access, bootstrapping, tests, and package choices inside a
  pattern.
- Databases: each pattern creates and owns `Stacks<Pattern>`.
- Ports: each pattern has its own port, so all ten can run side by side.
