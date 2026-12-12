# Auth plan: Google sign-in, verified email, account linking, 2FA, legal, security

*Written 2026-11-21, updated 2026-11-22 with the user's answers (§10). Status: **approved, starting A1.***

**How we work on this (user, 2026-11-22):** Claude never edits code on the device. Claude only edits its own planning
markdown in `claude-notes/`. Code comes as **snippets** the user adds himself. Steps are small, each with a **mini test** so the
user sees progress and how the pieces connect. The logic stays as simple as possible: basic `if`s and plain steps, no
clever code. This is the user's first time building auth, so every snippet explains what it does and why.

This is the main plan. It's written from the MAUI app's point of view, and each step also lists the Django work it needs.
The backend detail (models, endpoint bodies and replies, settings, libraries) is in **`02-backend-auth.md`**.
When a step is built, its plain-English flow goes in **`03-auth-flow-explained.md`** (working-rules §5).

---

## 1. What changed since the first draft (and does it still scale?)

| New fact | What it changes |
|---|---|
| **The Django web app is being retired.** Only `/api/` stays, and the MAUI app is the only client. | Everything about website login is **removed**: website 2FA, website lockouts, the website deletion page with login. The API can drop `SessionAuthentication` (only browser pages needed it), which also removes CSRF/cookie concerns from the API. **Less to build and less to attack.** |
| **New accounts are activated by a button in an email; every sign-in after that needs a code emailed to that address.** | Two steps, built **before** Google: A4 (activation button) and A5 (sign-in code). Every account then has a real, proven email, which is also what password reset and safe Google linking need. |
| **Only one real user's data matters.** | No migration system for existing users. Your account gets fixed up once (§7), and test accounts can be deleted. |
| **I read the real code this time.** | Some items moved, some are already done (the token is already in `SecureStorage`), and some urgent problems were found (§2). |

**Does it still scale?** Yes, and it's simpler than before. The design was already API-only for the app:
Google sign-in goes through Django endpoints, tokens are per device, and limits and the audit log live in the API.
The one thing the retired web app *did* give us was a place to host public pages. Google, Google Play and Apple
still need a **homepage, privacy policy, terms and an account-deletion page on a public website you own** (§S5).
Those become a tiny **static site** (plain HTML, no login, no Django). The API itself doesn't need to serve any pages,
apart from one small "you can close this window" page used during Google sign-in.

Growing past one user: tokens are per device and hashed, rate limits use a shared cache (works with several server
workers), and emails go through a real email provider. Nothing in the plan assumes a single user.

---

## 2. Problems found in the current code (fix first: step A1)

These are real security problems, not style.

1. **`api_login` prints every password to the server log.**
   `print(f"LOGIN ATTEMPT — username={username!r} password={password!r}")   # TEMP DEBUG` in `api_views.py`.
   On Render, logs are kept and visible in the dashboard. **Delete this line now.** If this ran on Render with your real
   password, change that password.
2. **`SECRET_KEY` is typed directly into `settings.py`, and that file is in git** (`.gitignore` only ignores `.env`).
   So the key is in your git history forever. Move it to `.env` / Render env vars and generate a **new** one. The old
   one counts as leaked.
3. **`DEBUG` defaults to `True`** and **`ALLOWED_HOSTS = ["*"]`.** If the `DEBUG` env var is ever missing on Render, the
   server shows full error pages (code, settings) to anyone.
4. **Android `allowBackup="true"`.** Android can back up app data to the cloud. That should never include the SecureStorage
   file or the `local_cache_u*.db3` files. Set `allowBackup="false"` (simplest), or add backup rules.
5. **`network_security_config.xml` allows plain `http://`** to `10.0.2.2` and `192.168.1.50`. That's fine for debugging, but a
   release build should allow **no** plain http. Make it a debug-only file.
6. **The release `ApiConfig.BaseUrl` is a placeholder** (`your-deployed-domain.com`). It gets a real `https://` address in S1.
7. **The app never reacts to a 401.** If the token stops working (revoked or expired), every call just fails.
   Step A3 adds this.
8. **`idempotency.py` also has a `# TEMP DEBUG` print.** Harmless, but remove it while you're there.
9. **Rule for later:** never put `@idempotent` on an auth endpoint. It saves the whole reply in `ProcessedRequest`, which
   would store login tokens in plain text in the database.

Already good: the token is stored in `SecureStorage` (`SecureTokenStore`), every API view requires a login by default,
and every query is filtered by `request.user`.

