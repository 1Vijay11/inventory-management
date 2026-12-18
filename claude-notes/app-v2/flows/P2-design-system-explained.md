# Phase 2: how the design system works

Plan: `features/P2-design-system-plan.md` (approved 2026-12-13). This doc grows one section per feature.

## 1. DS-tools: how Claude sees the app (branch `v2/ds-tools`)

The app's screens are a web page inside a native window (WebView2 on Windows). A web page can be opened by a browser's developer
tools, and that's what this uses.

- **The debug port.** `MauiProgram.cs`, only in **Debug builds on Windows** (`#if DEBUG && WINDOWS`), sets
  `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9222` before the web view starts. WebView2 then listens on
  `127.0.0.1:9222`: only programs on this PC can connect (checked with `netstat`: `127.0.0.1:9222 LISTENING`). A Release build
  never has it, because the line isn't compiled in.
- **`uicheck`** (`minitests/p2/uicheck/`, a Node script, dev only, never shipped). With the Debug app running:
  `node uicheck.mjs home` (phone width, 390 px) or `node uicheck.mjs home --width 1280`. It connects through the port, opens the page,
  and checks the "never again" rules a machine can check:
  1. everything you can tap is at least 44 × 44 px (a tick box counts as its whole label when it sits inside the `<label>`);
  2. the page never scrolls sideways;
  3. no emoji used as icons (©, ® and ™ are allowed);
  4. no spinners.
  It prints `PASS` / `FAIL` with the first 15 problems, `N/M passed`, and saves a screenshot in the uicheck folder's own `shots/`
  wherever you run it from (git-ignored: it can show your data). `playwright-core` is pinned to one exact version in `package.json`.
  The checks themselves are in `checks.mjs`. Exit code 0 = all passed, 1 = a check failed, 2 = it couldn't check: the app isn't
  running, something else holds port 9222, or the page redirected (e.g. signed out → `/login`), so it never reports on the wrong page.
  Review fixes (2026-12-13) are pinned by `t_review_fixes.mjs` (3/3).
  In Git Bash write the page without its first `/` (`home`), because Git Bash turns `/home` into a Windows folder path.
- **Today's Home** (`before-home.txt`): 2/4 (small tap targets: the menu button, the column headers, the +/− buttons, the toggles;
  one `⚠` used as an icon). That's the "before" list; Phase 3 fixes it.
- **The Playwright MCP server** (so Claude can click and look during a chat, not only run the script): added once by the user with
  `claude mcp add playwright -- npx @playwright/mcp@0.0.86 --cdp-endpoint http://127.0.0.1:9222`.
  Works after a Claude Code restart: on 2026-12-13 Claude took a screenshot of Home through it.
- **Skills vetted** (Task 2, 2026-12-13). Claude downloaded each motion/UI skill from `03-design-and-skills.md` §1 into a scratch
  folder and read its files before anything was installed. Only **design-motion-principles** is worth installing (text only, CSS-first,
  restraint for tools like ours). The rest are thin, repeat it, contradict it, or (Icons8) bring an online service and big downloads.
  The verdicts, and how to copy the one skill into `.claude/skills/`, are in `03` §1. You install it, not Claude.

## 2. DS-direction: picking the look (branch `v2/ds-direction`)

- **Task 4: our design skill** (`.claude/skills/app-design-system/`). Claude Code loads it before any UI work: the feel, the pick,
  every token with where it may be used (`reference/tokens.md`), how each piece looks and behaves (`reference/components.md`),
  the 16 never-again rules, and "read what you wrote for a page first". Its 60 colour values match the mockup table.
- **Review (one reviewer, no Critical):** fixed 5 Important: the plan said 17 colours (now 31) and lacked font / weight / radius-xl
  tokens; the skill claimed a 3:1 rule the soft outlines don't meet (now said plainly, and it's your call: see "open question");
  "sync" was banned yet used (now: "Sync problems" is a page name only); search with a folded group showed nothing (fixed, test
  added); a product couldn't be opened by keyboard (the name is now a real button, test added).
