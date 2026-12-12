# A10: Security sweep, the mini-step plan

*Written 2026-11-22. Details and the original values are in `02-backend-auth.md` §9; this file splits the work into small steps,
each with its own mini test, in the order to build them. **User answered on 2026-11-24 (see "Decisions" at the bottom); A10a applied the same day.***

**Rules for every step (same as A3–A9):** simple code, every snippet explained, Claude applies it and shows every snippet,
notes updated after each step. All of it is backend except where marked **App**.

---

## What we found while writing this plan (read first)

1. **The "basic limit on each endpoint the day it's built" didn't happen.** Before A9e there were no throttle rates at all, so
   login, the code check, signup, forgot-password and the Google endpoints have **no rate limits today**. The codes still have their own
   5-tries limit, but a bot can ask for unlimited attempts. → A10a is first for this reason.
2. **`api_login` calls `authenticate(username=…, password=…)` without `request=`** (the other 5 calls already pass it). django-axes
   needs the request to know the IP. → fixed in A10b.
3. **No cache is configured**, so Django uses an in-memory cache **per process**. On Render, gunicorn runs several worker processes, so
   each would keep its **own** throttle count (a limit of 10/min becomes 10 × workers), and every deploy resets them. → A10a switches to a
   database cache (one shared count, survives restarts; nothing new to install).
4. ~~`requirements.txt` is missing packages~~ **Corrected 2026-11-24:** it's saved as UTF-16 (looked garbled when read as plain text), but it
   does list knox, google-auth and requests. pip detects the UTF-16 marker and reads it fine, so nothing to fix. New packages
   (django-axes, argon2-cffi) get added to it when their step is built.
5. 15 `print(...)` calls in `api_views.py`. Some include user ids or error details. → A10j moves them to `logging` with the secret-blanking filter.

---

## A10a: Rate limits on every auth endpoint + shared cache + requirements.txt

**What changes**
- `settings.py`:
  - `CACHES` → `django.core.cache.backends.db.DatabaseCache` (table `django_cache`, made once with `python manage.py createcachetable`).
  - `REST_FRAMEWORK['DEFAULT_THROTTLE_CLASSES'] = ['rest_framework.throttling.UserRateThrottle']` with `'user': '1000/hour'`.
    This covers every normal API view automatically; views that set their own `@throttle_classes` replace it.
  - `REST_FRAMEWORK['NUM_PROXIES']` from `.env` (`TRUSTED_PROXY_HOPS`: `0` on your PC, `1` behind ngrok or Render). DRF uses it to find the
    **real** IP in `X-Forwarded-For`. Wrong number = either everyone shares one IP (limits hit everybody) or anyone can fake their IP.
  - The rates from §9.2: login 10/min, code check 10/min, code send 5/hour, signup 5/hour, Google 20/min, password reset 5/hour, export 3/day.
- `api_views.py`: small throttle classes next to `ExportThrottle` (`LoginThrottle`, `CodeCheckThrottle`, …) and one `@throttle_classes([...])`
  line on each auth view:

  | Throttle | Views |
  |---|---|
  | `LoginThrottle` (per IP) | `api_login`, `google_link_confirm` |
  | `CodeCheckThrottle` (per IP) | `login_verify`, `password_reset`, `password_set`, `account_delete` |
  | `CodeSendThrottle` (per IP) | `login_resend`, `resend_activation`, `password_set_start`, `account_delete_start` |
  | `SignupThrottle` (per IP) | `api_signup` |
  | `GoogleThrottle` (per IP) | `google_start`, `google_callback`, `google_exchange`, `google_link_ticket`, `google_disconnect` |
  | `PasswordResetThrottle` (per IP) | `password_forgot` |
  | `ActivateThrottle` (per IP, 30/hour) | `activate_account` |
- Signed-in actions (`password_change`, `password_set_start`, `password_set`, `account_delete_start`, `account_delete`, `google_link_ticket`,
  `google_disconnect`) use `SensitiveActionThrottle` (**per user**, 20/hour): `AnonRateThrottle` skips signed-in users, so they need their own.
