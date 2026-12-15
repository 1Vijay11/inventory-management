# P3-1 · Auth pages: plan (approved 2026-12-15, all picks; Steps 1–6 built)

*Written 2026-12-14, approved 2026-12-15. Branch `v2/p3-1-auth-pages`. How it turned out: `flows/P3-1-auth-pages-explained.md`.*

**Change while building:** the Terms / Privacy links got their own row instead of sitting inside the tick's words (every link must be
44 px tall), so `Checkbox` holds plain text and never has links inside it.

Master plan step 3.1: Login, Signup, Verify, Forgot, Link Google, Accept Terms get the Phase 2 look, plus
**DS-14** (live password rules), **DS-15** (eye button) and **FIX-2** (6 code boxes).

## 1. What you asked for (from the wishlist, the answers and the master plan)

| Id | What you wrote | Where it lands |
|---|---|---|
| DS-14 | Each password rule turns green as you type | Signup password, Forgot "new password" (TextField `LiveRules`) |
| DS-15 | Eye button to show / hide (not "last letter shows"); Android's own setting still works | Every password box (TextField `Type="Password"` already has it) |
| FIX-2 | The code box shouldn't give away "6 digits"; decided (P1): no fake length, six boxes with paste / auto-fill | Verify + Forgot step 2 (`CodeInput`) |
| FIX-1 / FIX-3 | Plain words, never "HTTP 404" | Already done in Phase 2: every sentence on these pages comes from `AuthService` → `FriendlyMessages`. Nothing to change, only checked |
| FIX-4 | Sign-in ignores username capitals | Already built (F8c). Nothing to change |
| AD-7 | Bootstrap goes page by page | These 6 pages stop using Bootstrap / `app.css` classes |

## 2. Rule for this step: the sign-in logic does not change

Every page keeps its `@code` logic as it is: the same `AuthService` / `AccountService` calls, the same checks in the same
order, the same sentences, the same navigation, logging, resend countdown, expired states and Legal panel.
**What changes is only the markup and the CSS**, plus three small things that are about the boxes, not about signing in:

1. Boxes move from `value="@x" @oninput` to the components' `@bind-Value`. Why: the design rules say the plain way loses letters
   when you type fast (bug found in Task 9). Same values end up in the same fields.
2. The code is now typed into `CodeInput`, which only lets 0–6 digits in. `FieldLimits.CheckCode` still runs before sending.
3. A new `PasswordRules` class (only used for the green ticks, see Step 2). The server still decides; nothing is refused by the
   ticks, and the existing `CheckPasswordLength` check stays.

Not touched: `AuthService`, `AccountService`, `SessionEvents`, `FieldLimits`, the route guard, `MainLayout`, the server.

## 3. What each page keeps today (checklist for the tests)

- **Login** (`/login`): username-or-email box (email length, no auto-capitals), password, "Forgot password?" link, Sign in,
  "or" + Continue with Google (+ the "New here? Terms / Privacy / 18+" line that opens the Legal panel), "Create one" link,
  the two arrival messages (account deleted on another device / signed out), code → `/verify-code`, Google match → `/link-google`,
  Google cancel shows nothing, double tap blocked while busy.
