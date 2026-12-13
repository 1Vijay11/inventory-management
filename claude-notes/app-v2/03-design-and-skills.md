# 03 · Design: skills, motion rules, and "never again" rules

*Written 2026-12-11. Covers DS-17 (the motion / UX principles list) and DS-18 (skills for Claude). Skills vetted 2026-12-13 (Phase 2 Task 2).*

---

## 1. Skills for Claude (DS-18)

### What a skill is, and one warning
A skill is a folder of instructions (sometimes scripts) that Claude loads when a task matches. Community skills are written by
strangers and run with **your** permissions, so each one gets read before it's installed. None of the ones below are made or checked
by Anthropic, and the search results don't show how good any of them are.

### Already installed
- **`frontend-design`** (Anthropic's own): aesthetic direction, typography, avoiding "templated" looks. Used for every UI step.

### Worth looking at (found 2026-12-11, vetted 2026-12-13)
Claude downloaded each one into a scratch folder and read its files (nothing was run or installed). Verdict: ⭐ = install.

| Skill | What it claims to do | Vetted 2026-12-13: what it really does |
|---|---|---|
| [design-motion-principles](https://github.com/kylezantos/design-motion-principles) | Build components with intentional motion, or audit existing animations | ⭐ **Install.** 18 text files, no scripts. Two modes: *create* (CSS-first recipes, always adds reduced-motion, only animates transform/opacity) and *audit* (finds missing/overdone motion). Picks a "lens" by app type; "SaaS dashboard / productivity" → Emil Kowalski's restraint, which fits us. Has some React examples but is not React-only. Two things to know: audit mode writes a report into `motion-audits/` at the repo root and opens it in the browser (one Bash `start` command), and that report loads Google Fonts. Ask for audits "in the terminal" to skip both. |
| [motion-system](https://github.com/owl-listener/designer-skills) (design-systems/) | Motion as a design-system layer (shared durations / easings) | **Skip, borrow.** One short text file, no scripts. Good token table (6 durations, 5 easings, reduced-motion at `:root`), but installing it brings the whole design-systems plugin (11 skills + 3 commands). Its table goes into our own project skill instead. |
| [animation-principles](https://github.com/owl-listener/designer-skills) (interaction-design/) | Classic animation principles applied to UI | **Skip.** 2 KB of general advice, nothing our §2 list doesn't already say. Installing brings a 23-skill plugin. |
| [LottieFiles motion-design](https://github.com/LottieFiles/motion-design-skill) | Motion rules for CSS, Lottie, springs | **Skip (second choice).** 19 text files, no scripts, not React-only, decent tables. But it recommends "ambient" looping pulses, which clashes with our no-spinner / calm rules and with design-motion-principles, and two motion skills would argue. It also points to LottieFiles' separate online Creator MCP when asked for video/Lottie files. |
| [emilkowalski-motion](https://github.com/nexu-io/open-design/tree/main/skills/emilkowalski-motion) | Based on Emil Kowalski's approach | **Skip.** One 2.6 KB file written for the "Open Design" tool. design-motion-principles already has a fuller Emil Kowalski lens. |
| [Icons8 agent-skills](https://github.com/icons8/agent-skills) | UI polish, typography, icons | **Skip.** 1.7 MB plugin: 10 skills plus a remote Icons8 MCP server that needs a browser sign-in (SVG icons need a paid plan). Its illustration animator downloads npm packages, Chrome for Testing and ffmpeg into your home folder. Far more than we need, and we already chose Lucide icons (P2-D3). |
| [ui-animation](https://github.com/travisjneuman/.claude/tree/main/skills/ui-animation) | Timing by use case | **Skip.** 10 short text files, no scripts, generic. Contradicts design-motion-principles in places (recommends plain `ease-in-out`, a ripple that starts at `scale(0)`) and includes Framer Motion / GSAP code. |

**How to install the ⭐ one (project scope, so it lives in git with the app):** from the repo folder,
`git clone --depth 1 https://github.com/kylezantos/design-motion-principles %TEMP%\dmp` then copy
`%TEMP%\dmp\skills\design-motion-principles` into `.claude\skills\design-motion-principles`. Vetted at commit `4a9ca87` (2026-05-30).
Avoid `npx skills add`: that runs a separate installer we haven't read. (`%TEMP%` is for cmd; in PowerShell write `$env:TEMP`.)
**Installed 2026-12-13** by the user in `C:\Users\bolto\.claude\skills\design-motion-principles` (user scope: every project, not in
this repo's git). Claude checked it's identical to the vetted copy.

**Skip:** anything built around React libraries (Framer Motion, React Spring, Magic UI, React Three Fiber). Our app is Blazor, so
our motion is **plain CSS** (transitions, keyframes, the View Transitions API) plus a little JavaScript. Skills that teach React
components would steer Claude the wrong way.

### ⭐ The one that matters most: our own skill
Generic skills don't know this app. What actually stops "AI design" drift is a **project skill** (`.claude/skills/app-design-system/`)
written once the design is decided, holding: our colour tokens and where each one may be used, the spacing scale, font sizes,
shadow levels, corner radius, motion durations + easings, the component rules (buttons, cards, dropdowns, tables, empty states,
skeletons), and the "never again" list below. Every UI step after that follows it. *Suggestion: write it in the DS stage, right
after the design direction is picked.*
**✅ Written 2026-12-13:** [`.claude/skills/app-design-system/`](../../.claude/skills/app-design-system/SKILL.md)
(`SKILL.md` + `reference/tokens.md`, `components.md`, `never-again.md`).

**⏰ Install reminder (user, 2026-12-11):** nothing gets installed now. **When the UI refactor (DS) starts, Claude reminds the user**
to install these. Before each install Claude reads the skill fully and reports what it does; then the project design skill gets written.

---

## 2. Your motion / UX list, applied to this app (DS-17)

| Principle | What it means in an app | Where it shows up here |
|---|---|---|
| **Exaggeration** | Make a key moment a little bigger than real life so it reads instantly | "Sale completed" check that pops slightly past full size; save success |
| **Origin awareness** | Things grow out of what you tapped and shrink back into it | Dropdowns and the column picker open from their button; a product's edit page expands from its row |
| **Staggering** | A list's items arrive one after another (20–40 ms apart), not all at once | Stat cards and table rows on first load; setup steps |
| **Squash and stretch** | A slight squish on press, a slight stretch on release: feels physical | Button press (scale to ~0.96), the +/− cart buttons |
| **Rubber banding** | Dragging past the end stretches and springs back | Elastic overscroll (DS-12), pull-to-refresh |
| **Doherty threshold** | Answer within ~400 ms or people lose focus; under ~100 ms feels instant | Every tap shows feedback at once; skeletons (DS-8) appear immediately instead of a blank wait |
| **Anticipation** | A tiny wind-up before a big motion tells you something's about to happen | A button dips before a page slides; the cart icon tilts before an item flies into it |
| **Fitts's law** | Big, close targets are faster and easier to hit | FIX-16 (whole dropdown row clickable), big +/− buttons, main actions near the thumb on phones |
| **Slow in, slow out** | Motion speeds up and slows down (easing), never a robot-like constant speed | One shared set of easing curves for the whole app |
| **Hick's law** | More choices = slower decisions | Setup asks one thing per step; few filters visible, the rest behind "Filters"; sensible defaults everywhere |
| **Follow through** | Parts keep moving slightly after the main motion stops | A card settles with a tiny overshoot; the bell swings after it rings (NOTIF-2) |
| **Arcs** | Natural motion follows curves, not straight lines | An item "flying" into the cart moves along a curve |
| **Von Restorff effect** | The one thing that's different gets remembered | Exactly one main button per screen in the accent colour; low stock / out of stock markers stand out; the red bell |
| **Timing** | Duration sets the feel: small things fast, big things slower | Duration tokens: 100 ms (press), 150–200 ms (small UI), 250–300 ms (pages, sheets), 400–600 ms (rare big moments) |
| **Interruptible motion** | You can tap again mid-animation and it reacts at once; nothing locks the screen | No animation blocks input; a closing menu can be reopened mid-close |
| **Secondary action** | A small extra motion supports the main one | While a sale saves, the total counts up; the theme fade (DS-9) while colours change |
| **Solid drawing** | Things look like they have weight and depth | Consistent shadow levels (1–3), a single light direction, consistent corner radius |
| **Staging** *(not on your list, worth adding)* | Direct the eye to one thing at a time | Dim the background behind sheets and popups; one focus per screen |

**Platform notes (Blazor inside MAUI):**
- Page transitions and the theme fade: the **View Transitions API** works in the web views we use (Windows WebView2, Android
  WebView, and recent iOS). Fallback: a plain fade.
- Elastic overscroll: iOS bounces on its own; Android 12+ has its own stretch effect; Windows has none, so it needs a small script.
  Decide per platform rather than forcing one look.
- Swipe back: Android has its own system back gesture; iOS needs edge-swipe handling; Windows uses the mouse back button / Alt+←.
- Haptics (DS-21): MAUI has `HapticFeedback` built in for Android / iOS.

---

## 2b. Letting Claude see and use the app (user asked 2026-12-11)

The app's screens are a web page inside a native window, which helps a lot:

| Option | What Claude gets | Effort | When |
|---|---|---|---|
| ⭐ **Windows: WebView2 remote debugging + Playwright MCP** | Start the Debug app with `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9222`; the Playwright MCP server connects to it (`--cdp-endpoint`). Claude can read the real page, click, type, take screenshots, and check layouts at phone width by resizing the window. | Small: one setting + one MCP server | Set up at the start of the DS stage (useful for bug checks before that too) |
| **Android emulator + Chrome DevTools** | MAUI Debug builds allow web view debugging, so the same remote-debugging approach works through `adb` (plus `adb screencap` for screenshots). | Medium | When checking phone-only bugs (FIX-7, FIX-8) |
| **Computer use** (already available) | Claude sees the whole desktop through screenshots and clicks with the mouse. Slower and less exact than the above, but needs no setup. | None | Quick one-off looks |
| **Appium MCP** | Drives the native app on Windows / Android / iOS like your future Appium suite. | Medium | Near TEST-4 |
| **iOS Simulator** | Only runs on macOS. Once the Mac arrives, the simulator also has a web inspector (Safari). | Needs the Mac | IOS stage |

## 3. "Never again" design rules (from your bad-UI list)

These go into the project design skill so the revamp doesn't repeat them.

1. **Words:** no technical words in messages ("server", "HTTP", "cache", "sync", "404"). Say what happened in plain words and what
   to do next.
2. **Colours:** only the theme tokens, never a raw colour in a page. Every page uses the same tokens the same way.
3. **Targets:** anything tappable is at least 44 × 44 px, and the whole row / card is the target, not a tiny box inside it.
4. **Dropdowns:** the action button (Apply) is always visible; only the options scroll, with a fade at the scroll edge.
5. **Every** input, select, multi-select and dropdown uses the shared styled component. No browser-default controls.
6. **Inline buttons stay inline:** a + next to an input never wraps onto its own line; on narrow screens the input shrinks first.
7. **Phones first:** every screen checked at phone width. Edit lists are 1 column (2 at most) on phones. Tables either fit with no
   sideways scroll (Sale History) or scroll sideways *on purpose* (the inventory table) — never by accident, and an expanded row
   never stretches its card.
8. **Menus close** when you pick something.
9. **Centring:** tab strips and toolbars span the full width of the card they belong to.
10. **No spinners:** every loading screen is a skeleton of the real layout.
11. **No emoji as icons:** use real SVG icons from one icon set.
12. **Decoration earns its place:** every line, icon or badge on a card means something; if it doesn't, it goes.
13. **Charts:** times always in clock order for that market (a market past midnight runs 6 PM → 1 AM, not 12 AM first).
14. **Lists aren't capped at 10:** show everything with infinite scroll, or a clear "show all".
15. **One spacing scale** (multiples of 4: 4, 8, 12, 16, 24, 32, 48) and one type scale; nothing in between.
16. **No footer.**
