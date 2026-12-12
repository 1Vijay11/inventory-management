# Audit Phase 1: Auth, 2FA and Google sign-in architecture review

*Written 2026-11-30 by Claude. Phase 1 of `02-audit-plan.md`. **Read-only review: no code was changed.***
*Scope: the Django API (`api_views.py`, `models.py`, `settings.py`, `authentication.py`, `permissions.py`, `checks.py`,
`idempotency.py`, `cleanup.py`, `logging_filters.py`) and the MAUI auth code (`Auth/`, `Http/AuthHeaderHandler.cs`,
`Services/Account/AuthService.cs`, Android manifest/callback). The old Django web app was NOT reviewed (CLAUDE.md rule 5).*

> **Update 2026-11-30 (after testing):** the "To prove" items were tested in Phase 3. Proven: A-1 (now **High**), A-2, A-3, A-4,
> A-5, A-6, A-7, A-8 (a HEAD request activates), A-9 (debug page shows the signup password), A-14 (500 at sign-in), A-15.
> A-13 was **dropped by the user** (no absolute session limit). Final severities and evidence: `03-findings-log.md`.
> How each gets fixed: `04-change-plan.md`.

How to read the labels:
- **Confirmed** = I can see it in the code; no test needed to know it's true.
- **To prove** = the code strongly suggests it; Phase 3/4 runs a test to prove or disprove it before anything is fixed.
- Severity: **High** (account takeover / data exposure is realistic) · **Medium** (real weakness, needs extra conditions)
  · **Low** (hardening, defence in depth) · **Nit** (style/clarity, no risk).

---

## 1. Verdict in one paragraph

For a first auth build, the foundation is better than most junior code I'd review: secrets are hashed everywhere, compares are
constant-time, 2FA is enforced by the **server** (not just a screen), Google ID tokens are properly verified and keyed by `sub`,
nothing is silently merged, and every data endpoint I checked is scoped to `request.user`. **The structural flaw** is in the
Google flow: account decisions (creating accounts and, worse, *linking* a Google account to an existing account) happen in the
**browser leg** (`google_callback`), *before* the app has proved with its PKCE verifier that it's the app that started the flow.
That one ordering mistake creates the most serious finding (A-1) and is also why the flow needs extra tables/kinds it shouldn't.
**The second systemic weakness** is that every "N tries" and "works once" rule is written as read-then-write in Python, so
parallel requests can likely slip past it (A-2), and every limit is per-IP with no per-account ceiling (A-3).
Both are fixable without throwing anything away. The rest are medium/low items.

---

## 2. What was done well (keep these patterns)

