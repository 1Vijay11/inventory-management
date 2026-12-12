# Mobile App Launch Checklist: Auth, Data & Request Handling

Nov 29, 2026 · @Jayden

## How to use this checklist

If you can't tick an item, either fix it or write down why it doesn't apply. "I didn't know about it" is the gap this list exists to close.

The golden rule behind almost every item: **the server is the only thing you control.** The mobile app runs on a device someone else owns. Anything in the app (hidden buttons, client-side checks, API keys, "the UI never sends that") can be read, modified, or bypassed with a proxy like Burp, mitmproxy or Charles in about ten minutes. Every rule that matters must be enforced on the backend.

The second rule: **assume everything happens twice, out of order, at the same time, on a bad network.** Most production bugs in a first app come from that, not from the happy path.

## Passwords, signup and account lifecycle

Passwords are the first factor, so 2FA doesn't excuse a weak password setup.

**Storage**

- [ ] Passwords hashed with a slow, salted algorithm: Argon2id (first choice), bcrypt or scrypt. Never MD5, SHA-1, SHA-256 alone, or anything "encrypted" that can be decrypted.
- [ ] Use your framework's built-in hasher (Django, ASP.NET Identity, Passport etc.) instead of rolling your own.
- [ ] Passwords never appear in logs, crash reports, analytics events or error messages. Check request-body logging middleware specifically.

**Signup**

- [ ] Email normalized before saving and comparing (trim, lowercase). `Bob@Mail.com` and ` bob@mail.com  ` must be the same account.
- [ ] Unique constraint on email **in the database**, not just a "check if exists" query in code (two fast signups will both pass the check).
- [ ] Email ownership verified before the account can do anything sensitive.
- [ ] Minimum length of 8+ (NIST suggests allowing up to 64+); block known-breached passwords (e.g. Have I Been Pwned range API). Don't force weird composition rules.
- [ ] Signup is rate limited and ideally bot-protected, or you'll get thousands of fake accounts.

**Login**

