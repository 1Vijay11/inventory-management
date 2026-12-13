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
