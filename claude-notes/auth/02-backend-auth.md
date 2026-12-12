# Auth plan: Django backend detail

*Written 2026-11-21, updated 2026-11-22 (activation button + sign-in code, 18+). Goes with `01-auth-plan.md`.*

> **Changed by audit fix F6 (2026-12-01):** the Google parts below describe the OLD design. Now the callback only learns the
> Google account, `google_exchange` decides who it is (after PKCE), and Settings → Connect Google sends its token + password to
> `google/exchange/` (`intent: "connect"`). There is no `connect` link ticket, no `google/link-ticket/` endpoint and no
> `link_user`. Current flow: `03-auth-flow-explained.md` §12–§13; decisions: `audit/06-fix-plan.md` "F6 REVISED".

**Reminder:** this is reference detail. The user builds it himself from small snippets, one mini-step at a time, and the
snippets keep the logic as plain as possible. Where this doc shows something more involved, the snippet can be simpler.

This is the detail for the Django side: libraries, settings, models, every endpoint's body and reply, and the rules each
one must follow. Code here is **sketch level**, written the way `api_views.py` already is (function views, numbered steps,
comments that say why). The real code is written step by step after the plan is approved.

The API only (the web app is being retired, see 01 §A2). Check library setting names against the installed versions'
docs when building, since they occasionally change between major versions.

---

## 1. New packages and where the code goes

| Package | Why |
|---|---|
| `django-rest-knox` | Tokens per device, stored hashed, with expiry (replaces `rest_framework.authtoken`) |
| `google-auth` | Checks Google's ID tokens (signature, audience, issuer, expiry) with Google's public keys |
| `requests` | Django → Google token swap (and Apple later) |
| `django-axes` | Counts wrong passwords and locks out (A10) |
| `argon2-cffi` (`pip install "django[argon2]"`) | Stronger password hashing (A10) |
| `cryptography`, `PyJWT` | Apple only (A12): encrypt Apple's refresh token, sign/verify Apple JWTs |
| `pip-audit` (dev only) | Finds packages with known security holes |

**New Django app `accounts`**, so auth code doesn't keep growing `inventory/api_views.py` (already 57 KB):

```
accounts/
  models.py         DeviceSession, UserSecurity, ActivationLink, EmailCode, SocialIdentity, OAuthAttempt, LoginCode, LinkTicket, AuthEvent
  api_views.py      every /api/auth/... and /api/account/... view
  api_urls.py       mounted at /api/auth/ and /api/account/ from the project urls.py
  services.py       the shared helpers (issue_device_session, email codes, google checks, delete account)
  throttles.py      the small throttle classes
  emails.py         one function per email the app sends
  templates/accounts/  the 2 tiny pages: "email verified" and "sign-in finished / failed"
  management/commands/ revoke_all_tokens, cleanup_auth_rows
```
`api_login`, `api_signup` and `current_user` move out of `inventory/api_views.py` into `accounts/api_views.py`. Their URLs move
to `/api/auth/login/` etc. The old `/api/login/`, `/api/signup/` and `/api/me/` can stay as aliases for one release so the
app and server don't have to update at the same moment.

**Never use `@idempotent` on these views.** It saves the full reply in `ProcessedRequest`, so tokens would end up stored in
plain text. Auth endpoints are made safe to retry by design instead (single-use codes).

---

## 2. Settings (A1 + A2)