- `activate_account`, `google_start`, `google_callback` are plain Django views (they show browser pages), so they call a tiny
  `is_throttled(request, ThrottleClass)` helper instead of the decorator: same counts, same rates.
- An `EXCEPTION_HANDLER` rewords DRF's `{"detail": "Request was throttled…"}` into `{"error": "Too many attempts. Please wait 1 minute…",
  "resend_in": 60}`, so **no app change is needed**: every page already shows `error`, and the code pages already count down `resend_in`.

**Mini test:** Postman: send a wrong password 11 times in a minute → the 11th is **429**. Restart Django → still 429 for the rest of that
minute (the count is in the database now). The app keeps working normally (1000/hour is far above a sync burst).

## A10b: Lockouts (django-axes)  ✅ applied 2026-11-24

*As built:* every password check goes through one helper, `check_password(request, username, password)` → `(user, locked_out)`, which
asks axes first and passes axes the original Django request (`request._request`). One `lockout_response` is used by our views **and** by
axes' middleware. axes finds the IP with the same DRF logic as the rate limits (`get_client_ip`). The per-username "20 failures a day"
notice moved to A10c, because it needs the `AuthEvent` table.


**What changes:** `pip install django-axes`; settings as in §9.1 (5 wrong passwords for the same **username + IP** → locked 15 minutes,
cleared on success). `api_login` passes `request=` to `authenticate`. A small `lockout_response` returns JSON 429
"Too many wrong passwords. Try again in 15 minutes." Plus a per-username daily count in the cache: 20 failures in a day from any IPs →
record an `AuthEvent` marked **needs attention** (for the future admin dashboard's notification box) instead of emailing.
**Why username + IP, not username alone:** with username alone, a stranger could lock *you* out on purpose by typing your username wrong 5 times.
**Mini test:** 5 wrong passwords → 6th says locked (even with the right password). Wait 15 minutes, or `python manage.py axes_reset` → works.
**Note:** A10a's 10/min limit and A10b's lockout do different jobs: the limit slows bots spraying many usernames; the lockout protects one account.

## A10c: Audit log (`AuthEvent`)  ✅ applied 2026-11-24

*As built:* `AuthEvent` also has a `username` column (kept after an account is deleted, and filled for unknown usernames).
One helper `log_auth_event(request, event, user=, username=, metadata=, needs_attention=)` that never raises. Logged centrally where
possible: `check_password` (password_failed, locked_out ⚑, many_failed_passwords ⚑ at 20 in 24 h across all IPs) and
`create_device_token` (signed_in + `last_login`). Elsewhere: signup ⚑ (password + Google), account_activated, code_failed (all 4 code
checks), logout, logout_all, device_signed_out, google_linked, google_disconnected, password_changed / set / reset, terms_accepted,
data_exported, account_deleted ⚑. (⚑ = needs_attention.) Cleanup: `python manage.py cleanup_auth_rows`.


**What changes:** the `AuthEvent` model from §9.3 (user, event, IP, user agent, metadata, time, **`needs_attention`** for the future
admin dashboard's notification box) + migration; every sign-in also sets Django's `user.last_login` (knox doesn't), so the dashboard can
later count "active users" without any new table; a one-line helper
`log_auth_event(request, user, "login_success", {...})` called at: sign-in success/failure, code sent/failed, lockout, Google signed in /
linked / disconnected, password changed/set/reset, device signed out, logout-all, terms accepted, data exported, account deleted
(user id kept in metadata since the user row is gone). Read-only in admin. A `cleanup_auth_rows` management command deletes events older
than 90 days **and** old expired `EmailCode` / `ActivationLink` / `OAuthAttempt` / `AppLoginCode` / `LinkTicket` rows.
**Never stored in metadata:** passwords, codes, tokens, tickets, verifiers.
**Mini test:** sign in, fail once, change password → three rows in admin with the right IP. Run the cleanup command → old rows gone.

## A10d: Admin notices instead of new alert emails *(changed by the user's answer)*

The emails users already get stay (password changed, Google connected/disconnected, account deleted). **No new emails.** Instead, things
the admin should see are stored as `AuthEvent` rows with `needs_attention=True`: a lockout, 20+ failed sign-ins on one username in a day,
a new account, an account deleted. The future admin dashboard (A13) reads them for its notification box, alongside counts from the existing
tables (all users, new signups, not-yet-activated, active users from `last_login`).
*Claude's note for later:* a "New sign-in on <device>" email **to the account owner** is the one alert worth adding once real email sending is
set up (before launch): it's how a user finds out someone else got in.
**Mini test:** trigger a lockout → a needs-attention row in admin (Django admin is the stand-in until A13).

## A10e: Passwords (Argon2, 12 characters)  ✅ applied 2026-11-24

*As built:* `inventory/password_rules.py` (`PasswordCharacterRules`: capital + lowercase + number + special), min length 12, Argon2 first
in `PASSWORD_HASHERS`. **Signup now uses `check_new_password` too** (it had its own 8-character checks and skipped Django's validators).


**What changes:** `pip install argon2-cffi`; `PASSWORD_HASHERS` with Argon2 first and PBKDF2 kept after it (old hashes still work and are
upgraded silently at your next sign-in); `MinimumLengthValidator` `min_length: 12`; one small custom validator class
(`PasswordCharacterRules`) requiring **a capital letter, a special character, and one more rule (see the open question below)**. Only **new**
passwords must follow the rules; your current one keeps working. App: Signup / change / reset hints list the rules.
**Mini test:** sign in → in admin your password hash now starts with `argon2`. Try setting an 11-character password → refused.

## A10f: Close the forgot-password timing gap  ✅ applied 2026-11-24

*As built:* `send_in_background(function, *args, **kwargs)` (a daemon thread that prints failures and closes its DB connection).
`start_login_code` and `send_activation_email` got an `in_background=False` option; only `password_forgot` and `resend_activation` turn it
on. The database row is still saved before replying (the challenge must exist when the app sends the code back); only the slow part,
talking to the email server, moved. Sign-in codes stay in the foreground: there the user already proved the password, and an email
failure should be reported.


**What changes:** `password_forgot` and `resend_activation` send their email in a background thread, so the reply comes back just as fast
whether or not an email was sent. A tiny helper `send_in_background(function, *args)` using `threading.Thread(daemon=True)`, with errors
logged (they can't reach the user anyway: the reply is the same either way).
**Mini test:** Postman, forgot-password with a real email and with a made-up one → both reply in about the same time; the real one still prints the email.

## A10g: Server-side terms check *(user: yes)*  ✅ applied 2026-11-24

*As built:* `HasAcceptedTerms` (a DRF permission whose `message` is `{"status": "terms_required", "error": …}`) on the 36 inventory and
market views. App: `AuthHeaderHandler` spots a 403 `terms_required` → `SessionEvents.TermsRequired` → MainLayout refreshes the profile →
A9f redirect. `SyncEngine` keeps such rows Pending. **Also fixed a gap A10a opened:** `SyncEngine` treated **429** as "Failed"
(it would have landed on Sync Issues); it now waits and retries.


Today only the app enforces A9f. This step adds a permission class `HasAcceptedTerms` and puts it next to `IsAuthenticated` on the
inventory and market views (not on `/me/`, `terms/accept/`, logout, devices, export or delete). Old app versions or Postman then get
`403 {status: "terms_required"}`, and the app treats that like `terms_ok: false`.

## A10h: Admin *(deferred by the user)*

Not now. The plan: build a **custom admin dashboard (A13)** with a better UI and stats (user counts, signups, the needs-attention notices),
locked to admin users with a strong password; then **turn Django admin off completely**. Until then Django admin stays as it is
(staff-only, and A10b's lockouts cover its login too once axes is in).

## A10i: HTTPS and security headers (production only)  ✅ applied 2026-11-24

*As built:* an `HTTPS_ONLY` env switch (not `DEBUG`), so a local run with `DEBUG=False` still works over http. `check --deploy` was run
on a copy of the project: with `HTTPS_ONLY=True` and a 50+ character `SECRET_KEY` it's **clean**. The two HSTS warnings about
subdomains / preload are silenced on purpose (`*.onrender.com` isn't ours); revisit with a custom domain. Also noticed: `STATICFILES_STORAGE` was removed in Django 5.1, so whitenoise's compression setting is
ignored; switch to `STORAGES` at deploy time (not a security issue).


**What changes:** when `DEBUG` is off: `SECURE_PROXY_SSL_HEADER` (Render terminates https), `SECURE_SSL_REDIRECT`, HSTS (start with 1 hour,
raise to a year once everything works), secure session/CSRF cookies, `X-Content-Type-Options`, `Referrer-Policy`. Run
`python manage.py check --deploy` until it's clean (or every remaining warning is explained in the decisions log).
**Mini test:** `check --deploy` output; on Render, `http://` redirects to `https://`.