| # | What | Where | Why it's right |
|---|---|---|---|
| W1 | **2FA is real.** A correct password returns only a `challenge_token` (random, hashed, 10 min, usable only at `login/verify/` and `login/resend/`). No knox token exists until the code is right. | `api_login`, `login_verify` | This is the #1 2FA bug in the checklist, and it's avoided. (Phase 3 proves it with curl.) |
| W2 | **Every secret stored as a hash**: knox tokens, activation secrets, codes, challenges, link tickets, app codes, OAuth state. | `hash_secret`, models | A database leak doesn't hand out working secrets. |
| W3 | **Constant-time compares** (`hmac.compare_digest`) and `secrets` (crypto RNG) everywhere. | codes, PKCE | Correct primitives, no `random`. |
| W4 | **Google done properly**: `verify_oauth2_token` (signature, `aud`, `iss`, `exp`), nonce check, `email_verified` required, PKCE with Google *and* with the app, identity matched by `sub` (never email), unique `(provider, subject)`, client secret only on the server, Google's tokens not stored, minimal scope `openid email`. | `google_callback`, `SocialIdentity` | Covers every item in the checklist's "Token verification" block. |
| W5 | **No silent merge.** Google email matching an existing account → `link_required` → must type that account's password. | `find_or_create_google_user`, `google_link_confirm` | The checklist's "dangerous part", handled. |
| W6 | **Anti-enumeration done carefully** on forgot-password (decoy challenge, background send so timing matches) and resend-activation. Login says "Invalid credentials" for both cases; `not_activated` only appears *after* a correct password. | `password_forgot`, `resend_activation`, `api_login` | Thoughtful. (One leak remains at signup: A-5.) |
| W7 | **Default deny.** `IsAuthenticated` + `HasAcceptedTerms` are the defaults; exemptions are explicit and policed by the `inventory.W001` system check. SessionAuthentication removed from the API. | `settings.py`, `checks.py` | A forgotten decorator fails *closed*. Excellent pattern. |
| W8 | **Object-level authorization is consistent.** All 25+ `get_object_or_404` / list queries I checked include `user=request.user` (or `market__user=` etc.), related ids in bodies are re-filtered by user. | inventory + market views | This is the #1 real-world API bug and it isn't here (Phase 3 proves it with a 2-user matrix). |
| W9 | **Session management**: per-device knox tokens, server-side logout, logout-all, device list + revoke, 10-device cap, password change/reset revoke other sessions, `is_active` checked by knox on every request. | `create_device_token`, `api_logout*` | Covers most of the checklist's "Tokens" block (see §5 for why refresh tokens don't apply). |
| W10 | **Google-only edge cases**: can't disconnect the last way in, set-password needs an email code, delete-account needs an email code. | A8/A9 views | These are the edge cases juniors usually crash on. |
| W11 | **Client basics**: token in `SecureStorage` (Keystore-backed), `allowBackup=false`, cleartext http only in Debug builds, PKCE + `app_state` check, per-user cache files, 401 vs 403 handled differently. | `Auth/`, `AuthHeaderHandler`, Android | Right defaults. |
| W12 | **Comments explain *why***, every step numbered. | everywhere | Makes this review (and your future self) much faster. Keep doing it. |

---

## 3. Findings

### A-1 · Google linking is committed in the browser step, before PKCE proof — account-linking CSRF · **Medium-High · Confirmed (flow), PoC in Phase 4**

**Where:** `google_start` (consumes the `connect` LinkTicket, stores `link_user` on the attempt) → `google_callback` step 5a
creates the `SocialIdentity` **right there** (lines ~1004–1022). The PKCE check only happens later in `google_exchange`, and by
then the link already exists.

**Attack:** an attacker signs in to *their own* account, asks `google/link-ticket/` for a connect ticket (needs only their own
password), then builds `/api/google/start/?app_challenge=<any 43 chars>&app_state=x&link_ticket=<their ticket>` and gets the
victim to open it (message, QR code, "log in to see the price list" page) within 10 minutes. The victim sees a normal Google
account picker and picks their account. Result:
1. The victim's Google `sub` is now linked to the **attacker's** account.
2. Next time the victim taps "Continue with Google" in the real app, they're signed in to the **attacker's** account; anything
   they enter is visible to the attacker.
3. The victim can never create their own account with that Google identity (`already_linked_elsewhere`).
The "Google was connected" notice email goes to the attacker, not the victim. PKCE can't help because the side effect already happened.

**Same root cause, smaller effect:** brand-new accounts are also created in the callback, so anyone who opens a start URL
creates an account for their Google identity even if no app ever finishes the exchange (orphan accounts).

**Fix (the core of the refactor in §4):** the callback should only *verify Google and remember the result*. Every account
decision (sign in / create / link_required / connect) moves to `google_exchange`, after PKCE. "Connect" becomes: the signed-in app
calls `google/exchange/` **with its own knox token** (+ password re-check), so the link is bound to the app session that started
it. The `connect` kind of LinkTicket and `OAuthAttempt.link_user` disappear.

### A-2 · "N tries" and "works once" rules are read-then-write → parallel requests likely bypass them · **High · To prove**

**Where:** every attempt counter and single-use flag:
`login_verify`, `password_set`, `password_reset`, `account_delete` (`row.attempts += 1; row.save()`), `google_link_confirm`
(`ticket.attempts += 1`), `google_exchange` / `google_callback` / `activate_account` (`used_at` read then set).

**Why it's a bug:** 50 requests sent at the same instant all read `attempts = 0`, all compare their guess, all write `attempts = 1`.
The 5-try limit becomes "5 tries per *batch*". DRF's throttles on the database cache are also read-then-write, so a burst can slip
past the 10/min limit too. Same for single-use: two parallel `login_verify` calls with the right code can both mint a token.