```python
# --- A1: secrets and environment ---
SECRET_KEY = os.environ["DJANGO_SECRET_KEY"]        # NEW key; the old one is in git history = leaked
DEBUG = os.getenv("DEBUG", "False") == "True"        # default flipped: forgetting the env var is now safe
ALLOWED_HOSTS = os.getenv("ALLOWED_HOSTS", "localhost,127.0.0.1,10.0.2.2").split(",")

# --- A1/A10: https and headers (production only) ---
if not DEBUG:
    SECURE_PROXY_SSL_HEADER = ("HTTP_X_FORWARDED_PROTO", "https")   # Render handles https in front of Django
    SECURE_SSL_REDIRECT = True
    SECURE_HSTS_SECONDS = 3600            # raise to 31536000 once everything works over https
    SECURE_HSTS_INCLUDE_SUBDOMAINS = True
    SESSION_COOKIE_SECURE = True          # admin only, now that the web app is gone
    CSRF_COOKIE_SECURE = True
SECURE_CONTENT_TYPE_NOSNIFF = True
SECURE_REFERRER_POLICY = "same-origin"
X_FRAME_OPTIONS = "DENY"

# --- A2: API only ---
REST_FRAMEWORK = {
    "DEFAULT_AUTHENTICATION_CLASSES": ["knox.auth.TokenAuthentication"],   # SessionAuthentication removed (A3 swaps in knox)
    "DEFAULT_PERMISSION_CLASSES": ["rest_framework.permissions.IsAuthenticated"],
    "COERCE_DECIMAL_TO_STRING": False,
    "DEFAULT_THROTTLE_CLASSES": ["rest_framework.throttling.UserRateThrottle"],
    "DEFAULT_THROTTLE_RATES": { ...see §9.2... },
    "NUM_PROXIES": 1,                     # Render = one proxy in front; makes throttles see the real IP
}
# TEMPLATES: remove 'inventory.context_processors.active_market'
# project urls.py: remove path("", include(inventory_urls)); keep admin (moved URL) and api/

# --- shared cache: throttles + code counters must be shared by all gunicorn workers ---
CACHES = {"default": {"BACKEND": "django.core.cache.backends.db.DatabaseCache", "LOCATION": "django_cache"}}
# run once: python manage.py createcachetable

# --- Google (A7) ---
GOOGLE_CLIENT_ID = os.getenv("GOOGLE_CLIENT_ID", "")
GOOGLE_CLIENT_SECRET = os.getenv("GOOGLE_CLIENT_SECRET", "")
GOOGLE_REDIRECT_URI = os.getenv("GOOGLE_REDIRECT_URI", "")   # https://<api>/api/auth/google/callback/
APP_CALLBACK_URL = "vividlyhooked://auth/callback"

# --- Email (A4) ---
EMAIL_BACKEND = os.getenv("EMAIL_BACKEND", "django.core.mail.backends.console.EmailBackend")  # console = codes print in terminal
DEFAULT_FROM_EMAIL = os.getenv("DEFAULT_FROM_EMAIL", "Vividly Hooked <no-reply@example.com>")
# provider SMTP host / user / password from env
PUBLIC_API_BASE = os.getenv("PUBLIC_API_BASE", "http://127.0.0.1:8000")   # used to build the email button link

# --- Policy versions (A4/A9/A11) ---
TERMS_VERSION = "2026-12-01"
PRIVACY_VERSION = "2026-12-01"

# --- Reviewer account (A5), off unless switched on ---
REVIEW_ACCOUNT_ENABLED = os.getenv("REVIEW_ACCOUNT_ENABLED", "False") == "True"
REVIEW_ACCOUNT_CODE = os.getenv("REVIEW_ACCOUNT_CODE", "")
```

*Why a database cache:* DRF throttles and the "max 5 emails an hour" counters live in the cache. Django's default cache is
**per worker process**, so with several gunicorn workers each one counts on its own and a bot gets several times the limit.
The database cache is shared and needs no new service.

A1 also deletes the two `# TEMP DEBUG` prints (`api_login` password print, idempotency replay print).

---

## 3. A3: Knox tokens and devices

```python
INSTALLED_APPS += ["knox", "accounts"]      # remove "rest_framework.authtoken" once knox works
REST_KNOX = {
    "TOKEN_TTL": timedelta(days=30),
    "AUTO_REFRESH": True,                   # each use pushes expiry out again ("30 days since last used")
    "TOKEN_LIMIT_PER_USER": 10,
    "AUTH_HEADER_PREFIX": "Token",          # same header the app sends today → AuthHeaderHandler unchanged
}
```
Knox keeps only a **hash** of each token. If the database leaked, the tokens in it wouldn't work. Today's `authtoken` table
holds them readable.

