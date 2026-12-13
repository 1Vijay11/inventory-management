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
  - **Status colours never change** (green / amber / red mean the same whatever the brand), and a broken saved colour
    ("blue", "") quietly gives coral.
  - **8 one-tap brand colours** (Claude's suggestion, waiting for your OK): coral, rose `#E88FAF`, lavender `#B9A5E8`, sky
    `#7FB2E5`, teal `#5DB8AE`, sage `#8DBF8F`, butter `#E8C25F`, clay `#C27A5A`.
- **`themecheck`** (`minitests/p2/themecheck`, `dotnet run`): 75 checks. The contrast formula (black on white = 21), reading hex
  (`#ABC`, capitals, "blue" refused), coral = the mockup table, and 23 brand colours (the swatches, pure yellow / blue / red /
  green, near-white, near-black, grey, broken values) × light and dark: 31 keys, every text pair ≥ 4.5:1, status colours
  unchanged, same answer twice. `dotnet run -- --preview shots/brands.html` draws each swatch as a tiny Home screen.
