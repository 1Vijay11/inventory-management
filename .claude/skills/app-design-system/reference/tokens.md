# Tokens: every value the app may use

Tokens are CSS variables in `wwwroot/css/tokens.css` (built in Task 6). Pages and components use **only** these.
The values below are the picked default theme (coral), copied from the checked mockup table
(`claude-notes/app-v2/design/direction-mockups.html`, the `/*THEMES*/` block; `check-mockups.mjs` checks every pair).

## Colours

`ThemePalette.Build(brand, dark)` (Task 5) returns these. For the default coral brand it returns exactly this table; for any other
brand colour it works them out with the colour maths and the same contrast rules.

### The core 17 (Task 5's list)

| Token | Light | Dark | Use it for | Never for |
|---|---|---|---|---|
| `--color-bg` | `#FFFAF7` | `#1A1311` | The page behind everything | Cards |
| `--color-surface` | `#FFFFFF` | `#241B18` | Cards, the table, text boxes | The page background |
| `--color-surface-raised` | `#FFFFFF` | `#2B201C` | Menus, sheets, dialogs (with `--shadow-3`) | Cards in the page |
| `--color-border` | `#F0D6CC` | `#45352E` | Text box / button outlines, the top bar's bottom line | Row dividers (use `border-soft`) |
| `--color-text` | `#2C1A0E` | `#F7EBE5` | All normal text | |
| `--color-text-muted` | `#7F5646` | `#CDB2A6` | Hints, labels, secondary text, header buttons | Anything you must read to act |
| `--color-accent` | `#E8927C` | `#EE9C86` | The one primary button, the current nav item, ticks, switches. Other brands: the brand's hue with coral's OKLCH lightness + strength (`ThemePalette.AddAccent`, 2026-12-18) | Text (too light: use `accent-text`) |
| `--color-accent-hover` | `#E2836B` | `#F2AA96` | Primary button on hover | |
| `--color-on-accent` | `#2C1A0E` | `#2C1A0E` | Text and icons on coral | |
| `--color-accent-soft` | `#FDF1EE` | `#33271F` | Hover and pressed backgrounds (rows, menu items, icon buttons) | Big areas |
| `--color-focus` | `#A64B35` | `#F3A992` | The focus ring (2 px) | |
| `--color-success` | `#25704A` | `#7FD4A0` | "Saved", good news | |
| `--color-success-soft` | `#E3F3E9` | `#1D3326` | Behind a success icon | |
| `--color-warning` | `#9A6000` | `#F2C26B` | Low stock number, amber notifications | |
| `--color-warning-soft` | `#FCF0D6` | `#3A2E15` | Behind a warning icon | |
| `--color-danger` | `#B3261E` | `#F4A49C` | Out of stock number, errors, Delete, Sign out, sync problems | |
| `--color-danger-soft` | `#FBE9E7` | `#3F201D` | Error text box background, Delete button, red notification icon | |

Status colours (success / warning / danger and their soft versions) are **the same whatever the brand** (Q8).

### Extra colours the picked look needs (added to Task 5's list)

