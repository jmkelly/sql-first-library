# Agent notes

Read `README.md`, `docs/CONTRACT.md` and `docs/PATTERNS.md` first. This repo is a
deliberate architecture comparison, not a normal app.

## Shape

- `hub/TheStacks.Hub` owns the shared UI and the `/proxy/{slug}/...` front door.
- `patterns/<slug>/` is a standalone solution. It owns its projects, database, data
  access, rules and tests.
- `shared/TheStacks.Testing` is the one shared test helper.
- `docs/CONTRACT.md` is the non-negotiable API and behaviour contract.

## Non-negotiables

- Every pattern implements the same routes, JSON property names, status codes, error
  messages and seed data in `docs/CONTRACT.md`.
- Success JSON is PascalCase. Set `JsonSerializerOptions.PropertyNamingPolicy = null`
  or annotate DTOs. The shared UI depends on it.
- Business-rule violations are 400, not-found is 404, malformed JSON is 400. Error
  bodies are `{ "error": "<message>" }` with the documented messages.
- Each pattern owns `Stacks<Pattern>` and creates it idempotently. Never read another
  pattern's database or schema.
- Each pattern keeps its own port from `docs/CONTRACT.md`.
- Do not add project references across `patterns/*`. The shared pieces are the hub,
  the testing helper, and the contract.
- Do not change the hub, shared UI, contract, ports, database names or seed data from
  inside a pattern task. Those are cross-cutting changes.
- Package versions belong in `Directory.Packages.props`; use `PackageReference` without
  a `Version`.
- Tests run against a real SQLite file. `shared/TheStacks.Testing/SqliteFixture.cs`
  creates a disposable temporary file. No Docker and no database server.

## Pattern-specific rules

- **sql-first**: no ORM, micro-ORM or query builder. The rules live in SQLite triggers
  and named SQL commands in `Data/Schema.sql`; reads use the JSON views. SQLite has no
  stored procedures, so do not pretend it does. The app tier binds ids and maps errors;
  it does not reshape the JSON projections.
- **dapper**: Dapper only for data access; hand-written SQL in the repository. Lending
  rules in the C# service. No EF Core and no stored procedures for the domain rules.
- **ef-core**: EF Core is the data access. Keep it deliberately simple/anemic; a service
  applies the rules. Do not turn this folder into the DDD folder.
- **layered**: controllers → application service → repository interface → EF Core
  implementation. The controller must not use `DbContext` directly.
- **vertical-slice**: each feature folder owns its endpoint, handler, validation and
  data access. No shared repository layer.
- **clean**: dependencies point inward. Domain has no EF Core/ASP.NET references;
  application use cases depend on ports; infrastructure implements the ports.
- **ddd**: aggregates, entities, value objects and domain events own the invariants.
  Persist whole aggregates through repositories. Do not put the rules in endpoints or
  an anemic service.
- **cqrs**: commands go through the write aggregate; queries bypass it and read a
  view. No message broker. Keep the read model explicitly separate.
- **event-sourcing**: append-only event stream is the source of truth; aggregates
  rehydrate from events; read tables are projections. Do not update a loans table as
  the primary write.
- **modular-monolith**: Catalogue, Membership and Lending are modules with their own
  schemas and narrow contracts in one process. Do not reach into another module's
  tables.

## Verify before reporting done

From the pattern folder:

```bash
dotnet build <Pattern>.slnx
dotnet test  <Pattern>.slnx
```

Then run the app on its port and exercise the API:

```bash
curl -s localhost:<port>/api/health
curl -s localhost:<port>/api/books
curl -s localhost:<port>/api/members
curl -s -X POST localhost:<port>/api/loans \
  -H 'content-type: application/json' \
  -d '{"memberId":1,"bookId":1}'
curl -s -X POST localhost:<port>/api/loans/1/return
curl -s -X POST localhost:<port>/api/members/1/pay-fines
```

Stop the app afterwards. Report what passed, the test count, the port, and any
deviations from `docs/CONTRACT.md`.
