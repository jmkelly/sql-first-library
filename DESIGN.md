# Design system

The miniature system for The Stacks. Tokens are named by job, not appearance.

## Seed and character

- **Seed:** `#1F5140`, the green glass of a reading-room lamp. The seed sits between green 700 and 800 on the ramp.
- **Neutrals:** warm paper, carrying a trace of green (hue 100–140, chroma 0.008–0.018), so the grays belong to the lamp, not to a default gray shell.
- **Chroma character:** quiet. The seed's chroma is about 0.062; the action step keeps it, the pale steps ease it down.
- **Contrast character:** soft. Paper and surface sit close together and hairlines do the dividing; shadows are reserved for the one raised object per view.
- **Oxblood is a status colour, not a second brand colour.** It appears only for overdue loans and unpaid fines. Everything actionable is green. This keeps "attention" meaningful.

## Ramps

### Reading-room green

| Step | Hex | Job |
| --- | --- | --- |
| 50 | `#EEF8F3` | palest state tint |
| 100 | `#DBEDE5` | `--accent-soft` on light |
| 200 | `#C0DCD0` | dark hover, pale rules |
| 300 | `#9FC5B5` | dark action, `--accent-on-dark` |
| 400 | `#7DAA98` | light focus ring |
| 500 | `#5E8F7C` | focus, quiet green |
| 600 | `#437562` | link on light, borders |
| 700 | `#2C5D4C` | **light action**, links |
| 800 | `#184435` | light hover |
| 900 | `#072B20` | light pressed, **masthead** |
| 950 | `#01160F` | dark masthead |

### Paper neutral

| Step | Hex | Job |
| --- | --- | --- |
| 0 | `#FEFDFA` | `--surface-raised` |
| 50 | `#FAF9F3` | `--surface` |
| 100 | `#F4F3EA` | `--paper` |
| 200 | `#DEDFD5` | `--rule` |
| 300 | `#CBCCBF` | `--rule-strong` |
| 500 | `#7C847A` | `--rule-control` (3.47:1 on paper) |
| 600 | `#656B64` | `--ink-faint` (4.83:1 on paper) |
| 700 | `#4C524B` | `--ink-soft` (7.09:1) |
| 900 | `#161D15` | `--ink` (15.2:1) |

### Due-date oxblood

| Step | Hex | Job |
| --- | --- | --- |
| 50 | `#FFEEEA` | light attention tint |
| 100 | `#FFDED7` | |
| 300 | `#F1A495` | **dark attention**, masthead error |
| 400 | `#DD8271` | |
| 500 | `#C25E4D` | |
| 600 | `#A74636` | **light attention** (5.19:1 on paper) |
| 700 | `#8D2E20` | attention hover / strong |
| 800 | `#6E1B0F` | |
| 900 | `#4B0B04` | |
| 950 | `#2B0402` | |

Soft state backgrounds are a tint of the role over the surface (`--accent-soft`, `--attention-soft`),
not a separate colour pick.

## Role map

| Role | Light | Dark |
| --- | --- | --- |
| `--paper` | `#F4F3EA` | `#0B120D` |
| `--surface` | `#FAF9F3` | `#111A13` |
| `--surface-raised` | `#FEFDFA` | `#17231A` |
| `--ink` | `#161D15` | `#ECEBE4` |
| `--ink-soft` | `#4C524B` | `#AFAEA6` |
| `--ink-faint` | `#656B64` | `#8B8981` |
| `--rule` | `#DEDFD5` | `#27352A` |
| `--rule-strong` | `#CBCCBF` | `#364638` |
| `--rule-control` | `#7C847A` | `#667568` |
| `--accent` | `#2C5D4C` | `#9FC5B5` |
| `--accent-hover` | `#184435` | `#C0DCD0` |
| `--accent-pressed` | `#072B20` | `#DBEDE5` |
| `--accent-soft` | `#DBEDE5` | `#1A2D22` |
| `--accent-contrast` | `#FEFDFA` | `#0B1A12` |
| `--attention` | `#A74636` | `#F1A495` |
| `--attention-strong` | `#8D2E20` | `#FEC4B9` |
| `--attention-soft` | `#FFEEEA` | `#2E1B16` |
| `--masthead` | `#072B20` | `#01160F` |
| `--masthead-ink` | `#F1EFE6` | `#ECEBE4` |
| `--masthead-muted` | `#A3B0A4` | `#93A094` |
| `--accent-on-dark` | `#9FC5B5` | `#9FC5B5` |
| `--attention-on-dark` | `#F1A495` | `#F1A495` |

Every text pair clears 4.5:1. Control borders and focus rings clear 3:1. Dark mode is computed from
the same hue and role map: surfaces take green-black steps, ink takes the pale end, and action moves
to green 300 with dark text.

## Type

| Role | Family | Use |
| --- | --- | --- |
| Display | Iowan Old Style / Palatino / Book Antiqua / Georgia, serif | product name, page headline, section titles, book titles, metric values, member names |
| UI | system sans stack (Avenir Next, Segoe UI, Roboto) | labels, body copy, actions, table text |
| Data | system monospace stack | ISBNs, dates, ids, SQL fragments, fines, status stamps, and the small typed catalogue labels |

