---
name: app-design-system
description: The look and feel rules for this inventory + market app (Blazor MAUI). Use before designing, building, restyling or reviewing ANY screen, component, CSS or animation in the app - colours, fonts, spacing, shadows, motion, components, and the never-again list.
---

# The app's design system

This is how the app looks and moves, picked by the user on 2026-12-13 after four rounds of mockups.
It is **a major polish of today's app, not a redesign**: same layout, same coral and pinks, same table, same top bar and
slide-in menu. The picture to copy is `claude-notes/app-v2/design/direction-mockups.html` (open it in a browser and tap around).

## Before you design any page: read what the user wrote for it

The mockups only decided the **look**. They do not replace what each page must do. Before planning or building a page:

1. Find that page's items in `claude-notes/app-v2/01-wishlist.md`, the answers in `claude-notes/app-v2/02-gaps-and-questions.md`,
   and its step in `claude-notes/app-v2/06-master-plan.md`.
2. List them in the page's plan and make sure every one is covered.
3. Then style it with the rules below.

(User, 2026-12-13: "keep in mind everything I wrote down in the original plan when making the other pages".)

## The feel, in one paragraph

Follow Apple's design guidance: large clear titles, grouped lists, 44 px targets, calm flat surfaces. **Nothing fancy**: no glass,
no glossy backgrounds, no loud gradients. The app should **feel alive**, and that comes from small answers to your taps (a button
gives a little, a menu grows from its button, a number rolls when it changes), never from decoration. **The small details matter
most.**

## The picked look

| | Picked |
|---|---|
| Brand colour | Today's coral **`#E8927C`** (light) / `#EE9C86` (dark). Buttons use **dark text on coral** (7.0:1); today's white on coral was 2.38:1. |
| Fonts | **Nunito** for headings and big numbers, **Nunito Sans** for everything else. Upright (no italics). Bundled in the app (OFL licence). |
| Weights | Only four: **400** text, **500** names / secondary buttons, **600** buttons / labels / headers, **700** headings and big numbers. Nothing heavier: the user finds bold buttons "too bold". |
| Navigation | Today's top bar. Phone: menu button, menu slides in from the right. Windows: links in the bar. |
| Top-left | Logo + the **business name**. No business name set: the **app's name** and icon. |
| Light / dark | Both, from the start. Dark is warm (brown-black), not grey. |

The exact values (colours, sizes, shadows, timings) are in `reference/tokens.md`. The rules for each piece (buttons, table,
dropdowns, text boxes...) are in `reference/components.md`. The 16 never-again rules are in `reference/never-again.md`.
Read the one you need before writing code.

## The short version of the rules

- **Colours only from tokens** (`var(--color-...)`), never a raw colour in a page or component.
- **Spacing only from the scale**: 4, 8, 12, 16, 24, 32, 48 px.
- **Type only from the scale**: 13, 15, 16, 18, 20, 28, 44 px.
- **Every tap target at least 44 x 44 px.** Make the hit area bigger than what you see when it helps (the stepper's + and -).
- **Page titles use `--color-accent-text`** (user, 2026-12-16): the theme's text colour, so they follow whatever brand colour
  is picked, light and dark. Never a fixed coral.
  **Except Home's "Inventory"** (user, 2026-12-16, later the same day): it stays the normal text colour.
- **Exactly one coral (primary) button per screen.**
- **Status colours never change with the theme**: green = good, amber = low / warning, red = out / problem.
- **Motion is short and never blocks a tap**: press 100 ms, small things 150-200 ms, pages and sheets 250-300 ms, rare big
  moments 400-600 ms. Everything turns instant with reduce motion (the phone's setting or the app's switch).
- **No spinners** (skeletons instead), **no emoji as icons** (Lucide SVGs until the designer's set arrives), **no footer**.
- **The iPhone camera never covers the top bar**: pad the bar with `env(safe-area-inset-top)`.

## Code rules still apply

The user is learning and rewrites every line: simple, readable code, no clever LINQ, generics or one-liners; comment the *why*;
copy existing patterns (`CLAUDE.md`, `claude-notes/working-rules.md`). Components live in `Components/UI/<Name>.razor` +
`<Name>.razor.css`. Never touch the old Django web app.

## How to check your work

| Check | What it does | Where |
|---|---|---|
| `uicheck` | Opens a page of the running Windows app (Debug, port 9222) at 390 and 1280 px: tap targets >= 44 px, no sideways page scroll, no emoji, no spinners, plus a screenshot. Exit 0 pass, 1 fail, 2 couldn't check. | `claude-notes/app-v2/minitests/p2/uicheck/` - `node uicheck.mjs <page>` |
| `themecheck` | (Task 5) The palette maths: every text colour pair >= 4.5:1 for any brand colour, light and dark. | `claude-notes/app-v2/minitests/p2/themecheck/` |
| `check-mockups` | The mockup page: contrast of 39 chosen colour pairs, and taps through every interaction. | `node check-mockups.mjs` in `uicheck/` |
| Your eyes | Take a screenshot (Playwright MCP or `uicheck`) and look at it, at phone and Windows width, light and dark. | |

Contrast rule: text (including the status numbers) >= **4.5:1**; the focus ring, icons and chevrons >= **3:1**.

**Soft outlines are on purpose (user, 2026-12-13: "keep the soft outlines").** The text-box / button outline (`--color-border`
on surface) is 1.38:1 and coral fills (switch track, ticks, primary button) are 2.38:1 against white, below the usual 3:1 for
"shapes you must see". They stay readable because a label sits above every box and buttons carry dark text. Don't darken them
and don't add a stronger outline.

## Things already decided for later

- **Notifications (NOTIF-8):** colour-coded by kind (sync problems red, low stock amber, news neutral), with an option to vibrate /
  pulse the bell for major problems like sync.
- **Logo:** today's PNG redrawn as a clean SVG, plus a proper app icon. Until then, today's PNG.
- **The brand colour can change later** (Q31): nothing may hard-code coral; it comes from the theme.
- **The 8 one-tap brand colours** (soft pastels, 2026-12-13; still being tuned with the user): coral, blush, peach, honey, sage,
  mint, powder blue, lilac (`ThemePalette.Swatches`). Keep any new one soft: as light as coral and no stronger (themecheck).
