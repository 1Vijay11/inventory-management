# P3-1: how the sign-in pages work now

Plan: `features/P3-1-auth-pages-plan.md` (approved 2026-12-15, all five picks). Branch `v2/p3-1-auth-pages`.
The sign-in itself (what is sent to the server, in what order, and where each page goes next) is still explained in
`auth/03-auth-flow-explained.md`. **None of that changed.** This doc explains the new look and the few small things around it.

## 1. What changed, in one paragraph

The six pages (Login, Signup, Verify code, Forgot password, Link Google, Accept Terms) used to each copy the same ~15 lines of
wrapper + error box and Bootstrap-era classes from `app.css`. Now they all sit in one new component, `AuthCard`, and use the
Phase 2 pieces: `TextField` (with the eye button), `CodeInput` (the 6 boxes), `Button`, `Card`, and a new round `Checkbox`.
Every page's `@code` keeps the same `AuthService` / `AccountService` calls, the same checks in the same order, the same sentences
and the same navigation. The `login-*` styles are deleted from `app.css` (both copies); `form-*` stays because other pages still
use it until they're rebuilt.

## 2. The new pieces

### `Components/UI/AuthCard.razor` (+ `.css`)
The centred card every sign-in page sits in. From top to bottom:
1. ~~the app's logo~~ **no logo** (you, 2026-12-15: today's PNG isn't the app's real logo and didn't look good there), no business name;
2. the big title (`Title`), and the line under it: `Subtitle` (plain text) or `SubtitleContent` (when it has a bold email in it);
3. **the error line**: `Error="@_error"`. A red line with an icon that slides in. Its box (`role="alert"`) is always in the page,
   even when empty, so a screen reader notices and reads the sentence the moment it appears;
4. the page's own boxes and buttons (`ChildContent`);
5. the small link line at the bottom (`Footer`): "Don't have an account? Create one".

Phone: full width minus 16 px each side. Windows: 400 px wide, centred. The top is padded for the iPhone camera
(`env(safe-area-inset-top)`). The card fades up once when the page opens (none with reduce motion).
Its CSS also holds a few helper classes the pages share (`auth-end`, `auth-links`, `auth-note`, `auth-ok`, `auth-or`), so the six
pages don't each need their own CSS file. Every link in the card is 44 px tall (the tap rule).

**The title's focus (B-32).** After each page change, Blazor moves the focus to the page's `h1` (`Routes.razor`,
`FocusOnNavigate`), so a screen reader reads the new page's title. That stays. The browser drew a black box round the focused
title, so the card's CSS removes the outline on the title only.

