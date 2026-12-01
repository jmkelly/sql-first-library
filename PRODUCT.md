# The Stacks

A SQL-first library console for developers evaluating a fat-database, thin-app architecture.

## Point of view

Every visible action is a stored procedure: the page should feel like a calm, well-printed library catalogue sitting on top of a database that owns every rule.

## Design read

- **Page type:** single-page operational catalogue for browsing, borrowing, returning and paying fines.
- **Audience:** developers and architects reading the demo as evidence of the architecture, plus anyone who wants to use the library.
- **Visual language:** warm paper, dark ink, editorial serif display type, compact sans UI type, one rust accent, hairline rules, and book-spine details. No gradients, mascots, or decorative badges.

## References and the principle taken from each

1. **NYPL catalogue** — *Catalogue clarity.* Availability and the next action sit with the book record, not in a separate help layer.
2. **Are.na** — *Quiet metadata.* Secondary facts such as ISBN, dates and counts stay small and close to the thing they describe.
3. **Linear** — *One action per object.* Each book, member and loan exposes the one action that makes sense for its state.
4. **Penguin Classics** — *Spine as identity.* A thin coloured spine on every book card makes the catalogue recognisably this product.
5. **Stripe Dashboard** — *Numbers as data.* Metrics use tabular figures and a data face only where the value is machine-produced.

## Product facts used in the interface

- One database: `LibraryDb` on SQL Server 2022.
- Six stored procedures: three reads, three writes.
- Four tables, one function, all business rules in T-SQL.
- Seed/demo data: 8 books, 3 members, one inactive member.

Invented member and book records are demo data from `DatabaseBootstrapper.cs`; they are not real people.