## A10j: Logs that never hold secrets + dependency checks  ✅ applied 2026-11-24 (dotnet check waiting on the user)

*As built:* `inventory/logging_filters.py` (`BlankSecretsFilter`) on the console handler in `settings.LOGGING`; the 17 `print()` calls in
`api_views.py` are now `logger.warning` (16) / `logger.info` (1, account deleted). **`pip-audit` found known advisories** in Django 5.2.0
(35), DRF 3.17.1 (5), pillow 12.2.0 (55), python-dotenv 1.2.1 (1), sqlparse 0.5.5 (5) → bumped to Django **5.2.19** (same 5.2 LTS line,
patch releases only), DRF **3.18.3**, pillow **13.0.0**, python-dotenv **1.2.4**, sqlparse **0.6.1**; `pip-audit` is clean afterwards.
**End-to-end smoke test** (a copy of the project, SQLite, Django test client, upgraded packages): 22/22 checks passed for A10a–A10g
(password rules, Argon2, activation, lockout per username+IP, codes, audit events, last_login, terms 403/accept, export, forgot-password
same reply + background email, rate limit, cleanup command). `dotnet list package --vulnerable` (run by the user) flagged `SQLitePCLRaw.lib.e_sqlite3` 2.1.2 (High, GHSA-2m69-gcr7-jv3q) on
Android, Mac Catalyst and Windows → `sqlite-net-pcl` bumped 1.9.172 → **1.11.285** (SQLitePCLRaw 3.0.3 + SQLite 3.53.x).