| Token | Light | Dark | Use it for |
|---|---|---|---|
| `--color-border-soft` | `#F6E6E0` | `#382A24` | Lines between table rows, menu dividers |
| `--color-accent-text` | `#A64B35` | `#F3A992` | Coral-coloured **text**: links, Back, sorted header, chevrons, + / - icons, ghost buttons |
| `--color-accent-line` | `#E8B4A8` | `#7A4A3C` | The outline of the sorted header's pill |
| `--color-bar` | `#FFECEB` | `#2B201C` | Top bar, the Windows filter bar, header pill on hover |
| `--color-row-group` | `#FFF1EE` | `#2E221E` | A subcategory row (softer than today's `#FFEBEB`) |
| `--color-row-group-child` | `#FFF9F7` | `#281E1B` | The products inside an open subcategory |
| `--color-tag` | `#FAF0F0` | `#33251F` | Category pill and SKU badge background |
| `--color-tag-border` | `#F2DCC4` | `#4B3A2D` | Their 1 px outline |
| `--color-card-1` / `-2` / `-3` | `#FAF1EF` / `#F9F2E9` / `#FAF6EF` | `#2C201D` / `#2C231B` / `#29241C` | The three stat cards (a hint of pink, sand, cream) |
| `--color-toast` | `#2C1A0E` | `#F7EBE5` | Toast background (dark in light mode, light in dark mode) |
| `--color-on-toast` | `#FFF6F2` | `#2C1A0E` | Toast text |
| `--color-toast-action` | `#F4B19F` | `#A64B35` | Undo in a toast |

## Shadows (warm, one light from above)

Shadows are not brand colours, so they are fixed in `tokens.css`.

| Token | Light | Dark | Use it for |
|---|---|---|---|
| `--shadow-1` | `0 0 0 1px rgba(120,60,40,.06), 0 1px 2px rgba(120,60,40,.06), 0 4px 12px rgba(120,60,40,.05)` | `0 0 0 1px rgba(255,235,225,.06), 0 1px 2px rgba(0,0,0,.4)` | Cards, the table, stat cards, filter bar |
| `--shadow-2` | `0 1px 0 var(--color-border), 0 4px 14px rgba(120,60,40,.06)` | `0 1px 0 var(--color-border), 0 4px 14px rgba(0,0,0,.3)` | The sticky top bar |
| `--shadow-3` | `0 0 0 1px rgba(120,60,40,.06), 0 8px 24px rgba(120,60,40,.14), 0 2px 6px rgba(120,60,40,.08)` | `0 0 0 1px rgba(255,235,225,.08), 0 12px 32px rgba(0,0,0,.55)` | Menus, sheets, dialogs, toasts |
| `--glow-accent` | `rgba(232,146,124,.30)` | `rgba(238,156,134,.22)` | The soft ring round a focused text box; under the primary button |
| `--glow-danger` | `rgba(179,38,30,.15)` | `rgba(244,164,156,.18)` | The ring round a focused text box that has an error |

Cards float on a shadow; they don't get a hard outline.

## Type

Fonts: `--font-head: "Nunito"`, `--font-body: "Nunito Sans"`, both with `system-ui, sans-serif` after them. Numbers use
`font-variant-numeric: tabular-nums` so columns of prices line up.

| Token | Size | Use it for |
|---|---|---|
| `--text-xs` | 13 px | Table header buttons (600, capitals, a little letter spacing), badges, stat card labels |
| `--text-sm` | 15 px | Hints, secondary text, toasts, phone table rows |
| `--text-base` | 16 px | Body text, text boxes (16 stops the iPhone zooming in), buttons, menu items |
| `--text-lg` | 18 px | Brand name in the top bar, empty state title |
| `--text-xl` | 20 px | Sheet titles, phone stat card values |
| `--text-2xl` | 28 px | Page titles ("Inventory"), Windows stat card values |
| `--text-3xl` | 44 px | Rare big numbers (a sale total) |

Weights: `--weight-text` 400, `--weight-mid` 500, `--weight-strong` 600, `--weight-head` 700. Nothing else.
Line height 1.5 for text, 1.15-1.3 for titles.

## Spacing

`--space-1` ... `--space-7` = **4, 8, 12, 16, 24, 32, 48 px**. Nothing in between. (The mockup used some 10 / 14 / 18 px gaps
for speed; in the app they round to the nearest step.)

## Corners

| Token | Size | Use it for |
|---|---|---|
| `--radius-sm` | 6 px | SKU badge |
| `--radius-md` | 12 px | Buttons, text boxes, menu rows, icon buttons |
| `--radius-lg` | 18 px | Cards, the table, menus and dropdowns, stat cards (16 on phones is fine) |
| `--radius-xl` | 24 px | The top of a bottom sheet |
| `--radius-full` | 999 px | Pills (category, count badge), round ticks, avatars, switches |

## Motion

| Token | Value | Use it for |
|---|---|---|
| `--dur-press` | 100 ms | A press going down |
| `--dur-small` | 180 ms | Hovers, menus opening, ticks, the error message, colour changes |
| `--dur-page` | 280 ms | Pages sliding, sheets, the side menu, a subcategory folding |
| `--dur-big` | 500 ms | Rare big moments (the sale-saved tick) |
| `--ease-out` | `cubic-bezier(.2,.8,.2,1)` | Most things: fast start, gentle stop |
| `--ease-in-out` | `cubic-bezier(.32,.72,0,1)` | Pages, sheets, the side menu (the iOS sheet curve) |
| `--ease-spring` | `cubic-bezier(.25,1.25,.4,1)` | Things that settle with a tiny overshoot: release after a press, ticks |

With reduce motion (`<html data-reduce-motion="true">` or the phone's setting) every `--dur-*` is `0ms`.
Only `transform` and `opacity` animate where possible (smooth on phones); colours may fade.