---

## 3. The big ideas (read before the steps)

### 3.1 Django is the middleman for Google (and later Apple)

The phone never talks to Google's token service and never holds a Google secret.

```
 MAUI app                       Django API (https)                 Google
 1. make a secret "verifier" + its fingerprint ("challenge"), and a random "state"
 2. open the phone's browser → /api/auth/google/start/?app_challenge=..&app_state=..
                                3. remember this attempt, send the browser on ──► Google account picker
                                4. Google sends the browser back → /api/auth/google/callback/?code=..
                                   swap the code for Google's ID token (Google secret stays here)
                                   check the ID token (signed by Google, for our app, not expired, email verified)
                                   find or create the user by Google's permanent user id ("sub")
                                   make a ONE-TIME code (works once, for 60 seconds, only with the app's verifier)
 5. browser → vividlyhooked://auth/callback?code=<one-time>&state=..   (opens the app)
 6. app checks state matches, POSTs /api/auth/exchange/ {code, verifier}
                                7. fingerprint(verifier) == saved challenge? → issue this device's login token
 8. token → SecureStorage (same as today)
```

**Why this way:**
- **No secret in the app.** Anything inside an APK can be pulled out.
- **Google has blocked custom-scheme redirects (`myapp://`) for new Android sign-in setups by default**, because a fake app
  can register the same scheme. Here, Google only ever redirects to your **https** Django address. The custom scheme only
  carries the one-time code, which is **useless without the verifier** that never leaves your app's memory. (This is the
  standard "PKCE" trick, used for the app↔Django hop.)
- **The same flow works on Android, iOS and Windows**, and later for Apple on Android.
- **Every way of signing in ends at one Django function**, `issue_device_session(...)`. So limits, the audit log, new-device
  emails and the devices list work the same for password, Google and Apple.

