# Auth flow, explained in plain English

*For the user to read, question and rewrite in his own words. Updated after each auth step.*
*Covers: **A1 (clean-up), A3 (tokens, logout, devices, 401), A4 (activate by email), A5 (sign-in code), A7 (Google), A8 (connect / link Google) and A9 (Account & Security page)**. A10 onward gets added as it's built.*

---

## 1. The cast (who does what)

| Piece | Where | Its one job |
|---|---|---|
| `.env` | Django folder (not in git) | Holds secrets: `DJANGO_SECRET_KEY`, `DEBUG`, `ALLOWED_HOSTS`. |
| `settings.py` | Django | Reads `.env`. Says "tokens come from knox, they last 30 days since last use". |
| **knox `AuthToken` table** | Django database | One row per signed-in device. Stores a **hash** of the token, who owns it, when it was made, and when it expires. |
| **`DeviceSession` table** | `inventory/models.py` | One row per knox token, holding the device name + platform. Deleted automatically when its token is deleted. |
| `create_device_token()` | `inventory/api_views.py` | The one place a sign-in turns into a token: tidy expired tokens → enforce 10 devices → make token → save device row. |
| `api_login`, `api_signup` | `api_views.py` | Check the details, then call `create_device_token()`. |
| `api_logout`, `api_logout_all` | `api_views.py` | Delete this device's token / all of the user's tokens. |
| `device_session_list`, `device_session_delete` | `api_views.py` | List my devices / sign one out. |
| `SecureTokenStore` | MAUI `Auth/` | Keeps the phone's token in `SecureStorage` (Android Keystore). |
| `AuthHeaderHandler` | MAUI `Http/` | Every API call passes through here. Adds `Authorization: Token ...`. Notices a **401** and reacts. |
| `SessionEvents` | MAUI `Auth/` | A tiny noticeboard: "the server rejected our token". |
| `AuthService` | MAUI `Services/Account/` | Login, signup, logout. The only place a token gets saved (`ReadAuthResponse`). |
| `MainLayout` | MAUI | Listens to `SessionEvents`, opens `/login`. |
| `Login.razor` | MAUI | Shows "You were signed out…" if that's why you're here. |

---

## 2. What a token actually is

A token is a long random password that **the app** uses instead of your real password on every request.
- The server makes it at sign-in and sends it **once**. The app keeps it in `SecureStorage`.
- The server only stores a **hash** of it (a one-way scramble). On each request, knox scrambles what the app sent and looks
  for a matching row. If the database ever leaked, the hashes couldn't be used to sign in.
- Each phone gets **its own** token. That's why you can sign out one phone and leave the others alone.

---

## 3. Flow: signing in

```
Login.razor ──► AuthService.LoginAsync
                 POST /api/login/  { username, password, device_name, platform }
                                   │
                         api_login (Django)
                         1. authenticate(username, password)  ── wrong? → 401 "Invalid credentials"
                         2. create_device_token(request, user)
                              a. delete this user's EXPIRED tokens
                              b. 10 or more tokens? delete the OLDEST until there's room
                              c. AuthToken.objects.create → (row with hash, raw token)
                              d. DeviceSession row: device name + platform, linked to that token
                         3. reply { token: <raw>, expiry, user_id, username }
                                   │
AuthService.ReadAuthResponse ◄─────┘
  1. _session.SetUser(user_id)      ← switch to THIS user's cache file FIRST (so the sync engine
                                       can't send someone else's queued changes with the new token)
  2. SecureTokenStore.SaveTokenAsync(token)
  3. AppState.RefreshAuthAsync()    ← UI now knows we're signed in
```
Signup is the same, except step 1 creates the user. (A4 changes signup so it no longer gives a token until the account is activated.)

---

## 4. Flow: every normal request

```
any service ──► HttpClient ──► AuthHeaderHandler
                                1. read token from SecureStorage
                                2. add header  Authorization: Token <token>
                                   (F10d: ONLY if the address is our server: same scheme + host +
                                    port as ApiConfig.BaseUrl. Anywhere else: no token, a Warn log
                                    line, and a 401 from there doesn't sign us out)
                                3. send
                                        │
                         knox TokenAuthentication (Django)
                         - hash the token, find the row          ── none / expired → 401
                         - AUTO_REFRESH: push expiry to now + 30 days
                           (at most once a minute, so it doesn't write on every call)
                         - request.user = the owner, request.auth = the token row
                         - the view runs, filtered by request.user as always
```
**Why "30 days since last use":** every request moves the expiry forward, so an app used at least once a month never signs
you out. Only a phone left untouched for 30 days in a row has to sign in again.

---

## 5. Flow: pressing Log out

```
MainLayout.HandleLogout
  - unsent changes? confirm box ("they stay on this device…")
  - AuthService.LogoutAsync
      1. TellServerWeLoggedOutAsync → POST /api/logout/   (5-second limit, failures ignored)
            api_logout: request.auth.delete()   → token gone → its DeviceSession row goes too (CASCADE)
      2. clear the token from SecureStorage
      3. outbox empty? delete this user's cache + photos. Not empty? KEEP them for next time.
      4. _session.Clear(), RefreshAuth → /login
```
**Order matters:** the server call happens *before* the token is cleared, because `AuthHeaderHandler` needs the token to
put on that request. **Offline:** step 1 fails quietly, and the rest still happens. The server-side token just expires on its own
after 30 days (or `logout-all` kills it).

---

## 6. Flow: the server rejects the token (401)

When does this happen? Someone used **log out everywhere**, the device was **revoked** from the device list, it was pushed out by
the **10-device limit**, or it sat unused for **30 days**.

```
any API call → 401
  AuthHeaderHandler
    - did we SEND a token?            no  → ignore (normal when signed out)
    - was this the logout call?       yes → ignore (we're leaving anyway)
    - is the saved token still the one that was rejected?  no → someone already handled it, stop
    - clear the token (ONLY the token)
    - SessionEvents.RaiseSessionExpired()  → ShowExpiredMessage = true
         │
  MainLayout.OnSessionExpired (hops to the UI thread) → Nav to /login
         │
  Login.razor.OnInitialized: ShowExpiredMessage? → red "You were signed out…" → set back to false
```
**This is NOT a logout.** `LogoutAsync` isn't called, so:
- the user id in `UserSession` stays → the same cache file stays,
- the outbox keeps every unsent change. `SyncEngine` already treats a 401 as "keep it Pending, try later".
- Sign back in as **the same user** → `SetUser(same id)` → same file → the outbox sends.
- Sign in as **someone else** → different id → their own file. The first user's changes wait untouched.

**Why `SessionEvents` is its own class:** `AppStateService` needs the `HttpClient`, the `HttpClient` needs `AuthHeaderHandler`. If
the handler needed `AppStateService`, each would need the other to exist first. The noticeboard needs nothing, so it breaks the circle.

---

### G26 (2026-11-28): the special 401 "account_deleted"
```
Phone: Account → Delete account
    account_delete: for each of the user's knox tokens → save DeletedAccountToken(token_key) → delete user (tokens go too)
PC, later: any API call with its old token
    TokenAuthWithDeletedCheck: knox says "invalid" → token_key in DeletedAccountToken? → 401 {"status": "account_deleted"}
    AuthHeaderHandler: body has "account_deleted" → clear token → SessionEvents.RaiseAccountDeleted() (flag + SessionExpired)
    MainLayout.OnSessionExpired: flag set → AuthService.ForgetDeletedAccountAsync() (cache file, photos, pending files, log) → /login
    Login: "This account was deleted on another device, so its data was removed from this one." → flags reset
```
Any other 401 still works exactly as above (token cleared, cache + outbox kept). The notes are swept after 31 days: after that the PC's
token would have expired anyway (30 days unused), and it gets the normal 401.

## 7. Flow: devices list and signing one out

