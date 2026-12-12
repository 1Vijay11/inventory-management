# 03 · Design: skills, motion rules, and "never again" rules

*Written 2026-12-11. Covers DS-17 (the motion / UX principles list) and DS-18 (skills for Claude). Nothing installed yet.*

---

## 1. Skills for Claude (DS-18)

### What a skill is, and one warning
A skill is a folder of instructions (sometimes scripts) that Claude loads when a task matches. Community skills are written by
strangers and run with **your** permissions, so each one gets read before it's installed. None of the ones below are made or checked
by Anthropic, and the search results don't show how good any of them are.

### Already installed
- **`frontend-design`** (Anthropic's own): aesthetic direction, typography, avoiding "templated" looks. Used for every UI step.

### Worth looking at (found 2026-12-11, not vetted yet)
| Skill | What it claims to do | Fit for us |
|---|---|---|
| [design-motion-principles](https://claudemarketplaces.com/skills/kylezantos/design-motion-principles/design-motion-principles) | Build components with intentional motion, or audit existing animations | Good: the audit mode suits a revamp |
| [motion-system](https://claudemarketplaces.com/skills/owl-listener/designer-skills/motion-system) | Motion as a design-system layer (shared durations / easings) instead of random values | Good: exactly the "tokens" idea below |
| [animation-principles](https://claudemarketplaces.com/skills/owl-listener/designer-skills/animation-principles) | The classic animation principles applied to UI | Good: matches your list |
| [LottieFiles motion-design-principles](https://www.claudepluginhub.com/plugins/lottiefiles-motion-design-principles) | Motion rules that work with plain CSS, Lottie, springs | Good: not tied to React |
| [emilkowalski-motion](https://claudemarketplaces.com/skills/nexu-io/open-design/emilkowalski-motion) | Based on a well-known UI motion designer's approach | Worth a read |
| [Icons8 UI skills](https://icons8.com/mcp/skills) | UI polish, typography, icons/assets | Maybe: icons especially |
| [ui-animation](https://claudemarketplaces.com/skills/travisjneuman/.claude/ui-animation) | Timing by use case (toggles instant, 200–300 ms for most) | Maybe |

**Skip:** anything built around React libraries (Framer Motion, React Spring, Magic UI, React Three Fiber). Our app is Blazor, so
our motion is **plain CSS** (transitions, keyframes, the View Transitions API) plus a little JavaScript. Skills that teach React
components would steer Claude the wrong way.

### ⭐ The one that matters most: our own skill
Generic skills don't know this app. What actually stops "AI design" drift is a **project skill** (`.claude/skills/app-design-system/`)
written once the design is decided, holding: our colour tokens and where each one may be used, the spacing scale, font sizes,
shadow levels, corner radius, motion durations + easings, the component rules (buttons, cards, dropdowns, tables, empty states,
skeletons), and the "never again" list below. Every UI step after that follows it. *Suggestion: write it in the DS stage, right
after the design direction is picked.*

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