Display sizes: `clamp(3.3rem, 6.2vw, 5.6rem)` hero, `1.8rem` section title, `1.08rem` book title,
`1.9–2.5rem` metrics. UI body is `0.76–1rem`; data labels stay between `0.52` and `0.7rem`; data
values never exceed `0.8rem`. Headings use `text-wrap: balance` where the line breaks matter. The data face is the typewriter on the catalogue card: it carries machine facts and the typed micro-labels, never body copy.

## Space and shape

Four-pixel base scale: `4, 8, 12, 16, 20, 24, 32, 36, 40, 48, 56, 64, 72, 88, 96`.

Radii: `--radius-xs: 4px` (stamps), `--radius-sm: 8px` (inputs, buttons, code), `--radius-lg: 12px`
(cards, register, toast), `--radius-pill: 999px` (status pills only). Nested radii are always smaller
than their parent.

Hairline borders are 1px; the book spine is 4px, the catalogue card's top edge 3px, and the toast's
left rule 3px. Control borders use the darker `--rule-control` so they stay visible. Shadows are
layered and soft: `0 1px 2px rgba(22,29,21,.04), 0 16px 40px rgba(22,29,21,.07)`. Only the catalogue
card and the toast carry a shadow at rest; book cards gain the soft shadow on hover. No glow.

## Layout signature

A **reading-room band** at the top and bottom, a **pattern selector** in the masthead, a
**numbered section rail** (`01 Catalogue`, `02 Members`, `03 Loan ledger`) with a hairline
running to the controls, a 4px **book spine** on every catalogue card, and one **catalogue
card** in the hero with ruled facts and a stamped live connection. The page is a desk: the
masthead and footer are the green desk blotter; the paper between them holds the records.
The library layout never changes when the pattern changes; only the copy and the facts on
the catalogue card do.

At 1360px and wider the catalogue and the member register sit side by side (4 book columns, 344px
register). From 1201–1359px they stay side by side with 3 book columns. At 1200px the workspace
becomes one column (still 3 book columns); at 820px the hero stacks, the book grid is two columns,
and the ledger becomes labelled rows; at 560px the catalogue becomes a compact spine-led list.

## Components

- **Pattern selector:** a compact, pill-shaped native select in the masthead, before the live status. Mono uppercase label, transparent border, chevron on the right. It lists `Name · family`; choosing one updates the hero copy, catalogue facts, ledger note and footer, then reloads the same library through that backend. It is the only control that changes the architecture.
- **Masthead:** deep green band, 40px stack mark in a bordered square, display-serif product name, mono sub-label, live status pill and one refresh icon button.
  ```html
  <a class="brand"><span class="brand-mark">…</span><span class="brand-text">…</span></a>
  ```
- **Catalogue card:** surface card with a 3px green top edge, ruled facts and a rotated, stamped connection status. It is the only raised object above the fold. Its engine, rules, schema and app-access facts plus the code sample and footnote are pattern-specific; the database name comes from the live backend.
  ```html
  <aside class="catalogue-card"><div class="catalogue-top">…</div><div class="catalogue-title">…</div><dl class="catalogue-facts">…</dl></aside>
  ```
- **Metric strip:** four open columns divided by hairlines; display-serif tabular value, mono uppercase label; the fine value alone uses oxblood when it is non-zero.
- **Book card:** surface card, 4px green spine, availability word plus dot, display-serif title, author, mono ISBN, one text action. On-loan cards switch the spine to `--rule-strong`, use a hollow dot, and put the due date (or lateness) at the foot instead of an action.
  ```html
  <article class="book-card"><div class="book-state">…</div><h3 class="book-title">…</h3><div class="book-foot">…</div></article>
  ```
- **Member register:** one bordered surface with hairline-separated rows, 36px initials mark, name, active/inactive word, fine at the right, one meta line (loans and next due, or overdue days), and one outlined pay action only when a balance exists. No three-equal-cards row.
- **Loan ledger:** open table, mono micro-headers, display-serif book title, mono dates and fines. Overdue is the only stamped status: a 1px oxblood box, uppercase mono, rotated 1.5deg. Returned uses a hollow dot and muted ink.
- **Filters:** text buttons with counts; selected state is a 2px green underline, not a filled pill.
- **Toast:** top-right below the masthead, slides from the top, 3px left rule in oxblood for errors and fines, green for recorded actions, one dismiss button.

## Motion

Only state and attention: 160–220ms transitions on hover/focus, arrow nudge on action links, toast
entrance from the top and a faster exit. No page-load choreography. All motion is removed under
`prefers-reduced-motion: reduce`.

## Writing

Use the product's nouns: catalogue, book, member, loan, fine, shelf, ledger. Prefer "on loan" to
"unavailable", "on the shelf" to "available". Machine facts stay in the data face; the page never
calls the seeded records fake.