- **Round 4 (2026-12-13): the pick.** Nunito + Nunito Sans. Plain − / + again (big tap area kept), low / out of stock only colours
  the number (amber / red). A row opens **Edit product** straight away. Later pages keep everything in the original plan.
- **Round 3 (2026-12-13): your notes on round 2.** No ⋯ on rows: tap a row to open the product, − / + have big hit areas and never
  open it. Header buttons sort with one click (today's hover pill kept). Subcategory rows keep a softer pink and fold open. Round
  ticks in rounder dropdowns. Text boxes warm up on focus and shake once if you Save while wrong. Only four font weights. Low / out
  of stock tint the number. Your name opens Account & security. Top-left shows the business name, or the app's name if none.
  `check-mockups.mjs` (35 colour pairs then, 39 after round 4; taps everything) 11/11. Why each: decisions log, "round 3".
- **Round 2 (2026-12-13): "Today's app, polished".** Round 1 (new themes, tab bar, side rail) strayed too far; you wanted a major
  polish of today's app. The page now shows today's Home on a phone and on Windows with the polish applied, and lists the 7 changes
  beside the phone. Round 1 below is kept for the record (it's in git history).
- **The mockup page** `claude-notes/app-v2/design/direction-mockups.html` (also a private claude.ai page, so it opens on a phone).
  Built from the Q20 answer: Apple-style structure (large titles, grouped lists, 44 px targets), flat calm surfaces, no glass or
  gradients; "alive" comes from small answers to your taps, not decoration. It shows: Home in Rose / Periwinkle / Sage (light +
  dark), every core piece, tab bar vs menu button vs the Windows rail, 8 motion demos, and Figtree / Inter / Poppins.
- **Theme colours** sit in the page as one JSON table (`/*THEMES*/ … /*END*/`) so a script can check them.
- **`check-mockups.mjs`** (in `minitests/p2/uicheck/`, uses the Edge already on Windows): 18 colour pairs × 3 themes × 2 modes
  (text ≥ 4.5:1, shapes ≥ 3:1; lowest text pair 5.22:1), then the page at 390 and 1280 px in light and dark (no sideways scroll,
  no emoji, no spinners), and taps every demo to make sure none breaks. 11/11.

## 3. DS-tokens: colours, theme switching, dark mode (branch `v2/ds-tokens`)

- **Task 5: the colour maths** (`Services/Theme/ColorMath.cs`, `ThemePalette.cs`). `ThemePalette.Build(brand, dark)` turns one
  brand colour into the app's 31 colours.
  - **Coral (the default) = exactly the colours you picked** in the mockups.
  - **Any other brand colour:** backgrounds are very light tints of its hue (dark mode: very dark shades); text, muted text and
    coral-style text start near-black (near-white in dark) and step darker (lighter) 0.01 at a time until they read at 4.5:1 on
    **every** background they can sit on. The button colour moves away from its text colour the same way until both the button
    and its hover colour read at 4.5:1. That's why even pure yellow or near-white still gives a usable theme.
  - **The button colour (changed 2026-12-18, "accent idea 1"):** it no longer starts from the swatch itself. `AddAccent` takes
    the brand's **hue** and gives it **coral's lightness and strength**, measured in **OKLCH** (`ColorMath.ToOklch` /
    `FromOklch`). OKLCH is a way of writing a colour as lightness / strength / hue where the same lightness *looks* equally
    light for every hue (HSL doesn't: an HSL yellow looks far lighter than an HSL blue). So every theme's button looks as
    strong as coral's and stands out from the bar about 2:1 instead of 1.5-1.7:1. Step by step:
    1. Build reads the brand in OKLCH and passes it to `WorkOutLight` / `WorkOutDark`, which pass it to `AddAccent`.
    2. `AddAccent` picks lightness 0.743 + strength 0.110 (dark mode 0.769 + 0.104: coral's and dark coral's own numbers).
       A grey brand keeps its own tiny strength, so the button stays grey.
    3. `ButtonColour` turns that into `#RRGGBB`. If a screen can't show the hue that strong (`ColorMath.IsOnScreen` says
       no), the strength comes down 0.002 at a time until it can, so the hue stays the same.
    4. The old safety net still runs: the button steps lighter until the dark text on it (and on its hover colour) reads 4.5:1.
  - **Status colours never change** (green / amber / red mean the same whatever the brand), and a broken saved colour
    ("blue", "") quietly gives coral.
  - **8 one-tap brand colours** (soft pastels, changed 2026-12-13 after you found the first set too vibrant): coral, blush
    `#EFA9B3`, peach `#F0B497`, honey `#E9C48E`, sage `#B5C9A5`, mint `#9FCAC0`, powder blue `#A9C2E2`, lilac `#C4B3E3`.
    A starting point to tune together; `themecheck` keeps them soft (as light as coral, no stronger fill) and readable.
    (Later the Settings page adds a colour wheel and "from my logo" for any other colour, wishlist DS-1.)
- **`themecheck`** (`minitests/p2/themecheck`, `dotnet run`): 75 checks. The contrast formula (black on white = 21), reading hex
  (`#ABC`, capitals, "blue" refused), coral = the mockup table, and 23 brand colours (the swatches, pure yellow / blue / red /
  green, near-white, near-black, grey, broken values) × light and dark: 31 keys, every text pair ≥ 4.5:1, status colours
  unchanged, same answer twice. `dotnet run -- --preview shots/brands.html` draws each swatch as a tiny Home screen.
- **Task 6: the theme reaches the screen.** How one colour choice becomes the page's look:
  1. **`wwwroot/css/tokens.css`** holds every value the new look may use: the 31 `--color-*` (starting as coral, so the very
     first frame is right), fonts and weights, the 7 text sizes, the 7 spacing steps, corners, shadows, and the 4 timings.
     Light is the default; if the phone / computer is in dark mode, the dark coral is used until the app has read the profile.
  2. **`MainLayout`** reads this device's layout profile (`GetCurrentAsync`) when the app opens, again when profiles change
     (a save here, or a refresh brought a change from another device), and when someone else signs in. It hands the profile's
     `theme` to **`ThemeService.ApplyAsync`**. Not awaited: on a brand-new device the profile may need the server, and the rest
     of the start-up shouldn't wait for colours.
  3. **`ThemeService`** works out BOTH palettes (`ThemePalette.Build(brand, false / true)`) and calls
     **`appTheme.apply(light, dark, mode, reduceMotion)`** in **`wwwroot/js/theme.js`**.
  4. **`theme.js`** picks light or dark ("system" = the phone / computer's setting, and it keeps following it), writes the 31
     colours onto `<html>` (they win over tokens.css), and sets `<html data-mode="light|dark" data-reduce-motion="true|false">`.
     When the look really changes (light ↔ dark, or another brand) it cross-fades with the browser's View Transitions; not the
     first time, and not with reduce motion.
  - **Reduce motion:** a new profile setting `theme.reduce_motion` (true / false, server checks it). On, **or** the phone's own
    "reduce motion" setting on, makes every `--dur-*` `0ms`, so everything built with the timing tokens simply jumps.
  - **Old profiles:** before Phase 2 there was no brand picker, but every Home save stored the whole theme, so profiles hold
    the old placeholder lavender `#B9A5E8` without anyone picking it. The app reads that one colour as "never chosen" = coral.
    No swatch is that colour (`themecheck` checks), and only that exact value counts, so a real pick is never mistaken for it.
  - **Fonts:** Nunito (600, 700) and Nunito Sans (400-700) are stored in the app (`wwwroot/fonts/`, from the fontsource 5.3.1
    packages, OFL licence files included), like Poppins: no downloads, same look offline. Poppins stays until every page moves.
  - **`/design`** (not in any menu, and the app has no address bar: Claude opens it in the running Debug app through the debug port): the 31 colours with their light / dark values, the text sizes, and
    buttons to try System / Light / Dark, Reduce motion and the 8 brand colours. **Trying here doesn't save anything**;
    "Back to my theme" or restarting puts your profile's theme back. Later tasks add every component here.
  - **Today's app.css** has a second, older copy of its first part from the "BASE VIEW CSS" line (~4490). The copies are only
    about half the same, and the later one wins, so deleting either would change today's pages. It stays until each page moves
    to the new look (Phase 3, with screenshots); a note at both places says to edit the second copy.
  - **Next to the old CSS:** today's app.css makes the whole app italic, so new-look pages set `font-style: normal` on their
    root, and Blazor's "focus the title after a page change" gets no ring on new titles (it isn't something you did).
- **Review fix:** a tinted background (bar, stat card) is nudged lighter (dark: darker) until green / amber / red all read
  at 4.5:1 on it, so "Low stock" stays readable with any brand. `themecheck` (79) checks status colours on every background
  and sweeps 3,000 random brands.
- **Checks for Task 6:** server `minitests/p2/t_layout_reduce_motion.py` 9/9 (and DATA-4 `t_api` 31/31); `layoutcheck` 33/33
  (reduce motion read / written, the old lavender reads as coral, the new lavender is kept); `themecheck` 78/78 (+ no swatch is
  the old placeholder, tokens.css's coral blocks = `ThemePalette`); **`uicheck/t_theme_live.mjs`** on the running app 13/13
  (Dark / Light / System change the colours to the palette's values, reduce motion → `0ms` and back, tokens loaded, Nunito
  loaded from the app, no italics, no title ring). `uicheck /design`: everything on the page is ≥ 44 px; the only small
  targets are today's top bar (the same on `/home`), which Task 13 rebuilds. Every check failed first.

## 4. DS-components: the building blocks (branch `v2/ds-components`)

Every component lives in `Components/UI/<Name>.razor` with its own `<Name>.razor.css`, uses only `tokens.css` values, and gets
a section on `/design` showing every state. Pages built in Phase 3 use these instead of writing their own buttons.

- **Task 7: Icon, Button, IconButton, haptics.**
  - **`<Icon Name="plus" />`** is the only way to show an icon. The names are files in `wwwroot/icons/` (Lucide, ISC licence,
    only the ones we use: plus, minus, check, x, save, download, trash-2). The SVG is used as a *mask* filled with the text
    colour, so an icon is always the colour of the words around it. A wrong name shows an empty box, never a crash, and
    `iconcheck.mjs` finds wrong names before you run the app. When the designer's icons arrive, they replace the files.
  - **`<Button Variant="ButtonVariant.Primary" OnClick="SaveAsync">Save</Button>`**: kinds Primary (coral, one per screen),
    Secondary (outlined, the default), Ghost (coral words), Danger (soft red); sizes Small 44 / Medium 48 / Large 56 px.
    `Icon="save"` puts an icon before the words. `Disabled`, `Loading` (a soft pulsing bar replaces the words, the width stays,
    taps do nothing) and `Haptic` (a tiny buzz on phones). **While its OnClick is still running, another tap is ignored**, so a
    quick double tap on Save can't save twice. Pressing shrinks it a little and it springs back.
  - **`<IconButton Icon="plus" Label="Add one" />`**: always 44 × 44; the label is what screen readers say and the tooltip.
    Fast taps all count here (the stock − / + needs that).
  - **Haptics:** `IHapticService.Click()` buzzes on Android / iPhone only, and never with the app's reduce motion switch on.
    Android needed the VIBRATE permission (a normal one: Android never asks the user about it).
- **Checks for Task 7:** `t_buttons_live.mjs` on the running app 14/14 (sizes and labels, Tab + Enter + Space, Loading and
  Disabled ignore taps, a double tap on a slow button counts once, the width stays while loading, the unknown icon box, icons
  load from the app, press = 0.96, reduce motion = no transition time, every kind ≥ 4.5:1 in light and dark). With the guard
  removed, the Loading and double-tap checks fail. `iconcheck` (12 uses, licence there), `themecheck` 84/84 (+ the haptics
  rule). `uicheck design --within .ds-page` 4/4 at 390 and 1280 (the new `--within` skips today's top bar until Task 13).
- **Task 8: Card, StatCard, Badge, EmptyState, Skeleton, ui-stagger.**
  - **`<Card>`** floats on a soft shadow (`Elevation` 1 cards / 2 top bar / 3 menus). With `OnClick` the **whole card is one
    button** (Tab + Enter work); such a card must not hold other buttons.
  - **`<StatCard Label="Stock value" Value="$1,284" Hint="Across 86 products" Icon="package" Tint="1" />`**: phone = small
    (three in a row, value 20 px, no hint, no icon: the label needs the room); Windows (768 px+) = value 28 px with the hint and
    icon. `Tint` 1-3 picks the soft background, so neighbours differ. Too-long values end in "…" (full value as tooltip).
    `Loading` shows skeletons in the same slots: every line has a fixed height, so nothing jumps when the number arrives.
  - **`<Badge Text="Low stock" Tone="BadgeTone.Warning" />`**: Neutral (today's category pill), Accent, Success, Warning,
    Danger. Long text ends in "…".
  - **`<EmptyState Icon="package" Title="No products yet" Text="..." ActionText="Add a product" OnAction="..." />`**: the soft
    square + coral icon, title, one line, the button; fades in (DS-11), just appears with reduce motion.
  - **`<Skeleton Shape="SkeletonShape.Line" Width="70%" />`** (Line / Box / Circle): grey-pink, softly pulsing; still with reduce
    motion. Never a spinner.
  - **`class="ui-stagger"`** (in `wwwroot/css/ui.css`, the shared helpers): its children arrive 45 ms apart (the skill's Home
    stat cards), the 8th and later together; at once with reduce motion.
- **Checks for Task 8:** `t_cards_live.mjs` 21/21 (shadows, clickable card by keyboard, stat cards at phone + Windows widths,
  labels fit, long values, same height loading on both, badge contrast light + dark, long badge, empty state + its button,
  skeleton shapes + pulse, stagger delays, reduce motion turns pulse / fade / stagger off, and **no Blazor error on the page**).
  That last one found a real bug while building: two neighbours with the same `@key` stopped the whole page. `iconcheck` now
  checks every component's `Icon="..."` (16 uses; a typo was caught when tried).
- **Task 9: TextField, CodeInput** (on `/design`, "Text boxes" section).
  - **`<TextField>`**: label above (a real `<label for>`), 48 px box. Click in: the label warms to coral and a soft ring
    shows. `Hint` = a help line under it. `Error` = red-tinted box and the message (with an icon) slides in; the PAGE decides
    when (`OnBlur` tells it the user left the box). `Type`: Text / Email / Password (eye button to show / hide, DS-15) /
    Number / Decimal (both plain text boxes with the number keyboard: a real number box changes when the mouse wheel scrolls
    over it). `Prefix="$"` for money. `LiveRules` = rules under a password that turn green as they're met (DS-14).
    `FocusAndShakeAsync()` = "Save found this wrong": one small shake and the cursor goes there (no shake with reduce motion).
  - **`<CodeInput>`** (FIX-2): ONE real input lies on top of 6 drawn boxes, so typing, Backspace, paste and the phone's
    "fill in the code" all just work; only digits get in, 6 at most; pasting a whole code on top of digits replaces them.
  - **A bug found while building:** typing fast lost letters ("Tulip" came out "Tuip"). Each key goes from the screen to C#
    and back; with a plain `value=` + `@oninput`, the box got redrawn with the text from one key earlier. Blazor's `@bind`
    (here `@bind:get` / `@bind:set` / `@bind:event="oninput"`) tells C# what the box already holds, so it can't happen.
    **Every text box in the app must type through `@bind`** (now a rule in the skill).
- **Checks for Task 9:** `t_fields_live.mjs` 20/20, six runs in a row (label, size, focus look, fast typing, hint + error
  linked for screen readers, slide-in, eye button, live rules, "$" + keyboard, disabled, shake + focus, reduce motion, code
  boxes: order, Backspace, letters, paste on top, 7th digit, error). Tap sizes in the section 44 px+; earlier checks still pass.
- **Task 10: Dropdown, DropdownItem, Select, MultiSelect** (on `/design`, "Choosing" section).
  - **`<Dropdown>`**: a button that opens a panel under it. The panel **grows from its button** (starts at 96% and see-through,
    its corner at the button) and closes a bit faster. It's a CSS *transition* (with `@starting-style` for the first frame),
    so tapping again mid-close simply turns it round. **Escape** closes and puts the focus back on the button; a **tap
    outside** closes (an invisible layer covers the page while it's open; the menu's own button sits above it, so tapping the
    button again toggles). `AlignEnd` for a button at the right edge.
  - **`<DropdownItem>`** (new, not in the plan): a 46 px menu row; tapping it runs it and **closes the menu** (never-again 8).
    It finds its menu through a `CascadingValue`, so pages don't have to close menus themselves.
  - **`<Select>`**: one choice; looks like a text box; picking closes it; long lists scroll inside the panel, a long option
    wraps, the box cuts a long choice with "...". `Options` are `(Value, Label)` string pairs (no generics).
  - **`<MultiSelect>`**: round ticks (fill coral, tick pops in), whole row taps; only the options scroll, with a fade, and
    **Clear / Apply stay in sight** (never-again 4). Picks count only on Apply; Escape or a tap outside throws them away.
  - **First JavaScript helper for components:** `wwwroot/js/ui.js` → `appUi.showWhole(element)`. A panel opening near the
    bottom of the screen scrolls the page just enough to show all of it (focus alone showed only part, cutting off Apply).
    The panel also has a 24 px bottom scroll margin, because while it's still growing it measures 4% short.
  - **Not yet:** arrow keys between items (Tab works) and opening upwards when there's no room below.
- **Checks for Task 10:** `t_selects_live.mjs` 27/27, three runs in a row (grow origin both sides, surface + shadow, 46 px
  rows, pick closes, Escape + focus back, tap outside, reopen mid-close, reduce motion, Select label / placeholder / pick /
  marked choice, 50 options + a 255-character option at 390 px, "..." in the box, error, MultiSelect scroll + fade + Apply in
  sight, round 24 px ticks, Apply saves, Escape discards, Clear). Earlier checks, `iconcheck` 29 uses, tap sizes all pass.
- **Task 11: Table, Tabs, Steps, Toast, Modal** (on `/design`: "Table", "Tabs and steps", "Toasts and sheets").
  - **`<Table>` + `<TableRow>`**: the page writes its rows itself (a `RowTemplate` would need generics). Sticky header; sort
    headers are 44 px pills that flip on a second click (the table shows the sort, the page sorts its rows via `OnSort`).
    Fits its box (long names wrap, **numbers never break**); `ScrollSideways="true"` scrolls inside its own box. A
    `TableRow` with `OnClick` opens on a tap anywhere; a button inside uses `@onclick:stopPropagation` so it doesn't also open
    the row; the name is a real button with no handler of its own (its click reaches the row).
  - **`<Tabs>`**: the iPhone-style segmented control, full card width; arrows / Home / End move between tabs.
  - **`<Steps>`** (DS-10): "Step 2 of 4: Prices" over a bar of segments.
  - **Toasts:** any page calls `IToastService.Show("Product saved", ToastTone.Success)` (or with "Undo" + what it does);
    `<ToastHost />` in MainLayout draws them. 4 s each (the clock stops while the pointer / keyboard is on one), at most 3,
    slide up + un-blur in, leave faster. Replaces MessageBar for new pages.
  - **`<Modal>`**: a bottom sheet on phones, a centred dialog from 768 px. Escape / shade / X close it; the keyboard stays
    inside (`appUi.keepFocusInside` in `ui.js`) and the focus goes back to the button that opened it. Title at the top,
    `Footer` buttons stay in sight while the middle scrolls. **Not the browser's `<dialog>`**: that blocks everything outside
    it, toasts included, and "Undo" must stay tappable. On phones a toast moves up above an open sheet's buttons.
  - **Found and fixed while checking:** prices broke across lines ("$18." / "00"); a toast covered the sheet's Save button;
    sort headers and row names were under 44 px.
- **Checks for Task 11:** `t_overlays_live.mjs` 25/25, three runs in a row (incl. Review Focus 2: the theme changes while a
  sheet, a menu and a toast are open and none of them closes). All earlier checks, tap sizes at 390 + 1280, Android pass.
- **Branch review (Tasks 7–11), fixed before merging:**
  - Entrance animations held their last frame forever (`fill-mode: both`), which silently killed the toast's leave fade and
    a staggered card's press, and would trap menus / sheets inside staggered cards. Now `backwards`; `cssrules.mjs` checks it.
  - Toasts: Undo tapped twice ran twice (now once); a failing Undo crashed the page (now a "Couldn't do that" toast); showing
    toasts from a background thread could break the list (now locked); pausing is per toast (a paused toast pushed out left
    every later toast stuck on screen). Checked by the new C# `toastcheck`.
  - A sheet removed while open (e.g. Android back) now cleans up, so phone toasts don't float up on every later page.
  - The focus glow follows the brand (it was always coral); the sheet's shade is a token (`--shade`), darker in dark mode.
- **Table fix (2026-12-14, your feedback: "no spacing on the right, things feel clipped, the stock is missing its +"):**
  - The outer columns now keep 16 px from the table's rounded sides.
  - **`<StockStepper>`** (new): the stock number with a plain coral - and + (48 x 52 tap areas, no circle), amber at or under
    `LowAt`, red at 0 (the - turns off), the number rolls up / down. Tapping it never opens the row.
  - A table that scrolls sideways fades at its right edge **only while there's more to scroll to** (a scroll-linked CSS
    animation), so on Windows, where it fits, it keeps a clean edge.
  - Checks: `t_overlays_live.mjs` 35/35 (stepper sizes, labels, colours, edge room, fade only when scrollable).

- **Closing Feature 4 (Task 12, 2026-12-14):** the empty `Components/Pages/Componenets` folder is gone. `uicheck.mjs` can
  now check `/design` in dark mode and with reduce motion (`--dark`, `--reduce-motion`; it presses the page's own switches and
  puts them back). All 8 runs (390 / 1280 × light / dark / still / dark + still) pass. Feature 4 is done: every building
  block the pages need now exists and is on `/design`.

## 5. DS-shell: the top bar and menu (branch `v2/ds-shell`)

- **What you see:** a pink top bar that stays at the top (clear of the iPhone camera) with your business name and logo, or
  "Vividly Hooked" when no business name is set. On the right: the bell and, on phones, the menu button. On Windows the
  page links sit in the bar and your name opens a small menu (your name / Account & security, Settings, Sign out).
- **The phone menu** slides in from the right: pages (the one you're on in coral), the market rows while a market runs,
  Settings and Sync problems (red count), then your name and Sign out at the bottom. Escape, the shade or any pick closes it.
- **The bell** shows a red dot when changes couldn't be sent and takes you to Sync problems. Real notifications: Phase 3.8.
- **Moving between pages:** the new page fades in quickly (at once with reduce motion). On Windows, scrolling past the top
  or bottom stretches the page a little and it springs back, like phones do. No footer.
- **In code:** `Components/UI/NavBar.razor` (+ `.css`) is the bar and menu; `MainLayout.razor` now only starts sync, puts
  your theme on, checks the terms and loads the markets, then shows NavBar + the page + the toasts.
- **Checks:** `t_shell_live.mjs` (24: sticky bar, name + logo, bell, menu open / close / focus, current page marks, links
  on Windows, the name menu, the fade, the mouse back button, the stretch and reduce motion).
