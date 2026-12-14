# Phase 2 · Design system: step plan

*Written 2026-12-13, **waiting for the user's OK**.*

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans
> to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the new look once (tokens, themes from one brand colour, shared components, the app shell, plain-word messages) so
every page rebuilt in Phase 3 uses it instead of Bootstrap and the 6,246-line `app.css`.

**Architecture:** One global `wwwroot/css/tokens.css` (spacing, type, radius, shadows, motion) plus colour variables written at run
time by a C# theme engine (`ThemePalette`, AD-6) from the layout profile's `theme.brand` + `theme.mode`. Own Blazor components in
`Components/UI/`, each with its own `.razor.css` (AD-7), shown together on a hidden `/design` page. Bootstrap stays loaded until
Phase 3 has rebuilt every page; new components never use it.

**Tech stack:** .NET MAUI Blazor (WebView2 / Android WebView), plain CSS (transitions, keyframes, View Transitions API), a little
JavaScript, MAUI `HapticFeedback`. Dev-only checking: WebView2 remote debugging + Playwright (Node 22 is installed).

**Spec:** `app-v2/06-master-plan.md` Phase 2 + AD-6 / AD-7; `app-v2/03-design-and-skills.md` (motion list, "never again" rules,
§2b tools); `app-v2/01-wishlist.md` DS-1…DS-21, FIX-1/2/3; `02` answers Q8 (theme proposal), Q17, Q19, Q31.

---

## The six features, in order (one branch each, like DATA-1/4/2)

| # | Feature | Branch | Tasks | Needs from you |
|---|---|---|---|---|
| 1 | **DS-tools**: Claude can see and click the running app; motion skills vetted | `v2/ds-tools` | 1–2 | run one `claude mcp add` line; say yes/no per skill |
| 2 | **DS-direction**: mockups → you pick → our own design skill | `v2/ds-direction` | 3–4 | Q20 (2–3 apps you like) **before Task 3**; the pick after it |
| 3 | **DS-1 tokens + themes**: tokens, palette engine, theme switching, dark mode, reduce motion | `v2/ds-tokens` | 5–6 | — |
| 4 | **DS-components**: the shared building blocks + the `/design` page | `v2/ds-components` | 7–12 | look at `/design` at the end |
| 5 | **DS-shell**: new MainLayout (nav, top-left name + logo, no footer, transitions) | `v2/ds-shell` | 13 | app test on Windows + phone |
| 6 | **FIX-1 messages**: every technical message becomes a plain sentence | `v2/fix-1-messages` | 14 | approve the sentence list |

