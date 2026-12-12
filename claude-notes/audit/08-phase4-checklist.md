# Phase 4 checklist: the tests only you can do

*Written 2026-12-02 (F12 Step 4). Everything the scripts could test is done (`03-findings-log.md` §1b). What's left needs a real
app window, a real phone, real Google screens, or your admin password. Do it in one sitting (~60–90 min) or in pieces, in any order.*

**How to use it:** tick each box, and for anything that does NOT match "you should see", write what you saw next to it (a
screenshot or the app log helps). Then tell Claude the numbers that failed: each one gets its own small plan, like every stage.

**Before you start:**
- Start the dev server: `python manage.py runserver` in `Inventory_management_django_backend/` (the dev DB is already on migration 0041).
- Rebuild the app (close it first, or the build can't replace the .exe).
- For Part C: two throwaway Google accounts added as **test users** on the Google consent screen (Q17). Never your real one.
- Android parts: the phone/emulator on the same network as the dev server (or the tunnel).

---

## Part A — Admin (2 minutes, closes finding A-11)

- [ ] **A1.** Django admin → Users → **Add user**: e.g. `admin-jayden`, a long password (password manager). Tick **Staff status**
  and **Superuser status**. Save. *Never sign in to the app with this account.*
- [ ] **A2.** Sign out of admin, sign in as `admin-jayden`. Open Users → `Jayden` → untick **Staff status** and **Superuser
  status** → Save.
- [ ] **A3.** Tell Claude: it re-checks "app tokens held by superusers / staff" = 0.
  *Why:* the admin account can see and change everyone's data. If it's also the account you use every day in the app, a stolen
  phone token is also an admin login.

## Part B — App tests still open from Stages 3–11

Each was built and tested by scripts; these check the app side.

| # | Stage | Do this | You should see | ✓ |
|---|---|---|---|---|
| B1 | F11 | Settings → **Download my data** → open `account.json` | `terms_history` with one entry, `"how": "before_history"` | ☐ |
| B2 | F10d | Home + Edit Product with photos; open a pattern file; sign out and in | photos load, the pattern opens, sign-in works as normal | ☐ |
| B3 | F10e | A **Debug** run with Logazmic open | log lines still show in Logazmic | ☐ |
| B4 | F9c | Sign up with a NEW email | "Verify your email" page → code from the email (it's in the subject) → Home | ☐ |
| B5 | F9c | Sign up again, type `000000` five times | back to sign in | ☐ |
| B6 | F9c | Sign up, close the app, reopen, sign in | "Verify your email" → right code → Home | ☐ |
| B7 | F9c / F8d | Sign up with YOUR existing email | the same code page, no code arrives; your inbox gets "Someone tried to sign up…" (once a day) | ☐ |
| B8 | F9c | A normal sign-in | "Enter your code" (not "Verify your email") | ☐ |
| B9 | F8a | Signup with the username `bad name!` | refused with the username rule sentence, before anything is sent | ☐ |
| B10 | F8c | Sign in with your **email** + password | code → in | ☐ |
| B11 | F8c | Sign in with `jayden` (lowercase) | code → in | ☐ |
| B12 | F8c | Account & security page | "You can sign in with Jayden or your email." | ☐ |
| B13 | F8f | Continue with Google with a Google account NOT used with the app before | "One last step" has a Username box with a suggestion → change it → Home shows your name; sign out + Google again → same name | ☐ |
| B14 | F7b | Sign in with your password, type a WRONG code 3 times | a "Someone tried to sign in" email; the right code still works afterwards | ☐ |
| B15 | F7 | Forgot password → reset → sign in | works | ☐ |
| B16 | F7c | Sign out → Continue with Google (an account that already exists) | a "New sign-in to your account" email naming your device | ☐ |
| B17 | F6c | Settings → Connect Google → right password → pick a Google account | "Google is connected" + a notice email | ☐ |
| B18 | F6c | Disconnect, then Connect with a WRONG password | you go through Google, then "That password isn't right." (still signed in) | ☐ |
| B19 | F6c | Continue with Google whose email belongs to your password account (not linked) | the "enter its password" page works | ☐ |
| B20 | F3d | Stop Django (or go offline) → start a market → record a sale → wait ~10 min → start Django | after sync, the market shows the start time and the sale at the times you did them, not the sync time | ☐ |
| B21 | F3b | Product with stock 1 → sell 3 | "Sale completed — $X. Stock for <name> was lower than the amount sold — check your count."; Home shows 0 | ☐ |
| B22 | F3a-2 | Edit Product, change only the name, save | the stock on Home doesn't jump back | ☐ |

## Part C — Real Google (the two throwaway test accounts)

| # | Test | Do this | You should see | ✓ |
|---|---|---|---|---|
| C1 | cancel | Continue with Google → close / cancel Google's screen (Windows + Android) | back on Login with a calm message, nothing stuck, you can try again | ☐ |
| C2 | revoke | Sign in with test account 1 → in your Google account settings remove the app's access → sign out of the app → Continue with Google again | Google asks again, then you're in (we keep no Google access, so nothing breaks) | ☐ |
| C3 | linking + the old A-1 attack | (1) Signed in to an app account with a password: Settings → Connect Google → pick **test account 2** → right password. Sign out, Continue with Google as **test account 2**. (2) Sign out, and open an old-style Google start link with `link_ticket=…` added (ask Claude for the exact address) | (1) you land in the app account you linked it to yourself (with its password). (2) the link is an ordinary Google sign-in: the `link_ticket` is ignored (F6a), so nobody's Google can be linked to someone else's account | ☐ |
| C4 | T-GOOG-10 | With the app open and NOT signing in, open `vividlyhooked://auth/callback?code=abc&state=xyz` (Windows: Win+R and paste it; Android: `adb shell am start -a android.intent.action.VIEW -d "vividlyhooked://auth/callback?code=abc&state=xyz"`) | nothing happens: no sign-in, no crash, no error page (the app only accepts a callback for a trip it started) | ☐ |

**Not needed (by design):** T-GOOG-2 (a real Google token made for another app) and T-GOOG-3 (an old Google token replayed).
The server never accepts a Google ID token from outside: it fetches it itself, straight from Google, with the one-time code and
its own secret (`google_exchange`), and checks it's for our client id. There is no place to hand it a foreign or old token. The
forged-token tests (T-GOOG-1) already ran against Google's real keys.

## Part D — App behaviour (T-CLI)

| # | Do this | You should see | ✓ |
|---|---|---|---|
| D1 | T-CLI-1: airplane mode in the middle of Complete Sale, and in the middle of a photo upload | the sale is saved on the phone (outbox count goes up); after airplane mode is off it syncs; the photo uploads on its own; nothing duplicated | ☐ |
| D2 | T-CLI-2: Django stopped, open the app | Home loads from the cache; "offline" behaviour, no crash, no endless spinner | ☐ |
| D3 | T-CLI-3: signed in on Windows + Android; on Windows, Devices → sign out the Android device | the Android app goes to Login at its next request, no crash | ☐ |
| D4 | T-CLI-4: sign out, sign in as a **different** account on the same device | none of the first account's products / sales show. ⚠️ Known: the running market + filters + settings carry over (**KI-1** in `known-issues.md`, not fixed yet) | ☐ |
| D5 | T-CLI-5: leave the app in the background for hours (or kill it from the task switcher), reopen | opens normally, still signed in, queued changes still there | ☐ |
| D6 | T-CLI-6: Android: deny the photo permission, then try to add a photo; then allow it in settings | a clear message, no crash; after allowing, it works | ☐ |
| D7 | T-CLI-7: app open on Home; on the server raise `TERMS_VERSION` (settings) and restart Django; tap around | the Accept Terms page appears ("What's changed"); accept → back to normal; queued changes send afterwards. **Put `TERMS_VERSION` back afterwards** (or every account accepts again) | ☐ |
| D8 | T-CLI-8: signed in on Windows + Android with the throwaway account; delete the account on Windows | Android signs out at its next request and that account's data is wiped from the phone | ☐ |

---

## Results

*Write here (or tell Claude): the date, which numbers you did, and what didn't match.*
