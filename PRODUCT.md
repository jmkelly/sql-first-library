# The Stacks

A library console for comparing ten architectures behind one unchanged demo.

## Point of view

Every pattern serves the same catalogue, the same lending rules and the same API. The
page should feel like the catalogue card on a reading-room desk: warm paper, lamp-green
ink, quiet facts, and one clear action per record. The pattern selector changes the
architecture, not the library.

## Design read

- **Page type:** single-page operational catalogue for browsing, borrowing, returning
  and paying fines, with a pattern selector in the masthead.
- **Audience:** developers and architects evaluating where rules, reads and writes
  should live, plus anyone using the library.
- **Visual language:** warm ivory paper, deep reading-room green, oxblood only for
  overdue and fines, editorial serif display type, compact sans UI type, mono for
  machine facts, hairline rules, book-spine details, one catalogue card. No gradients,
  mascots, or decorative badges.
- **One job:** see what is on the shelf, borrow or return it, and watch the selected
  architecture record the result.

## Brand source

The seed is the **green glass of a reading-room lamp** (`#1F5140`), the colour that falls
on a catalogue card at a library desk. The paper is the card itself (`#F4F3EA`). The
oxblood is the **due-date stamp** (`#A74636`), used only when a date has passed. The mark
is a stack of books seen edge-on — the product's name, not a generic book glyph.

The obvious leather-and-rust palette was rejected because it is the warm-paper default
every generated library page reaches for. The lamp green is specific to this product's
subject, and it gives the overdue stamp a separate, precise job instead of sharing one
accent with every action.

## References and the principle taken from each

1. **NYPL catalogue** — *Catalogue clarity.* Availability and the next action sit with
   the book record, not in a help layer.
2. **Are.na** — *Quiet metadata.* ISBN, dates and counts stay small and close to the
   thing they describe.
3. **Linear** — *One action per object.* Each book, member and loan exposes the one
   action its state allows.
4. **Penguin Classics** — *Spine as identity.* A thin coloured spine on every book card
   makes the catalogue recognisably this product.
5. **Stripe Dashboard** — *Numbers as data.* Metrics use tabular figures; machine facts
   use the data face.

## Positioning

For developers evaluating where an application's seams should be, The Stacks is the
library console that runs the same demo through SQL-first, Dapper, EF Core, layered,
vertical-slice, clean, DDD, CQRS, event-sourced and modular-monolith backends, because
the page binds the same ids and renders the same JSON while the architecture changes
underneath.

## Message pillars

1. **One contract, ten implementations.** Same routes, same JSON names, same errors,
   same seed data. Proof: `docs/CONTRACT.md` and the shared integration checks.
2. **The architecture is the variable.** SQL-first puts the rules in SQLite triggers and views; Dapper keeps
   SQL visible in C#; EF Core tracks a model; DDD guards aggregates; CQRS splits reads;
   event sourcing keeps the log. Proof: the pattern card and code sample update as you
   switch.
3. **The interface is the evidence.** The catalogue card shows the live database, the
   selected pattern's rules and schema, and the current code shape. Proof: every borrow,
   return and payment goes through the selected backend.
4. **One command starts the lab.** `./scripts/run-all.sh` starts every
   SQLite-backed backend and the hub; the pattern selector switches between them. Proof:
   `http://localhost:5080`.

## Voice

| Trait | Do | Don't |
| --- | --- | --- |
| Plain, not simplistic | "The rules live in SQLite." | "Leverage a seamless lending workflow." |
| Precise, not pedantic | "50002 is a 404." | "The system surfaces a not-found condition." |
| Warm, not cute | "Ada has $3.50 in fines." | "Ada's wallet is feeling a little light!" |
| Direct, not curt | "Choose a member first." | "Please be advised that a member selection is required." |

Tone stays plain when something fails: label the source ("Database error", "Domain
rule"), then quote the message unchanged.

## Lexicon

| Instead of | Use | Why |
| --- | --- | --- |
| available / unavailable | on the shelf / on loan | the library's own state words |
| fee, charge | fine | the domain word |
| transaction | loan | names the object, not the mechanism |
| user | member | the audience's noun |
| checkout | borrow | matches the API and the action |
| catalog | catalogue | the product's spelling |
| implementation | pattern | the comparison's noun |
| seamless, elevate, unlock | the concrete result | says nothing |
| demo data | seeded demo data (docs only) | honest about invented records |

## Seeded demo state

The bootstrap creates 8 books and 3 members (2 active, 1 inactive). The screenshot and
demo state add 5 loans: Ada has two active loans and one returned seven days late ($3.50
unpaid); Grace has two active loans, one three days overdue. Four books are on the shelf.
Invented member and book records are demo data, not real people.