Each branch: tasks → one reviewer on the branch diff → your check → merge (working rules). Phase 2 adds **no new personal data**,
so no Privacy Policy change and no terms bump (the reduce-motion switch is an app preference, already covered by "settings and
layouts").

## Decisions (⭐ = Claude's pick, waiting for your OK)

| # | Question | Pick |
|---|---|---|
| P2-D1 | Where the new code lives | `wwwroot/css/tokens.css`; `Services/Theme/` (colour maths, palette, theme service); `Components/UI/` (one `.razor` + `.razor.css` per component); `wwwroot/js/theme.js`, `wwwroot/js/ui.js` (the few things CSS can't do). The empty `Components/Pages/Componenets` folder is deleted. |
| P2-D2 | Phone navigation | **Revised 2026-12-13 (user):** keep **today's top bar**: the menu button + slide-in menu from the right on phones, the links in the bar on Windows. Polished, not replaced: sticky, clear of the iPhone camera (safe area), a bell, Settings + sync problems in the menu / user menu. ~~Bottom tab bar + side rail~~ dropped: "strayed too far from the original". |
| P2-D3 ⭐ | Icons until the designer's SVGs arrive (Q31) | **Lucide** (ISC licence, one consistent 24 px line style), only the icons we use, copied in as SVG files. `<Icon Name="..."/>` is the only way pages show icons, so swapping to the designer's set later = one folder + one file. No emoji as icons. |
| P2-D4 | Fonts | **Picked 2026-12-13 (user): Nunito (headings) + Nunito Sans (everything else)**, upright, four weights only (400 / 500 / 600 / 700). Both **SIL Open Font Licence**, bundled in the app (no font downloads: the Privacy Policy promises that). |
| P2-D5 ⭐ | The `/design` page | Kept in the app, hidden from the nav (like `/settings` today), until publishing. It shows every component in every state, light and dark, and is what the checks and screenshots run against. |
| P2-D6 ⭐ | How components are tested | Logic in C# gets a console mini test (like `fieldcheck`). Looks get a **repeatable Node + Playwright script** (`minitests/p2/uicheck`, dev only, never shipped) that opens `/design` through the debug port at 390 px and 1280 px and checks the "never again" rules a machine can check (below), plus screenshots for you. |
| P2-D7 ⭐ | Reduce motion (DS-20) | The phone/PC "reduce motion" setting is always respected. An in-app switch is added now as `theme.reduce_motion` in the layout profile (one known key added to `layout_settings.py`, default off); its settings box comes with the 3.2 Settings page. |
| P2-D8 ⭐ | Swipe back (Q19, your earlier "pick") | Edge-swipe back only (iOS later, with the Mac; Android has its own; Windows = mouse back button / Alt+←). No swiping between tabs. |
| P2-D9 | Theme fade (DS-9) and page transitions (DS-7) | View Transitions API (`document.startViewTransition`); where it's missing, a plain 200 ms cross-fade; with reduce motion, an instant swap. |
| P2-D10 | Haptics (DS-21) | `IHapticService.Click()` wraps MAUI `HapticFeedback.Default.Perform(HapticFeedbackType.Click)`; does nothing on Windows or with reduce motion on. Buttons call it when `Haptic="true"`. |

## Global constraints (every task)

- **Simple, readable code** (working rules): no clever LINQ, generics or one-liners; comment the *why*. Copy existing patterns.
- **Never again rules** (`03` §3), all 16. The machine-checkable ones are enforced by `uicheck` (P2-D6):
  1. every tappable thing is **≥ 44 × 44 px**; 2. **no horizontal page scroll at 390 px** (a table scrolls inside its own box only);
  3. **no raw colours** in `Components/UI/**/*.razor.css` (only `var(--color-…)`; checked with a grep); 4. **no emoji** in UI text;
  5. **no spinners** (no element with a spin animation); 6. text contrast **≥ 4.5:1**, large text / icons / focus ring **≥ 3:1**.
- **Spacing scale** only: 4, 8, 12, 16, 24, 32, 48 px (`--space-1` … `--space-7`).
- **Motion durations** (`03` "Timing"): press 100 ms, small UI 150–200 ms, pages / sheets 250–300 ms, big moments 400–600 ms. No
  animation blocks input (interruptible).
- **Status colours are fixed** whatever the theme: success = soft green, warning = amber, danger = red (Q8 answer).
- **The brand colour + logo arrive later** (Q31): nothing may hard-code the default theme's colour; it's one constant.
- **No new server endpoint**; the only server change in Phase 2 is the `theme.reduce_motion` key (Task 6).
- **Never touch the old Django web app.**
- **Every page built later keeps everything the user wrote in the original plan** (`01-wishlist.md`, the answers in
  `02-gaps-and-questions.md`, `06-master-plan.md`). The direction mockups only settled the look; they don't replace any of it.
  (User, 2026-12-13.)

## Review Focus

1. **A brand colour that's hard to use** (pure yellow `#FFFF00`, near-white `#FAFAFA`, near-black `#050505`, pure blue `#0000FF`,
   a broken value like `"blue"`) → still a readable palette in light **and** dark. Pinned in Task 5 (`themecheck`).
2. **Switching theme / mode while a dropdown, sheet or toast is open** → it recolours in place, nothing closes or jumps. Task 6 +
   Task 11 `uicheck` step.
3. **Reduce motion on** (system setting or the switch) → every transition, stagger and press animation is instant, nothing is
   hidden behind an animation that never runs. Task 6 + every component's showcase section.
4. **Phone width with long text** (a 255-character product name, a 50-option pick list, a 40-character field name) → wraps or
   truncates with an ellipsis inside its component; no sideways page scroll. `uicheck` at 390 px, Tasks 8–11.
5. **Keyboard and screen-reader use on Windows** → every component reachable with Tab, Enter/Space work, Escape closes
   menus/sheets, focus ring visible in both modes, icons have a text label. Task 7 (Button) + Tasks 10–11.

---

## Feature 1 · DS-tools (branch `v2/ds-tools`)

### Task 1: Claude can see the running Windows app

**Files:**
- Modify: `MauiProgram.cs` (top of `CreateMauiApp`)
- Create: `claude-notes/app-v2/minitests/p2/uicheck/package.json`, `uicheck.mjs`
- Create: `claude-notes/app-v2/flows/P2-design-system-explained.md` (started here, grows each feature)

**Interfaces:**
- Produces: debug builds on Windows listen on `http://127.0.0.1:9222` (CDP); `node uicheck.mjs <path> [--width 390]` prints
  `PASS`/`FAIL` lines and `N/M passed`, and saves `shots/<path>-<width>.png`.

- [ ] **Step 1:** In `MauiProgram.cs`, inside `#if DEBUG && WINDOWS`, set the environment variable
      `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` to `--remote-debugging-port=9222` **before** the web view starts. Comment why
      (Claude/Playwright can look at the page; debug only; WebView2 binds it to 127.0.0.1, so nothing outside this PC can connect).
- [ ] **Step 2:** Build, run the Debug app, then `curl -s http://127.0.0.1:9222/json/version`.
      Expected: JSON with a `"Browser": "Edg/…"` line. A Release build: connection refused.
- [ ] **Step 3:** `uicheck/package.json` pins `playwright-core` to one exact version (no `^`); `npm install` in that folder
      (`node_modules/` git-ignored). `uicheck.mjs` connects with `chromium.connectOverCDP("http://127.0.0.1:9222")`, navigates the
      app's page to the given path, sets the viewport width, and runs these checks:
      `targets ≥ 44×44` (every `button`, `a`, `[role=button]`, `input`, `select` that is visible), `no page sideways scroll`
      (`document.documentElement.scrollWidth <= innerWidth`), `no emoji in text` (Unicode emoji ranges), `no spinner`
      (no element whose computed `animation-name` contains `spin`).
- [ ] **Step 4:** Run it on today's `/home`. Expected: it **runs** and reports today's problems (this is the "before" list; save the
      output to `minitests/p2/uicheck/before-home.txt`). Not a failure: Phase 3 fixes them.
- [ ] **Step 5:** **You** run, once: `claude mcp add playwright -- npx @playwright/mcp@<exact version> --cdp-endpoint http://127.0.0.1:9222`
      (Claude gives the exact version line). Claude then takes one screenshot through it to prove it works.
- [ ] **Step 6:** Commit `chore(ds): debug port + uicheck so Claude can see the app`.

### Task 2: Vet the motion skills (no code)

**Files:** Modify `claude-notes/app-v2/03-design-and-skills.md` §1 (a "Vetted 2026-12-xx" column).

- [ ] **Step 1:** Read each skill in `03` §1's table fully (all files, any scripts) **before** anything is installed; write one line
      per skill: what it really does, whether it assumes React, any script that runs commands, ⭐ install / skip.
- [ ] **Step 2:** You say yes/no per skill; **you** install the yeses. Then: one reviewer on the branch, merge.

## Feature 2 · DS-direction (branch `v2/ds-direction`)

### Task 3: Mockups to pick from (needs your Q20 answer first)

> **Revised 2026-12-13 after round 1.** The user liked the motion but the look strayed too far: "not a complete redesign, more a
> major polish" of today's app (keep the table, the nav menu, the coral). Round 2 = `direction-mockups.html` rewritten as "Today's
> app, polished": one theme (today's coral with readable text colours, light + dark), 4 font options, safe area, filters sheet on
> phones, row / column dots, bell, Settings in the menus, better text boxes, toasts, empty states. Theme presets (Q8) come later on
> the same tokens.

**Files:** Create `claude-notes/app-v2/design/direction-mockups.html` (one self-contained page, published as a **private** artifact
too, so you can open it on your phone).

- [ ] **Step 1:** Build the page with, side by side:
  - **3 default themes** from Q8: a dusty periwinkle, a muted sage, a refined version of today's coral, each light + dark;
  - **2–3 font pairings** (P2-D4);
  - for each theme, the same **sample set**: a stat card, a product table row (normal / low stock / out of stock), primary +
    secondary + danger buttons, a text field with an error, a dropdown open with a sticky Apply, a toast, an empty state, a skeleton;
  - **navigation**: bottom tab bar vs top burger at phone width; side rail at desktop width (P2-D2);
  - **motion examples** you can click: button press squash, dropdown growing from its button, staggered cards, page slide, theme
    fade, reduce-motion off/on toggle;
  - **a phone-width Home** in each theme (the Q20 apps shape this).
- [ ] **Step 2:** Check the page itself with the contrast rule (every text pair ≥ 4.5:1) and at 390 px (no sideways scroll).
- [x] **Step 3:** Send it. **You pick:** theme, font pairing, nav style, anything to change. Commit the file.
      **Done 2026-12-13 after 4 rounds:** today's coral (readable text colours), Nunito + Nunito Sans, today's top bar + menu.

### Task 4: Write down the pick: our own design skill

**Files:**
- Create: `.claude/skills/app-design-system/SKILL.md` (+ `reference/tokens.md`, `reference/components.md`, `reference/never-again.md`)
- Modify: `claude-notes/decisions-log.md`, `project-status.md`, `03-design-and-skills.md` (link)

- [x] **Step 1:** The skill holds: the picked default theme (brand hex + font names), every token name and where it may be used
      (Task 5's list), the spacing + type scales, shadow levels, radius, motion durations + easings, the component rules
      (Tasks 7–12), the 16 never-again rules, and "how to check" (`uicheck`, `themecheck`). Plain English, the user can read it.
      It also says: **before designing any page, re-read what the user wrote for it** (wishlist, Q answers, master plan); the
      mockups only settled the look.
- [x] **Step 2:** Load the skill once in a fresh session (`/app-design-system`) to make sure Claude Code finds it.
      **Done 2026-12-13:** `claude -p` in a fresh session listed it with its description.
- [ ] **Step 3:** Commit; one reviewer; merge.

## Feature 3 · DS-1 tokens + themes (branch `v2/ds-tokens`)

### Task 5: Colour maths + palette engine (C#, tested)

**Files:**
- Create: `Services/Theme/ColorMath.cs`, `Services/Theme/ThemePalette.cs`
- Test: `claude-notes/app-v2/minitests/p2/themecheck/` (console project linking both files, like `fieldcheck`)

**Interfaces:**
- Produces:
  - `ColorMath.TryParseHex(string? text, out (double R, double G, double B) rgb) -> bool` (accepts `#RGB` / `#RRGGBB`, any case)
  - `ColorMath.ToHex((double R, double G, double B) rgb) -> string` (`"#RRGGBB"`, capitals)
  - `ColorMath.ToHsl(rgb) -> (double H, double S, double L)`, `ColorMath.FromHsl((double H, double S, double L)) -> rgb`
  - `ColorMath.ContrastRatio(string hexA, string hexB) -> double` (WCAG 2.x formula)
  - `ThemePalette.DefaultBrand` (`const string`, the colour picked in Task 3: **`"#E8927C"`** (today's coral), same as `ThemeLayout.Brand`)
  - `ThemePalette.Build(string? brandHex, bool dark) -> Dictionary<string, string>`: token name (without `--`) → `"#RRGGBB"`,
    exactly these keys: `color-bg`, `color-surface`, `color-surface-raised`, `color-border`, `color-text`, `color-text-muted`,
    `color-accent`, `color-accent-hover`, `color-on-accent`, `color-accent-soft`, `color-focus`, `color-success`,
    `color-success-soft`, `color-warning`, `color-warning-soft`, `color-danger`, `color-danger-soft`.
  - `ThemePalette.Swatches` (`List<string>`, the 8 one-tap colours; not picked in Task 3 (it settled one theme), so Claude
    suggests 8 here and the user OKs them)
  - **Revised 2026-12-13 (Task 4):** the picked look needs 14 more keys: `color-border-soft`, `color-accent-text`,
    `color-accent-line`, `color-bar`, `color-row-group`, `color-row-group-child`, `color-tag`, `color-tag-border`, `color-card-1`,
    `color-card-2`, `color-card-3`, `color-toast`, `color-on-toast`, `color-toast-action` (31 in all; table and uses in
    `.claude/skills/app-design-system/reference/tokens.md`). For `DefaultBrand`, `Build` returns that checked table exactly
    (hand-tuned in the mockups); other brands go through the maths. `themecheck` also checks `text` on `bar` / `row-group` /
    `row-group-child` and `warning` / `danger` on `surface` / `row-group-child` ≥ 4.5.

- [x] **Step 1: write `themecheck` first.** For every brand in `{DefaultBrand, the 8 swatches, "#FFFF00", "#FAFAFA", "#050505",
      "#0000FF", "#FF0000", "blue", "", null}` × `{light, dark}`:
  - the result has exactly the **31** keys (the 17 above + the 14 added in Task 4), every value matches `^#[0-9A-F]{6}$`;
  - `ContrastRatio(color-text, color-bg) ≥ 4.5`, `(color-text, color-surface) ≥ 4.5`, `(color-text-muted, color-surface) ≥ 4.5`,
    `(color-on-accent, color-accent) ≥ 4.5`, `(color-on-accent, color-accent-hover) ≥ 4.5`, `(color-focus, color-bg) ≥ 3.0`,
    `(color-danger, color-surface) ≥ 3.0`, `(color-success, color-surface) ≥ 3.0`, `(color-warning, color-surface) ≥ 3.0`;
  - `"blue"`, `""` and `null` give exactly the `DefaultBrand` palette;
  - the same input twice gives the same output;
  - `color-success` / `color-warning` / `color-danger` are the same for every brand (fixed status colours, Q8);
  - `ContrastRatio("#000000", "#FFFFFF")` is 21.0 (±0.01) and `ContrastRatio("#777777", "#FFFFFF")` is 4.48 (±0.01).
  Run → fails (classes missing).
- [x] **Step 2: write `ColorMath` + `ThemePalette`.** The approach (Q8 answer): accent = the brand, darkened (light mode) or
      lightened (dark mode) in small HSL steps until `on-accent` (white or near-black, whichever is higher) reaches 4.5:1;
      bg / surface / border = very light tints of the brand hue (light) or very dark shades (dark); text = near-black / near-white
      with a hint of the hue; muted text nudged until it passes. A loop that nudges lightness is fine; no library.
- [x] **Step 3:** `themecheck` → all PASS. Commit `feat(ds): colour maths + palette engine`.
      **Done 2026-12-13:** 75/75 (lowest text pair 4.50:1); proved it fails with the readability loop switched off (16 FAIL).
      `ThemeLayout.Brand` default is now `#E8927C` too (themecheck checks they match; `layoutcheck` still 25/25).

### Task 6: Tokens, theme switching, dark mode, reduce motion

> **Found 2026-12-13 (Task 5):** a layout profile saved before Phase 2 may hold the old default `#B9A5E8` (lavender) as its
> brand, because DATA-4 saved the whole theme. Decide in Task 6 whether `#B9A5E8` counts as "never chosen" (show coral) or as a
> real pick (ask the user; it's one of the swatches now).
>
> **Found 2026-12-13:** today's `wwwroot/app.css` (6246 lines) has a second copy of itself from about line 4497 (`:root`,
> `.sku-badge`, `.category-tag` all appear twice). Delete the copy while moving to tokens; don't edit both.
>
> **Done in Task 6 (2026-12-13):** `#B9A5E8` = never chosen → coral; the lavender swatch is `#B8A4E8`. The app.css copy is
> NOT deleted: the copies differ (~56% the same, the later one wins), so deleting changes today's pages. Notes in app.css say
> to edit the second copy; each page drops its old styles when it moves (Phase 3). See decisions log.

**Files:**
- Create: `wwwroot/css/tokens.css`, `wwwroot/js/theme.js`, `Services/Theme/IThemeService.cs`, `Services/Theme/ThemeService.cs`
- Modify: `wwwroot/index.html` (load `tokens.css` **before** `app.css`, `theme.js` before Blazor), `MauiProgram.cs` (register),
  `Components/Layout/MainLayout.razor` (apply on load + on `LayoutProfiles.ProfilesChanged`), `Models/Settings/LayoutSettings.cs`
  (`ThemeLayout.ReduceMotion`), server `inventory/layout_settings.py` (`"reduce_motion": "yes_no"` under `theme`)
- Test: server mini test `minitests/p2/t_layout_reduce_motion.py`; `uicheck` on `/design` (a first, tokens-only version of the page)

**Interfaces:**
- Consumes: `ThemePalette.Build` (Task 5); `ILayoutProfileService.GetCurrentAsync()` / `ProfilesChanged` (DATA-4).
- Produces:
  - CSS variables (all in `tokens.css`): `--space-1…7` = 4/8/12/16/24/32/48 px; `--text-xs/sm/base/lg/xl/2xl/3xl` (sizes from the
    Task 4 skill); `--font-head`, `--font-body`; `--weight-text/mid/strong/head` (400/500/600/700); `--radius-sm/md/lg/xl/full`;
    `--shadow-1/2/3`, `--glow-accent`, `--glow-danger`; `--dur-press` 100 ms, `--dur-small` 180 ms, `--dur-page` 280 ms,
    `--dur-big` 500 ms; `--ease-out`, `--ease-in-out`, `--ease-spring`; the 31 `--color-*` with the default light palette as the
    starting values (so the first frame is never unstyled).
  - `<html data-mode="light|dark" data-reduce-motion="true|false">`; with `data-reduce-motion="true"` **or**
    `prefers-reduced-motion: reduce`, every `--dur-*` becomes `0ms`.
  - JS: `appTheme.apply(lightVars, darkVars, mode, reduceMotion)`: picks light/dark (for `"system"`: the OS setting, and follows it
    when it changes), writes the variables on `<html>`, fades with the View Transitions API (P2-D9).
  - C#: `IThemeService.ApplyAsync(ThemeLayout theme) -> Task`; `IThemeService.Current -> ThemeLayout`.

- [x] **Step 1 (server, test first):** `t_layout_reduce_motion.py`: saving a profile with `theme.reduce_motion: true` keeps it;
      `"yes"` → 400 naming the key; a profile without it reads `false`. Run → fails (key dropped). Add the key; run → PASS; DATA-4
      `t_api` still 31/31.
- [x] **Step 2:** `tokens.css`, `theme.js`, `ThemeService`, the `ReduceMotion` property, MainLayout wiring. A first `/design` page
      shows the 31 colours as labelled swatches + the type scale, with buttons for light / dark / system and reduce motion.
- [x] **Step 3:** `uicheck /design` at 390 and 1280 → PASS (the page itself; today's top bar fails as on `/home`, Task 13). Through the debug port: switch dark → `getComputedStyle(html)`
      `--color-bg` equals `Build(brand, true)["color-bg"]`; set reduce motion → `--dur-page` is `0ms`.
- [ ] **Step 4:** Windows + Android build 0 errors. Commit; one reviewer; your look at `/design`; merge.

## Feature 4 · DS-components (branch `v2/ds-components`)

Every component: `Components/UI/<Name>.razor` + `<Name>.razor.css`, colours only from tokens, its own section on `/design` showing
every state (normal, hover/pressed, focus, disabled, error, loading, long text) in light and dark, and `uicheck /design` passing at
390 + 1280 at the end of each task. Visual details follow the Task 4 skill; the parameters below are fixed now so pages in Phase 3
can rely on them.

### Task 7: Icon, Button, IconButton, haptics
- `Icon`: `Name` (string, a file in `wwwroot/icons/`), `Size` (int, default 20), `Label` (string?; null = decorative,
  `aria-hidden`). Unknown name → an empty box of the same size (never a crash).
- `Button`: `Variant` (`Primary | Secondary | Ghost | Danger`), `Size` (`Small | Medium | Large`, all ≥ 44 px tall), `Disabled`,
  `Loading` (shows a skeleton shimmer inside, keeps its width, ignores clicks), `Haptic`, `Icon` (string?), `OnClick`
  (`EventCallback`), `ChildContent`. Press = scale 0.96 over `--dur-press`. A double tap while `Loading` does nothing.
- `IconButton`: `Icon`, `Label` (required: becomes `aria-label` + tooltip), `Variant`, `OnClick`; 44 × 44 even with a 20 px icon.
- `IHapticService` / `HapticService` (P2-D10). Test: `/design` "Button" section; `uicheck`; Tab + Enter + Space work (Review Focus 5). **✅ Done 2026-12-13** (`t_buttons_live` 14/14, `iconcheck`, decisions log).

### Task 8: Card, StatCard, Badge, EmptyState, Skeleton
- `Card`: `ChildContent`, `Elevation` (1–3), `OnClick` (optional: then the whole card is the target).
- `StatCard`: `Label`, `Value` (string), `Hint` (string?), `Icon`, `Loading` (→ Skeleton of the same shape).
- `Badge`: `Text`, `Tone` (`Neutral | Accent | Success | Warning | Danger`).
- `EmptyState`: `Icon`, `Title`, `Text`, `ActionText`, `OnAction` (fades in, DS-11).
- `Skeleton`: `Width`, `Height`, `Shape` (`Line | Box | Circle`); shimmer stops with reduce motion.
- Stagger helper: a CSS class `ui-stagger` that delays children 30 ms apart (0 with reduce motion). **✅ Done 2026-12-13** (45 ms per the skill; `t_cards_live` 21/21, decisions log).

### Task 9: TextField, CodeInput
- `TextField`: `Label`, `Value` + `ValueChanged`, `Type` (`Text | Password | Email | Number | Decimal`), `Placeholder`, `Hint`,
  `Error`, `MaxLength`, `Disabled`; password type has the eye button (DS-15); `LiveRules` (`List<(string Text, Func<string, bool> Met)>`,
  each turns green as it's met, DS-14). The label is a real `<label for>`.
- `CodeInput`: 6 one-digit boxes (FIX-2): typing moves to the next box, Backspace goes back, **pasting "123456" into any box fills
  all six**, `autocomplete="one-time-code"` for phone auto-fill, `Value` + `ValueChanged` (string of 0–6 digits), `Error`.
- **✅ Done 2026-12-13** (`t_fields_live` 20/20; extra: `Prefix`, `OnBlur`, `FocusAndShakeAsync()`, CodeInput `Label`; typing
  goes through `@bind` so fast typing can't lose letters; decisions log).

### Task 10: Select, MultiSelect, Dropdown
- `Select<T>` is avoided (no generics, working rules): `Select` takes `Options` (`List<(string Value, string Label)>`), `Value` +
  `ValueChanged` (string), `Label`, `Placeholder`, `Error`. **Closes when you pick** (never-again 8).
- `MultiSelect`: same options, `Values` + `ValuesChanged` (`List<string>`), **sticky Apply** button, only the options scroll with a
  fade at the edge (never-again 4), whole row is the tap target (FIX-16).
- `Dropdown`: `Trigger` (RenderFragment), `ChildContent` (menu items), grows from its button (origin awareness); Escape and a tap
  outside close it; can be reopened mid-close (interruptible).
- Review Focus 4: a 50-option list and 255-character labels at 390 px.
- **✅ Done 2026-12-13** (`t_selects_live` 27/27; extra: `DropdownItem`, `wwwroot/js/ui.js`; no arrow keys or open-upwards
  yet; decisions log).

### Task 11: Table, Tabs, Steps, Toast, Modal / BottomSheet
- `Table`: `Columns` (`List<TableColumn>` with `Key`, `Title`, `Align`, `Width?`), `Rows` + a `RowTemplate`, sticky header,
  **scrolls sideways inside its own box only** when `ScrollSideways="true"`; otherwise must fit (never-again 7); `OnRowClick`.
- `Tabs`: `Items` (`List<(string Key, string Label)>`), `Active` + `ActiveChanged`; spans the full width of its card (never-again 9).
- `Steps`: `Count`, `Current`, `Labels` (DS-10).
- `Toast` + `IToastService.Show(string text, ToastTone tone)`: replaces `MessageBar` for new pages; stacks, auto-hides after 4 s,
  stays while hovered/focused.
- `Modal` / `BottomSheet` (sheet on phones, centred dialog on Windows): `Open` + `OpenChanged`, `Title`, `ChildContent`, dims the
  background (staging), Escape / backdrop tap closes, focus stays inside while open.
- Review Focus 2: open a dropdown + a sheet + a toast on `/design`, switch theme and mode → nothing closes or jumps.
- **✅ Done 2026-12-13** (`t_overlays_live` 25/25; Table takes rows as ChildContent + `TableRow` instead of a RowTemplate;
  Modal is not `<dialog>` so toasts stay usable; decisions log).

### Task 12: Close the component branch
- [x] Remove the empty `Components/Pages/Componenets` folder; `uicheck /design` 390 + 1280 light + dark + reduce motion → all
      PASS; screenshots to you; Windows + Android 0 errors; flow doc section; one reviewer; your look; merge.

## Feature 5 · DS-shell (branch `v2/ds-shell`)

### Task 13: New MainLayout ✅ (2026-12-14)
**Files:** Modify `Components/Layout/MainLayout.razor` + `.razor.css`; create `Components/UI/NavBar.razor` (+ css),
`wwwroot/js/ui.js` (overscroll on Windows, back gestures); modify `wwwroot/index.html`.
- Top bar: business **logo + business name top-left**, or the **app's name + icon** when no business name is set (revised
  2026-12-13, design round 3) (from `IAccountSettingsService.GetProfileAsync()`; the logo
  through `ImageCache` like `/settings`), a **bell placeholder** (no behaviour yet: NOTIF is Phase 3.8), the sync status icon.
- Nav per P2-D2 (the pick from Task 3), current page highlighted, **closes / settles after a pick** (FIX-5).
- **No footer.** Page transitions (P2-D9). Elastic overscroll per platform (`03` platform notes). Windows back = mouse back button
  / Alt+← (P2-D8). Haptic on nav taps (phones).
- Old pages still render inside it (they keep Bootstrap until Phase 3). `uicheck` on `/home`, `/market`, `/settings`, `/design`
  at 390 + 1280: no sideways scroll from the shell itself; nav targets ≥ 44 px.
- Windows + Android 0 errors; one reviewer; **your app test** on Windows + phone (every page still opens, nav works, name + logo
  show, dark mode); merge.

## Feature 6 · FIX-1 messages (branch `v2/fix-1-messages`)

### Task 14: Plain words everywhere
**Files:** Create `Services/App/FriendlyMessages.cs`, `claude-notes/app-v2/messages-table.md`; modify every place that builds a
technical message (today **42** lines contain `HTTP {` or "Something went wrong (HTTP …)", and ~19 pages say "server").
Test: `minitests/p2/messagecheck` console project.
- `FriendlyMessages.ForReply(int status, string? code, string? serverError) -> string`: the server's own sentence when it sent one
  (they're already plain, from the readers); otherwise by `code` (`throttled`, `locked_out`, `request_too_big`, `not_found`,
  `server_error`, `app_update_required`, `request_id_reused`, `invalid_request_id`, `bad_request`, `invalid`), then by status;
  never a number, never "HTTP", "server", "cache", "sync", "404" (never-again 1).
- `FriendlyMessages.CouldNotConnect` (the offline sentence) and `ChangesOnAllDevicesOffline` (the AD-2 sentence, moved here from
  `AccountSettingsService` / `FieldService` / `LayoutProfileService`).
- [x] **Step 1:** `messages-table.md`: every code / status → the sentence. **You approve the list** (Q17) before any code.
      ✅ Approved 2026-12-14 as written (commit 5d08434). Count found while making it: 39 `HTTP {` lines, not 42.
- [x] **Step 2:** `messagecheck` first: each table row → its sentence; no sentence contains a banned word (case-insensitive);
      unknown code + 500 → the generic sentence. Run → fails.
- [x] **Step 3:** Write `FriendlyMessages`; replace the 42 lines; `grep -rn "HTTP {" Services Components` → 0 hits.
- [x] **Step 4:** `messagecheck` PASS; Windows + Android 0 errors; one reviewer; merge. **Phase 2 done.**
      ✅ 2026-12-14: 66/66, 0 `HTTP {` left, Windows + Android 0 errors.

---

## What happens after your OK

1. Claude starts **Task 1** on `v2/ds-tools`.
2. **You, any time before Task 3:** Q20: name 2–3 apps (any kind) whose look you like, and any you dislike. Phase 2 pauses at
   Task 3 until then.
3. Still open from DATA-2 (separate): push + Neon migrations 0043 + 0044 + 0045 after a backup, with your OK.