- [ ] Same error message for "no such user" and "wrong password" ("Invalid email or password"). Otherwise attackers can list which emails have accounts.
- [ ] Same for "forgot password": always say "If that email exists, we sent a link."
- [ ] Response time roughly equal for existing and non-existing users (hash a dummy password when the user isn't found).
- [ ] Brute-force protection: rate limit per account AND per IP, with growing delays or temporary lockout. Make sure lockout can't be abused to lock real users out forever.

**Password reset**

- [ ] Reset tokens are long, random (crypto RNG), single-use, and expire (15–60 min).
- [ ] Store a hash of the reset token, not the token itself.
- [ ] Using a reset link invalidates all other reset links and **logs out all existing sessions**.
- [ ] Reset does not bypass 2FA. After resetting the password, the user still has to pass 2FA to log in.
- [ ] Reset link host is hardcoded server-side, never built from the request's `Host` header (host header poisoning).
- [ ] Notify the user by email when their password changes.

**Account changes and deletion**

- [ ] Changing email, password, or 2FA settings requires re-entering the password or a fresh 2FA code ("step-up auth").
- [ ] Email change: confirm on the new address AND notify the old address with a way to undo.
- [ ] Account deletion exists in the app. Apple and Google both require in-app account deletion for apps that allow account creation.
- [ ] Deletion actually removes or anonymizes the data (and you know which tables, files and third-party services hold it). Decide soft vs hard delete on purpose.
- [ ] Disabling or banning an account kills its active sessions immediately, not when the token happens to expire.

## Two-factor auth

The most common 2FA bug is that it only exists in the UI: the server issues a usable token after the password step, and the 2FA screen is just a screen.

**The flow itself**

- [ ] After a correct password, the server returns only a short-lived, limited "2FA pending" token (5–10 min) that can do nothing except submit a 2FA code. No real access or refresh token until the code is verified.
- [ ] Every protected endpoint rejects the pending token. Test this directly with curl/Postman, not through the app.
- [ ] The 2FA step is bound to the same login attempt (same pending token / user). A valid code for user A can't complete user B's login.
- [ ] Skipping the 2FA screen (killing the app, deep-linking past it, calling the next endpoint directly) gets you nothing.

**Codes**

- [ ] TOTP (authenticator app) preferred over SMS. SMS is vulnerable to SIM-swap and costs money per message; if you offer it, treat it as the weaker option.
- [ ] TOTP secrets stored encrypted at rest (not hashed, the server needs to read them), never sent back to the client after setup.
- [ ] Accept a small clock-drift window (±1 time step of 30s) and no wider.
- [ ] A TOTP code can't be reused within its window (store the last used time step per user). Prevents replay.
- [ ] Emailed/SMS codes: random from a crypto RNG, expire in 5–10 min, single-use, stored hashed, and a new code invalidates the old one.
- [ ] Comparison uses a constant-time compare.

**Brute force**

- [ ] A 6-digit code has only 1,000,000 possibilities. Limit attempts per pending token (e.g. 5) and per account over time, then force a fresh password login.
- [ ] "Resend code" is rate limited (e.g. once per 60s, few per hour). Unlimited resend = SMS bill attack and spam to the victim's phone.
- [ ] Failed 2FA attempts are logged and, after a threshold, the user is alerted (someone has their password).

**Setup and recovery**

- [ ] Enabling 2FA requires confirming one valid code from the new authenticator before it's switched on (otherwise a typo locks the user out).
- [ ] Backup/recovery codes generated at setup (8–10 single-use codes), shown once, stored hashed.
- [ ] Disabling 2FA or regenerating backup codes requires password + current 2FA code.
- [ ] A clear, documented account recovery path for "lost my phone and my backup codes". Support staff recovery must verify identity properly; this is where social-engineering attacks happen.
- [ ] "Remember this device" (if you offer it) uses a separate random, expiring, revocable device token, not a flag the client sets.
- [ ] Emails sent on 2FA enabled, disabled, and new device login.

**Interaction with Google Sign-In**

- [ ] Decide explicitly: does a Google login also require your app's 2FA? Common answer: no, rely on Google's own 2FA, but then a Google login must not be a way to dodge 2FA on a password account (see next section).
- [ ] Write that decision down; mixed rules are where holes come from.

## Google Sign-In and account linking

The app gets a Google ID token; the **server** must verify it. If the app just sends "I'm user@gmail.com" and the server trusts it, anyone can log in as anyone.

**Token verification (server-side)**

- [ ] Verify the ID token on the backend with Google's official library (or Google's JWKS keys), every time. Never decode-only.
- [ ] Check the signature, `iss` (accounts.google.com / https://accounts.google.com), `exp`, and that `aud` equals **your** client ID(s). Without the `aud` check, a token issued to some other app works on yours.
- [ ] Identify the user by Google's `sub` claim (stable unique ID), not by email. Emails can change and be reused.
- [ ] Only trust the email if `email_verified` is true.
- [ ] After verifying, issue your own session/tokens. Don't use the Google token as your API token.
- [ ] Use a nonce if your library supports it, to stop a captured token being replayed.

**Account linking (the dangerous part)**

- [ ] Decide what happens when a Google login's email matches an existing password account. Do NOT silently merge them. Safer options: ask the user to log in with their password first and then link Google, or link only when `email_verified` is true and the user confirms.
- [ ] Reverse case: someone signs up with password using an email that already belongs to a Google account. Don't create a duplicate; don't hand over the account either.
- [ ] Pre-account takeover: an attacker registers a password account with the victim's email (unverified), victim later signs in with Google and gets merged into the attacker's account. Unverified accounts must never be merge targets.
- [ ] A Google-only user has no password. Make sure "change password", "forgot password" and "disable 2FA (needs password)" flows don't crash or become a bypass for them.
- [ ] Unlinking Google from an account that has no password would lock the user out. Block it or require setting a password first.
- [ ] Store linked identities in a separate table (`user_id`, `provider`, `provider_subject`) with a unique constraint on (`provider`, `provider_subject`).

**Config and platform gotchas**

- [ ] Separate OAuth client IDs for Android, iOS and web, and the server accepts all the ones you actually use as valid `aud` values.
- [ ] Android: the **release** SHA-1/SHA-256 signing fingerprints are registered in Google Cloud Console, and also the Play App Signing key fingerprint. Classic bug: works in debug, fails for everyone after publishing.
- [ ] iOS: URL scheme / reversed client ID configured; test on a real device.
- [ ] OAuth consent screen moved from "Testing" to "Production", or only your listed test users can sign in.
- [ ] Request minimal scopes (`openid email profile`).
- [ ] If you ship on iOS with Google Sign-In, check Apple's current rules on also offering Sign in with Apple (App Store guideline 4.8).
- [ ] Handle the user cancelling the Google sheet, no Google Play Services, and no network, without crashing.
- [ ] User revokes your app in their Google account settings: next login should just work again cleanly.

## Tokens, sessions and secure storage on device

A common working setup: short-lived access token (5–15 min) + long-lived refresh token that is stored server-side, rotated on every use, and revocable.

**Tokens**

- [ ] Access tokens expire quickly. If you use JWTs, remember they can't be revoked before expiry without extra work, so keep them short.
- [ ] JWT secret/key is long, random, in env/secret storage, and different per environment. Library is configured to reject `alg: none` and only accept your algorithm.
- [ ] JWT payload holds no secrets or personal data beyond IDs (it's only base64, anyone can read it).
- [ ] Refresh tokens are stored hashed in the DB with user, device, created, last used, expiry.
- [ ] Refresh token rotation: each use issues a new one and invalidates the old. If an old one is used again, assume theft and revoke that whole token family.
- [ ] Logout revokes the refresh token server-side, not just deleting it from the phone.
- [ ] "Log out of all devices" exists and works; password change and 2FA change trigger it.
- [ ] A sessions/devices list for the user is a nice extra ("iPhone, last active 2h ago — revoke").
- [ ] Server checks the user still exists and isn't disabled when refreshing.

**Storage on the phone**

- [ ] Tokens stored in iOS Keychain / Android Keystore-backed storage (e.g. `expo-secure-store`, `react-native-keychain`, MAUI `SecureStorage`). Never AsyncStorage, SharedPreferences, plain files, or SQLite in plaintext.
- [ ] Nothing secret is hardcoded in the app bundle: no DB passwords, no admin keys, no third-party secret keys. Assume the APK/IPA will be decompiled. Public keys (e.g. a Maps key) should be restricted by app signature/bundle ID in the provider console.
- [ ] Sensitive screens excluded from app-switcher snapshots if relevant; no tokens in screenshots, clipboard, or logs (`console.log(token)` in a release build is a real leak).
- [ ] On logout, clear tokens AND cached user data, images, query caches, and local DB rows. Next user on the same phone must not see the previous user's data.
- [ ] iOS Keychain survives app uninstall. Handle a fresh install that finds old tokens (usually: clear them on first launch).

**Refresh logic in the client (where juniors get bitten)**

- [ ] When several requests fail with 401 at once, only **one** refresh call happens; others wait for it and retry. Otherwise with rotation, the second refresh uses an already-rotated token and logs the user out.
- [ ] Retry the original request only once after refresh; no infinite 401 → refresh → 401 loops.
- [ ] If refresh fails, go to login cleanly, keeping any unsaved user input if possible.
- [ ] App resumed after days in the background: expired tokens handled without a crash or blank screen.
- [ ] Distinguish 401 (not authenticated → refresh/login) from 403 (authenticated but not allowed → show error, don't log out).

## API and request handling: validation, authorization, rate limiting

The number one real-world API bug is broken object-level authorization: `GET /orders/124` returns someone else's order because the server only checked that you're logged in, not that order 124 is yours.

**Authorization**

- [ ] Every endpoint that touches a record checks ownership/permission on the server: `WHERE id = ? AND owner_id = current_user`, or an explicit policy check. Logged-in is not the same as allowed.
- [ ] The user ID comes from the verified token, never from the request body or URL (`"userId": 5` in the body is attacker-controlled).
- [ ] Test by logging in as user A and requesting user B's IDs on every endpoint (GET, PUT, PATCH, DELETE). Sequential integer IDs make this trivial to exploit; UUIDs help but don't replace the check.
- [ ] Mass assignment blocked: clients can't set fields like `role`, `is_admin`, `owner_id`, `balance`, `email_verified` by including them in a PATCH. Use explicit allow-listed serializers/DTOs.
- [ ] Responses only include fields the client needs. No password hashes, other users' emails, internal flags, or TOTP secrets leaking through a "return the whole model" serializer.
- [ ] Admin endpoints protected by role checks on the server, not just hidden in the UI.
- [ ] Default is deny: a new endpoint without an explicit permission setting should fail closed.

**Input validation**

- [ ] Validate every input on the server: type, length, range, format, allowed values. Client validation is UX only.
- [ ] Parameterized queries / ORM everywhere; no string-built SQL.
- [ ] Max request body size; max string lengths; max array lengths; max page size on list endpoints (`?limit=1000000` should not work).
- [ ] File uploads: size limit, type checked by content not extension, random filenames, stored outside the web root / in object storage, images re-encoded, no executable serving.
- [ ] User content rendered in any web view or admin panel is escaped (stored XSS).
- [ ] Any feature that fetches a URL the user supplies (link previews, image by URL) can't reach internal addresses (SSRF).
- [ ] Money and quantities validated: no negative quantities, no client-supplied prices. The server calculates totals.

**Rate limiting and abuse**

- [ ] Rate limits on login, 2FA verify, 2FA resend, signup, password reset, and anything that sends email/SMS or costs money (stricter limits).
- [ ] General per-user and per-IP limits on the whole API to absorb buggy clients and scrapers.
- [ ] Limits stored somewhere shared (Redis, DB) if you run more than one server instance; in-memory counters reset on deploy and don't work across instances.
- [ ] Return `429 Too Many Requests` with `Retry-After`; the app shows a friendly message and backs off instead of hammering.
- [ ] Be careful keying on IP: mobile carriers put many users behind one IP (CGNAT). Prefer per-account limits where you can, and only trust `X-Forwarded-For` from your own proxy.
- [ ] Expensive endpoints (search, reports, exports) have tighter limits or are async jobs.

**Errors and responses**

- [ ] Consistent error format (`{ "error": { "code": "...", "message": "..." } }`) and correct status codes: 400 validation, 401 unauthenticated, 403 forbidden, 404 not found, 409 conflict, 422, 429, 500.
- [ ] Return 404 (not 403) for records the user doesn't own, so you don't confirm they exist.
- [ ] No stack traces, SQL errors, file paths or framework debug pages in production responses (`DEBUG=False`).
- [ ] Timeouts on every outbound call your server makes (DB, email provider, Google, payments). One slow dependency without a timeout can hang every request.
- [ ] API is versioned (`/v1/`) or otherwise able to change without breaking old app versions (see mobile section).
- [ ] CORS locked to your own origins if you have any web clients; not `*` with credentials.

## Database setup and data integrity

Put the rules in the database, not only in code: constraints are the last line of defence when two requests, a bug, or a manual script all disagree.

**Schema and constraints**

- [ ] Primary keys on every table; foreign keys with a deliberate `ON DELETE` (cascade, restrict or set null). Deleting a user should not leave orphan rows or fail halfway.
- [ ] `UNIQUE` constraints for anything that must be unique: email, username, (provider, provider\_subject), (user\_id, item\_id) for likes/favourites/bookings etc.
- [ ] `NOT NULL` and `CHECK` constraints where they apply (quantity >= 0, end\_date > start\_date, status in allowed values).
- [ ] Correct types: money as integer cents or `DECIMAL`, never float. Timestamps stored in UTC (`timestamptz`), converted to local time only for display.
- [ ] Strings: decide case sensitivity (emails) and length limits; know your DB collation.
- [ ] Soft-delete (`deleted_at`) applied consistently, and unique constraints still behave (a deleted user's email shouldn't block a new signup, or should; decide).

**Performance**

- [ ] Indexes on every foreign key and every column you filter or sort by (`user_id`, `created_at`, `status`, `email`). Run `EXPLAIN` on your main queries.
- [ ] No N+1 queries: loading 50 items should not run 51 queries. Use `select_related`/`prefetch_related`, `Include`, joins.
- [ ] Every list endpoint is paginated. Prefer cursor/keyset pagination (`WHERE created_at < ?`) for feeds; offset pagination skips or duplicates rows when new data is inserted while scrolling.
- [ ] Test with realistic volume (100k+ rows), not 12 test records. Things that are instant with 12 rows time out with a million.
- [ ] Connection pooling configured; pool size fits your DB's max connections across all server instances. Serverless/many instances can exhaust connections fast.
- [ ] Query timeouts set so one bad query can't hold a connection forever.

**Transactions**

- [ ] Multi-step writes that must all succeed or all fail are wrapped in a transaction (create order + order items + decrement stock + charge).
- [ ] Don't call slow external services (email, payment, HTTP) while holding a DB transaction open. Commit first, then send, or use a job queue/outbox.
- [ ] Know your isolation level and what it does and doesn't protect against.

**Migrations and environments**

- [ ] Schema changes only through versioned migrations committed to the repo; never hand-edited in production.
- [ ] Migrations are backward compatible with the currently-running code (add a nullable column first, backfill, then make required; never rename/drop a column the live app still uses). Old app versions in the wild will keep calling the old API for months.
- [ ] Large table migrations tested for locking (adding an index or a NOT NULL column can lock a big table for minutes).
- [ ] Separate dev, staging and production databases with different credentials. Never test against prod data.
- [ ] DB not reachable from the public internet; app connects with a least-privilege user (no superuser, no DROP rights).
- [ ] Seed/fixture data can't accidentally run against production.

**Backups and data safety**

- [ ] Automated backups with point-in-time recovery, stored separately from the DB.
- [ ] **A restore has actually been tested.** An untested backup isn't a backup.
- [ ] Encryption at rest and TLS for DB connections.
- [ ] Know where personal data lives (DB, logs, backups, analytics, email provider) for deletion requests and privacy laws (PIPEDA in Canada, GDPR if you have EU users).

## Concurrency: many users, many devices, same data

The classic bug is read-then-write: two requests both read "1 seat left", both pass the check, both book it. Code that is correct for one user is often wrong for two at once.

**Races and double actions**

- [ ] Check-then-act logic ("is it available? then take it", "has user voted? then add vote", "enough balance? then spend") is made atomic: a unique constraint, a conditional update (`UPDATE stock SET qty = qty - 1 WHERE id = ? AND qty > 0` and check rows affected), or a row lock (`SELECT ... FOR UPDATE`).
- [ ] Counters updated atomically in SQL (`count = count + 1`), never read-modify-write in app code.
- [ ] Double-tap on a submit button can't create two records: disable the button while in flight AND make the server safe (the client fix alone isn't enough).
- [ ] Idempotency keys for create/payment endpoints: the app sends a unique key per action; the server stores it and returns the original result if the same key arrives again. Mobile networks retry, and a request can succeed on the server while the phone sees a timeout.
- [ ] Retries (client or server) only automatically retry requests that are safe to repeat (GET, or idempotent writes).
- [ ] Background jobs and webhooks are safe to run twice (most queues and providers deliver "at least once").
- [ ] Scheduled jobs don't run twice when you scale to two server instances (use a lock or a single scheduler).

**Same user, multiple devices**

- [ ] Lost updates: phone and tablet both open the same record, both edit, last save silently wins. Use optimistic concurrency: a `version` or `updated_at` column; update `WHERE id = ? AND version = ?`; return 409 Conflict if it changed, and let the app reload or merge.
- [ ] Changes made on one device show up on the other: pull-to-refresh, refetch on app focus, or push/websocket updates. Decide which and make stale data obvious.
- [ ] Deleting on device A while device B is editing: B gets a clean 404/410 and a message, not a crash or a resurrected record.
- [ ] Logging out or changing password on one device: decide whether others are logged out, and make it happen server-side.
- [ ] Per-device push notification tokens stored per device (not one per user), removed on logout, and cleaned up when the push provider reports them invalid.
- [ ] Settings/preferences: decide if they're per account (synced) or per device, and be consistent.

**Offline and sync (if the app works offline at all)**

- [ ] Queued offline actions replay in order, with idempotency keys, and handle conflicts or rejections (item was deleted, permission removed) without losing the user's work silently.
- [ ] Client-generated IDs (UUIDs) for records created offline, so replays don't duplicate.
- [ ] Clock on the phone is not trusted for ordering or security: server sets `created_at`, server decides expiry. Users can set their phone to any date.

**Many users at once**

- [ ] Load test the main flows (login, home feed, main write action) with a tool like k6, Locust or JMeter at a few times your expected peak. Watch DB connections, CPU, response times and error rate.
- [ ] Thundering herd: a push notification sent to all users makes everyone open the app at the same second. Can your backend take that spike? Stagger sends or cache the landing data.
- [ ] Caching: anything cached is invalidated when the data changes, and per-user data is never served from a shared cache to another user (check CDN and proxy caching of authenticated responses: `Cache-Control: private, no-store`).
- [ ] Hot rows (a global counter everyone updates) don't become a lock bottleneck.

## Mobile-client failure modes

Unlike a website, you can't force everyone onto the latest version, and the network disappears mid-request all the time.

**Network**

- [ ] Every request has a timeout, a loading state, an error state with retry, and an empty state. No infinite spinners.
- [ ] Tested on slow 3G, flaky Wi-Fi, airplane mode toggled mid-request, and switching Wi-Fi → cellular. (Android emulator and iOS Network Link Conditioner can simulate these.)
- [ ] Request finishes after the user left the screen: no crash, no state update on an unmounted screen, no stale response overwriting newer data (cancel or ignore out-of-date responses).
- [ ] Fast typing in search doesn't fire a request per keystroke (debounce) and old results don't arrive after new ones.
- [ ] HTTPS only. No cleartext traffic allowed in release builds (Android `usesCleartextTraffic`, iOS ATS exceptions removed).

**App versions**

- [ ] Forced/soft update mechanism: the app sends its version (header), and the server can reply "update required" so you can retire broken or insecure versions.
- [ ] API changes are additive; old app versions keep working until you deliberately force them off. Don't remove a field the old app reads.
- [ ] Unknown enum values or new fields in responses don't crash old apps (parse defensively).
- [ ] Feature flags / remote config for risky features so you can turn them off without a store release (store review can take days).

**App lifecycle and device**

- [ ] Backgrounding and returning, after minutes and after days. Android may kill the process and restore the screen with no in-memory state.
- [ ] Rotation, split-screen, dark mode, large font sizes, small screens and notches / safe areas.
- [ ] Deep links and push notification taps when logged out, logged in as a different user, or for an item that was deleted or isn't yours (server must still check access).
- [ ] Permissions denied (camera, location, notifications, photos) and permission revoked later in system settings: the app degrades gracefully.
- [ ] Low storage, low memory, older OS versions you claim to support, and at least one cheap Android phone.
- [ ] Time zones and locales: user in a different zone, daylight-saving changes, 24h vs 12h, non-English characters and emoji in names and inputs, right-to-left if relevant.

**Release builds**

- [ ] Test the actual release build (minified/obfuscated, release signing, production API URL). Things break in release that work in debug: ProGuard/R8 stripping, missing release keys, wrong env file.
- [ ] Debug menus, test accounts, dev API URLs and verbose logging removed or disabled in release.
- [ ] Crash reporting (Sentry, Crashlytics) set up before launch, with personal data scrubbed.
- [ ] Privacy policy URL, App Store privacy labels / Play Data safety form filled in accurately for what you collect (including through Google Sign-In and analytics SDKs).

## Security hygiene, ops, monitoring

You can't fix what you can't see: if something breaks at 2am, logs and alerts are how you find out before your users tell you in a one-star review.

**Secrets and config**

- [ ] No secrets in git, ever (check history too, not just the current files). Use env vars or a secret manager; add `.env` to `.gitignore`; run a scanner like gitleaks.
- [ ] A secret that was ever committed or pasted somewhere public is rotated, not just deleted.
- [ ] Different keys per environment; production keys only on production.
- [ ] Know how to rotate every secret (JWT key, DB password, Google client secret, email API key) without a long outage.

**Dependencies and server**

- [ ] Dependency vulnerability scanning on (Dependabot, `npm audit`, `pip-audit`, `dotnet list package --vulnerable`), and someone actually reads the alerts.
- [ ] Lockfiles committed so builds are reproducible.
- [ ] Framework security settings for production: debug off, secure cookies, HSTS, allowed hosts set.
- [ ] Admin panel (e.g. Django admin) not at the default URL, behind strong auth and 2FA, ideally IP-restricted.

**Logging and audit**

- [ ] Structured logs with a request ID that the app can show in error messages, so a user report can be traced.
- [ ] Security events logged: logins (success/fail), 2FA failures, password/email/2FA changes, token reuse detected, permission denied, rate limit hits.
- [ ] Logs never contain passwords, tokens, 2FA codes, full card numbers, or reset links. Mask emails/PII where you can.
- [ ] Log retention set; logs aren't world-readable.

**Monitoring and alerts**

- [ ] Uptime check on the API and alerts for error rate spikes, slow responses, DB CPU/connections, disk space, and queue backlog.
- [ ] Alerts go to a person who will see them.
- [ ] Cost alerts on your cloud, SMS and email providers (an SMS-pumping attack or a retry loop can run up a big bill overnight).

**Deploys and incidents**

- [ ] Deploys are repeatable (CI/CD), run tests first, and can be rolled back quickly.
- [ ] Zero-downtime deploys or a maintenance plan; the app handles 502/503 during deploy gracefully.
- [ ] A short written plan for "we leaked data / got breached": who to contact, how to revoke all sessions, how to rotate keys, legal obligation to notify users.
- [ ] Terms of service and privacy policy exist and match what the app really does.

## Must-test list

Each row is a concrete test with a pass condition. Run the security ones directly against the API (curl, Postman, an automated test), not through the app UI, because attackers won't use your UI either. Automate the ones marked as backend tests so they run on every change.

| Area | Test | Pass condition |
| --- | --- | --- |
| 2FA | Log in with correct password, then call a protected endpoint with the pending token | 401/403, no data |
| 2FA | Submit wrong code 6+ times | Locked out of that attempt; must re-enter password |
| 2FA | Reuse a TOTP code that just worked | Rejected |
| 2FA | Submit user A's valid code with user B's pending token | Rejected |
| 2FA | Hit "resend code" 20 times fast | Rate limited after a few; no 20 SMS sent |
| 2FA | Reset password, then log in | 2FA still required |
| 2FA | Use a backup code twice | Second use rejected |
| Google | Send a forged/edited Google ID token | Rejected (signature) |
| Google | Send a valid Google token issued for a different client ID | Rejected (`aud`) |
| Google | Send an expired Google token | Rejected |
| Google | Google login with email matching an existing password account | No silent merge; follows your linking rule |
| Google | Sign in with Google on a **release** build installed from the store/internal track | Works |
| Google | Google-only user opens "change password" and "disable 2FA" | No crash, no bypass |
| Login | Wrong password vs non-existent email | Identical message and similar timing |
| Login | 50 wrong passwords against one account | Throttled/locked; real user can still recover |
| Tokens | Call API with expired access token | 401, app refreshes once and retries |
| Tokens | Fire 5 requests at once with an expired token | Exactly one refresh call; user stays logged in |
| Tokens | Reuse an old (rotated) refresh token | Rejected and that token family revoked |
| Tokens | Log out, then use the old refresh/access token | Refresh rejected; access token dies within its short lifetime |
| Tokens | Change password on device A | Device B's session is revoked |
| Tokens | Disable a user in the admin | Their next request fails |
| Tokens | JWT with `alg: none` or tampered payload | Rejected |
| AuthZ | As user A, GET/PUT/DELETE every endpoint with user B's IDs | 404 for all |
| AuthZ | PATCH your profile with `role: admin` / `is_staff: true` / `owner_id` | Field ignored or 400 |
| AuthZ | Call admin endpoints as a normal user | 403 |
| AuthZ | Call every endpoint with no token | 401 (except truly public ones) |
| Input | Huge strings, empty strings, emoji, SQL quotes, HTML/script tags, negative and huge numbers | 400 or safely stored; no 500 |
| Input | `?limit=1000000` and `?page=-1` | Capped / 400 |
| Input | Upload a 500 MB file and a script renamed `.jpg` | Rejected |
| Concurrency | Same create request sent twice in parallel (double-tap) | One record |
| Concurrency | Same request retried with the same idempotency key | Same result, no duplicate |
| Concurrency | Two users claim the last item / seat at the same time | Exactly one succeeds |
| Concurrency | Edit the same record on two devices, save both | Second save gets 409 or a merge, not silent overwrite |
| Concurrency | Delete on one device while editing on another | Clean error, no crash |
| Rate limit | Hammer login, signup, reset, 2FA resend | 429 with `Retry-After`; app shows a message |
| DB | Run main screens with 100k+ rows seeded | Responses stay fast; no N+1 in query logs |
| DB | Restore last night's backup into a fresh database | It works, and you timed it |
| DB | Delete a user | No orphans, no FK errors; data gone where it should be |
| Mobile | Airplane mode mid-request; slow 3G | Error + retry, no infinite spinner, no duplicate submit |
| Mobile | Background app for a day, reopen | Session refreshes or clean login; no crash |
| Mobile | Log out, log in as another user on same phone | No trace of previous user's data |
| Mobile | Deep link / push to someone else's item | Server denies; app shows not-found |
| Mobile | Old app version against new API | Still works, or shows "update required" |
| Mobile | Deny every permission | App still usable where possible |
| Ops | Trigger a 500 in production | It shows in logs/crash reporting with a request ID; no stack trace to the client |
| Ops | Search logs for passwords, tokens, codes | Nothing found |

## Pre-launch gate

If any of these ten is a "no", don't ship yet. They're the items that cause account takeovers, data leaks, or data loss.

1. The server rejects every protected request made with only a password (no completed 2FA).
2. Google ID tokens are verified server-side, including `aud`, and users are keyed by `sub`.
3. Every endpoint checks the record belongs to the caller (user A can't read or change user B's data).
4. Passwords are hashed with Argon2id/bcrypt; tokens live in Keychain/Keystore; no secrets are in the app bundle or git.
5. Login, 2FA, reset, signup and SMS/email sends are rate limited with shared storage.
6. Refresh tokens are revocable, rotated, and revoked on logout and password change.
7. Unique constraints and atomic updates protect anything that can be double-submitted or raced.
8. Backups run and a restore has been tested.
9. Production has debug off, no stack traces in responses, and crash reporting + alerts on.
10. The release build (not debug) has been tested end-to-end on real Android and iOS devices, including Google Sign-In.

**Good references to keep:** the [OWASP Mobile Application Security](https://mas.owasp.org/) guide and checklist (MASVS), the [OWASP API Security Top 10](https://owasp.org/API-Security/), the [OWASP Authentication Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html), and Google's [Verify the Google ID token on your server side](https://developers.google.com/identity/sign-in/web/backend-auth) guide.
