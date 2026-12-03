# The Stacks

A SQL-first library console for developers evaluating a fat-database, thin-app architecture.

## Point of view

Every visible action is a stored procedure. The page should feel like the catalogue card on a
reading-room desk: warm paper, lamp-green ink, quiet facts, and one clear action per record.

## Design read

- **Page type:** single-page operational catalogue for browsing, borrowing, returning and paying fines.
- **Audience:** developers and architects reading the demo as evidence of the architecture, plus anyone using the library.
- **Visual language:** warm ivory paper, deep reading-room green, oxblood only for overdue and fines, editorial serif display type, compact sans UI type, mono for machine facts, hairline rules, book-spine details, one catalogue card. No gradients, mascots, or decorative badges.
- **One job:** see what is on the shelf, borrow or return it, and watch the database record the result.

## Brand source

The seed is the **green glass of a reading-room lamp** (`#1F5140`), the colour that falls on a
catalogue card at a library desk. The paper is the card itself (`#F4F3EA`). The oxblood is the
**due-date stamp** (`#A74636`), used only when a date has passed. The mark is a stack of books seen
edge-on — the product's name, not a generic book glyph.

The obvious leather-and-rust palette was rejected because it is the warm-paper default every
generated library page reaches for. The lamp green is specific to this product's subject, and it
gives the overdue stamp a separate, precise job instead of sharing one accent with every action.

## References and the principle taken from each

1. **NYPL catalogue** — *Catalogue clarity.* Availability and the next action sit with the book record, not in a help layer.
2. **Are.na** — *Quiet metadata.* ISBN, dates and counts stay small and close to the thing they describe.
3. **Linear** — *One action per object.* Each book, member and loan exposes the one action its state allows.
4. **Penguin Classics** — *Spine as identity.* A thin coloured spine on every book card makes the catalogue recognisably this product.
5. **Stripe Dashboard** — *Numbers as data.* Metrics use tabular figures; machine facts use the data face.

## Positioning

For developers evaluating a fat-database, thin-app architecture, The Stacks is the library console
that shows every lending rule running in T-SQL, because the page binds ids, calls six stored
procedures, and renders their JSON unchanged.

## Message pillars

1. **The rules live in the database.** Eligibility, due dates, loan limits, fines and payment are decided in T-SQL. Proof: four tables, one function, six stored procedures; borrowing is serialized with `UPDLOCK, HOLDLOCK`.
2. **The app tier stays thin.** The page binds ids, calls procs, and writes the JSON back out; C# maps error `50001` to 400 and `50002` to 404. Proof: every runtime query is an inline `EXEC dbo.usp_*`.
3. **One command starts the demo.** Testcontainers starts SQL Server 2022 on demand and bootstraps the schema idempotently. Proof: `dotnet run`, then `http://localhost:5080`.
4. **The interface is the evidence.** The catalogue card shows the live database, the ledger shows the proc results, and every action is a proc. Proof: the seeded demo state below.

## Voice

| Trait | Do | Don't |
| --- | --- | --- |
| Plain, not simplistic | "Borrow, return, and settle fines. The rules live in T-SQL." | "Leverage a seamless lending workflow." |
| Precise, not pedantic | "50002 is a 404." | "The system surfaces a not-found condition." |
| Warm, not cute | "Ada has $3.50 in fines." | "Ada's wallet is feeling a little light!" |
| Direct, not curt | "Choose a member first." | "Please be advised that a member selection is required." |

Tone stays plain when something fails: label the source ("Database error"), then quote the SQL
message unchanged.

## Lexicon

| Instead of | Use | Why |
| --- | --- | --- |
| available / unavailable | on the shelf / on loan | the library's own state words |
| fee, charge | fine | the domain word |
| transaction | loan | names the object, not the mechanism |
| user | member | the audience's noun |
| checkout | borrow | matches the proc and the action |
| catalog | catalogue | the product's spelling |
| seamless, elevate, unlock | the concrete result | says nothing |
| demo data | seeded demo data (docs only) | honest about invented records |

## Seeded demo state

The bootstrap creates 8 books and 3 members (2 active, 1 inactive). The screenshot and demo state
add 5 loans: Ada has two active loans and one returned seven days late ($3.50 unpaid); Grace has
two active loans, one three days overdue. Four books are on the shelf. Invented member and book
records are demo data, not real people.
