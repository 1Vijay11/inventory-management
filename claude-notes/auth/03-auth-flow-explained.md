# Auth flow, explained in plain English

*For the user to read, question and rewrite in his own words. Updated after each auth step.*
*Covers so far: **A1 (clean-up), A3 (tokens, logout, devices, 401) and A4 (activate by email)**. A5 onward gets added as it's built.*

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

---

## 9. Gotchas met along the way
- **`KNOX_TOKEN_MODEL = 'knox.AuthToken'`** must be in `settings.py` once any model points at knox's token table, or
  `makemigrations` crashes (`'Settings' object has no attribute 'KNOX_TOKEN_MODEL'`).
- **Razor `@inject` name = type name** confused the compiler (`SessionEvents SessionEvents`). Inject it under a different name:
  `@inject SessionEvents Sessions`.
- **Never put `@idempotent` on auth views.** It saves the reply in `ProcessedRequest`, which would mean saving tokens.
- `request.auth` is `None` for browser-session requests (the old web pages), so `api_logout` checks it first.

---

## 10. Flow: signing up and activating (A4)

**New pieces:** `UserSecurity` (one row per user: `activated`, `email_key`, terms version, 18+), `ActivationLink` (one per email
sent; only the **hash** of the link's secret is stored), helpers `get_user_security`, `hash_secret`, `hide_email`,
`send_activation_email`, `simple_page`; app: `AuthStatusResponse`, `CheckEmail.razor`, `AuthService.PendingActivationUsername`.

```
Signup.razor (both boxes ticked) ──► AuthService.SignupAsync
    POST /api/signup/ {username, email, password, password_confirm, accept_terms, confirm_18_plus}
        api_signup: checks (username free, email valid + not used in ANY capitals, passwords, both boxes)
          → in ONE transaction: create User + UserSecurity(activated=False, email_key=lowercase, terms version + time, 18+)
          → send_activation_email: delete older unused links, new random secret, save its HASH (24 h), email the link
          → 201 {status: "activation_sent", email_hint: "t•••@example.com"}   (NO token)
    AuthService remembers PendingActivationUsername + hint (memory only) → /check-email

User taps the email button (any browser) → GET /api/activate/<secret>/
    activate_account: find link by hash(secret) → missing / used / expired? say so
      → used_at = now, UserSecurity.activated = True → page "Account activated, go back to the app"
      (the browser NEVER gets a login token: the user signs in from the app)

Login.razor ──► POST /api/login/
    api_login: 1. password wrong → 401 "Invalid credentials"   (same answer activated or not)
               2. password right but not activated → 403 {status: "not_activated", error, email_hint}
                  → app remembers who → /check-email
               3. activated → (A5: send a code) 

CheckEmail.razor "Resend email" (60-second countdown) ──► POST /api/activate/resend/ {username}
    resend_activation: ALWAYS {status: "sent_if_needed"}, so it never reveals whether an account exists.
      Only actually emails if: account found + has email + not activated + no email in the last 60 s.
```
**Why our own `activated` flag and not Django's `is_active`:** with `is_active=False`, `authenticate()` fails even with the right
password, so "wrong password" and "not activated" would look identical. Checking the password first means a stranger learns nothing.

**Why `email_key` is unique and lowercase:** one account per email, whatever the capitals. Google linking later depends on that.

**Dev email:** `EMAIL_BACKEND` = console, so emails print in the runserver terminal. Copy the link from the plain-text part
(the HTML part may wrap long lines with `=`).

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
                  hmac.compare_digest(saved hash, hash(code))  wrong → attempts+1 → "x tries left"
                  right → used_at = now → create_device_token (A3: 10-device cap, DeviceSession) → token
    AuthService.ReadAuthResponse saves it exactly as before (SetUser first, then token) → Home

"Resend code" ──► POST /api/login/resend/ {challenge_token}
    wait 60 s since the last email (429 + resend_in otherwise), max 5 emails per attempt,
    new code replaces the old one, tries reset, fresh 10 minutes
```
**Why a challenge AND a code:** the challenge proves "this device just typed the right password"; the code proves "this person can read
the account's email". Both are needed, so knowing just one gets nobody in.

**Why the app is NOT asked for a code every day:** the code is only asked for at **sign-in**. After that, the knox token (30 days since
last use, §4) keeps the phone signed in. So there's no separate "trust this device" switch.

**Why memory only:** if the app is closed on the code page, the challenge is gone and you sign in again. Nothing half-finished is saved on the phone.