### `Components/UI/Checkbox.razor` (+ `.css`)
One tick with its words, for "I agree…" and "I'm 18 or older". A real `<input type="checkbox">` sits inside the `<label>`, so a
tap anywhere on the row ticks it, Space ticks it, and screen readers say "checkbox". The input is invisible; the round tick
drawn next to it (copied from `MultiSelect`) shows its state. **Never square** (the design rules). The words are plain text:
the Terms / Privacy links moved to their own row above the ticks, so a tap on a link can't tick the box and each link is
big enough to tap. (Before, the links sat inside the tick's sentence and needed `preventDefault` to not tick it.)

### `Services/offline/PasswordRules.cs` (DS-14)
The five rules a NEW password must meet, as plain methods: 12+ characters, a capital, a lowercase letter, a number, a special
character. Copied from the server (`inventory/password_rules.py` + the minimum length 12 in `settings.py`), same order and words.
`PasswordRules.LiveRules` is the list a `TextField` shows; each line turns green as it's met.
- The ticks are **only help while typing**. Nothing is refused because of them: the server still checks every new password
  (and also checks what the app can't, like "too like your username"), and its sentence is what the card shows.
- One detail: "is it a number?" uses `CharUnicodeInfo.GetDigitValue`, because the server (Python's `isdigit`) also counts digits
  like "²" as numbers and C#'s `char.IsDigit` doesn't. With this the app and the server agree (checked).

**One eye, not two.** Windows' web view (Edge) adds its own "show password" eye inside every password box, so for a moment
there were two. `TextField.razor.css` hides Edge's (`::-ms-reveal`, plus its "x" `::-ms-clear`); ours works on every platform.

## 3. The three small changes around the boxes (plan §2)

1. **Boxes use `@bind-Value`** (the components do it) instead of `value="@x" @oninput`. Why: in the app every key goes to C#
   and back, and with the old way a fast typist loses letters (found in Phase 2 Task 9). The same text ends up in the same field.
2. **Where a message shows (Q-A2).** The app's own small checks (empty box, too long, bad username, passwords don't match) now
   show **under that box**, the box gives one small shake and gets the focus. Typing in the box takes the message away
   (`@bind-Value:after="ClearXError"`). The **server's** answers (wrong password, wrong code, too many tries) still go in the
   card's error line at the top. The tick messages ("Please accept the Terms…", "18 or older") also stay in the card's line
   (a tick isn't a box). Same sentences as before, only the place changed.
3. **Verify: the code is sent by itself (Q-A1).** `OnCodeTyped` runs every time the boxes change; when there are 6 digits
   (typed, pasted, or the phone's auto-fill) it calls the same `HandleVerify` as the button. Enter and the Verify button still
   work. `_busy` stops a second send while the first is on its way. Forgot password doesn't auto-send: its code goes together
   with the new password, so "Reset password" sends both.

Plus: Enter now signs in on Login too (it already did on Verify and Link Google).

## 4. Page by page

| Page | Pieces | Notes |
|---|---|---|
| Login | 2 `TextField` (username / password + eye), `Button` Primary "Sign in", `Button` Secondary "Continue with Google" | "Forgot password?" under the box at the right; the "New here?" sentence + its own Terms / Privacy row; the two arrival messages (account deleted / signed out) still show in the error line. `autocomplete` lets password managers fill it |
| Signup | 4 `TextField` (password with the 5 ticks, confirm with "Both passwords match"), Terms / Privacy row, 2 `Checkbox` | Button text "Create account" (was "Create Account") |
| Verify code | `CodeInput`, `Button` Primary "Verify", `Button` Secondary "Resend code (42s)" | "We emailed a code to …" (no "6-digit", Q-A3; the boxes show the length). Wrong code: card message, boxes empty. A green "new code is on its way" line after Resend |
| Forgot password | step 1 `TextField` Email; step 2 `CodeInput` + 2 `TextField` (ticks on the new one); step 3 "Go to sign in" | the same "If … has an account" wording, now "…a code." |
| Link Google | `TextField` password + eye, `Button` Primary | expired state = the card with "Back to sign in" |
| Accept Terms | `Card` "What's changed", Terms / Privacy row, `TextField` username (One last step only), 2 `Checkbox` | footer: "Download your data or delete your account, or sign out" |

Exactly one coral (Primary) button on every screen. The "© 2026 … Vividly Hooked" line under Login / Signup is gone (Q-A4).

## 5. How it was checked

- `minitests/p3-1/passwordrulecheck` (C#, `dotnet run`): failed first (no class), then **44/44**: 20 sample passwords give the
  same yes / no as the server (`server_answers.py` prints the server's answers), every tick green = `AllMet`, the 5 ticks' words.
- `minitests/p2/uicheck/t_auth_live.mjs design` (app signed in): **19/19**, the tick and the card on `/design`.
- `t_auth_live.mjs pages <django log>` (local dev server, test data): **42/42 twice**. It signs the app out (stops if changes are
  waiting), checks Login (one coral button, 44 px taps, no sideways scroll, eye, legal panel keeps what was typed, a wrong password
  shows the server's sentence), the two "expired" states, signs up a throwaway account `p31_…` (box messages, ticks, live rules,
  "Both passwords match"), verifies it with the real code read from the server's console log (a wrong code first, then a paste),
  signs out, resets the password (Forgot, all three steps), and signs in with the new one (username in capitals). Ends signed in
  as the test account.
- `t_fields_live.mjs` 20/20 (the `/design` password box now uses the real rules, so the check types a 5-rule password).
- Screenshots at 390 and 1280 px, light and dark, looked at by Claude.
- Windows + Android build, 0 errors.
- **Not checked by Claude (your app test, plan Step 7):** Accept Terms (needs new terms on the server), Google sign-in + Link
  Google on Android, the phone's code auto-fill, a real email.