```
GET /api/sessions/
  DeviceSession rows of request.user whose token hasn't expired, newest first
  each: id, device_name, platform, signed_in_at, expires_at, is_this_device
        (is_this_device = this row's token is the one used for THIS request)

DELETE /api/sessions/<id>/
  get_object_or_404(DeviceSession, id=id, user=request.user)  ← only YOUR devices; others → 404
  session.token.delete()  → token gone, row gone (CASCADE)
  → that phone's next request gets 401 → section 6
```
**10-device limit:** checked in `create_device_token` at every sign-in. The oldest token is deleted, so that device sees a 401 next time.

---

## 8. Clean-up done in A1 (and why)

| Change | Why |
|---|---|
| Password `print` removed from `api_login` | Server logs are kept and readable; passwords must never be in them. |
| `SECRET_KEY` from `.env`, new key | The old one is in git history = public. It signs Django's internal data. |
| `DEBUG` off unless `.env` says on | A forgotten setting can't show strangers Django's detailed error pages. |
| `ALLOWED_HOSTS` from `.env` | `"*"` answered requests for any address. |
| Android `allowBackup="false"` | Cloud backup could copy the token + cache to another phone. |
| http config only in Debug (`MainApplication.cs`) | Release builds can only use https; nobody on the same Wi-Fi can read the token. |