```python
class DeviceSession(models.Model):
    """One row per signed-in device. Powers the 'Signed-in devices' list."""
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="device_sessions")
    token_key = models.CharField(max_length=25, unique=True)   # knox's short public id for the token (not the secret)
    device_name = models.CharField(max_length=100, blank=True)
    platform = models.CharField(max_length=30, blank=True)      # Android / iOS / WinUI
    login_method = models.CharField(max_length=20)              # password / google / apple
    created_at = models.DateTimeField(auto_now_add=True)
    last_seen_at = models.DateTimeField(auto_now=True)
    ip_address = models.GenericIPAddressField(null=True)
```

**The one shared exit for every successful sign-in** (`accounts/services.py`):
```python
def issue_device_session(request, user, login_method):
    # Step 1: make the token. Knox gives us the real token ONCE; the database only keeps its hash.
    token_row, raw_token = AuthToken.objects.create(user=user)

    # Step 2: remember which device this token belongs to (for the devices list)
    DeviceSession.objects.create(
        user=user, token_key=token_row.token_key,
        device_name=(request.data.get("device_name") or "")[:100],
        platform=(request.data.get("platform") or "")[:30],
        login_method=login_method, ip_address=get_client_ip(request))

    # Step 3: audit log + "new sign-in" email
    log_auth_event(request, user, "login_success", {"method": login_method})
    send_new_device_email(user, request)

    # Step 4: same reply shape the app already reads (LoginResponse), plus expiry
    return {"status": "signed_in", "token": raw_token, "expiry": token_row.expiry,
            "user_id": user.id, "username": user.username}
```

