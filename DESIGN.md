# Design system

The miniature system for The Stacks. Tokens are named by purpose, not appearance.

## Type

| Role | Family | Use |
| --- | --- | --- |
| Display | Iowan Old Style / Palatino / Georgia, serif | Product name, page headline, book titles, metric values |
| UI | System sans stack | Labels, body copy, actions, table text |
| Data | System monospace stack | ISBNs, dates, ids, SQL fragments, fine amounts |

Display sizes: `clamp(3rem, 6vw, 5.4rem)` for the page headline, `1.15rem` for book titles, `1.9rem` for metric values. UI body is `0.9–1rem`; metadata is `0.56–0.78rem`; data labels stay between `0.56` and `0.7rem`; data values never exceed `0.8rem`.

## Color

Named jobs, not decoration:

| Token | Light | Dark | Job |
| --- | --- | --- | --- |
| `--paper` | `#f2ede4` | `#111411` | Page base |
| `--surface` | `#fbf8f1` | `#191d19` | Cards and inset sections |
| `--surface-raised` | `#fffdf8` | `#202520` | Hovered cards, menus |
| `--ink` | `#201f1b` | `#f2ede4` | Primary text |
| `--ink-soft` | `#5f5b52` | `#b3afa3` | Secondary text |
| `--ink-faint` | `#6f695d` | `#8f9388` | Tertiary metadata |
| `--rule` | `#ded6c7` | `#30362f` | Hairline borders |
| `--rule-strong` | `#c9bfae` | `#414940` | Hover borders, table rules |
| `--accent` | `#a8442c` | `#e08a6d` | Action, attention, focus, links |
| `--accent-soft` | `#f2dfd7` | `#2e1d17` | Attention backgrounds |
| `--accent-contrast` | `#fffaf3` | `#17110d` | Text on accent |
| `--accent-on-dark` | `#e08a6d` | `#e08a6d` | Accent for the inverted masthead |
| `--masthead` | `#201f1b` | `#0b0e0c` | Inverted brand band |
| `--masthead-ink` | `#f2ede4` | `#f2ede4` | Text on the brand band |
| `--masthead-muted` | `#b8b1a5` | `#8f978c` | Secondary text on the brand band |

The accent is a library stamp / leather-bound book rust. It is only used for actions, attention, focus rings and links. Availability is communicated with ink and words, not a second hue.

## Space and shape

Four-pixel base scale: `4, 8, 12, 16, 20, 24, 32, 36, 40, 48, 56, 64, 72, 96`.

Radii: `--radius-sm: 6px` (inputs, small controls), `--radius-md: 10px` (buttons, inner blocks), `--radius-lg: 16px` (cards, hero card), `--radius-pill: 999px` (status pills only). Nested radii are always smaller than their parent.

Borders are 1px `--rule`. Shadows are layered and soft: `0 1px 2px rgba(32,31,27,.04), 0 12px 32px rgba(32,31,27,.06)`. No glow.

## Layout signature

A numbered section rail — `01 Catalogue`, `02 Members`, `03 Loan ledger` — with a hairline running to the controls on the right. Beneath it, every book card carries a 4px vertical spine on its leading edge (3px in the compact phone list). These two devices repeat across the page.

## Components

- **Masthead:** inverted ink band, custom shelf mark, product name in display type, live database status and one refresh icon button.
- **Hero:** display headline left, a bordered "system card" right with real database facts and one mono `EXEC dbo.usp_*` line.
- **Metric strip:** four columns separated by hairlines; display-serif value, uppercase UI label. No cards.
- **Book card:** surface card with a 4px spine (3px on phones), availability word, display-serif title, author, mono ISBN, one text action. On-loan cards use an accent spine and no action.
- **Member card:** inset surface, initials mark, active/inactive word, on-loan count, fine amount in accent only when owed, one outlined pay action.
- **Loan ledger:** open table with uppercase micro-headers, display-serif book title, data-face dates and fine amounts, status as word plus dot. No enclosing card.
- **Filters:** text buttons with counts; selected state is an ink underline, not a filled pill.
- **Toast:** top-right, slides down from the masthead, accent left rule, one dismiss button. Errors are labelled "Database error"; success is labelled "Recorded".

## Motion

Only state and attention: 160–220ms transitions on hover/focus, arrow nudge on action links, toast entrance from the top and a faster exit. No page-load choreography. All motion is removed under `prefers-reduced-motion: reduce`.

## Writing

Use short, concrete sentences. Prefer "on loan" to "unavailable", "on the shelf" to "available". Do not call the data fake or sample in the interface; demo records are named as such in PRODUCT.md.