**Fix (simple, no locks needed):** count the attempt *first*, atomically, and only then compare:
`EmailCode.objects.filter(pk=row.pk, attempts__lt=5).update(attempts=F("attempts") + 1)` → if it returns 0, refuse.
For single-use: `filter(pk=row.pk, used_at__isnull=True).update(used_at=now)` → only the request that gets `1` continues.
One small helper per table, used everywhere (fits "copy existing patterns").

### A-3 · No per-account ceiling on code guessing or code emails (all limits are per IP) · **Medium · Confirmed**

- Each `/login/` with the right password makes a **new** challenge (5 fresh guesses) and emails the owner. Each resend **resets
  attempts to 0** (5 resends × 5 = 25 guesses per challenge). Forgot-password allows a new challenge per account every minute.
- Every limit is per IP (`AnonRateThrottle`). With rotating IPs (cheap) or CGNAT, there's no account-level cap. axes doesn't help
  here: `AXES_RESET_ON_SUCCESS` clears the count as soon as the right password is used.
- Same gap gives **email bombing**: forgot-password → up to 60 emails/hour to any registered address; signup → activation emails
  to *any* address (5/hour per IP), which combines with A-4.
- Only failed *passwords* raise a `needs_attention` alert (20/day); failed *codes* never do, even though a failed code means
  "someone has this person's password".

**Fix:** per-user caps stored in the DB: e.g. max 10 code emails/day/user, max 15 failed codes/day/user → freeze code sign-in for
that user for some hours + `needs_attention` + a "someone has your password" email. Don't reset `attempts` on resend.

### A-4 · Signup doesn't validate the username → HTML injection in emails we send to any address · **Medium · Confirmed**

`User.objects.create_user()` does **not** run Django's username validators (only forms/`full_clean` do). So the username can be
any length and contain anything: HTML, spaces, emoji, look-alike characters. Then `send_activation_email` puts it unescaped into
the **HTML** email (`f"<p>Hi {user.username},</p>"`) and sends it to whatever email was typed.
That's a phishing relay: an attacker signs up with `username = <a href="https://evil">Click here to verify your bank</a>` and the
victim's email, and *your* domain sends it (hurts your sender reputation too). Also: > 150 characters → database error → 500.