| Method | URL | Who | What |
|---|---|---|---|
| POST | `/api/auth/logout/` | signed in | delete this request's token + its DeviceSession |
| POST | `/api/auth/logout-all/` | signed in | delete all of this user's tokens; body `{"keep_current": true}` keeps this one |
| GET | `/api/auth/sessions/` | signed in | `[{id, device_name, platform, login_method, created_at, last_seen_at, is_current}]` |
| DELETE | `/api/auth/sessions/<id>/` | signed in | revoke one of **your own** devices (404 for anyone else's) |

Management command `revoke_all_tokens`: the "something leaked" button. It deletes every token, so everyone signs in again.

---

## 4. A4: Activate account by email button

```python
class UserSecurity(models.Model):
    """Extra account facts Django's User doesn't have. Made by a post_save signal + a data migration for existing users."""
    user = models.OneToOneField(User, on_delete=models.CASCADE, related_name="security")
    email_key = models.CharField(max_length=254, unique=True, null=True)  # lower-cased email; unique = one account per email
    activated = models.BooleanField(default=False)        # email proven (button tapped, or Google said verified)
    activated_at = models.DateTimeField(null=True)
    terms_version = models.CharField(max_length=20, blank=True)
    privacy_version = models.CharField(max_length=20, blank=True)
    terms_accepted_at = models.DateTimeField(null=True)
    terms_accepted_ip = models.GenericIPAddressField(null=True)
    confirmed_18_plus = models.BooleanField(default=False)
    review_account = models.BooleanField(default=False)    # A5 reviewer account flag

class ActivationLink(models.Model):
    """One 'Activate your account' email. The button's secret token is only stored hashed."""
    user = models.ForeignKey(User, on_delete=models.CASCADE)
    token_hash = models.CharField(max_length=64, unique=True)   # sha256 of the token in the email link
    created_at = models.DateTimeField(auto_now_add=True)
    expires_at = models.DateTimeField()                         # 24 hours
    used_at = models.DateTimeField(null=True)
```
*Why a separate `UserSecurity` and not `User.is_active`:* Django treats `is_active=False` users as unable to authenticate at all,
so `authenticate()` would return `None` and we couldn't tell "wrong password" from "not activated yet". Keeping our own flag means
the password is checked first, and only then do we say "not activated". That way an attacker without the password learns nothing.

| Method | URL | Body → Reply |
|---|---|---|
| POST | `/api/auth/signup/` | `{username, email, password, password_confirm, accept_terms: true, confirm_18_plus: true}` → checks (below) → user + `UserSecurity(activated=False)`, terms version/time/IP saved, activation email sent → **201** `{status:"activation_sent", email_hint:"j•••@gmail.com"}`. **No token.** |
| GET | `/api/auth/activate/<token>/` | opened from the email → find by `sha256(token)` → unused + unexpired → `activated=True`, link `used_at` set → tiny HTML page "Account activated. Go back to the app and sign in." Used/expired → page "This link has expired or was already used. Request a new one in the app." **Never gives out a login token.** |
| POST | `/api/auth/activate/resend/` | `{username_or_email}` → if a not-activated account matches and the limits allow (1/minute, 5/hour), old links are cancelled and a new one is sent → **always** `{status:"sent_if_needed"}` |
| POST | `/api/auth/login/` | `{username, password, device_name, platform}` (username **or** email) → wrong → 401 `{error:"Invalid username or password."}` (same text either way) → right but not activated → 403 `{status:"not_activated", email_hint}` → right + activated → A5 code step (§8). (Until A5 is built: `issue_device_session`.) |

**Signup checks**, in order, plain `if`s like today's `api_signup`: username present + not taken (any case); email present, valid
(`validate_email`) and no account has this `email_key` (message: "That email can't be used. Try signing in instead.", which doesn't say
whose account it is); passwords match; `validate_password` (so the settings rules apply in one place); `accept_terms` and `confirm_18_plus` true.

**Activation email:** "Welcome to Vividly Hooked", the button (`{PUBLIC_API_BASE}/api/auth/activate/<token>/`), "this link expires in 24
hours", "didn't sign up? ignore this email." Token = `secrets.token_urlsafe(32)`, only its sha256 stored.

**Existing users:** the data migration creates `UserSecurity` for each with `email_key = email.lower()` (duplicates: only the first gets
it; fix by hand, it's only test data) and `activated=False`. The one real account is ticked as activated by hand in admin (01 §7).

---

## 5. A7: Google sign-in (Django as middleman)

```python
class SocialIdentity(models.Model):
    PROVIDERS = [("google", "Google"), ("apple", "Apple")]
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="identities")
    provider = models.CharField(max_length=20, choices=PROVIDERS)
    subject = models.CharField(max_length=255)        # Google/Apple "sub" = THE match key, never email
    email_at_link = models.EmailField(blank=True)     # shown in Settings only
    created_at = models.DateTimeField(auto_now_add=True)
    last_used_at = models.DateTimeField(null=True)
    class Meta:
        constraints = [
            models.UniqueConstraint(fields=["provider", "subject"], name="one_user_per_provider_account"),
            models.UniqueConstraint(fields=["user", "provider"], name="one_provider_account_per_user"),
        ]

class OAuthAttempt(models.Model):
    """One trip to Google and back. Lives 10 minutes, used once."""
    provider = models.CharField(max_length=20)
    state_hash = models.CharField(max_length=64, unique=True)   # sha256 of the state we gave Google
    nonce = models.CharField(max_length=64)                     # must come back inside Google's ID token
    provider_code_verifier = models.CharField(max_length=128)   # Django's own PKCE with Google (server-only)
    app_code_challenge = models.CharField(max_length=128)       # the phone's PKCE fingerprint
    app_state = models.CharField(max_length=128)                # handed back to the phone unchanged
    intent = models.CharField(max_length=10)                    # "login" or "link"
    link_user = models.ForeignKey(User, null=True, on_delete=models.CASCADE)   # who is linking (intent=link)
    expires_at = models.DateTimeField()
    used_at = models.DateTimeField(null=True)

class LoginCode(models.Model):
    """The one-time code the browser hands to the app. 60 seconds, used once, only with the app's verifier."""
    code_hash = models.CharField(max_length=64, unique=True)
    result = models.CharField(max_length=20)                    # signed_in / linked / link_required
    user = models.ForeignKey(User, null=True, on_delete=models.CASCADE)
    pending_identity = models.JSONField(default=dict)           # link_required: {provider, sub, email}
    app_code_challenge = models.CharField(max_length=128)
    expires_at = models.DateTimeField()
    used_at = models.DateTimeField(null=True)
```
`cleanup_auth_rows` (daily Render cron) deletes expired attempts, codes, tickets and challenges.

### `GET /api/auth/google/start/` (opened in the phone's browser, no token)
1. Check the query: `app_challenge` (43–128 chars, base64url), `app_state` (≤128), `intent` = login/link. For `link`, a valid
   unused `link_ticket` (§6) gives `link_user`.
2. Make `state`, `nonce` (`secrets.token_urlsafe(32)` each) and Django's own PKCE verifier + challenge.
3. Save the `OAuthAttempt` (**hash** of state, not state).
4. Redirect to `https://accounts.google.com/o/oauth2/v2/auth` with `client_id`, `redirect_uri`, `response_type=code`,
   `scope=openid email` (G-f 2026-11-28: `profile` dropped, the name was never used), `state`, `nonce`, `code_challenge`, `code_challenge_method=S256`, `prompt=select_account`.

### `GET /api/auth/google/callback/` (Google sends the browser here)
1. Find the attempt by `sha256(state)`: it must exist, be unused and unexpired. **Mark it used straight away** (even if later steps fail).
   No attempt found → small "sign-in failed" page, and **don't** redirect anywhere.
2. Google sent `error` (e.g. `access_denied`) → redirect to the app with `?error=...&state=<app_state>`.
3. POST `https://oauth2.googleapis.com/token` (`code`, `client_id`, `client_secret`, `redirect_uri`,
   `grant_type=authorization_code`, `code_verifier`), 10 s timeout. Anything but 200 → error redirect.
4. Check the ID token:
   ```python
   info = google_id_token.verify_oauth2_token(raw_id_token, google_requests.Request(), settings.GOOGLE_CLIENT_ID)
   # the library checks: Google's signature, audience = our client id, expiry, issuer is Google
   if info.get("nonce") != attempt.nonce:  → fail
   if not info.get("email_verified"):      → fail ("Your Google email isn't verified")
   ```
   Google's access/refresh tokens are **thrown away**. We never call Google APIs, so we never store them.
5. Decide, in this order:
   - `intent == link` → Google `sub` already on a **different** user → fail `already_linked_elsewhere`; otherwise create the
     `SocialIdentity` for `link_user`, send the "Google connected" email, result `linked`.
   - `SocialIdentity(google, sub)` exists → result `signed_in` for that user.
   - Some account already has this email (`email_key`) → result `link_required` with `pending_identity`; **nobody is signed in**.
   - Otherwise → new user: username from the part of the email before `@` (plus a number if taken), `set_unusable_password()`,
     `UserSecurity(email_key, activated=True)`, `SocialIdentity` → result `signed_in`. Terms are accepted on the app's first
     screen (`/api/account/terms/accept/`, §7).
6. Make the one-time code (`secrets.token_urlsafe(32)`), save its hash in a `LoginCode` with the attempt's `app_code_challenge`.
7. Redirect to `vividlyhooked://auth/callback?code=<one-time>&state=<app_state>`.

### `POST /api/auth/exchange/` (from the app, no token)
Body `{login_code, code_verifier, device_name, platform}`
1. Find by `sha256(login_code)`: unused and unexpired. **Mark used first.**
2. `hmac.compare_digest(base64url(sha256(code_verifier)), row.app_code_challenge)`, otherwise 400 "Sign-in failed".
3. `signed_in` → `issue_device_session(request, user, "google")`; `linked` → `{status:"linked"}`;
   `link_required` → make a `confirm_link` ticket (§6) → `{status:"link_required", link_ticket, email_hint}`.

Every failure gives the app the **same plain message**, and the real reason goes to `AuthEvent`. That way an attacker can't use the
error text to learn what went wrong.

---

## 6. A8: Linking

```python
class LinkTicket(models.Model):
    ticket_hash = models.CharField(max_length=64, unique=True)
    kind = models.CharField(max_length=20)            # start_link (user known) / confirm_link (Google account waiting)
    user = models.ForeignKey(User, null=True, on_delete=models.CASCADE)
    pending_identity = models.JSONField(default=dict)
    expires_at = models.DateTimeField()               # 5 minutes
    used_at = models.DateTimeField(null=True)
```

| Method | URL | Rules |
|---|---|---|
| POST | `/api/auth/link/google/ticket/` | signed in **and** `current_password` in the body (no-password users: a `sensitive` email challenge + code instead) → `{link_ticket}` for `google/start/?intent=link&link_ticket=...`. *Why a ticket:* the browser doing the Google part can't carry the app's token. |
| POST | `/api/auth/link/confirm/` | `{link_ticket (confirm_link), password, device_name, platform}` → find the account owning the pending email → check the password with `authenticate(request=...)` (lockout applies) → create the `SocialIdentity` → `issue_device_session(..., "google")`. After A5: password → code → *then* identity + token. |
| DELETE | `/api/auth/identities/google/` | signed in + password/code re-check → refused unless `user.has_usable_password()` or another identity exists → delete → email. |

**Rule tested on purpose:** no code path attaches a Google account to an existing user without either (a) that user's token
plus a fresh password/code re-check, or (b) that user's password (+ code after A5).

---

## 7. A9: Account management

| Method | URL | Notes |
|---|---|---|
| GET | `/api/auth/me/` | add `email`, `activated`, `has_password`, `identities:[{provider, email_at_link, created_at}]`, `terms_version_accepted`, `current_terms_version` |
| POST | `/api/account/terms/accept/` | `{terms_version, privacy_version}` → saved with time + IP |
| POST | `/api/auth/password/change/` | `{current_password, new_password}` → change → revoke all **other** tokens → email |
| POST | `/api/auth/password/set/` | for Google-only users: `sensitive` challenge + code + `new_password` |
| POST | `/api/auth/password/forgot/` | `{email}` → **always** the same reply `{status:"sent_if_exists", challenge_token}` (a fake token if no account, so the replies look identical) |
| POST | `/api/auth/password/reset/` | `{challenge_token, code, new_password}` → set → **revoke every token** → email "password changed" |
| POST | `/api/auth/email/change/` | re-check → `change_email` challenge to the **new** address + notice to the old → user types the code (same check as §8) → swap `email` + `email_key` |
| GET | `/api/account/export/` | zip: `profile.json`, products/categories/subcategories/markets/sales/sale items/expenses as CSV, plus photos and pattern files. Throttled 3/day. |
| POST | `/api/account/delete/` | re-check (password, or a `sensitive` code for no-password users) → `delete_user_account(user)` |

`delete_user_account(user)`, visible steps:
1. `revoke_provider_tokens(user)` (nothing for Google; Apple's revoke in A12)
2. remember the email address for the goodbye email
3. delete every product photo and pattern **file** from storage (`.delete(save=False)` in a loop). Deleting rows alone leaves the files behind.
4. `user.delete()` (cascades products, markets, sales, tokens, devices, challenges, identities)
5. keep one `AuthEvent("account_deleted")` with **no user link** (the record that a deletion happened)
6. send the "your account was deleted" email

---

## 8. A5: Code on every password sign-in

```python
class EmailCode(models.Model):
    """One 'we emailed you a 6-digit code' event. Used for sign-in now; forgot-password, change-email and
    'confirm it's you' later (same table, different purpose)."""
    PURPOSES = [("login", "Sign-in code"), ("password_reset", "Password reset"),
                ("change_email", "Change email"), ("sensitive", "Confirm it's you")]
    user = models.ForeignKey(User, on_delete=models.CASCADE)
    purpose = models.CharField(max_length=20, choices=PURPOSES)
    challenge_token_hash = models.CharField(max_length=64, unique=True)  # sha256 of what the APP holds in memory
    code_hash = models.CharField(max_length=64)       # sha256 of (SECRET_KEY + id + code): never the code itself
    target_email = models.EmailField()
    attempts = models.PositiveSmallIntegerField(default=0)   # wrong guesses; 5 = dead
    last_sent_at = models.DateTimeField()
    expires_at = models.DateTimeField()               # 10 minutes after the last send
    used_at = models.DateTimeField(null=True)
```

- `login/` (right password, activated) → cancel the user's older open `login` codes → new `EmailCode` → email it →
  `{status:"code_required", challenge_token, email_hint, resend_in: 60}`.
- `POST /api/auth/login/verify/` `{challenge_token, code, device_name, platform}` → find by `sha256(challenge_token)` → not used,
  not expired, attempts < 5 → compare hashes with `hmac.compare_digest` → right: `used_at` set → `issue_device_session(..., "password")`.
  Wrong: `attempts += 1` → 400 `{error:"That code isn't right.", attempts_left}` (at 0: "Too many tries. Please sign in again.").
- `POST /api/auth/login/resend/` `{challenge_token}` → if ≥60 s since `last_sent_at` and fewer than 5 sends for this user in the last
  hour: **new** code (the old one stops working), `expires_at` pushed out → `{resend_in: 60}`; else 429 `{error, retry_in}`.
- Code = `f"{secrets.randbelow(1_000_000):06d}"` (a random number 0–999999, padded to 6 digits).
- `link/confirm/` (A8) uses the same code step before linking.
- **Reviewer account:** if `REVIEW_ACCOUNT_ENABLED` and `user.security.review_account`, the accepted code is `REVIEW_ACCOUNT_CODE` and no
  email is sent. Every use is logged. Fake data only. Switch it off after each review.
- **No "trust device" flag needed:** the code is only asked for at sign-in, and the Knox token (30 days since last use, §3) keeps an
  active phone signed in.
- Optional later: authenticator-app codes with recovery codes.

---

## 9. A10: Security sweep

### 9.1 Lockouts (`django-axes`)
```python
INSTALLED_APPS += ["axes"]
AUTHENTICATION_BACKENDS = ["axes.backends.AxesStandaloneBackend", "django.contrib.auth.backends.ModelBackend"]
MIDDLEWARE += ["axes.middleware.AxesMiddleware"]        # last in the list
AXES_FAILURE_LIMIT = 5
AXES_COOLOFF_TIME = timedelta(minutes=15)
AXES_LOCKOUT_PARAMETERS = [["username", "ip_address"]]  # lock the pair, so a stranger can't lock you out everywhere
AXES_RESET_ON_SUCCESS = True
AXES_LOCKOUT_CALLABLE = "accounts.services.lockout_response"   # JSON 429: "Too many attempts. Try again in 15 minutes."
# + axes' IP settings: trust exactly one proxy hop (Render). Check on staging that the logged IP is really yours.
```
- Every password check **must** call `authenticate(request=request, username=..., password=...)`. Today's `api_login` leaves out
  `request`, and axes needs it.
- Also a per-username count (cache): 20 failures in a day → slow down + email the owner. This catches attacks spread over many IPs.

### 9.2 Rate limits (`accounts/throttles.py`)
Function views can't easily set `throttle_scope`, so use tiny subclasses:
```python
class LoginThrottle(AnonRateThrottle):          scope = "auth_login"
class CodeCheckThrottle(AnonRateThrottle):      scope = "auth_code_check"
class CodeSendThrottle(AnonRateThrottle):       scope = "auth_code_send"
class SignupThrottle(AnonRateThrottle):         scope = "auth_signup"
class GoogleThrottle(AnonRateThrottle):         scope = "auth_google"
class PasswordResetThrottle(AnonRateThrottle):  scope = "auth_password_reset"
class ExportThrottle(UserRateThrottle):         scope = "account_export"
```
```python
"DEFAULT_THROTTLE_RATES": {
    "user": "1000/hour",
    "auth_login": "10/min", "auth_code_check": "10/min", "auth_code_send": "5/hour",
    "auth_signup": "5/hour", "auth_google": "20/min", "auth_password_reset": "5/hour",
    "account_export": "3/day",
}
```
Used as `@throttle_classes([LoginThrottle])` on each view. **The basic throttle goes on each endpoint when it's built (A3–A5).**
A10 checks the numbers and adds the rest.

*Offline-sync note:* `SyncEngine` can send a burst of queued rows after a long offline day. 1000/hour per user leaves room. If a big
market day ever hits it, the outbox already retries, but raise the number rather than slow the sync.

### 9.3 Audit log
```python
class AuthEvent(models.Model):
    user = models.ForeignKey(User, null=True, on_delete=models.SET_NULL)
    event = models.CharField(max_length=40)   # login_success, login_failed, code_sent, code_failed, lockout, google_linked,
                                              # google_unlinked, password_changed, token_revoked, account_deleted, review_code_used, ...
    ip_address = models.GenericIPAddressField(null=True)
    user_agent = models.CharField(max_length=300, blank=True)
    metadata = models.JSONField(default=dict)  # NEVER passwords, codes, tokens
    created_at = models.DateTimeField(auto_now_add=True, db_index=True)
```
Kept 90 days (`cleanup_auth_rows`). Registered read-only in admin.

### 9.4 Passwords
Argon2 first in `PASSWORD_HASHERS` (keep PBKDF2 after it so old hashes still work and upgrade on next sign-in);
`MinimumLengthValidator` `min_length: 12`.

### 9.5 Admin
Move it to a non-default URL from an env var, staff only, and add `django-otp` (authenticator code) for your admin login, or limit it by IP.

### 9.6 Logs
A logging filter that blanks `password`, `code`, `token`, `code_verifier`, `login_code`, `link_ticket`, `challenge_token`. If you add
error monitoring (e.g. Sentry), turn off sending personal data.

### 9.7 Private media (flag, its own mini-plan)
`/media/` files are public to anyone with the link. Product photos are low risk, but **pattern files** may be paid patterns. Move them
behind an authenticated download view or short-lived signed links, and make `ImageCacheService` send the token when downloading.
(Note: with `DEBUG=False` the current `static(MEDIA_URL...)` line serves nothing, so media hosting needs deciding for production anyway.)

---

## 10. A12: Apple (later, design only)

- `POST /api/auth/apple/native/` (iPhone): `{identity_token, authorization_code, raw_nonce, full_name?, email?, device_name, platform}`
  → check the JWT with Apple's keys (`https://appleid.apple.com/auth/keys`): issuer `https://appleid.apple.com`, audience = bundle id,
  expiry, nonce (Apple puts a SHA-256 of the app's raw nonce in the token; confirm when building) → swap `authorization_code` at
  `https://appleid.apple.com/auth/token` using the client-secret JWT → save Apple's refresh token **encrypted** (`AppleCredential`) →
  same decision order as §5 step 5 (match on `sub`; save name/email the **first** time, they don't come again) → `issue_device_session(..., "apple")`.
- Android: `auth/apple/start/` + `auth/apple/callback/` with a **Services ID** and `response_mode=form_post` (the callback is a
  POST, so the view is `@csrf_exempt`, protected by the hashed `state` + `nonce` check like Google). `OAuthAttempt`, `LoginCode` and
  `exchange/` are reused unchanged.
- `revoke_provider_tokens(user)` → POST `https://appleid.apple.com/auth/revoke` with the saved refresh token. Required when deleting
  an account.
- `POST /api/auth/apple/notifications/`: check Apple's signed message; on consent revoked / Apple account deleted → revoke tokens + unlink.
- Client secret JWT: ES256, header `kid`, claims `iss=<team id>`, `iat`, `exp` (≤ 6 months), `aud=https://appleid.apple.com`,
  `sub=<client id>`, signed with the `.p8` key from env; cached and remade before it expires.
- Emails to `@privaterelay.appleid.com` only arrive if your sending domain is registered with Apple's Private Email Relay.

---

## 11. Backend tests (Django `TestCase`, one file per area in `accounts/tests/`)

- **A1:** settings load with env vars; `check --deploy` passes with production-like env.
- **A3:** token stored hashed; expiry and sliding refresh; device limit; logout only kills this token; revoking someone else's device → 404; `revoke_all_tokens` works.
- **A4:** signup gives no token; not-activated sign-in → 403 only with the right password (wrong password → plain 401); link works once; expired link refused; resend reply identical whether or not the account exists; duplicate email (any case) refused; 18+/terms boxes required.
- **A5:** right password → code, no token; wrong code ×5 → dead; expired → dead; resend <60 s refused; 6th email in an hour refused; old code dead after resend.
- **A7** (Google's token service and `verify_oauth2_token` mocked): bad/reused state refused; nonce mismatch refused; `email_verified=false` refused; new user has no usable password; email clash → `link_required` and **no** token; wrong verifier refused; reused or expired one-time code refused.
- **A8:** ticket needs the password; Google account already on another user refused; confirm attaches the identity only after the password check; removing the last way in refused.
- **A9:** forgot-password replies identical for known and unknown emails; reset revokes every token; delete removes rows **and files** and sends the email; export only contains the caller's data.
- **A5 reviewer:** reviewer code only works while enabled and only for the flagged account.
- **A10:** 5 failures → 429 lockout; success resets it; throttles answer 429; codes/passwords never appear in logs (assert on the log filter).