### Dev safety (audit fix F1, 2026-11-30)
The dev server can be reached from the internet through the ngrok tunnel, so "it's only my PC" isn't true. What happens on a crash now:
1. **`DEBUG=False` in `.env`** (the normal setting): a crash shows a plain "Server Error (500)" page. No code, no values.
2. **If you turn `DEBUG=True` on to debug something:** Django shows its detailed error page, with the value of every variable in
   every function that ran. Functions that hold a secret (password, code, challenge, ticket, token, PKCE verifier) are marked with
   `@sensitive_variables("password", ...)` just above their `def` in `api_views.py`. On the error page their values show as `********`.
   Functions they call (e.g. Django's `create_user(password=...)`) are hidden too, because Django looks back up the chain of callers.
3. **Why there's an extra file:** Django's own hiding only works when DEBUG is **off**. `inventory/error_page_filter.py` is the same
   filter, always switched on (`DEFAULT_EXCEPTION_REPORTER_FILTER` in settings). **When you add a new function that holds a secret,
   add the marker**, or its value will show on the error page.
4. **`/media/` is off** unless `.env` has `SERVE_MEDIA_LOCALLY=True`. It hands any uploaded file to anyone with the address; the app
   uses `/api/files/...` instead (owner checked).
5. **The old DRF token app is gone** (`rest_framework.authtoken`): knox has been the only token since A3, and its table held 4 old
   plain-text tokens. Removed with `manage.py migrate authtoken zero`, then taken out of `INSTALLED_APPS`.
6. **Admin vs everyday account (user):** sign in to the app with an account that is NOT a superuser, so a stolen phone token can't be an
   admin's.

---

## 9. Gotchas met along the way
- **`KNOX_TOKEN_MODEL = 'knox.AuthToken'`** must be in `settings.py` once any model points at knox's token table, or
  `makemigrations` crashes (`'Settings' object has no attribute 'KNOX_TOKEN_MODEL'`).
- **Razor `@inject` name = type name** confused the compiler (`SessionEvents SessionEvents`). Inject it under a different name:
  `@inject SessionEvents Sessions`.
- **Never put `@idempotent` on auth views.** It saves the reply in `ProcessedRequest`, which would mean saving tokens.
- `request.auth` is `None` for browser-session requests (the old web pages), so `api_logout` checks it first.

---

## 10. Flow: signing up and verifying the email with a code (A4, rewritten in Stage 9)

> **Stage 9 (2026-12-02):** the activation LINK is replaced by a 6-digit CODE on the code page the app already has (section 11).
> Status: **all of Stage 9 done (F9a, F8d, F9b server; F9c app), 2026-12-02.** The app's Check Email page and
> "Resend activation" are deleted; Signup and Login both end on the Verify Code page.

**Pieces:** `UserSecurity` (one row per user: `activated`, `email_key`, terms version, 18+), `EmailCode` (the same table as
sign-in codes, `purpose="verify_email"`), helpers `start_login_code`, `find_open_login_code`, `send_login_code_email`,
`hide_email`, `get_user_security`.

```
Signup.razor (both boxes ticked) ──► AuthService.SignupAsync
    POST /api/signup/ {username, email, password, password_confirm, accept_terms, confirm_18_plus}
        api_signup, in THIS order (F9a, decision X2):
          username rules → username taken → email present / looks like an email → password rules → Terms → 18+
          → LAST: "email already has an account?"   (why last: see below)
          (a list or number as email → "That doesn't look like an email address."; as password → treated as empty)
        → in ONE transaction: create User + UserSecurity(activated=False, email_key=lowercase, terms version + time, 18+)
        → count the email in the account's daily code budget (F7b, shared with sign-in codes)
        → start_login_code(user, "verify_email", in_background=True): saves the code's HASH (10 min), emails it in a thread
        → 201 {status: "code_required", challenge_token, email_hint, resend_in: 60, verify_email: true}   (NO token yet)
    AuthService.SignupAsync → KeepPendingCode(info): challenge (memory only), hint, resend_in, IsVerifyingEmail = true
    → Signup.razor opens /verify-code: title "Verify your email", "…Enter it to finish creating your account."

VerifyCode.razor ──► POST /api/login/verify/ {challenge_token, code}
    login_verify: find_open_login_code(challenge, ["login", "verify_email"])   (a reset / delete code is "not found")
      → wrong code: "That code isn't right." + tries left (5 per code). NOT counted for the F7b warning/pause (X7)
      → right code: used up once (F2) → purpose "verify_email"? → activated = True + "account_activated" log row
      → create_device_token → the normal token reply. Activated AND signed in, in one step.

Never entered the code (closed the app, lost the email)? Just sign in:
Login.razor ──► POST /api/login/
    api_login: 1. password wrong → 401 "Invalid credentials"   (same answer activated or not)
               2. password right + NOT activated → a NEW "verify_email" code (the older one stops working)
                  → 200 {status: "code_required", ..., verify_email: true} → the same code page
               3. password right + activated → a normal sign-in code, verify_email: false (section 11)

"Resend code" ──► POST /api/login/resend/   → a new code of the SAME kind ("verify your email" wording kept)
```
**The app side (F9c).** `AuthService` has ONE private method, `KeepPendingCode(info)`, used by both `SignupAsync` and
`LoginAsync`, because both replies are the same `code_required` shape. It stores the challenge, the email hint, the resend wait and
`IsVerifyingEmail` (`verify_email == true`). `ClearPendingCode()` resets all four. `VerifyCode.razor` only reads
`IsVerifyingEmail` to pick its words ("Verify your email" vs "Enter your code"); verify, resend and "start again" work exactly the
same for both. Removed in F9c: `CheckEmail.razor` + `/check-email`, `ResendActivationAsync`, `ResendActivationRequest`,
`PendingActivationUsername` / `PendingActivationEmailHint`, the 403 `not_activated` branches in `LoginAsync` and `Login.razor`.

**Why the "email already has an account" check is last:** F8d will answer an existing email with exactly the same reply as a new
one, so strangers can't use signup to find out who has an account. If that check came before the password check, "existing
email + weak password" would get the normal reply while "new email + weak password" got "password too short", and the difference
would give it away.

### Signup with an email that already has an account (F8d)
```
api_signup: every check passes, then find_user_by_email(email) finds an account
    → signup_existing_email_reply:
        make_password(password)          hash once, throw away: the same slow step as creating an account (timing)
        start_decoy_challenge()          a DecoyChallenge row (hash only), nothing emailed
        log "signup_existing_email" + send_signup_attempt_notice(owner)   (at most one a day, background)
        → 201 {status: "code_required", challenge_token, email_hint, resend_in: 60, verify_email: true}   (word for word)
Two signups with the same NEW email at the same moment: the database refuses the second (IntegrityError) → the same decoy reply.
```
The owner's email: "Someone tried to sign up with your {APP} email … You already have an account, so nothing was created. If it
was you: sign in with your username (shown) or this email address. Forgot your password? …". Counted with an AuthEvent row
`signup_attempt_notice_sent` (24 hours), under the F7b user-row lock so two signups at once can't both send it.

### Decoys (F8d): pretend challenges that answer like real ones
Used by signup (existing email) and forgot-password (unknown email). Table `DecoyChallenge`: challenge hash, tries, emails
"sent", last sent, expires, and a `used_at` that is never set (only so the shared F2 `use_attempt` works on it). No user, no code.
```
login/verify/ or password/reset/: no real code found → find_open_decoy(challenge)?
    → decoy_wrong_code_reply: use_attempt (F2) → "That code isn't right." + 4, 3, 2, 1 tries left → "Too many wrong codes. …"
      (password/reset/ checks the new password FIRST, as for a real code)
login/resend/: no real code found → decoy? → decoy_resend_reply: the same 60-second wait, the same 5-email limit,
      the same {"resend_in": 60} reply, nothing sent
After 10 minutes, or 5 tries: "not found" → the same "This code has expired" as a real one. Cleanup deletes old rows daily.
```
**Why:** a decoy that matched nothing answered the FIRST code with "This code has expired" while a real one said "That code isn't
right. 4 tries left", so typing `000000` once told a stranger whether the email had an account.
**Accepted difference:** on the reset page, the "too similar to your username/email" password rule has no account to compare
against for a decoy, so a password like the owner's username would be refused for a real account but not for a decoy. Someone
would already need to know the username to try it.

**Why the email goes in the background:** the reply then doesn't wait for the mail server. F8d's reply for an existing email
sends no code, so a real reply that waited for the mail server would be slower, and the timing would give it away.

**Why the code doesn't count toward the warning/pause:** those emails say "someone typed your password correctly", which is wrong
for a brand-new account, and the only person who can be guessing is whoever just created it. The 5 tries per code still apply
(10 code emails a day × 5 = at most 50 guesses a day).

**Old way (A4 to Stage 8), for reference:** signup emailed a one-time LINK (`ActivationLink`, 24 h); opening it in a browser
set `activated`; signing in to an unactivated account gave 403 `not_activated` and the app's Check Email page could ask
`activate/resend/` for a new link. Problems: link scanners opening it (a HEAD request) activated accounts (audit A-8), and it
took two emails and a browser trip.

**F9b (2026-12-02): the link is gone.** Deleted: `ActivationLink` (migration 0040), `send_activation_email`, `resend_activation`
+ its URL, `ActivateThrottle` + the `auth_activate` rate, the `PUBLIC_API_BASE` setting (only the link used it). Kept for a few
months: `GET /api/activate/<anything>/` = a tiny page "This link is no longer used. Open the app and sign in: we'll email you a
code…". It never reads the secret or the database, so a link scanner (HEAD) or a click can't change anything. Someone holding
an old link just signs in and gets a verify code. (`activate/resend/` now lands on that page's URL too; a POST there gets
Django's CSRF 403. Only the pre-F9c app ever called it.)

**Why our own `activated` flag and not Django's `is_active`:** with `is_active=False`, `authenticate()` fails even with the right
password, so "wrong password" and "not activated" would look identical. Checking the password first means a stranger learns nothing.

**Why `email_key` is unique and lowercase:** one account per email, whatever the capitals. Google linking later depends on that.

**Dev email:** `EMAIL_BACKEND` = console, so emails print in the runserver terminal. The code is in the subject line.

**Gotcha:** a new model needs `makemigrations` + `migrate` before use. The signup still worked (201), but the email step failed
with `relation "inventory_activationlink" does not exist`.

---

## 11. Flow: the code on every sign-in (A5)

**New pieces:** `EmailCode` (one row per sign-in attempt: hashed **challenge**, hashed **code**, tries, sends, expiry), helpers
`make_six_digit_code`, `hash_code` (hashes with `SECRET_KEY` mixed in), `start_login_code`, `find_open_login_code`;
views `login_verify`, `login_resend`; app: `VerifyCode.razor`, `AuthService.IsWaitingForCode` (+ private `_pendingCodeChallenge`).

```
Login.razor ──► POST /api/login/
    api_login: password wrong → 401 · not activated → 403 (A4)
               right + activated → start_login_code:
                   delete this user's older open codes, make challenge (long random) + code (6 digits),
                   save BOTH as hashes, 10-minute expiry, email the code
               → 200 {status: "code_required", challenge_token, email_hint, resend_in: 60}    (NO token)
    AuthService keeps the challenge in memory only → /verify-code

VerifyCode.razor ──► POST /api/login/verify/ {challenge_token, code, device_name, platform}
    login_verify: find row by hash(challenge) → missing/used/expired/5 tries → {status: "start_again"}
                  use_attempt (F2): the DATABASE adds 1 to attempts, only if < 5 + unused + not expired → refused → "start_again"
                  hmac.compare_digest(saved hash, hash(code))  wrong → read attempts back → "x tries left"
                  right → use_once (F2): the DATABASE sets used_at, only if still empty → lost → "start_again"
                        → create_device_token (A3: 10-device cap, DeviceSession) → token
    AuthService.ReadAuthResponse saves it exactly as before (SetUser first, then token) → Home

"Resend code" ──► POST /api/login/resend/ {challenge_token}
    wait 60 s since the last email (429 + resend_in otherwise), max 5 emails per attempt,
    new code replaces the old one, tries KEPT (F7a), fresh 10 minutes
```
**Resend keeps the tries (audit fix F7a, 2026-12-01).** Before, a resend set `attempts` back to 0, so pressing Resend after every
4 wrong guesses gave 20+ guesses on one sign-in (audit A-3). Now the wrong guesses made on the old code still count: one sign-in
gets **5 wrong guesses in total**, whatever you resend. After 5 wrong guesses the sign-in is dead and a resend answers
"start again" (you type your password again). Resend also saves only the 4 fields it changes (`save(update_fields=[...])`): a plain
`save()` writes back the `attempts` number it read at the start, so a wrong guess counted in between would be undone (proven
with a small script).
**Why a challenge AND a code:** the challenge proves "this device just typed the right password"; the code proves "this person can read
the account's email". Both are needed, so knowing just one gets nobody in.

**Why the app is NOT asked for a code every day:** the code is only asked for at **sign-in**. After that, the knox token (30 days since
last use, §4) keeps the phone signed in. So there's no separate "trust this device" switch.

**Why memory only:** if the app is closed on the code page, the challenge is gone and you sign in again. Nothing half-finished is saved on the phone.

### A try is counted BEFORE the code is checked (audit fix F2, 2026-11-30)
**Before:** each view read the row, checked "attempts < 5?" in Python, compared the code, then saved `attempts + 1`. 60 guesses sent at
the same moment all read "attempts = 0" before any of them saved, so 11 got compared (the database still said 5).
**Now** (`inventory/one_time.py`): two helpers, each ONE database update with the rule inside it:
- `use_attempt(model, id, 5)`: "add 1 to attempts **where** attempts < 5 and not used and not expired". The database changes the row
  one request at a time, so only 5 of these can ever succeed. 1 row changed = you may compare once; 0 = "start again".
- `use_once(model, id)`: "set used_at **where** used_at is empty". Only one request can win; the other gets "start again".

**Who uses them:** `login_verify`, `password_set`, `password_reset`, `account_delete` (code path) — both; `google_link_confirm` —
`use_attempt` for the password tries, `use_once` for the ticket; `google_start` (connect ticket), `google_callback` (state),
`google_exchange` (one-time code), `activate_account` — `use_once`.

**Things you might notice:** the right code also uses a try (it's claimed before it's checked), so if the right code arrives as the
6th of many parallel guesses it's refused — that's correct, the 5 tries were spent. Under a flood of guesses a wrong guess may say
"Too many wrong codes" even if it wasn't the 5th itself (it read the count after others added theirs). `password_set` /
`password_reset` still check the new password first, so a password typo costs no try. Messages, status codes and limits didn't change.

---

## 12. Flow: Sign in with Google (A7)

**New pieces:** `OAuthAttempt` (one row per "Continue with Google" press: hashed `state`, `nonce`, Google's PKCE verifier, the app's
PKCE fingerprint, the app's own state), `AppLoginCode` (a 60-second one-time code that carries the result back to the app),
`SocialIdentity` (links a user to a Google account by Google's permanent id, `sub`); views `google_start`, `google_callback`,
`google_exchange`; app: `Pkce.cs`, `AuthService.GoogleSignInAsync` / `RunGoogleBrowserAsync`, `GoogleCallbackActivity` (Android),
WinUIEx `WebAuthenticator` (Windows).

**The big idea: Django is the middleman.** The app never talks to Google directly and never holds the Google client **secret**.
Google only ever talks to our server, and our server only hands the app one of our own tokens.

```
Login.razor "Continue with Google" ──► AuthService.RunGoogleBrowserAsync
    1. make a random VERIFIER (kept in memory) and its fingerprint (SHA-256 = the "challenge"), plus a random app_state
    2. open the browser at  GET /api/google/start/?app_challenge=..&app_state=..   (Windows: WinUIEx adds its own state=..)
        google_start: save an OAuthAttempt (10 min) with HASHED state + nonce + our own Google verifier
                      → redirect the browser to Google's sign-in page (client id, our callback URL, state, nonce, PKCE)

User picks their Google account ──► Google sends the browser to GET /api/google/callback/?code=..&state=..
    google_callback: 1. find the attempt by hash(state) → unknown / used / expired → plain error page, NO redirect
                     2. mark it used straight away (can't be replayed)
                     3. swap Google's code for Google's ID token (client SECRET used here, server only)
                     4. verify the ID token: Google's signature, our client id, not expired, nonce matches, email verified
                     5. save an AppLoginCode (60 s) holding ONLY: Google's sub + email + the app's PKCE fingerprint
                        (F6a: no account is looked up, made or linked here)
                     → redirect to  vividlyhooked://auth/callback?code=<one-time code>&app_state=<app_state>

The app catches vividlyhooked://… (Android: GoogleCallbackActivity · Windows: protocol activation via WinUIEx)
    AuthService checks app_state matches what IT sent (stops another app injecting a result)
    POST /api/google/exchange/ {code, code_verifier, device_name, platform}
        google_exchange: body must be a JSON object, code + verifier must be text
                         find code by hash → used / older than 60 s → fail · mark used FIRST
                         fingerprint(code_verifier) == saved app_challenge?  (hmac.compare_digest)
                         NOW decide_google_account(sub, email)   (F6b, in this order):
                           a. sub already linked            → that user                ("signed_in")
                           b. an activated account owns the email → 409 link_required + confirm ticket (§13)
                           c. only an empty, never-activated account owns it ("squatter") → delete it, then d
                           d. nobody                         → new user (no password, activated, terms NOT agreed yet)  ("created")
                         → signed in: create_device_token (same as §3)
                         → "signed_in" only (F7c): email "New sign-in to your account … with Google on <device> (<platform>)"
    ReadAuthResponse saves the token exactly like a password sign-in
```
**The "New sign-in" email (audit fix F7c, 2026-12-01).** A password sign-in already emails a code every time, which doubles as a
notice. A Google sign-in sent nothing, so someone who got into your Google account could sign in to this app quietly (A-16). Now
every Google sign-in to an EXISTING account emails the owner, naming the device and its type (read back from the `DeviceSession`
row that `create_device_token` just saved). It says how to sign that device out (Account & security → Signed-in devices).
- **Every time, not only "new devices":** a phone can't be recognised again reliably: its name is whatever it says ("Pixel 7"
  for thousands of people). If it ever feels like too many emails, "same device name in the last 30 days → skip" is easy to add.
- **Not for a brand-new account** (`decide_google_account` answers `"created"`): its owner is the person signing in right now.
  (Two taps at the same moment on a brand-new Google account: the second one finds the first's account and answers `"signed_in"`,
  so that one rare case sends one email.)
- **Not for link-confirm** (§13): that already emails "Google was connected to your account".
- Sent in the background (the A10f helper), so the sign-in reply doesn't wait for the email.
**Why the decision moved from the callback to the exchange (audit fix F6, 2026-12-01).** The callback is the *browser* step:
anyone can open a start link in a browser, including a link someone else made. Only the exchange proves (with the verifier) that
the app asking is the app that started the trip. Before F6 the callback already made accounts and linked Google, so a link made by
an attacker could link the victim's Google to the attacker's account (audit A-1), and a trip nobody finished still left an account
behind (T-GOOG-11). Now the browser step only *learns* which Google account it is; every account change waits for the proof.

**The squatter rule (c).** Anyone can sign up with your email address and never activate (the activation email goes to your inbox,
not theirs). That used to block you: Google sign-in asked you for a password you never set (audit A-7). Google has just proved the
email is yours, so such an account is deleted and you get your own, but only if **every** one of these holds: not activated, never
signed in, no products, no markets, no Google link, not an admin account, and it has a security row (very old accounts don't, and
then we can't tell). Anything else → `link_required` as before. Each replacement is written to the audit log as
`squatter_replaced` (needs attention).

**Two devices at the same moment.** If two exchanges for the same new Google account arrive together, the database lets only one
create it (unique email, unique Google id). The other one looks again and finds the account the first just made, so both are signed
in. (A race test found 5 of 120 replies got "enter the password" before this "look again" was added.) A username clash between two
*different* new people answers "Google sign-in failed. Please try again.", and the retry works.
**Why PKCE twice:** our server uses PKCE with Google, and the app uses PKCE with our server. If another app on the phone grabbed the
`vividlyhooked://` link, it would have the one-time code but **not** the verifier (which never left the real app's memory), so the
exchange fails.

**Why no sign-in code for Google:** Google already did the second check (their own 2-step, and they proved the email). Asking for an
emailed code would just go to the same Gmail inbox.

**Why match on `sub`, not email:** a Google account's email can change; `sub` never does. Email is only used to spot "this email already
has an account" (§13).

**New Google account: agreeing to the terms (G-g, 2026-11-28).** Pressing "Continue with Google" isn't ticking a box, so the server
no longer pretends it is. A brand-new Google account is saved with `terms_version=""` and `confirmed_18_plus=False`. Then the same
machinery as "new terms" (§14, A9f) takes over:
```
google_exchange → token → app goes to Home
    /me/ → terms_ok: false, terms_never_accepted: true
    MainLayout / Routes → /accept-terms  ("One last step" wording, because terms_never_accepted is true)
    (if anything slips through: every inventory/market call → 403 terms_required → same redirect, A10g)
User ticks BOTH boxes → POST /api/terms/accept/ → version + time + IP + 18+ saved → Home
```
*Why:* both ways of signing up (password and Google) now record consent the same way, with a real tick, and no new page was needed.
A Google account that never accepts stays signed in but locked out of inventory/market; they can still sign out or delete it from /account.

**Windows:** an unpackaged MAUI app can't normally receive `vividlyhooked://` links. WinUIEx registers the link handler during sign-in and
puts its own `state` in the URL. `google_start` keeps that as `windows_state` and hands it back untouched, so WinUIEx recognises its reply.

---

## 13. Flow: connecting Google to an existing account (A8)

**New pieces:** `LinkTicket` (10 min, works once, max 5 password tries; kind `confirm`), views `google_link_confirm`,
`google_disconnect`, and the connect half of `google_exchange` (`connect_google_from_settings`); `/me/` returns `has_password`,
`google_connected`, `google_email`; app: `LinkGoogle.razor`, the Connected accounts card on `/account`.
*(Until F6c there was also a `connect` kind of ticket and a `google_link_ticket` view; see Case B.)*

**Case A: the user signs in with Google, but that email already has a password account.**
We do **not** just sign them in. Google proves they own the email, but the account may have been made by a different
person who once had that address, and the owner should decide whether Google gets attached. So we ask for the account's password once.
```
google_exchange → 409 {status: "link_required", link_ticket: <confirm ticket>}
  app → /link-google: "An account with this email exists. Enter its password to connect Google."
  POST /api/google/link/confirm/ {link_ticket, password, device_name, platform}
      right password → SocialIdentity saved (Google now linked) + this device gets a token + notice email
      wrong → tries left · 5 wrong / expired → "start again"
```
**Case B: signed in, Settings → Connect Google (new flow since audit fix F6c, 2026-12-01).**
```
Account page: type your password → AuthService.ConnectGoogleAsync(password)
  1. the SAME browser trip as "Continue with Google" (§12): google/start/ → Google → google/callback/ → one-time code
     (the browser never says who it's for)
  2. POST /api/google/exchange/  {code, code_verifier, device_name, platform, intent: "connect", password}
       + the header Authorization: Token <our token>   (AuthHeaderHandler adds it by itself)
     google_exchange: code once + PKCE (as §12) → intent "connect" → connect_google_from_settings:
        not signed in (no token)            → 400 "Google sign-in failed"   (it never turns into a sign-in)
        20 connects this hour already       → 429 "please wait"   (account_sensitive, per user)
        you already have a Google account   → 400 already_connected   (checked BEFORE the password: no try used up)
        password wrong                      → 400 "That password isn't right."   (axes counts it; NOT 401, see below)
        that Google account is someone else's → 400 already_linked_elsewhere   (never moved)
        otherwise → SocialIdentity for request.user + notice email + audit event → {status: "linked"}
  3. app refreshes /me/ → the card shows the Google email
```
*Why it changed:* before F6c the app first traded the password for a "connect" ticket and put that ticket in the start link,
because the browser can't carry our token. But a link is just text: an attacker could make one with **their** ticket and send it to
you; you'd pick **your** Google account, and it got linked to **their** account (audit A-1). Now the account Google is linked to
is simply whoever's token is on the exchange, and only the app that started the trip has the verifier for that exchange.

*Why a wrong password is 400, not 401:* the app treats every 401 that answered a request with a token as "your sign-in has ended"
and signs you out (§6). A typo in Settings must not do that.

*The trade-off (accepted in the plan):* the password is now checked **after** the Google trip. A mistyped password means picking
your Google account again (before, the password was checked first and failed instantly).

*An old app build* that still calls `google/link-ticket/` gets the normal JSON 404 ("Not found.") and connects nothing.
**Disconnect:** `POST /api/google/disconnect/ {password}`. **Refused if the account has no password**, because Google would be the only way
in and removing it would lock the user out. They set a password first (§14).

---

## 14. Flow: the Account & Security page (A9)

All on `/account` (`AccountSettings.razor`). Every action that changes the account re-checks who you are (password, or an emailed code for
Google-only accounts), because a phone left unlocked shouldn't be enough.

**Signed-in devices (A9a).** §7's list, now on screen. "Sign out all other devices" = `POST /api/logout-all/ {keep_current: true}`. The
count is taken **before** deleting (deleting tokens also deletes device rows, which would count twice).

**Change password (A9b).** `POST /api/password/change/ {current_password, new_password, new_password_confirm}`
→ check the current one with `authenticate` → `validate_password` (Django's rules) → save → **sign out every other device** → notice email.

**Set a password (Google-only accounts, A9b).** `password/set/start/` emails a code (purpose `set_password`, same `EmailCode` table and
rules as §11) → `password/set/ {challenge_token, code, new_password, …}`. Now they can disconnect Google or sign in with a password.

**Forgot password (A9c).** From the Login page.
```
POST /api/password/forgot/ {email}
    ALWAYS the same reply {status: "sent_if_exists", challenge_token, resend_in}
    no account? the challenge is a DECOY and no email is sent. F8d: the decoy acts like a real code on the reset
    page (wrong, 4 / 3 / 2 / 1 tries left, then start again). See section 10, "Decoys".
POST /api/password/reset/ {challenge_token, code, new_password, new_password_confirm}
    password rules checked BEFORE the code (a typo doesn't burn a try) → right code → save
    → delete EVERY token (anyone who had the old password is out) → mark activated (they proved the email)
    → no token in the reply: sign in normally (new password + sign-in code)
```
*Known gap (fixed in A10):* sending a real email takes longer than sending none, so the reply time could hint whether an account exists.

**Delete account (A9d).** Required by Google Play and Apple.
```
type DELETE + password   (Google-only: account/delete/start/ emails a code first)
POST /api/account/delete/ → delete_user_account:
    1. delete every product photo + pattern FILE from storage (deleting rows doesn't delete files)
    2. user.delete() → CASCADE removes products, categories, markets, sales, tokens, codes, Google link…
    3. goodbye email
app: AuthService.DeleteAccountAsync wipes the token, this user's cache file, cached photos, pending files and the session.
     Unsent changes are warned about first; they're lost on purpose.
```

**Download my data (A9e).** `POST /api/account/export/` → a zip built in memory: `account.json` + 9 CSV files + `README.txt`, only the
user's own rows, never password hashes / tokens / codes. Limited to **3 a day** (DRF `UserRateThrottle`, the first rate limit).
Windows saves it to Downloads; phones open the share sheet.

**New terms (A9f).** Changing the Terms / Privacy Policy = bump `TERMS_VERSION` in `settings.py`.
```
/me/ → terms_ok: false  (stored terms_version ≠ TERMS_VERSION)
  app: Routes guard + MainLayout (when the profile arrives) → /accept-terms   (only /account is still reachable,
       so someone who doesn't agree can export or delete)
  POST /api/terms/accept/ {terms_version, accept_terms: true, confirm_18_plus: true}
       version must equal the CURRENT one (409 otherwise: they haven't seen the newest) → save version + time
```

**Gotchas met in A7–A9**
- **URL order:** `activate/resend/` must come **before** `activate/<str:secret>/`, or Django treats "resend" as a secret.
- **logout-all double count:** count first, then delete (CASCADE).
- **WinUIEx not found:** switch the editor's target to Windows and restore NuGet; watch for NU1605 (WindowsAppSDK version).
- **Mixed app names in emails:** everything uses `settings.APP_NAME` now.

## 15. Box limits on the sign-in pages (F5e, 2026-12-01)

Every sign-in box stops at a fixed size, and the button checks it again before anything is sent (numbers in
`Services/offline/FieldLimits.cs`, master list `audit/limits-table.md`):

| Box | Limit | Pages |
|---|---|---|
| username | Signup + "One last step": 3–30 characters, `a–z A–Z 0–9 . _ -`, starts with a letter or number (F8a, see §18). Login: "Username or email", ≤ 254 (F8c) | Login, Signup, AcceptTerms |
| email | ≤ 254 characters (the email standard's maximum) | Signup, ForgotPassword |
| password (every password box) | ≤ 128 characters, **never trimmed** (a space is part of the password) | Login, Signup, LinkGoogle, ForgotPassword, AccountSettings |
| emailed code | exactly 6 digits 0–9 (spaces around it ignored) → "The code is 6 digits." | VerifyCode, ForgotPassword, AccountSettings (set password, delete) |
| "type DELETE" | 6 characters | AccountSettings |

- Passwords use `FieldLimits.CheckPasswordLength` (counts the text exactly as typed). The server's full password rules (12+
  characters, a capital, …) are unchanged and still only checked by the server. The server gets the same 128 cap in F5a.
- Codes use `FieldLimits.CheckCode`. It only accepts 0–9 (`char.IsDigit` would also accept digits from other alphabets).
- On Login the check runs **before** `_busy = true`, so a refused value doesn't leave the button greyed out.
- ⚠ F8c (sign-in by email): the Login box is capped at 30 (a username). When it also takes an email, raise it to `EmailMax`.

## 16. What an error reply looks like now (F5d, 2026-12-01)

Every time the server says "no", the reply has the same two parts:

```
{"error": "Please sign in again.", "code": "not_authenticated"}
```

- **`error`** is a sentence a person can read. The app shows it as it is.
- **`code`** is one short word for programs. The app doesn't use it yet; it's there so a future screen can tell two "no"s apart without
  comparing sentences.
- A reply can still carry the extra keys it always had: `status` (`not_activated`, `terms_required`, `account_deleted`, `start_again`,
  `locked_out`), `resend_in` (seconds to wait), `attempts_left`, `challenge_token`, `email_hint`, `link_ticket`. Nothing was removed or renamed.
- A successful reply (200, 201) is never changed.

**Where does the `code` word come from?**
1. If the reply already has a `status` word, that word is the code (`terms_required` → `"code": "terms_required"`).
2. Otherwise it's a default for the HTTP number: 400 `bad_request`, 401 `not_authenticated`, 403 `forbidden`, 404 `not_found`,
   405 `method_not_allowed`, 409 `conflict`, 415 `unsupported_media_type`, 429 `throttled`, 500 `server_error`.
3. One small piece of code does this for every reply: `inventory/renderers.py` (the last step before a reply becomes JSON).

**Errors the server used to send in other shapes**

| What happened | Before | Now |
|---|---|---|
| No token, a bad token | `{"detail": "Invalid token."}` | `{"error": "Please sign in again.", "code": "not_authenticated"}` |
| Something that isn't yours / doesn't exist | `{"detail": "No Product matches the given query."}` | `{"error": "Not found.", "code": "not_found"}` |
| Wrong kind of request (method, content type, broken JSON) | `{"detail": ...}` | a sentence + `method_not_allowed` / `unsupported_media_type` / `parse_error` |
| A request that is far too big (3 MB) | an HTML page | `{"error": "That request is too big.", "code": "request_too_big"}` |
| An address that doesn't exist under `/api/` (e.g. an old app calling a removed endpoint) | an HTML page | `{"error": "Not found.", "code": "not_found"}` |
| A crash on the server | an HTML page | `{"error": "Something went wrong on our side. Please try again.", "code": "server_error", "error_id": "9f3a0c21"}` |

Outside `/api/` (the admin, the legal pages) Django's normal pages are unchanged.

**What the app does with errors (unchanged, on purpose)**
- It decides what to do from the **status number**: 401 → sign in again, 403 → check for "terms_required", 404 → "gone on the server",
  429 → wait and retry, 500 or more → back off (F4). It does not read `code`.
- Two plain text searches in the body stay exactly as they were: `"account_deleted"` on a 401 (this phone's account was deleted on
  another device → wipe this phone) and `"terms_required"` on a 403 (→ open the Accept Terms page). Only those two replies contain
  those words, which was checked on the real replies.
- The 44 places that show `info?.Error ?? "Something went wrong (HTTP …)"` now find a real sentence in the cases that used to
  fall back to the generic text.

**If someone reports "Something went wrong on our side" with an id**: look for that id in the server log. The line reads
`error_id=9f3a0c21 POST /api/sales/create/ ValueError`, and the full traceback is on the lines just above it. The reply never
contains the cause: that only ever goes in the log.

## 17. Limits per account (F7b, 2026-12-01)

**Why:** every older limit counts per IP address. Someone who knows a password can use many IPs: in the audit, 15 sign-ins from
15 IPs sent 15 code emails and gave 75 guesses at the code (A-3). These limits count per **account**, whatever the IP.
**Where:** `inventory/user_limits.py` (all the rules and numbers), called from the views in `api_views.py`.
**Stored:** nothing new. Every count is a count of `AuthEvent` rows (the security log, kept 90 days).

| What | Limit (per account) | When it's reached |
|---|---|---|
| Account-code emails: sign-in, resend, set password, delete account (together) | 10 per 24 h | sign-in → 429 `too_many_codes` "Too many sign-in codes were sent in the last 24 hours…"; resend → the same, but the code screen stays (the last code still works); set-password / delete start → 429 "Too many codes…" |
| Password-reset emails | 5 per 24 h, **their own budget** | forgot-password gives the usual decoy reply, no email |
| Wrong **sign-in** codes | 3rd → warning email (once); 10th → **sign-in paused** | see below |

**Why two email budgets:** anyone who knows your email address can press "Forgot password". If reset emails used the sign-in budget,
a stranger could use it up and you couldn't get a sign-in code for a day. Separate budgets mean a stranger can only use up the
reset one.
**Why only wrong SIGN-IN codes count:** you only reach the sign-in code screen after typing the RIGHT password, so only someone
who knows the password can cause a pause. A stranger can make wrong reset codes (forgot-password gives them a real challenge),
so those don't count. The reset budget already limits them to 25 guesses a day (5 emails × 5 tries).

```
Wrong sign-in code ──► login_verify
    writes "code_failed" (purpose login) as before
    user_limits.after_wrong_sign_in_code:
        lock this user's row (one request per user at a time) → count wrong sign-in codes in the window
        10 or more → write "code_sign_in_paused" (needs_attention) → pause email → reply 429 start_again "Sign-in is paused…"
        3 or more and no warning yet → write "wrong_code_warning_sent" → warning email → the usual "x tries left"
    (emails go out after the lock is released, in the background)

While paused:
    login/ with the RIGHT password → 429 {"status": "paused", "error": "Sign-in is paused for your safety. Check your email, or reset your password."}
    login/ with a WRONG password → the usual 401 (someone without the password learns nothing)
    login/verify/ and login/resend/ on a code that was still open → 429 start_again (back to the sign-in page)
    NOT blocked: Google sign-in, forgot-password, anything done while signed in

The pause ends:
    by itself 24 hours after it began
    at once on a password RESET (forgot-password) or a password CHANGE in Settings
        → resume_code_sign_in writes "code_sign_in_resumed" (how, was_paused)
```

**The window:** every count looks back to `window_start` = 24 hours ago, **or** the last `code_sign_in_resumed`, whichever is later.
So a new password restarts the counts: without that, the 10 old wrong codes would still be inside the 24 hours and your first typo
after resetting would pause you again. The reset-email budget is the one exception: it always counts a plain 24 hours (it's the
budget a stranger can use, so a reset doesn't give it back).

**Why the lock:** "count, then write" is two steps. Twenty sign-ins arriving at the same moment could all count "9" before any of
them wrote its row, and all twenty emails would go out (tested: up to 20 got through without the lock, exactly 10 with it).
`lock_user_row` uses `select_for_update` on the user's row: requests for the SAME user wait their turn for those few lines;
other users never wait. Same idea as `stock.py` locking a product row.

**The rows it writes** (Django admin → Auth events, filter by event): `code_sent` (purpose), `reset_code_sent`,
`wrong_code_warning_sent`, `code_sign_in_paused` (also ticked "needs attention"), `code_sign_in_resumed`.
**The app** didn't change: Login shows the server's `error` sentence, VerifyCode goes back to sign-in on `start_again`.

## 18. Usernames and email (Stage 8, 2026-12-02)

**Why:** before Stage 8 any text was a username (HTML became a working link inside an email, 300 characters crashed the server),
`Bob` and `bob` could both exist, email sign-in was promised but refused, and email lookups happened three different ways (two old
accounts sharing an email crashed sign-in). **Where:** `inventory/account_rules.py` holds every rule below; the app copies the
username rule in `FieldLimits.CheckUsername`.

### 18.1 What a username may be
3–30 characters, only `a–z A–Z 0–9 . _ -`, starting with a letter or number. Plain a–z on purpose: `é` or a Cyrillic `а` would let
two names LOOK the same. **Never an `@`**: that's how sign-in tells an email from a username (18.3). The app checks the same rule
with the same sentences before sending (proven on 332 inputs), so a bad name is caught on the phone.

**Unique ignoring capitals, and the DATABASE says so** (migration 0038, a unique index on `lower(username)`). Why not just the
check in Python: signup checks "is it taken?" and then creates the account, in two steps. Two signups at the same moment could both
pass the check. The index makes the database refuse the second one; the view catches that refusal and answers the normal
"That username is already taken." (no 500).

```
POST signup/ ──► check_username (rules) → taken? (ignoring capitals) → email taken? → password rules → boxes
            ──► create user + security row together
                   database refuses (someone else got the name / email a moment ago) → look again → the normal "taken" sentence
```

### 18.2 Google accounts: a suggestion, then THEIR choice (F8f)
A brand-new Google account gets a suggestion made from the email (`username_from_email`: the part before `@`, lowercase, only the
allowed characters, cut to 25, then `2`, `3`… if taken). It then lands on **"One last step"** (the same screen that asks for the
Terms, §12/G-g), which now has a **Username box prefilled with the suggestion**. Keep it or change it. Nothing in the app opens until
this screen is done (`HasAcceptedTerms`).

```
"One last step" ──► terms/accept/ {terms_version, both boxes, username}
     username only allowed the FIRST time (terms_version still empty) → later: 400 "can only be chosen when your account is created"
     check_username → taken by someone else? (own suggestion in other capitals is fine)
     save the username AND the terms together (both or neither) → a bad name changes nothing, the person just fixes it
     app: refresh /me/ → the top-left name shows the chosen one
```
The phone's cache file is named by user **id**, not the username, so a new name loses nothing.

### 18.3 Signing in with username OR email (F8c)
The Login box says "Username or email". The JSON key is still `"username"` (old apps keep working).

```
POST login/ {"username": what was typed, "password"}
   username_for_sign_in(typed):
       has "@"  → find_user_by_email → that account's real username
       no "@"   → username ignoring capitals → its real spelling ("jayden" → "Jayden")
       not found → the typed text, unchanged
   check_password(real username, password) → the rest of §11 as before (code email, verify)
```
**Why "not found" passes the typed text on:** the normal password check then fails normally, including Django's fake password check
that takes as long as a real one. A stranger can't tell from the reply or the time whether an account exists (measured: all within
the audit's timing rule). **Why the REAL username goes to the check:** the lockout (5 wrong passwords per name + IP) and the security
log then count ONE name per account. Typing the email instead of the username can't buy a second set of 5 tries.
A list or number sent as the password now counts as empty (it used to crash with a 500).

### 18.4 One way to find an account by email (F8b)
`find_user_by_email` is the only one. It reads `UserSecurity.email_key` (the email in lowercase, **unique in the database**), so it
can never find two accounts. Django's own `User.email` is never searched (Django lets two users share one, which is how old accounts
ended up crashing sign-in). Emails are still SENT to `User.email`.
Used by: signup (is the email free?), forgot password, Google sign-in (both lookups), Google link-confirm, resend activation, 18.3.

**Accounts with no security row:** signup and Google always make the row together with the account. Only Django admin "add user"
or `createsuperuser` make an account without one. Such an account is invisible to the email finder (a Google sign-up with its email
makes a new, separate account; the user chose to accept this). When it's first used, `get_user_security` makes its row; if its email
already belongs to someone else, the row is made **without** an email and an `email_clash` event (needs attention) tells the admin.
Before Stage 8 that case crashed with a 500.

### 18.5 Clean-up of accounts that were never activated (F8e)
Every day (`cleanup.py` step 7, the same daily run as §8's rows): accounts that were never activated, are 7+ days old, never signed in,
aren't staff and hold nothing (no products, markets or Google link) are deleted. The check is `is_unused_unactivated_account`, the
SAME function Google sign-in uses to replace such an account (§12), so the two can never disagree. The email and username become
free again. Privacy Policy §7 says so. No security row → left alone (we can't tell whether it was activated).

### 18.6 Files
| File | What changed |
|---|---|
| `inventory/account_rules.py` (new) | `check_username`, `username_from_email`, `find_user_by_email`, `username_for_sign_in`, `is_unused_unactivated_account`, `delete_user_account` |
| `inventory/limits.py` | `USERNAME_MIN = 3`, `USERNAME_MAX = 30` |
| `inventory/migrations/0038_username_unique_ignoring_case.py` | pre-check (lists clashes and stops) + the `lower(username)` index |
| `inventory/api_views.py` | `api_signup`, `api_login`, `terms_accept`, `get_user_security`, Google + forgot-password use the finder; the activation email escapes the username |
| `inventory/cleanup.py` | step 7 |
| App `FieldLimits.cs` | `UsernameMin`, `CheckUsername`, `UsernameCharactersMessage` |
| App `Signup.razor`, `Login.razor`, `AccountSettings.razor`, `AcceptTerms.razor` | rules + hint; "Username or email"; "You can sign in with … or your email"; the username box on "One last step" |
| App `AcceptTermsRequest.cs`, `AccountService` | `Username` (left out when null); `AcceptTermsAsync(username)` refreshes the profile |

## 19. Terms acceptance history (F11, 2026-12-02)

### 19.1 Why
Agreeing to the Terms + Privacy Policy is a legal record: which version, when, from which IP, and the 18+ box. Before F11 only the
**latest** one was kept (4 columns on `UserSecurity`), so when we changed the Terms and someone accepted the new version, the proof
of the old one was overwritten. Now every acceptance also adds one row to a history table, `TermsAcceptance`, and a row is never
changed afterwards.

### 19.2 Two places, two jobs
| Where | What it holds | Who reads it |
|---|---|---|
| `UserSecurity.terms_version` (+ time, IP, 18+) | the LATEST acceptance | `HasAcceptedTerms` on every inventory / market request, `/me/` (`terms_ok`, `terms_never_accepted`). One lookup, so every request stays fast. |
| `TermsAcceptance` (new) | EVERY acceptance, one row each: `version`, `accepted_at`, `ip_address`, `confirmed_18_plus`, `how` | the data export and admin only |

Both are written **in the same `transaction.atomic()` block** with the **same** time and IP (worked out once), so they can never
disagree: either both are saved or neither is.

### 19.3 When a row is added (`how`)
1. **`signup`**: `api_signup`, in the block that creates the user + security row. A refused signup, or the F8d "email already has an
   account" reply (no account is made), adds nothing.
2. **`first_time`**: `terms_accept` on an account whose `terms_version` is empty: a new Google account on "One last step", or an
   account made in Django admin. (The server can't tell those two apart cheaply, hence one name for both.)
3. **`re_accept`**: `terms_accept` after we raised `settings.TERMS_VERSION`: the app showed the Accept Terms page again.
4. **`before_history`**: made once by migration 0041, copied from `UserSecurity` for every account that had already agreed. We
   don't know whether those were signups or re-accepts. (0041 stops with a list if an account has a version but no time.)

A Google account is created with NO row (it hasn't agreed to anything yet); its first row comes from step 2.

### 19.4 Accepting the same version again
A double tap, or a retry after a lost reply: `terms_accept` answers `{"status": "accepted"}` as before, but **adds no row and keeps
the original time + IP**. The first acceptance is the real proof. (Before F11 the time moved forward each time.) This check runs
before the F8f username step, so a double tap on "One last step" is fine too.

### 19.5 Export and deletion
- `account/export/` → `account.json` keeps its 4 old keys (`terms_version_accepted`, `terms_accepted_at`, `terms_accepted_from_ip`,
  `confirmed_18_plus` = the latest) and adds `terms_history`: every row, oldest first, each `{version, accepted_at, from_ip,
  confirmed_18_plus, how}`.
- Deleting the account deletes the rows (`on_delete=CASCADE`), like everything else. Privacy Policy §3.1 + §7: "until you delete your
  account".

### 19.6 Admin
Read-only: no Add, no editing, no "Delete selected". Delete itself is **not** switched off (unlike AuthEvent), on purpose: when you
delete a USER in admin, Django checks the delete permission of every row that goes with it and refuses if one says "no". AuthEvent
can say no because its rows are kept (SET_NULL) when a user is deleted; history rows are deleted with the user. Tested both ways.
Nobody should delete a single history row by hand.

⚠️ **Order when deploying:** run `migrate` before starting the new code. The code knows about the table, so with the code running and
the table missing, deleting ANY user fails ("relation inventory_termsacceptance does not exist"). Found while testing 0041.

### 19.7 Files
| File | What changed |
|---|---|
| `inventory/models.py` | new `TermsAcceptance` (under `UserSecurity`) |
| `inventory/migrations/0041_terms_acceptance.py` | the table + the backfill with its stop-check |
| `inventory/api_views.py` | `api_signup` (row `signup`), `terms_accept` (same-version early return; row `first_time` / `re_accept`), `account_export` (`terms_history`) |
| `inventory/admin.py` | `TermsAcceptanceAdmin` (read-only, no bulk delete) |
| `legal_documents/privacy-policy.en.md` + `.fr.md` | §3.1: "each version you accepted … the earlier one is kept too" (draft, no version bump) |
| App | nothing |

## 20. The rules in one place (W12, F12 2026-12-02)

Everything below is already explained in its own section (§10–§19). This is the one-page summary: **what has to be proven for each
thing, and every number**, with the file where the number lives. If you change a number, change it in that file and here.

### 20.1 Who counts as proven (per path)
| To do this | You must prove | Where (section) |
|---|---|---|
| Sign in with a password | the password **and** a 6-digit code emailed to you | `api_login` → `login_verify` (§11) |
| Sign in with Google | Google's own sign-in (with Google's 2FA, if you use it) **and** the app's PKCE secret, so only the app that started the trip can finish it | `google_exchange` (§12) |
| Google meets a password account with the same email (not linked yet) | Google **and** that account's password (5 tries per ticket, 10 minutes) | `google_link_confirm` (§12) |
| Connect Google from Settings | signed in **and** your password **and** Google | `connect_google_from_settings` (§13) |
| Finish signing up | the 6-digit code sent to the new email: it activates the account and signs you in | `login_verify` with `verify_email` (§10) |
| Reset a forgotten password | a 6-digit code emailed to you. Afterwards every device is signed out and the next sign-in still needs password + code | `password_forgot` → `password_reset` (§14) |
| Change your password | signed in **and** the current password | `password_change` |
| Set a password (Google-only account) | signed in **and** a code emailed to you | `password_set_start` → `password_set` |
| Disconnect Google | signed in **and** your password (Google-only accounts must set a password first) | `google_disconnect` |
| Delete the account | signed in **and** typing `DELETE` **and** your password (Google-only: an emailed code) | `account_delete` (§14) |
| Use inventory / market | a valid sign-in token **and** the current Terms accepted | `HasAcceptedTerms` (§19) |

Nothing else signs anyone in: no magic links (the activation link was removed in F9b), no "remember me" passwords on the phone
(only the token, in the phone's secure storage).

### 20.2 Codes (every emailed 6-digit code)
| Rule | Number | Lives in |
|---|---|---|
| Lifetime | 10 minutes after the last email | `api_views.CODE_LIFETIME_MINUTES` |
| Wrong guesses per code | 5, counted by the database **before** comparing (F2) | `MAX_CODE_ATTEMPTS`, `one_time.use_attempt` |
| Works | once (F2) | `one_time.use_once` |
| Resend | after 60 seconds, at most 5 emails per sign-in; a resend keeps the tries already used (F7a) | `RESEND_WAIT_SECONDS`, `MAX_CODE_EMAILS` |
| Stored as | a hash of `SECRET_KEY` + the code, never the code | `EmailCode.code_hash` |
| No account / existing email | a decoy challenge that behaves exactly like a real one (F8d) | `DecoyChallenge` |

### 20.3 Password policy (A10e + F5a; no breach-list check, your decision Q8)
12 to 128 characters, with a capital, a lowercase letter, a number and a special character; not too similar to the username or
email; not a common password; not only numbers. Same rules at signup, change, set and reset. Stored with Argon2. Sign-in never
checks the rules (an old password still works until you change it). Lives in: `settings.AUTH_PASSWORD_VALIDATORS`,
`inventory/password_rules.py`.

### 20.4 Lockouts and limits
| Limit | Number | Counts per | Lives in |
|---|---|---|---|
| Wrong passwords | 5 → locked 15 minutes (the real owner on another IP can still sign in) | username + IP | `settings.AXES_*` |
| Password sign-in, link confirm | 10 / minute | IP | `DEFAULT_THROTTLE_RATES['auth_login']` |
| Typing a code | 10 / minute | IP | `auth_code_check` |
| Resend buttons | 5 / hour | IP | `auth_code_send` |
| New accounts | 5 / hour | IP | `auth_signup` |
| Google steps | 20 / minute | IP | `auth_google` |
| Forgot password | 5 / hour | IP | `auth_password_reset` |
| Password change / set, delete, connect / disconnect Google | 20 / hour | account | `account_sensitive` |
| Download my data | 3 / day | account | `account_export` |
| Everything else signed in | 1,000 / hour | account | `user` |
| Photo + pattern downloads | 5,000 / hour (own budget) | account | `file_download` |
| Photo + pattern uploads | 200 / hour (on top of the 1,000) | account | `file_upload` (F10c) |
| Account-code emails (sign-in, resend, set password, delete) | 10 / 24 h | account | `user_limits.SIGN_IN_CODE_EMAILS_PER_DAY` (§17) |
| Password-reset emails | 5 / 24 h, own budget | account | `RESET_CODE_EMAILS_PER_DAY` (§17) |
| Wrong sign-in codes | 3rd → warning email; 10th → code sign-in paused until a password reset or change | account | `WARN_AFTER_WRONG_CODES`, `PAUSE_AFTER_WRONG_CODES` (§17) |

The per-IP limits are a coarse first layer (DRF's counters can let a burst of ~11 through a 10/minute limit: B-6, accepted). The
per-account ones are exact database counts.

### 20.5 Sessions (decision 2026-11-30)
- One knox token per device, stored hashed on the server and in the phone's secure storage.
- **30 days sliding:** every request moves the expiry 30 days forward, so a phone used at least once a month stays signed in. **No
  absolute limit** (A-13 dropped by you).
- At most **10 devices**: an 11th sign-in signs out the oldest (`MAX_DEVICES_PER_USER`).
- Signed out everywhere by: a password reset, "sign out all devices", deleting the account (other devices then hear
  `account_deleted` and wipe that account's data, G26). One device: Log out, or "sign out" next to it on the Devices list.
- The token is only ever sent to our own server's address (F10d).

### 20.6 Notices you get by email
New Google sign-in to an existing account (F7c) · 3 wrong sign-in codes (F7b) · code sign-in paused (F7b) · someone tried to sign
up with your email, at most once a day (F8d) · Google connected (F6c). No marketing emails, ever (CASL).


---

## 21. "Please update" (app v2 ACC-5, P1-prep, 2026-12-11)

**Why:** once the app is in the stores, people keep old versions for months. If the server ever changes in a way an old app can't
handle, it needs a polite way to say "please update" instead of letting old phones break. A phone can only react to an answer it
already understands, so this had to be built into the very first published version.

**The flow:**
1. Every request the app sends to OUR server carries `X-App-Version: 1.0` (`AuthHeaderHandler`; the number is
   `ApplicationDisplayVersion` in the `.csproj`). Signed in or not. Never to other sites.
2. The server's `AppVersionMiddleware` (`inventory/app_version.py`, runs before any view) compares it with `MIN_APP_VERSION`
   from `.env`. Versions are compared **as numbers** (`10.0` is newer than `9.0`; as text it would look older).
3. Too old → `426 {"error": "Please update the app to keep going.", "code": "app_update_required"}`.
   Let through when: the switch is empty (normal), there's no header (Postman, scripts), or the header can't be read (logged; a
   typo must never lock real people out). Pages outside `/api/` (legal pages, admin) are never blocked.
4. The app sees the 426 (`AuthHeaderHandler`) → `SessionEvents.RaiseUpdateRequired()` → `UpdateRequiredPanel` (placed in
   `Routes.razor`, outside every layout, so it also covers Login) covers the screen until the app is closed.
5. The sync engine keeps every queued change **Pending** on a 426 ("Waiting for the app to be updated."), so nothing is lost or
   marked failed; it all goes through after the update.

**How to use it later:** put `MIN_APP_VERSION=1.3` in the server's environment when version 1.3 is the oldest one that still works,
restart the server. Remove it (or leave it at the oldest supported version) the rest of the time. A store button on the panel gets
added when the app is published.