**Fix:** validate username at signup (Django's `UnicodeUsernameValidator` or an ASCII rule + length 3–30), and build every HTML email
with `django.utils.html.format_html` / `escape`.

### A-5 · Signup reveals which emails have accounts · **Medium (debatable) · Confirmed**

"That email can't be used. Try signing in instead." tells anyone whether an email is registered — the exact thing forgot-password
works hard to hide. Usernames are inherently enumerable (that's normal); emails don't have to be.
**Fix option:** always reply "check your email"; if the email already has an account, send *that* address a "someone tried to sign
up with your email — did you forget your password?" note instead. **Scope question Q6.**

### A-6 · "Sign in with your username or email" is promised but the server only accepts usernames · **Medium (correctness) · Confirmed (server side)**

`authenticate(username=...)` with `ModelBackend` matches the **username** only. Yet the set-password email says *"You can now also
sign in with your username or email"* and Stage A test 2.6 expects it. Google-only users also never chose their username (it's
auto-made from the email, e.g. `jayden.b2`), so after setting a password they may not know what to type.
**Fix:** either accept email at login (look up `email_key` → username, then the normal check, same error either way) or drop the
promise and show the username clearly on the Account page. **Decision Q7.**

### A-7 · An unactivated account still "owns" its email (pre-account squatting) · **Medium · Confirmed (flow)**

Someone registers a password account with the victim's email and never activates it. When the victim later uses Google, they get
`link_required` and are asked for a password they never set. No takeover (the squatter can't sign in: codes go to the victim), but
the victim is stuck unless they think of "forgot password". Unactivated accounts are also never cleaned up.
**Fix:** an email isn't "owned" until proven. Google sign-in with a verified email that matches an **unactivated** account replaces
that account (it holds no data: it was never able to sign in). Plus: delete unactivated accounts after e.g. 7 days in `cleanup.py`.

### A-8 · Account activation happens on a plain GET · **Low-Medium · Confirmed**

Corporate email gateways and some mail apps (Outlook Safe Links, link scanners) open every link in an email automatically. A GET
that changes state gets "clicked" by a robot, so `activated = True` no longer proves a human read it.
**Fix options:** (a) the GET shows a page with an "Activate" button that POSTs; or (b) simpler overall: activation becomes the same
6-digit code screen as sign-in (`EmailCode` with `purpose="activate"`), which also removes the `ActivationLink` table (§4).

### A-9 · Dev server exposed to the internet with DEBUG on and public `/media/` · **Medium (now) · Confirmed**

`.env` has `DEBUG=True`, and the fixed ngrok domain (A7a) publishes the dev server whenever the tunnel is up. With DEBUG on:
Django's yellow error pages (code, local variables, SQL, most settings) are public, and `+ static(MEDIA_URL, ...)` in the root
`urls.py` serves **every uploaded file at `/media/` without login** — older uploads have guessable names
(`products/1/127/image/NewEggERD.png`), which defeats K1's "private files" work for anyone hitting the tunnel.
**Fix:** `DEBUG=False` whenever the tunnel is up (or protect the tunnel with ngrok's basic-auth/IP allow-list), and only add the
`static(MEDIA...)` line behind an explicit dev flag. Production is fine already (`static()` does nothing when DEBUG is off).

### A-10 · The old web app is still mounted and has a password-only login · **Medium · Scope question Q1**

I did not open its code (rule 5). But `urls.py` mounts it at `/`, and the settings comment confirms it has its own Django session
login. As long as it's deployed, a password alone (no email code, no Terms) opens that account's data in a browser — i.e. it is a
**2FA bypass for every account**, which fails pre-launch gate #1. I'm not proposing to change it; I'm asking to add one gate item:
*"the old web app's URLs are not mounted in production"*.

### A-11 · Django admin is password-only · **Medium (production) · Confirmed**

Admin uses its own session login: no email code, no axes-independent 2FA, reachable on the internet (hidden URL is not a lock).
If your superuser is also your everyday app account, its password alone gives full database access.
**Fix (pick one, Q9):** don't expose admin in production at all (use `manage.py shell` / a future dashboard), or IP allow-list it,
or add `django-otp`. And use a separate staff account that is never used in the app.

### A-12 · The old DRF token app is still installed · **Low · Confirmed**

`rest_framework.authtoken` is still in `INSTALLED_APPS` and imported in `api_views.py`. Its table may still hold the old
forever-tokens **in plain text** (they no longer work, since only knox is accepted, but they're sensitive dead data and confusing).
**Fix:** delete the rows, `migrate authtoken zero`, remove the app + import. (Phase 2 counts the rows first.)

### A-13 · Sessions never have to re-authenticate · **Low (debatable) · Confirmed**

knox's 30-day sliding expiry with no absolute maximum: a token that's used at least monthly lives forever, so a stolen token
does too (until the user notices it in the device list). Option: an absolute limit (e.g. re-sign-in every 180 days) checked in
`TokenAuthWithDeletedCheck` from `token.created`. **Q10.**

### A-14 · Email is stored in two places · **Low · Confirmed**

`User.email` (as typed, not unique) and `UserSecurity.email_key` (lowercase, unique). Code has to check both everywhere
(`signup`, `find_account_by_email`, `find_or_create_google_user`), and legacy users get their `UserSecurity` row lazily, so two
legacy users with the same email would make `get_user_security` crash (IntegrityError → 500) at sign-in.
**Fix:** a one-time data migration that gives every user a row, then one lookup helper and no fallbacks (§4).

### A-15 · Some rules exist only in code, not in the database · **Low · Confirmed**

- One Google account per user: checked in code, no `unique(user, provider)` constraint (two parallel connects could both pass).
- Username uniqueness is checked case-insensitively in code but the DB constraint is case-sensitive (`Bob` + `bob` racing).
- `EmailCode.purpose` / `LinkTicket.kind` / `AppLoginCode.result` are free text (a typo creates a new "kind" silently).

### A-16 · Missing security notices · **Low · Confirmed**

No email on a new Google sign-in / new device; no alert on repeated failed codes (A-3). The checklist asks for both.
(Password sign-ins already email a code, which doubles as a notice.)

### A-17 · Password rules vs. the checklist · **Low (debatable) · Confirmed**

You chose 12+ with capital/lowercase/number/special (A10e). The checklist (following NIST) says length matters, forced composition
doesn't, and recommends a breached-password check (Have I Been Pwned range API) instead. Not a vulnerability either way. **Q8.**

### A-18 · The 2FA rules differ per sign-in path and aren't written down · **Low · Confirmed**

Password sign-in: password + email code. Google sign-in: Google only. "Account exists" link-confirm: Google + password, no code.
Each is reasonable, but the checklist explicitly asks for the decision to be written down because mixed rules are where holes
come from. **Fix:** a short "who counts as proven" table in `auth/03-auth-flow-explained.md` (done during Phase 5).

### A-19 · Token is attached to every request regardless of host · **Low · To prove**

`AuthHeaderHandler` adds `Authorization: Token ...` to anything sent through the shared `HttpClient`. If an absolute URL ever goes
through it (e.g. `ImageCacheService.ToFullUrl` given a full address), the token goes to that host. **Fix:** attach only when the
request's host equals the API's host.

### Nits

- **N-1** `hash_code` is `sha256(SECRET_KEY + ":" + code)`. Use a real keyed hash (`hmac.new(key, msg, sha256)`) and include the
  challenge in the message. Not exploitable today; it's the textbook form.
- **N-2** `password_change` doesn't cancel outstanding reset/sign-in challenges; `login_verify` / Google flows don't re-check
  `is_active` before minting a token (knox refuses it on first use anyway, so it's cosmetic).
- **N-3** `api_views.py` is 3,255 lines with auth, inventory, files and market in one file. Splitting auth into `auth_views.py`
  would make every future audit easier. Not urgent; mention so it's a conscious choice.

### Seen in passing (not auth, logged so they aren't lost)

- **G-1** 22 uploaded files under `media/` are **tracked in git** (current tree, not history). They'd be published with the new
  repo. Add `media/` to `.gitignore` and untrack them.
- **G-2** `requirements.txt` is saved as UTF-16; pip copes, but some scanners/CI tools don't. Re-save as UTF-8.
- **G-3** `STATICFILES_STORAGE` was removed in Django 5.1, so WhiteNoise's compressed/manifest storage is silently off. Use `STORAGES`.
- **G-4** `.env` has `SQUARE_*` keys no code uses. Remove them (and rotate if they were ever real).
- **G-5** Placeholders that block release: `ApplicationId com.companyname...`, release `BaseUrl`.

---

## 4. The auth tables: is each one needed? And a cleaner design

### 4.1 Table by table

| Table | Job | Needed? | Verdict |
|---|---|---|---|
| `auth_user` (Django) | the account | yes | Keep. (A custom user model would be cleaner but switching mid-project is painful; not worth it now.) |
| `UserSecurity` | unique email, activated, Terms consent | yes | **Keep, make it the only source of truth for email** (backfill every user, drop the `User.email` fallbacks, A-14). Consent fields: see Q11 (history table or not). |
| `ActivationLink` | email-button activation | **no** | Could be replaced by `EmailCode(purpose="activate")`: one table, one verification path, fixes A-8. Option, Q12. |
| `EmailCode` | 6-digit codes (login, reset, set password, delete) | yes | Keep. Good generic design. Needs atomic counters (A-2) and per-user caps (A-3). |
| knox `AuthToken` | device tokens | yes | Keep. |
| `DeviceSession` | device name/platform next to the token | yes* | Keep. (*knox supports a custom token model, which would merge these two, but it's more change than value.) |
| `SocialIdentity` | Google `sub` → user | yes | Keep. Add `unique(user, provider)` (A-15). |
| `OAuthAttempt` | server-side state for the browser trip | yes | Keep; **drop `link_user`** (A-1). |
| `AppLoginCode` | one-time hand-off from browser to app | yes | Keep; **always store `google_sub`/`google_email`; decisions move to exchange** (A-1). |
| `LinkTicket` | `connect` + `confirm` kinds | half | **Drop the `connect` kind** (A-1); keep `confirm`. |
| `AuthEvent` | audit log | yes | Keep. |
| `DeletedAccountToken` | "this token's account was deleted" note | yes | Keep. Small, no personal data, swept after 31 days. Reasonable. |
| `ProcessedRequest` | idempotency (not auth) | yes | Keep; also compare `path` so a reused key on a different endpoint is refused (Phase 2 detail). |
| axes tables | lockout counters | yes | Keep. |
| DRF `authtoken_token` | old forever tokens | **no** | Remove (A-12). |
| `django_session` | admin's browser login only | yes (admin) | Goes away only if admin isn't deployed (Q9). |
| `django_cache` | throttle counts, daily cleanup flag | yes | Keep (shared across workers, correct choice). |

### 4.2 Proposed target design (what changes, in plain words)

**Rule 1 — "Decide after the proof."** The Google browser step only proves *who Google says this is*. Nothing about our accounts
changes until the app that started the flow proves itself with its PKCE verifier at `google/exchange/`.

```
App ── GET google/start/?app_challenge&app_state ──► Django          (no link_ticket any more)
Django ── redirect ──► Google ── redirect ──► google/callback/
   callback: check state → swap code (client secret) → verify ID token + nonce + email_verified
             → save AppLoginCode{google_sub, google_email, app_challenge}       ◄── NO user lookup, NO create, NO link
             → redirect vividlyhooked://auth/callback?code=…&app_state=…
App ── POST google/exchange/ {code, verifier}  [+ Authorization: Token … and password, only when CONNECTING] ──► Django
   exchange: PKCE ok? → now decide:
     signed-in request (connect)        → re-check password → link Google to request.user
     sub already linked                 → sign in
     email owned by ACTIVATED account   → 409 link_required + confirm ticket (unchanged)
     email owned by UNACTIVATED account → replace it, then create (A-7)
     otherwise                          → create account (terms page next, as today)
```
Effect: fixes A-1 and A-7, removes the `connect` ticket kind and `OAuthAttempt.link_user`, and the browser leg has no side effects
to replay or forge.

**Rule 2 — "Count first, atomically."** One tiny helper per one-time table: `use_attempt(row)` and `use_once(row)` built on
conditional `UPDATE`s (A-2). Every view calls them; no more `row.attempts += 1`.

**Rule 3 — "Limits per account, not just per IP."** A small `check_user_limit(user, kind)` that counts recent `EmailCode` sends and
`AuthEvent` failures for that user (both tables already exist, so no new table) (A-3).

**Rule 4 — "One place for email."** `UserSecurity.email_key` only, backfilled, one `find_user_by_email()` helper (A-14).

**Optional Rule 5 — "One way to prove an inbox."** Activation by code instead of link (removes `ActivationLink`, fixes A-8). Q12.

### 4.3 Things I considered and do NOT recommend

- **Short-lived access token + rotating refresh token** (the checklist's default). That pattern exists because JWTs can't be revoked.
  knox tokens are opaque, hashed, looked up on every request and deleted on logout: revocation is instant already. Adding refresh
  tokens would add a whole client-side refresh race problem for no security gain. (A-13 is the only piece worth borrowing.)
- **TOTP authenticator app + backup codes.** Stronger in theory, but: secret encryption at rest, backup codes, a recovery process,
  support burden, and a lot of code for a learner. With email codes the inbox is the root of trust (reset and sign-in both go
  there) — an honest, documented trade-off for this app. Q4.
- **Native Google Sign-In (Android Credential Manager → ID token → API).** Fewer moving parts on Android, but Windows has no native
  equivalent, so you'd maintain two flows. The server-in-the-middle design is defensible once Rule 1 is applied.
- **Switching to a custom user model** — the right call on day one, the wrong call with live data and migrations 0001–0032.

---

## 5. What happens next

The full phased plan, the checklist filtered for this stack, the test catalogue, tooling and the open questions are in
**`02-audit-plan.md`**. No fix is applied until the user has answered the questions and agreed the Phase 5 fix plan.