*Not chosen:* `django-allauth`. It's good, but it hides most of the flow inside the library, and you want to be able to
read and rewrite every line. Instead the plan uses small, trusted pieces: `google-auth` (checks Google's tokens),
`django-rest-knox` (tokens), `django-axes` (lockouts), DRF throttles, and Argon2. **Rule: no hand-written crypto.**
Only `secrets`, `hashlib`, `hmac.compare_digest` and these libraries.

*Possible later upgrade:* Android's native "Sign in with Google" bottom sheet. It would POST Google's ID token to one more
endpoint that reuses the same checks. Not needed for launch.

### 3.2 Tokens: from "one forever token" to "one token per device"

Today: DRF `authtoken`, one token per user, it **never expires**, and it's stored **readable** in the database.
After A3: **Knox** tokens, one per phone, stored **hashed**, expiring after **30 days of not being used**. Every time the app
talks to the server (opening the app, syncing, any page), the 30-day clock restarts. So someone who uses the app at least once a
month **never gets signed out**; only a phone left unused for 30 days in a row does. You can also sign out one device or all of them. The header stays `Authorization: Token ...`, so
`AuthHeaderHandler` keeps working as is.

### 3.3 Activation button, then a code on every sign-in

- **A4: activate your account.** Signing up sends an email with an **"Activate your account"** button. Tapping it opens a
  small "Your account is activated, go back to the app and sign in" page. Until then, the account can't sign in. The app
  shows "Check your email to activate your account" with a **Resend email** button.
  - *Why a button here:* it's the familiar pattern for new accounts, and it's simple. The app doesn't have to wait or poll.
    The user taps the button, goes back to the app and signs in normally.
  - Google sign-ups skip this, because Google has already proven the email (`email_verified` in Google's token).
- **A5: a code on every password sign-in (2FA).** Right username + password → the server emails a **6-digit code** → the user
  types it in the app → token. The code expires in 10 minutes and allows 5 wrong tries.
  - **This doesn't mean a code every day.** The code is only asked for when a phone **signs in**. After that, the 30-day sliding
    token (§3.2) keeps the phone signed in while it's used. That's why a separate "trust this device for 30 days" switch isn't
    needed: the token already is the trust, and it refreshes with activity.
  - Email codes stop the common attacks (reused passwords, guessing, bots). They're weaker than an authenticator app, because
    whoever controls the email gets the code, so an optional authenticator app can come later.
  - **Google sign-ins don't get an extra code.** It would go to the same Gmail inbox, so it adds nothing. Google's own 2-step
    protects that path.

### 3.4 Account linking: by Google's user id, never by matching email

If Google sign-in auto-joined accounts whenever the emails matched, someone who registered *your* email first could get
your account. Rules:
1. Match Google accounts by Google's permanent id (`sub`), **never** by email.
2. **Connect Google from Settings** (you're signed in, you re-enter your password, then do Google sign-in): safe.
3. **Google sign-in finds an existing account with that email:** "An account with this email already exists. Sign in with
   your password to connect Google." Password (+ code once 2FA exists), then connected: safe.
4. **Disconnect** only if another way in remains (a password, or another provider).

Once A4 makes every email proven and unique, rule 3 can't be abused either.

---

## 4. Setup tasks you do yourself (not code)

| # | Task | Needed before |
|---|---|---|
| S1 | **Buy a domain** (e.g. `vividlyhooked.ca`). Point `api.<domain>` at the Render service. Add Google Search Console verification (a DNS TXT record). | A7 (Google needs https on a domain you own) |
| S2 | **Email provider**: the service that actually sends the app's emails (activation links, sign-in codes). Django can't reliably send email by itself, and a personal Gmail used from a server gets blocked or lands in spam. You sign up with a provider (Postmark, Resend, Amazon SES, Mailgun, Brevo…), it gives you SMTP settings, and Django sends through it. Send from `no-reply@<domain>`. Add **SPF, DKIM, DMARC** DNS records, or codes land in spam. Dev uses Django's console email (codes print in the terminal). | deploying A4 |
| S3 | **Google Cloud dev project** (`vividlyhooked-dev`): consent screen **External / Testing**, scopes **only** `openid email` (G-f: `profile` dropped 2026-11-28), add your Gmail(s) as **test users**, create a **"Web application"** OAuth client (*not* Android, because Django is the client), redirect URI = your ngrok address + `/api/auth/google/callback/`. Put the client id and secret in `.env`. **Never in the MAUI project.** | A7 |
| S4 | **ngrok reserved domain** for dev, used as the app's Debug `BaseUrl` during auth work. The Android emulator's browser can't reach `10.0.2.2` the way Google needs, and Google needs a fixed https redirect address. Use an emulator image **with Google Play**. | A7 |
| S5 | **Public static site** on `<domain>` (free hosts: Cloudflare Pages, GitHub Pages, Render static site): **Home** (what the app is, not just a login page), **Privacy Policy**, **Terms**, **Delete your account** (how to do it in the app + a request form/email for people who can't sign in), **Support**. The app links to these. | A11 (publishing) |
| S6 | **Google Cloud prod project** + brand verification (§A11). | going public |
| S7 | **Google Play Console**: Data safety form, privacy URL, account-deletion URL, reviewer login. | publishing |

**Your question "how do we give Google a privacy policy URL when it's an app?"** It's answered by S5: the policy lives on
your website, and the app just links to it. Google, Play and Apple all ask for exactly this.

---

## 5. Steps (small, reviewable, in order)

Each step: plan detail → build → user review/run-test → update `project-status.md`, `decisions-log.md`, and the flow doc.

| Step | What | Depends on |
|---|---|---|
| A0 | This plan, approved | — |
| A1 | Urgent clean-up (§2): password print, secret key, DEBUG/hosts, Android backup + debug-only http | — |
| A2 | Retire the Django web app (unmount pages, drop SessionAuthentication) | A1 |
| A3 | Knox tokens + devices + logout endpoint + **app reacts to 401** | A1 |
| A4 | **Activate account by email button** (signup + "not activated" sign-in message + resend) | A3, S2 to deploy |
| A5 | **Code on every password sign-in** (2FA) | A4 |
| A6 | Your real account fix-up (§7) | A5 |
| A7 | **Google sign-in** | A3, S1, S3, S4 |
| A8 | Linking: Connect/Disconnect Google in Settings, "account already exists" flow | A7 |
| A9 | Account & Security page: devices, change/forgot password, delete account, download my data, terms re-accept | A5 |
| A10 | Security sweep: lockouts, rate limits, audit log, alert emails, Argon2, headers, admin | A3–A9 |
| A11 | Legal pages + Google verification + Play forms + reviewer account | S5–S7 |
| A12 | Sign in with Apple ⏸️ later (explained in §8) | Mac + Apple Developer account |

Rate limits: each new auth endpoint gets a basic limit **the day it's built** (an unthrottled login endpoint is the first
thing bots find). A10 is the full sweep.

### A1: Urgent clean-up
Split into mini-steps, each with its own test:
- **A1a** (Django): delete the password `print`, `SECRET_KEY` from `.env` (new key), `DEBUG` defaults to False, `ALLOWED_HOSTS` from `.env`.
- **A1b** (Django): remove the idempotency debug print; run `check --deploy` and read the warnings together (most get fixed later, at deploy time).
- **A1c** (MAUI): `allowBackup="false"`; plain-http rules only in Debug builds.

**Django:** delete the password `print`; `SECRET_KEY` from env (new key); `DEBUG` default `False`; `ALLOWED_HOSTS` from env;
remove the idempotency debug print. Run `python manage.py check --deploy`.
**MAUI:** `allowBackup="false"` in `AndroidManifest.xml`; plain-http rules only in Debug builds.
**Test:** app still logs in locally; Render still serves the API.

### A2: Retire the web app
**Django:** stop mounting `inventory.urls` (the HTML pages) in the project `urls.py`; remove `SessionAuthentication` from
`REST_FRAMEWORK`; remove the `active_market` context processor. *Don't delete* `services.py` functions the API still uses
(`create_pattern_files`, `process_csv_upload`). Deleting the templates, `views.py` and `forms.py` can be a later tidy-up
commit once you're sure. **Admin:** keep it for now (handy for fixing your account) at a non-default URL, then lock it down in A10.
**MAUI:** nothing.
*Timing is your call.* Nothing else in this plan waits on A2 except "no website parity work".

### A3: Knox tokens + reacting to 401
**Django** (02 §3): add Knox (30-day sliding expiry, max 10 devices), a `DeviceSession` row per token (device name, platform,
how they signed in, last seen), and the shared `issue_device_session()`. New endpoints `auth/logout/`,
`auth/logout-all/`, `auth/sessions/` (list), `auth/sessions/<id>/` (revoke). `login/` and `signup/` return Knox tokens. Remove
`rest_framework.authtoken` (everyone signs in once more).
**MAUI:**
1. `LoginRequest` / `SignupRequest` also send `DeviceName` (`DeviceInfo.Name`) and `Platform` (`DeviceInfo.Platform`).
2. `AuthHeaderHandler`: when a reply is **401** and the request *had* a token, clear the token and raise an
   `IAppStateService.SessionExpired` event. `MainLayout` listens and goes to `/login` with "Your session ended, please sign
   in again." (Not for `login/` itself.)
3. **Caching rule:** a 401 is **not** a logout. The token is cleared, but **the user's cache file and outbox stay**
   (`UserSession` keeps the user id). `SyncEngine` pauses while there's no token, which it already does because calls just fail.
   When the **same** user signs back in, the outbox drains as normal. A **different** user gets their own file (existing Step 11 behaviour).
4. `LogoutAsync`: call `auth/logout/` first (best effort, ignore if offline), then the existing cleanup.
**Test:** sign in on two devices, revoke one from the other (Postman for now), and the revoked one returns to Login with its outbox intact.

### A4: Activate account by email button
**Django** (02 §4):
- Signup **requires** an email, checks it looks like an email and **isn't used by another account** (any upper/lower case),
  creates the user as **not activated**, and emails an **"Activate your account"** button. **No token.**
  Reply: `{status: "activation_sent", email_hint: "j•••@gmail.com"}`.
- The button opens `auth/activate/<token>/` in the browser: it marks the account activated and shows a tiny
  "Account activated, go back to the app and sign in" page. The link works once and expires after 24 hours.
- Signing in to a not-activated account (right password) replies `403 {status: "not_activated", email_hint}` instead of a token.
- `auth/activate/resend/` `{username_or_email}` sends a fresh link. The reply is always the same, so it never reveals whether
  an account exists. Max 1 email a minute and 5 an hour.
- Allowed: signing in with **username or email**, since emails are now unique.
**MAUI:**
1. `Signup.razor`: email required, plus a Terms/Privacy checkbox (required; the server records which version you agreed to).
   On success → new `CheckEmail.razor` page.
2. New `CheckEmail.razor` (`/check-email`): "We sent an activation link to j•••@gmail.com. Tap it, then come back and sign in."
   Buttons: **Go to sign in** and **Resend email** (greyed out for 60 seconds after each send).
3. `Login.razor`: if the server says `not_activated`, show that same message with **Resend email**.
4. `AuthService`: `SignupAsync` returns "activation sent" instead of signing in. `LoginAsync` can return "not activated".
   New `ResendActivationAsync`.
**Mini tests:** sign up → no token, the email (in the Django terminal while in dev) has the link → sign in before tapping it gives
"not activated" → tap the link → page says activated → sign in works. Tap the same link again → "this link was already used".

### A5: Code on every password sign-in (2FA)
**Django** (02 §8): `login/` with the right password (activated account) emails a 6-digit code and replies
`{status: "code_required", challenge_token, email_hint, resend_in: 60}`, **still no token**. `auth/login/verify/`
`{challenge_token, code, device_name, platform}` → token (through `issue_device_session`). Code rules: expires in 10 min,
5 wrong tries kills it, resend after 60 s, max 5 emails an hour, stored only as a hash.
**Reviewer account** (needed in A11): store reviewers can't get your emails, so one flagged demo account (fake data only) accepts
a fixed code from an env var, only while `REVIEW_ACCOUNT_ENABLED=True`. Turn it off after review.
**MAUI:**
1. New `VerifyCode.razor` (`/verify-code`): "We sent a code to j•••@gmail.com", one input
   (`inputmode="numeric" autocomplete="one-time-code" maxlength="6"`), **Verify**, **Resend** with a countdown from the server's
   `resend_in`, and "attempts left" from the server's reply. Later reused for forgot-password and "confirm it's you".
2. `AuthService.LoginAsync` can return "code required". The `challenge_token` is kept **in memory only**: if the app closes, you
   sign in again (on purpose). New `VerifyLoginCodeAsync`, `ResendLoginCodeAsync`.
3. `ReadAuthResponse` stays the one place that saves a token (`_session.SetUser` first, as today).
**Mini tests:** sign in → code page → code from the Django terminal → Home. Wrong code shows attempts left; 5 wrong → "start
again". Resend is greyed out for 60 s. Close the app and reopen → still signed in (token), **no new code**.

### A6: Your account
See §7. Done by hand once, no feature code.

### A7: Google sign-in
**Django** (02 §5): models `OAuthAttempt`, `LoginCode`, `SocialIdentity`; endpoints `auth/google/start/`,
`auth/google/callback/`, `auth/exchange/`. Rules: check Google's token with `google-auth` (signature, our client id,
issuer, expiry, `nonce`), require `email_verified`. New Google user → account with **no password** and email verified.
Known Google id → sign in. Email already used by another account → **`link_required`, no sign-in** (A8).
**MAUI:**
1. **Callback registration (Android):** a small `WebAuthenticatorCallbackActivity` subclass in `Platforms/Android`
   for `vividlyhooked://auth`. iOS: URL type in `Info.plist` (later).
   **Windows:** MAUI's `WebAuthenticator` doesn't work on Windows (known open issue), so **Windows shows password sign-in
   only for now**. Add WinUIEx's version later if you want it on Windows.
2. New `Auth/Pkce.cs`: `CreateVerifier()`, `ChallengeFor(verifier)`, `CreateState()`. Plain methods, using `RandomNumberGenerator`
   and `SHA256`, each commented.
3. New `IGoogleSignInService` / `GoogleSignInService`: builds the start URL, calls `WebAuthenticator.Default.AuthenticateAsync`,
   checks `state`, posts `auth/exchange/`, and returns signed in / link required / cancelled / error. Closing the browser =
   cancelled, with no error message. The verifier is never logged.
4. `Login.razor` + `Signup.razor`: **"Continue with Google"** button that follows Google's button rules (official "G" logo and
   wording; reviewers check this), then "or", then the existing form. Footer links to Terms + Privacy (open with `Browser.OpenAsync`).
5. Friendly errors only: "Google sign-in was cancelled", "That Google account isn't allowed yet" (Testing mode),
   "Something went wrong, please try again". Never raw server text.
**Test:** emulator, a test Gmail → Home with your products; a non-test Gmail is refused cleanly; a tampered `state` is refused.

### A8: Linking
**Django** (02 §6): `auth/link/google/ticket/` (signed in + password re-entered → a single-use 5-minute ticket; needed because the
browser can't carry the app's token), callback with `intent=link`, `auth/link/confirm/` for the "already exists" case,
`DELETE auth/identities/google/`. An email is sent on every connect and disconnect.
**MAUI:** Settings → **Connected accounts** (Google: connected or not), Connect (asks for password), Disconnect (disabled if it's
the only way in: "Set a password first"). New `LinkAccount.razor` for "An account with j•••@gmail.com already exists, enter its
password to connect Google." Google-only users can **set a password** (email code first).

### A9: Account & Security page
**Django** (02 §7): extend `me/` (`activated`, `has_password`, `identities`, terms versions), change password (revokes other
devices), forgot password (code → new password → **all** devices signed out), change email (code to the new address, notice to the
old one), **delete account**, **download my data**, terms accept.
**MAUI:** new `Account.razor`:
- Email (verified badge) / change email
- Change or set password
- Connected accounts (A8)
- **Signed-in devices**: "This device", revoke each, "Sign out everywhere else"
- **Download my data**
- **Delete account**: explains what's deleted, **shows how many unsent changes will be lost** (outbox count), password/code
  re-check, type `DELETE` to confirm, then wipes everything local (DB file, photos, pending files, SecureStorage) and goes to Login
- Privacy / Terms / Support links
- Login page gets **"Forgot password?"** (the reply never says whether an email exists)
- "We've updated our Terms" screen if `me/` shows an older accepted version
*(Google Play requires in-app account deletion **plus** a web way to ask for it, which is S5's page. Apple requires in-app deletion too.)*

### A10: Security sweep
Details and values in 02 §9.

| Measure | Values (changeable) |
|---|---|
| Lockout (`django-axes`) on username + IP | 5 wrong passwords → 15 min; clears on success; same message whether the username exists or not |
| Per-username daily cap (slows many-IP attacks on one account) | 20 failures/day → email the owner |
| Rate limits (DRF throttles) | login 10/min per IP; code check 10/min; code send 5/hour; signup 5/hour per IP; Google 20/min; password reset 5/hour; export 3/day; normal API 1000/hour per user |
| Real client IP behind Render's proxy | trust exactly 1 proxy hop, or limits hit everyone (or can be faked) |
| Argon2 passwords, min 12 characters | old hashes upgrade on next sign-in |
| Audit log (`AuthEvent`) | sign-ins, failures, codes, lockouts, connect/disconnect, password changes, revokes, deletes; kept 90 days |
| Alert emails | new device, password changed, email changed (to the old address), Google connected/disconnected, account deleted |
| Admin | non-default URL, staff only, authenticator code for staff (`django-otp`) or IP-restricted |
| HTTPS settings | SSL redirect, HSTS, secure headers; `check --deploy` clean |
| Logs | a filter that blanks passwords, codes, tokens, verifiers, tickets |
| Dependency checks | `pip-audit`; `dotnet list package --vulnerable` (the SQLite advisory already in `decisions-log.md`) |
| **Private media** (flag) | photos and pattern files are public to anyone with the URL; move behind auth / signed links (own mini-plan) |

### A11: Legal + publishing

> I'm not a lawyer, and this isn't legal advice. Nothing makes an app "safe from all lawsuits". What this step does is cover
> what stores and regulators actually check: clear policies, honest disclosures, consent records, deletion, security and a
> breach plan. Before taking **paying** users, have an Alberta lawyer review the Privacy Policy + Terms once (flat-fee
> packages are common), and ask whether to incorporate so business liability isn't personal.

**Privacy Policy (on the S5 site), in plain language:**
- Who you are, and a privacy contact email.
- **What's collected:** username, email, password hash; from Google: name, email, Google id (`sub`) (no profile photo); what the
  user enters (products, photos, patterns, markets, sales, expenses, customer age *bracket*); security data (IP, device name,
  sign-in times). No ads, no tracking, no selling, no analytics SDKs. Say so explicitly.
- **Why:** run the app, secure accounts, send security/service emails.
- **Service providers + where data is stored:** Render (hosting), Neon (database), the email provider, Google (sign-in), and later
  Apple and Square. Name the country (probably the US). Canadian privacy law expects you to be open about storage outside Canada.
- **Google data section:** Google data is only used to sign you in and identify your account. It's never sold or shared, and never used for ads.
- **Keeping data:** until deletion; deleted accounts purged within 30 days (plus database backup retention, check Neon's);
  security logs 90 days.
- **Your rights:** access (download), correction, deletion, withdrawing consent, and who to complain to (federal Privacy
  Commissioner / Alberta OIPC).
- Security summary, **18+ only** (the app is a business tool for adults; Square also requires 18+), and how changes are announced (version + date, re-accept in app).

**Terms of Service:** what the service is, account responsibilities, acceptable use, **users own their data**, "as is" / no
warranty, limitation of liability, suspension for abuse, termination/deletion, not a payment processor, Alberta law, contact.

**Cookies:** the app uses none (only Google's own cookies inside the browser during sign-in), and the static site needs none.
A short line in the Privacy Policy is enough. No banner.

**Consent records:** the server stores the terms/privacy version, the time and the IP when you agreed (A4 signup, A9 re-accept).
Old policy versions stay up at stable URLs.

**Breach plan (one page, written now):** under PIPEDA (the federal privacy law), a breach with a "real risk of significant harm"
has to be reported to the Privacy Commissioner, the affected people have to be told, and a record of **every** breach has
to be kept for 24 months. Alberta's PIPA has its own reporting rule. The plan covers how you'd notice, the "sign everyone out"
command (02 §3), rotating secrets, and the email template. *Confirm these duties in the lawyer review.*

**Google production:** new `vividlyhooked-prod` project, same 3 scopes, Web client with
`https://api.<domain>/api/auth/google/callback/`, branding (name, logo, support email, home/privacy/terms URLs),
**authorized domain** = `<domain>` (verified in Search Console with a project owner's account). The homepage must describe the app
and link the privacy policy at **the same URL** as the consent screen. Then **Publish** and submit for **brand verification**.
Only basic scopes are used, so there's no security assessment or demo video. Then swap the client id/secret in Render.

**Google Play:** Data safety form (email, name, user ids, IP/device for security, photos/files; encrypted in transit; deletion
offered + the S5 URL), privacy URL in the listing and in the app, "App access" with the reviewer account (A5), release build
with no plain http and no debug URLs.

---

## 6. Where things go in the MAUI project (copying existing layout)

| New / changed | Folder |
|---|---|
| `Pkce.cs` | `Auth/` (next to `SecureTokenStore`) |
| `IGoogleSignInService` / `GoogleSignInService` | `Services/Account/` |
| `IAccountService` / `AccountService` (devices, password, delete, export, identities) | `Services/Account/` |
| `AuthService` (three-way results, verify/resend, logout endpoint) | `Services/Account/` (changed) |
| Request/reply models (`VerifyCodeRequest`, `AuthResult`, `ChallengeResponse`, `DeviceSessionModel`, `IdentityModel`...) | `Models/Account/` |
| `AuthHeaderHandler` (401 → `SessionExpired`) | `Http/` (changed) |
| ~~`CheckEmail.razor`~~ (removed in F9c, Stage 9), `VerifyCode.razor`, `LinkAccount.razor`, `ForgotPassword.razor`, `Account.razor`, `TermsUpdate.razor` | `Components/Pages/` (auth pages use `AuthLayout`) |
| `GoogleCallbackActivity.cs` | `Platforms/Android/` |
| `ApiConfig` (ngrok in Debug, real domain in Release) | `Configuration/` (changed) |

Code style as always: interfaces first, `(bool Success, X? Result, string? Error)` style returns, plain `if`s, NLog, and
comments that explain why.

---

## 7. Your real account (A6): manual, one time

1. **Before deploying A4:** in Django admin, make sure your account's email is correct (you'll need it to get the code).
2. Delete the throwaway test accounts in admin, or just leave them: not activated, so they can't sign in.
3. Mark your account **activated** by hand in Django admin (tick the box on its `UserSecurity` row), since you can't tap an
   activation link for an account that already exists. Then sign in with your password → code email → enter it → Home.
4. After A7/A8: Settings → Connected accounts → **Connect Google**. This uses the normal safe linking flow, so there's no hand-editing
   of database rows. (Fallback if anything goes wrong: create the `SocialIdentity` row in admin with your Google `sub`, which shows
   in the server log on a sign-in attempt.)
5. Your outbox/cache: A3 resets tokens, so you'll sign in once. The same user id means your cache file and any queued changes stay.

---

## 8. Sign in with Apple ⏸️ (explained now, built later)

**Not yet.** It needs a Mac and the Apple Developer Program ($99 USD/year), and you can't test it yet.

**Why you'll need it:** Apple's App Store rule 4.8 says that if an app uses a third-party login (like Google) for the main
account, it must also offer an equivalent option that limits data to name + email, lets the user hide their email, and doesn't
track them for ads. **Sign in with Apple meets all of that**, so in practice: **Google on iPhone means Apple on iPhone too.** Your
own username/password doesn't count as that option.

**How it works:**
- Same idea as Google (OpenID Connect). You get an **identity token** (a signed JWT). Django checks it against Apple's public
  keys: issuer `https://appleid.apple.com`, audience = your app's bundle id (iPhone) or **Services ID** (Android/web), expiry, nonce.
- The permanent user key is **`sub`**. Same rule as Google: match on `sub`, never on email.
- **Name and email only come the first time** someone signs in to your app. Save them right then, or you never get them again.
- **"Hide My Email":** users can give you a forwarding address `…@privaterelay.appleid.com`. **Your code emails only reach those
  addresses if your sending domain is registered in Apple's Private Email Relay settings** (with SPF/DKIM). If you skip this,
  emails silently vanish.
- **iPhone:** MAUI's `AppleSignInAuthenticator` shows Apple's native Face ID sheet. The app posts Apple's token + code to
  `auth/apple/native/`, and Django checks it and calls `issue_device_session`. No browser needed.
- **Android:** the **same middleman flow as Google** (`auth/apple/start/` → Apple → `auth/apple/callback/`). The one difference is that
  Apple sends the callback as a **form POST**, not a GET.
- **Apple's "client secret"** is a short-lived JWT that Django signs with a downloaded `.p8` key (valid max 6 months), made on demand.
- **Deleting an account** that uses Apple: you must call Apple's **token revoke** endpoint, so at sign-in Django saves Apple's
  refresh token **encrypted**.
- **Apple server notifications:** Apple can tell your server when a user stops using Apple sign-in with your app or deletes
  their Apple account. Django then signs them out / unlinks.

**What the earlier steps already prepare:** `SocialIdentity.provider` has a slot for `apple`; the middleman models work for
any provider; `issue_device_session` is shared; the linking rules don't care which provider; account deletion calls
`revoke_provider_tokens(user)` (does nothing for Google, calls Apple's revoke later); the Privacy Policy gets Apple added
when it ships.

---

## 9. Test checklist (per step, then everything before publishing)

- [ ] No password in any log (server and app); `check --deploy` clean; new `SECRET_KEY` from env
- [ ] Release build: no plain http, real https `BaseUrl`, `allowBackup=false`
- [ ] Token hashed in the DB; expires after idle; revoke one device → that device lands on Login **with its outbox kept**
- [ ] Same user signs back in → outbox drains; a different user → separate cache
- [ ] Signup: no token; sign-in before activation → "not activated"; activation link works once, expires in 24 h; duplicate email refused
- [ ] Every password sign-in → code; code ×5 wrong → dead; resend 60 s; reopening the app does **not** ask for a new code
- [ ] Google: test user in; non-test user refused; bad `state` / reused one-time code / wrong verifier / code after 60 s all refused
- [ ] Google with an email of an existing account → `link_required`, **not** signed in
- [ ] Connect/disconnect rules; same Google on two accounts refused; disconnecting the last way in is refused
- [ ] Forgot password signs out all devices; change password signs out the others
- [ ] Delete account: server data + files gone, local data gone, unsent-changes warning shown
- [ ] (A5) reviewer account works only while enabled
- [ ] (A10) 5 wrong passwords → locked; limits answer 429; real IP logged correctly
- [ ] (A11) legal pages live; Google brand verification approved; Play forms match reality

---

## 10. Decisions (answered 2026-11-22)
1. **Domain:** any. Pick one when doing S1 (e.g. `vividlyhooked.ca` / `.com`). Nothing before A7 needs it.
2. **Email provider:** explained to the user (a service that actually sends the app's emails, see S2). Choose one before
   deploying A4. Dev uses Django's console email, so building can start without one.
3. **Activation:** a **button** in the email for new accounts (A4); a **code** on every sign-in (A5).
4. **Staying signed in:** the token refreshes with any activity and expires after **30 days of complete inactivity** (A3).
   The sign-in code is only asked for when signing in, so no separate "trust device" switch.
5. **Retiring the web pages (A2):** later. Not now.
6. **Minimum age: 18** (recommended). Square requires its account holders to be 18+, the app handles sales/money, and an
   adults-only business tool avoids extra rules around minors' data and consent. Users confirm "I'm 18 or older" at signup
   (checkbox next to the Terms checkbox). Confirm in the lawyer review.