**What changes:** a `LOGGING` setting with a filter that blanks `password`, `code`, `token`, `code_verifier`, `link_ticket`,
`challenge_token`; the 15 `print(...)` calls become `logger.warning(...)` / `logger.info(...)`. Then run `pip-audit` and
`dotnet list package --vulnerable` and fix or note what they find (the SQLite advisory already in the decisions log).
**Mini test:** trigger a failing email → the terminal shows the logged warning, no secrets in it. Both audit commands' output reviewed together.

## Consent-IP fix (found while reviewing the plan)  ✅ applied 2026-11-24

`UserSecurity.terms_accepted_ip` is saved at signup (password + Google) and at terms re-accept, shown in admin and included in the data
export. *Why:* the plan's consent record is version + time + IP, and the IP only lived in the audit log, which is deleted after 90 days.

## A10k: Private media *(plan written 2026-11-24: `05-a10k-private-media-plan.md`)*

Photos and pattern files are public to anyone with the URL, and with `DEBUG=False` Django doesn't serve `/media/` at all. Needs a decision
on hosting (Render disk vs. S3-style storage) plus an authenticated download view, and `ImageCacheService` sending the token. Planned separately.

---

## Decisions (user, 2026-11-24)

1. **Admin:** deferred. A custom admin dashboard comes later (A13), admin-only + strong password; Django admin is then disabled.
2. **Server-side terms check (A10g):** yes.
3. **Passwords (A10e):** at least 12 characters, with at least 1 capital, 1 lowercase letter, 1 number and 1 special character
   (confirmed 2026-11-24).
4. **Alerts:** no new emails; store notices in Django (`AuthEvent.needs_attention`) for the future dashboard's notification box,
   which will also show user counts, new signups and active users.