- **Signup** (`/signup`): username (+ its rules hint), email, password, confirm, terms tick (links open the panel, a tap on a link
  doesn't tick it), 18+ tick, the checks in today's order and sentences, → `/verify-code`, "Sign in" link.
- **Verify** (`/verify-code`): two wordings (verify email / sign-in code), the email hint, expired state with "Back to sign in",
  Enter submits, box cleared after a wrong code, "new code" message, Resend with countdown from the server's wait,
  "expires after 10 minutes", "Use a different account".
- **Forgot** (`/forgot-password`): step 1 email → step 2 code + new password ×2 + resend (60 s), same "if the email has an account"
  wording, step 3 done → "Go to sign in", wrong code clears the code box, "Back to sign in".
- **Link Google** (`/link-google`): expired state, the email hint, password, Enter submits, wrong password clears the box,
  "Not your account?".
- **Accept Terms** (`/accept-terms`): "One last step" (username box prefilled from the email) vs "We've updated our terms"
  (+ "What's changed" box), links to both documents, both ticks, Accept and continue, "Download your data or delete your account",
  sign out.

## 4. Which Phase 2 pieces each page uses

| Page | Uses |
|---|---|
| All 6 | **new `AuthCard`** (Step 1), `Button` (one Primary per screen), `Icon` (error line), `ToastHost` not needed |
| Login | `TextField` (Text, Password + eye), `Button` Primary "Sign in", `Button` Secondary "Continue with Google" |
| Signup | `TextField` ×4 (Password with `LiveRules`; Confirm with one "Both passwords match" rule), **new `Checkbox`** ×2 |
| Verify | `CodeInput`, `Button` Primary "Verify", `Button` Secondary "Resend code (42s)" |
| Forgot | `TextField` Email; `CodeInput`; `TextField` Password ×2 (`LiveRules` on the first) |
| Link Google | `TextField` Password + eye, `Button` Primary |
| Accept Terms | `Card` for "What's changed", `TextField` username, **new `Checkbox`** ×2, `Button` Primary |

Two new small components, because nothing in Phase 2 covers them:

- **`AuthCard`** (`Components/UI/AuthCard.razor` + `.css`): the centred card all 6 pages share: logo, big title, a line under it,
  the error line (icon + sentence, red, slides in), the page's own content, and the small link line at the bottom. Why: today
  the same ~15 lines of wrapper + error box are copied into every page. One copy is simpler to read and to restyle.
  Phone: full width with 16 px sides; Windows: 400 px wide, centred. Safe area padded at the top.
- **`Checkbox`** (`Components/UI/Checkbox.razor` + `.css`): one tick with its text, for the terms and 18+ ticks. Copies the
  **round tick** from `MultiSelect` (the design rules say "never square checkboxes"), whole row is the 44 px target, the text can hold
  links (a tap on a link opens the panel and doesn't tick it, like today).

## 5. Steps (one commit each, each with its mini test)

**Step 1 · `AuthCard` + `Checkbox`** (shown on `/design` first, like every Phase 2 component).
Test: new `t_auth_live.mjs` part 1: card centred at 390 + 1280, error line appears / goes, tick toggles by tapping the row,
a tap on a link inside doesn't tick it, 44 px targets, light + dark.

**Step 2 · `PasswordRules`** (`Services/offline/PasswordRules.cs`): the 5 rules as plain methods (12+ characters, a capital, a
lowercase letter, a number, a special character), copied from the server's `inventory/password_rules.py` and the min length 12
in `settings.py` (I'll read exactly what the server counts as "special" and copy it). The list of (text, check) pairs for `LiveRules`.
Test: new C# `passwordrulecheck` (like `messagecheck`): fails first (no class), then the same ~20 sample passwords give the same
yes / no as the server's validator.

**Step 3 · Login + Link Google** (the two "sign in with a password" pages).
**Step 4 · Signup + Accept Terms** (the two "agree" pages; live rules on Signup).
**Step 5 · Verify + Forgot** (the two code pages; `CodeInput`; live rules on Forgot's new password).
Each of Steps 3–5 test: `t_auth_live.mjs` gains that page's part (every item in §3 that can be reached signed out: boxes, eye,
ticks, live rules, links, the Legal panel, empty-box and size messages, expired states, Enter, busy button) + `uicheck` on the page at
390 + 1280, light, dark, reduce motion. Windows + Android build, 0 errors.

**Step 6 · Clean-up + notes.** Delete the `login-*` / `form-*` rules from `app.css` only where nothing else still uses them
(checked with a search). Flow doc `flows/P3-1-auth-pages-explained.md`, `project-status.md`, `decisions-log.md`, bug log.
No new data, so no Privacy Policy change.

**Step 7 · Your app test** (needs the real server + email): sign in with a code (type it, paste it, phone auto-fill), wrong code,
resend; sign up a new account; forgot password end to end; Google sign-in + Link Google on Android; Accept Terms both versions
(I bump `TERMS_VERSION` on the dev DB for that, test data only). Then one reviewer on the branch diff, fixes, merge.

## 6. Questions (my pick first; say "all picks" if fine)

- **Q-A1 · Auto-send the code** when the 6th digit is typed or pasted? **Pick: yes** (Verify only; Forgot still needs the new
  password first). Enter and the Verify button still work. Tiny change to *when* `HandleVerify` runs, not what it does.
- **Q-A2 · Where small mistakes show.** **Pick:** the app's own checks (empty box, too long, passwords don't match, bad
  username) show **under that box** with one shake; the server's answers (wrong password, wrong code...) stay in the error line at
  the top of the card. Same sentences either way.
- **Q-A3 · The "6-digit" words.** Six boxes show the length anyway, so **pick:** keep "We emailed a code to …" without "6-digit"
  (FIX-2 spirit), nothing else changes.
- **Q-A4 · The "© 2026 JaydenBolton · Vividly Hooked" line** under Login / Signup. The design says no footer. **Pick:** drop it
  (the legal links are already on the page).
- **Q-A5 · Logo on the card.** **Pick:** today's PNG above the title (the SVG comes later), no business name (nobody is signed in).
