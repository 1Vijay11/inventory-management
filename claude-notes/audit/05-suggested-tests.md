# Suggested tests (ideas for the future backend + frontend suites)

*Written 2026-11-30 by Claude. A catalogue of test ideas, not test code. ★ = already run once in the audit (`03-findings-log.md`),
so the expected result is known. ⚠ = currently FAILS (a known bug; the test should pass once `04-change-plan.md` is built).
Each line: **what to do → what must be true.** Ids are stable so notes can refer to them.*

## 0. How to organise them (suggestions)

- **Backend:** `pytest` + `pytest-django` (fresh test DB per run, automatic rollback), `factory_boy` for users/products/markets,
  `freezegun` for "10 minutes later" tests (code expiry, 24 h caps), `unittest.mock` / `responses` for Google, Django's
  `CaptureQueriesContext` for query budgets, `hypothesis` for property tests (money math, validation). Races need a real server +
  threads (like the audit's `burst` helper) or `TransactionTestCase` with threads; keep them in a separate "slow" group.
- **Frontend:** xUnit + NSubstitute/Moq for services; **bUnit** for Razor components; an in-memory SQLite for
  `LocalDatabaseService`/`OutboxService`; a fake `HttpMessageHandler` that returns scripted replies for `SyncEngine`,
  `AuthHeaderHandler` and services; Appium (later) for real-device flows.
- **Shared rule tables** (limits, upload rules, name rules) tested on **both** sides from the same list of cases, so app and server
  can't drift (like the 26/26 `UploadRules` cross-check).
- Group names below = suggested test files.

---

# BACKEND

## B1. Signup (`test_signup.py`)
- SU-1 ★ valid signup → 201, user + UserSecurity created together, terms version/time/IP/18+ saved.
- SU-2 missing username / email / password / confirm → 400 with the field named.
- SU-3 passwords don't match → 400.
- SU-4 each password rule alone fails: 11 chars, no capital, no lowercase, no number, no special, common password, all digits, too like username, too like email.
- SU-5 `accept_terms` / `confirm_18_plus` = false, missing, `"true"` (string), 1 → all refused (must be exactly `true`).
- SU-6 invalid emails: no @, two @, spaces inside, 255+ chars, unicode lookalikes → 400.
- SU-7 ★⚠ existing email in other case + spaces → same reply as a new email (after W7), notice email to the owner. *(still ⚠: F8d, moved to Stage 9 after F9a)*
- SU-8 ★ username with HTML / script / quotes → 400; emails never contain raw HTML from user input. *(✅ F8a: passes since 2026-12-02)*
- SU-9 ★ username 300 chars → 400 (not 500); 2 chars → 400; 30 chars → OK; 31 → 400. *(✅ F8a)*
- SU-10 ★ username with spaces / emoji / RTL characters → 400. *(✅ F8a)*
- SU-11 username taken (exact, different case) → 400 "taken".
- SU-12 ★ 5 parallel signups with one email → exactly 1 account, no 500. *(✅ F8a)*
- SU-13 ★ `Bob` and `bob` in parallel → 1 account, the other "taken". *(✅ F8a: the database index decides)*
- SU-14 signup sends exactly one email (code after W8) to the given address and nothing to anyone else.
- SU-15 signup rate limit: 6th signup from one IP within an hour → 429 with wait time.
- SU-16 signup body as a JSON list / string / null → 400.
- SU-17 extra fields (`is_staff`, `is_superuser`, `activated`) ignored.
- SU-18 email delivery failure (mock SMTP raising) → account still created, user can recover by signing in.
- SU-19 audit event `signup` written with method password, needs_attention true.

## B2. Email verification (`test_verify_email.py`, after W8; today's link tests in brackets)
- VE-1 right code → activated + token (today: link → activated page).
- VE-2 wrong code ×5 → challenge dead; right code after that refused.
- VE-3 code after 10 minutes (freezegun) → refused.
- VE-4 resend within 60 s → 429 with seconds left; after 60 s → new code, old code dead.
- VE-5 ★⚠ (today) HEAD/GET by a link scanner doesn't activate.
- VE-6 sign-in on an unactivated account with the right password → new verification code (purpose verify_email).
- VE-7 unactivated account older than 7 days removed by the cleanup job; email and username free again. *(✅ built in F8e; full keep/remove list in UN-9)*
- VE-8 verification codes count toward the per-user email cap.

## B3. Password sign-in + 2FA (`test_login.py`, `test_login_codes.py`)
- LG-1 ★ wrong password vs unknown user → identical status + body.
- LG-2 ★ timing: medians within noise (run as a slow/benchmark test).
- LG-3 ★ unactivated + wrong pw → 401; unactivated + right pw → 403 not_activated (or code after W8).
- LG-4 right pw → `code_required`, challenge, email_hint masked (`j•••@…`), resend_in 60; exactly 1 email with a 6-digit code.
- LG-5 ★ challenge used as `Authorization: Token` on every protected URL → 401.
- LG-6 ★ garbage / empty / expired / used challenge → `start_again`.
- LG-7 ★ 5 wrong codes → dead; right code afterwards → refused.
- LG-8 ★ user A's code on user B's challenge → refused.
- LG-9 ★ right code → token (64 hex), expiry ~30 days, DeviceSession with device name/platform cut to 100/30 chars.
- LG-10 ★ 10 parallel right codes → exactly 1 token.
- LG-11 ★⚠ 60 parallel wrong guesses → at most 5 comparisons, attempts in DB = number of comparisons.
- LG-12 ★⚠ resend doesn't reset the try budget (4 wrong, resend, 1 wrong → dead).
- LG-13 ★⚠ 15 correct-password sign-ins from 15 IPs → at most 10 code emails / 24 h per user.
- LG-14 ⚠ 10 wrong codes in 24 h across challenges → code sign-in frozen 24 h, alert email, needs_attention event.
- LG-15 freeze lifted by a password reset; lifted after 24 h (freezegun).
- LG-16 ⚠ 3 wrong codes → "someone has your password" email, once per 24 h.
- LG-17 ★ 20 instant resends → 0 extra emails.
- LG-18 resend count cap: 6th resend on one challenge → `start_again`.
- LG-19 ★⚠ sign in with email instead of username → code_required (after W7); unknown email → same "Invalid credentials".
- LG-20 email sign-in with different case/spaces → works.
- LG-21 account with no email → clear 400 (legacy).
- LG-22 ★⚠ legacy users sharing an email → no 500 (after W7 backfill).
- LG-23 last_login updated at verify; audit `signed_in` with path.
- LG-24 11th device sign-in → oldest token deleted, its DeviceSession gone.
- LG-25 expired tokens of the user cleaned at next sign-in.
- LG-26 email send failure at sign-in → 503 friendly message, no orphan challenge usable.
- LG-27 `is_active=False` user with right password → refused like wrong password.

## B4. Lockouts and rate limits (`test_throttles.py`, `test_axes.py`)
- RL-1 ★ 5 wrong passwords from one IP → 6th locked (429 locked_out), right password from that IP also locked.
- RL-2 ★ owner from another IP still signs in.
- RL-3 lockout ends after 15 min (freezegun / axes reset).
- RL-4 right password resets the axes counter.
- RL-5 ★ 20 failures on one username in 24 h → exactly one `many_failed_passwords` alert.
- RL-6 every auth endpoint's limit: login 10/min, code check 10/min, code send 5/h, signup 5/h, google 20/min, reset 5/h, activate 30/h → the next call 429 with `resend_in` and `Retry-After`.
- RL-7 ★⚠ 40 parallel from one IP vs 10/min → document the allowance (DRF burst) or tighten.
- RL-8 signed-in default 1000/h per user; file downloads have their own 5000/h.
- RL-9 `TRUSTED_PROXY_HOPS=0` ignores a fake `X-Forwarded-For`; `=1` uses the last hop only.
- RL-10 throttle counts survive across workers (shared DB cache): two processes share one budget.
- RL-11 all password-checking endpoints (link-ticket, disconnect, change, delete, link confirm) feed axes.

## B5. Forgot / reset / change / set password (`test_passwords.py`)
- PW-1 ★ forgot: real vs unknown email → same body shape and status, similar time, email only for real.
- PW-2 forgot for an email with an account but no usable email → decoy.
- PW-3 forgot twice within 60 s → second is a decoy, no second email.
- PW-4 ★ reset with right code → every token of the user dead; notice email; next sign-in still needs a code.
- PW-5 reset with a weak new password → 400 and the code try NOT used up.
- PW-6 ★⚠ 25 parallel reset guesses → ≤ 5 comparisons.
- PW-7 reset activates a not-yet-activated account.
- PW-8 decoy challenge from forgot can never reset anything.
- PW-9 ★ change: wrong current pw → 400 + axes count; right → other devices signed out, this one kept, notice email.
- PW-10 change on a Google-only account → 400 "use set a password".
- PW-11 set-password start on an account WITH a password → 400; within 60 s twice → 429.
- PW-12 set-password: code for user X used by user Y's token → refused.
- PW-13 set-password success → `has_password` true, sign-in with username+password works (and email after W7).
- PW-14 new password equal to the old one → decide (allow or refuse) and test it.
- PW-15 reset/change cancels outstanding sign-in and reset challenges (N-2, if adopted).

## B6. Sessions and devices (`test_sessions.py`)
- SE-1 ★ random / truncated / SQL-ish / empty token → 401.
- SE-2 ★ logout → that token 401, others alive.
- SE-3 ★ logout-all → all dead; with `keep_current: true` → current alive, others dead; `keep_current: "true"` (string) → treated as false.
- SE-4 sessions list: only live tokens, newest first, `is_this_device` true on exactly one.
- SE-5 ★ revoke another user's session id → 404.
- SE-6 ★ `is_active=False` → next request 401.
- SE-7 sliding expiry: use the token on day 29 → expiry moves; unused 31 days → 401 (freezegun).
- SE-8 ★ deleted account's other devices → 401 `account_deleted`; random invalid token → plain 401.
- SE-9 `DeletedAccountToken` notes swept after 31 days.
- SE-10 ★ old DRF authtoken key → 401.
- SE-11 knox token stored hashed: the DB never contains the raw token.

## B7. Account deletion and export (`test_account.py`)
- AC-1 ★ delete with password → 0 rows referencing the user in any table (generated over all models), files removed from storage.
- AC-2 delete without typing exactly `DELETE` (lowercase, spaces) → 400.
- AC-3 Google-only delete: start → code → delete; wrong code ×5 → dead.
- AC-4 goodbye email sent; failure to send doesn't undo the deletion.
- AC-5 AuthEvent rows keep the username with user NULL (by design) and are swept at 90 days.
- AC-6 export: zip contains account.json + 9 CSVs + README, only the caller's rows (seed two users, check none of B's names appear).
- AC-7 export never contains password hashes, tokens, codes, challenge hashes, other users' emails.
- AC-8 export 4th time in a day → 429.
- AC-9 CSV formula injection: product named `=HYPERLINK(...)` → decide (prefix with `'`) and test the export cell.
- AC-10 export of a 20k-product account under a time budget (e.g. < 5 s) and memory budget.
- AC-11 terms history rows included in export (after W11).

## B8. Terms (`test_terms.py`)
- TE-1 ★ user on an old version → every non-exempt view 403 `terms_required` (generated from the URL list).
- TE-2 exempt views work on an old version (list from `checks.py`).
- TE-3 accept with wrong version → 409 with `terms_version_required`.
- TE-4 accept with boxes not exactly true → 400.
- TE-5 accept saves version/time/IP; history row added (W11).
- TE-6 `inventory.W001` warns for a test view without HasAcceptedTerms and not on the exempt list.
- TE-7 brand-new Google account → `terms_never_accepted` true; after accept false.

## B9. Google (`test_google_*.py`, Google mocked except where noted)
- GO-1 ★ forged ID token (unknown key id / real key id with our signature / `alg=none`) → `error=failed` (uses Google's real keys: network test).
- GO-2 token for another client id (`aud`) → failed (needs a real token from OAuth Playground, manual/integration).
- GO-3 expired token → failed; `iss` not Google → failed.
- GO-4 ★ nonce from another attempt → failed.
- GO-5 ★ `email_verified` false → `email_not_verified`, no account.
- GO-6 ★ state unknown / used / expired → error page, no redirect.
- GO-7 user cancelled (`error` param) → redirect with `error=cancelled`, attempt used up.
- GO-8 Google token endpoint timeout / 500 → `error=failed`, logged.
- GO-9 start: challenge shorter than 43 / longer than 128, empty app_state, Windows state > 255 → error page.
- GO-10 ★ exchange: wrong verifier burns the code; reuse → 400; > 60 s → 400.
- GO-11 ★ known `sub` → sign in same user even if the Google email changed.
- GO-12 ★ email of an activated password account → 409 link_required, not linked until the password.
- GO-13 ★ link confirm: wrong password ×5 → ticket dead; right → linked + token + notice email; Google linked elsewhere meanwhile → start_again.
- GO-14 ★⚠ A-1: attacker's connect flow can't link a victim's identity (after W3: link target = token on the exchange).
- GO-15 ★⚠ unactivated squatter replaced; activated account never replaced.
- GO-16 ★⚠ no account exists until the exchange succeeds.
- GO-17 ★⚠ database refuses a 2nd Google identity for one user.
- GO-18 ★ Google-only: change password 400, disconnect 400 (last way in), delete needs a code.
- GO-19 disconnect with a password set + right password → unlinked, notice; wrong password → 400 + axes.
- GO-20 connect when already connected → `already_connected`; identity owned by someone else → `already_linked_elsewhere`.
- GO-21 auto-username from a Google email follows the username rules and is unique (`jayden.b`, `jayden.b2`…), even for odd local parts (`+tag`, very long, non-ASCII).
- GO-22 Windows `state` passed back unchanged; phones get none.
- GO-23 new Google sign-in on a new device → notice email (W6).
- GO-24 Google flow audit events (`signup` method google, `google_linked`, `google_disconnected`).

## B10. Authorization matrix (`test_authz_matrix.py`, generated)
- AZ-1 ★ every URL in `api_url.py` without a token → 401 (except the documented public list).
- AZ-2 ★ every object URL with user B's token on user A's ids (GET/PUT/POST/DELETE) → 404, A's data unchanged.
- AZ-3 ★ ids inside bodies: `market_id`, `categories`, `sub_category`, sale lines' `product_id`, `quantities` keys → never touch A's rows.
- AZ-4 ★ every list endpoint as B → none of A's ids.
- AZ-5 ★ mass assignment: `user`, `user_id`, `id`, `total`, `subtotal`, `line_total`, `unit_price`, `is_active`, `started_at`, `created_at` in bodies → ignored.
- AZ-6 a test that FAILS when a new URL is added without being in the matrix (forces every new endpoint into the suite).

## B11. Products, categories, subcategories (`test_products.py`, `test_categories.py`)
- PR-1 create with every field valid → 201, serializer shape stable (snapshot test).
- PR-2 ★⚠ every field × wrong type (text in numbers, list in text, object, null, bool) → 400, never 500.
- PR-3 boundaries: name 2/3/255/256; SKU −1/0/2,147,483,647/2,147,483,648; price −0.01/0/9,999.99/10,000; stock −1/0/1,000,000/1,000,001.
- PR-4 duplicate SKU → 400 with next free SKU; ★ 4 parallel same SKU → 1 created, others 400.
- PR-5 categories list with someone else's ids → silently ignored; with 101 ids → 400.
- PR-6 update partial fields only changes those fields.
- PR-7 SKU change to a taken one → 400; to own current → no-op.
- PR-8 delete → files gone from storage, sale items keep their snapshots (product_id NULL).
- PR-9 ★⚠ change-stock unknown action → 400; minus at 0 → 400; ★⚠ 20 parallel `add` → +20.
- PR-10 change-stock `add` during a running market → snapshot +1 (atomic).
- PR-11 category name 3/100/101 chars (★⚠ 101 → 500 today), case-insensitive duplicates, title-casing.
- PR-12 delete category → products lose it, products not deleted; delete subcategory → products' subcategory NULL? (check model: CASCADE today deletes products! verify intended).
- PR-13 suggested SKU = max + 1; empty account → 1.
- PR-14 description / notes length cap (5,000 after W4).

## B12. Files (`test_files.py`)
- FI-1 ★ HTML-as-JPG, SVG, PNG bomb, > 15 MB image, fake docx, macro docx (vbaProject.bin), macro odt (Basic/), EXE-as-PDF → 400.
- FI-2 real JPEG/PNG/WebP → stored as WebP ≤ 1600 px + 400 px thumbnail, EXIF/GPS stripped, rotation applied.
- FI-3 ★ path traversal names → random stored name under the user's folder.
- FI-4 ★ download someone else's image / thumbnail / pattern → 404; link pattern download → 404.
- FI-5 ★ text files served `text/plain` + `nosniff`; unknown type served as attachment.
- FI-6 `Cache-Control: private` on downloads.
- FI-7 quota: upload that would exceed 1 GB → 400, nothing stored; replacing a photo frees the old bytes.
- FI-8 parallel uploads near the quota → total never exceeds it (or document the allowance).
- FI-9 PDF that pikepdf can't read → stored as uploaded (no 500).
- FI-10 corrupted image (truncated) → 400.
- FI-11 ★⚠ pattern link `javascript:` / `data:` / `file:` → 400; http/https → OK; 501 chars → 400.
- FI-12 multi-pattern upload: one bad file → nothing saved.
- FI-13 product delete / account delete remove every stored file (check storage, not just rows).
- FI-14 upload throttle (W10) → 429 after the limit.

## B13. Markets, expenses, sales (`test_markets.py`, `test_sales.py`)
- MK-1 start market → snapshot rows for every non-discontinued product with current stock.
- MK-2 ★ second start while one runs → 400; ★⚠ 5 parallel starts → 1 running (DB constraint after W2).
- MK-3 end → ended_at set; end twice → 400.
- MK-4 update name/notes on running and ended markets; empty name → 400.
- EX-1 expense create/delete; amount −0.01 → 400; ★⚠ 1e12 → 400 (not 500); on someone else's market → 404.
- SA-1 sale create: prices from the server, snapshots copied, total = subtotal − discount + tip.
- SA-2 same product twice in items → one line with summed quantity.
- SA-3 discontinued product → 400; deleted product → 400; ended market → 400.
- SA-4 discount > subtotal → 400; negative tip → 400; ★⚠ tip 1e9 → 400; ★⚠ quantity 10^9 → 400.
- SA-5 ★⚠ 10 parallel sales of one product → stock decreases by exactly 10.
- SA-6 sale when stock is 0 → recorded, stock stays 0, `stock_clamped` true (after W2).
- SA-7 ★ (not reproduced yet) sale + product edit at the same moment → edit survives.
- SA-8 sale update: quantity up/down adjusts stock by the difference (atomically); item id not in this sale → 400; quantity 0 → 400.
- SA-9 sale delete → stock back for every line; product deleted meanwhile → no crash.
- SA-10 sale item delete: last line → 400; discount would exceed new subtotal → 400; stock back.
- SA-11 `sold_at` rules (W2): future > 5 min clamped; before market start clamped; missing → now.
- SA-12 money math property test (hypothesis): any valid lines/discount/tip → totals exact to the cent, never negative.
- SA-13 every write is idempotent: replay with the same key → same reply, no second sale, stock changed once.
- SA-14 ★⚠ same key on a different endpoint → 422 (W10).

## B14. Idempotency (`test_idempotency.py`)
- ID-1 ★ 6 parallel identical creates with one key → 1 row, identical replies.
- ID-2 failed request (400) not stored: retry with the same key after fixing the body → processed.
- ID-3 key from user A reused by user B → independent (keys are per user).
- ID-4 keys older than 90 days swept; replay after that is processed again (documented).
- ID-5 key longer than 64 chars / not a UUID → 400 (W10).

## B15. Validation and errors in general (`test_validation.py`, `test_errors.py`)
- VA-1 ★⚠ fuzz every write endpoint with a type-confusion matrix (string, int, float, huge int, negative, bool, null, list, object, empty) per field → only 2xx/4xx.
- VA-2 ★ 3 MB body → 400 JSON (after W4; HTML today); invalid JSON → 400.
- VA-3 non-object JSON body (list, string, number) → 400.
- VA-4 wrong content type (form data to a JSON endpoint) → 400/415.
- VA-5 every error reply is JSON `{"error", "code"}` (401, 403, 404, 405, 413, 415, 429, 500).
- VA-6 500 replies never contain tracebacks, SQL, file paths (DEBUG off).
- VA-7 unicode: emoji, RTL, zero-width characters, NUL byte in every text field → stored safely or 400.
- VA-8 the server limits table and the app's NameRules/limits produce the same verdict for the same inputs (shared cases).

## B16. Ops, settings, logging (`test_settings.py`, `test_logging.py`)
- OP-1 `check --deploy` with production env → no warnings (CI).
- OP-2 ★ BlankSecretsFilter: log lines with password/code/token/challenge/ticket/state/nonce values come out `***`; `status_code` untouched.
- OP-3 ★ full run of the suite, then grep logs for every password/code/token used → none.
- OP-4 ★⚠ debug page (DEBUG on) masks passwords and codes (W9 sensitive markers).
- OP-5 `/media/` not routed unless the explicit local flag is on.
- OP-6 cleanup job deletes exactly what's expired (each table) and nothing live; runs once per 24 h across processes.
- OP-7 migrations: apply from zero on an empty Postgres; no missing migrations (`makemigrations --check`).
- OP-8 system check W001 passes on the real URL list.

## B17. Performance budgets (`test_performance.py`, slow group)
- PF-1 ★ products list with 20k products: ≤ 20 queries (today 17), time budget.
- PF-2 ★⚠ CSV export 20k products: ≤ 10 queries (today 9,000+ / 45 s).
- PF-3 every list endpoint: query count independent of row count (N+1 detector: 10 rows vs 1,000 rows → same count).
- PF-4 market start with 20k products: 1 bulk insert (today 16 queries, 2.2 s).
- PF-5 account export 20k products: time + memory budget.


## B18. Usernames, email lookup, sign-in by email, clean-up (Stage 8, added 2026-12-02) (`test_account_rules.py`, `test_identity.py`)
*All of these were run once by hand during Stage 8 (scratch scripts), so the expected result is known. Write them as real tests later.*

**The rule functions (`inventory/account_rules.py`, plain unit tests, no server needed)**
- UN-1 `check_username`, one case per sentence: `None` / `""` / `"   "` → "Username is required."; `12345`, `["bob"]`, `True` → "must be
  text"; `"ab"` → "at least 3"; 31 chars → "30 characters or fewer"; `"<b>hi</b>"`, `"bob smith"`, `"bob@x.com"`, `"josé"`, Cyrillic
  `"bоb"`, `"bob" + NUL + "x"`, an emoji, `".hidden"`, `"-x-"`, `"___"` → the "can only use letters…" sentence; `"bob"`, `"  Jayden  "`
  (→ `"Jayden"`), `"jay.b_2-x"`, 30 × `x`, `"1abc"`, `"abc."` → fine.
- UN-2 `username_from_email`: `level.spendingtracker.help@…` → `level.spendingtracker.hel` (cut at 25); `O'Brien+Shop@…` → `obrienshop`;
  `a@…` → `user`; `__x.y@…` → `x.y`; `+++@…` → `user`; a taken base (other capitals) → `base2`, then `base3`; property test: 200+ random
  email local parts → every result passes `check_username` and is ≤ 30.
- UN-3 `find_user_by_email`: capitals + spaces → found; unknown → None; `""`, `"   "`, `None`, a list, a number → None; a user who has
  only `User.email` (no security row) → None.
- UN-4 `username_for_sign_in`: email (any capitals) → the real username; username in other capitals → the real spelling; unknown
  username / unknown email → the typed text unchanged; a list / dict / number → `""`; a legacy username containing `@` (made directly)
  → not found by email → typed text → still signs in when typed exactly.
- UN-5 `is_unused_unactivated_account`: a fresh unactivated empty account → True; each ONE of these alone makes it False: staff,
  superuser, no security row, activated, has signed in, has a product, has a market, has a Google link.
- UN-6 `get_user_security`: missing row → made (not activated, email_key = lowercased email); the email belongs to another account →
  row made WITHOUT an email + exactly one `email_clash` event with needs_attention; calling it again → no second event; two calls at
  once for the same user → one row.

**Database + migration**
- UN-7 the `lower(username)` index: creating `bob` when `Bob` exists → IntegrityError (also through Django admin "add user").
- UN-8 migration 0038 (with a migration-test tool, e.g. `django-test-migrations`): `Bob` + `bob` present → migrate stops naming both ids,
  no index made; one deleted → applies; backwards → index gone and a capitals twin is allowed again; forwards → refused again.

**Clean-up (`cleanup.py` step 7)**
- UN-9 with `date_joined` moved back: 8 days, unactivated, empty → removed. KEPT: 6 days old; 8 days with a product; with a market;
  with a Google link; activated; staff; has signed in; no security row. Count reported as "Unactivated accounts older than 7 days";
  a second run right after → 0; `cleanup_auth_rows` prints the line.

**Signup (`api_signup`) beyond B1**
- UN-10 username taken in other capitals → 400 "That username is already taken."; spaces around a good name → saved trimmed.
- UN-11 nothing is created by a refused signup (the email isn't in `UserSecurity` afterwards), for each bad username.
- UN-12 the IntegrityError fallback: force a race (two threads, same username / same email) → one 201, the other the normal "taken" /
  "can't be used" sentence, 0 × 500. Run 10+ rounds (slow group). A 4-way race `Bob` / `bob` / `BOB` / `bOB` → exactly 1 account.
- UN-13 the activation email (until F9b deletes it): an account whose username is HTML (made directly) → the HTML part shows
  `&lt;a href=…`, never a working link.
- UN-14 ⚠ `email` or `password` / `password_confirm` sent as a list or number → 400 (TODAY 500; fixed in F9a).

**Sign in with username or email (`api_login`) beyond B3**
- UN-15 email + right password → `code_required`; email in capitals with spaces → same; username in any capitals → same.
- UN-16 unknown email, unknown username, email + wrong password → the SAME 401 `Invalid credentials` (status + body identical).
- UN-17 timing (slow group, new IP each try): medians of unknown email / known email + wrong password / username + wrong password /
  unknown username all within the T-AUTH-3 rule (measured 224 / 255 / 206 / 209 ms).
- UN-18 one lockout counter per account: 5 wrong passwords typed with the EMAIL from one IP → locked; then the USERNAME (right password,
  same IP, any capitals) → 429 locked_out; the `password_failed` log rows name the real username, not the email.
- UN-19 non-text bodies → 401 not 500: username a list / dict, password a list / number, empty body.

**Forgot password**
- UN-20 email in capitals + spaces → the reset email is sent; email as a list / number / object / null → the decoy reply (was 500 for a list).

**"One last step" chooses the username (`terms_accept`, F8f)**
- UN-21 new Google account sends `username` → 200, `/me/` shows it, terms accepted, a `username_chosen` event with `{"from", "to"}`.
- UN-22 bad names (each sentence of UN-1, plus `null` and a list) → 400 and NOTHING saved: `/me/` still says `terms_never_accepted`, the
  name is unchanged.
- UN-23 someone else's name in other capitals → 400 "taken"; its own suggestion in other capitals → 200 (allowed).
- UN-24 `username` left out → 200, the suggestion stays (old app versions).
- UN-25 `username` on a later re-accept, or from a password account → 400 "Your username can only be chosen when your account is
  created."; a re-accept WITHOUT a username still → 200.
- UN-26 two new accounts send the same name at the same moment (10+ rounds) → one 200, one 400, the loser saved nothing, 0 × 500.

**Google (beyond B9)**
- UN-27 a brand-new Google account's username follows UN-2 (e.g. `O'Brien+Shop.x@Gmail.com` → `obrienshop.x`) and
  `decide_google_account` answers `"created"`.
- UN-28 an account with NO security row holding the same email (made like Django admin) → Google makes a NEW account (200) and leaves
  the old one untouched (user's choice "a", T-GOOG-9b).

---

# FRONTEND (MAUI / Blazor)

## F1. Token storage and HTTP (`AuthHeaderHandlerTests`, `SecureTokenStoreTests`)
- FH-1 token present → `Authorization: Token …` added; absent → none.
- FH-2 ⚠ request to a host other than the API → no token header (A-19).
- FH-3 401 with a token → token cleared, `SessionExpired` raised once even for 5 parallel 401s.
- FH-4 401 without a token → nothing happens.
- FH-5 401 on `logout/` → no "you were signed out" event.
- FH-6 401 body `account_deleted` → `AccountDeleted` raised, not `SessionExpired`.
- FH-7 403 `terms_required` → `TermsRequired` raised; other 403s → nothing.
- FH-8 body still readable by the caller after the handler peeked at it.
- FH-9 network exception → logged and rethrown.
- FH-10 SecureStorage failure on read → null (signed out), on save → exception surfaces.

## F2. AuthService (`AuthServiceTests`)
- AS-1 login `code_required` → challenge kept in memory only (never SecureStorage/Preferences/log).
- AS-2 login `not_activated` → pending username set, navigates to Check Email (or code page after W8).
- AS-3 verify success → `SetUser` BEFORE `SaveToken` (order matters for the outbox), AppState refreshed.
- AS-4 logout with 0 unsent → server told first, token cleared, user cache file deleted, photos + pending files deleted, log cleared.
- AS-5 logout with unsent changes → cache kept, token cleared, session cleared.
- AS-6 logout offline → still logs out locally within 5 s.
- AS-7 ForgetDeletedAccount → that account's cache, outbox, photos, files gone.
- AS-8 Google: returned `app_state` mismatch → ignored; cancel → no error shown; `error=email_not_verified` → right message.
- AS-9 Google `link_required` → link ticket kept in memory, LinkGoogle page opened.
- AS-10 PKCE: verifier 43 chars base64url; challenge = server's formula (cross-check with the Python function on fixed inputs).
- AS-11 reset / delete challenges never persisted; cleared after success.
- AS-12 ⚠ connect Google sends the token + intent + password on exchange (after W3).

## F3. Pages (bUnit: `LoginTests`, `SignupTests`, `VerifyCodeTests`, …)
- PG-1 Login: empty fields → button disabled / message; server error text shown as-is; "you were signed out" shown once.
- PG-2 Signup: rules shown; boxes required; username rules (W7) checked before sending. *(✅ built in F8a: see UA-1, UA-2)*
- PG-3 VerifyCode: 6 digits only, paste works, resend countdown from `resend_in`, attempts left shown, `start_again` → back to Login.
- PG-4 ForgotPassword: always the same "if an account exists" message.
- PG-5 AccountSettings: Google-only shows "Set password", not "Change"; disconnect hidden/blocked when it's the only way in; device list marks this device; sign out one / all others.
- PG-6 AcceptTerms: both boxes required; 409 → reloads the new version; "one last step" wording for new Google accounts.
- PG-7 Delete account: typed DELETE required; unsent-changes warning shown when the outbox isn't empty.
- PG-8 Routes guard: signed out → Login; terms not ok → AcceptTerms; `/account` reachable without terms.
- PG-9 ⚠ EditProduct: a `javascript:` pattern link is not rendered as a clickable link.
- PG-10 MainLayout reacts to `SessionExpired`, `AccountDeleted`, `TermsRequired` exactly once each.

## F4. Offline cache and sync (`OutboxServiceTests`, `SyncEngineTests`, `LocalDatabaseServiceTests`)
- SY-1 each reply branch: 2xx → removed + id swap; 401 → Pending; 429 → Pending + message; 403 terms → Pending; 403 other → Failed; 404 delete → done; 404 other → Failed + gone; 4xx → Failed with server text.
- SY-2 ⚠ 5xx once → retried later; 5xx 5× on one entry → Failed, later independent entries still sent (B-2 / W5).
- SY-3 ⚠ server down (every entry 5xx) → round stops, nothing marked Failed.
- SY-4 negative ids: create offline → `-1`; sync → real id swapped in every dependent row and queued entry.
- SY-5 blocking: a sale of a product whose create failed stays blocked; discarding the product warns about dependent sales.
- SY-6 idempotency key generated once per entry and reused on every retry (never regenerated).
- SY-7 order preserved: entries for the same thing sent in creation order.
- SY-8 cache-first reads: page shows cached data instantly; background refresh replaces it only when different (CacheCompare 23.0 == 23).
- SY-9 per-user cache files: user A's file never opened while user B is signed in; switch users → B sees only B.
- SY-10 cache tables created on first run and on upgrade (new columns added, old rows kept).
- SY-11 a refresh that started before a write finished doesn't hide the new row (known gap noted in decisions-log).
- SY-12 ⚠ NameRules max lengths match the server (shared case list, W4) so nothing is queued that the server will refuse.
- SY-13 UploadRules verdicts = server verdicts on the shared 26-file set (+ new cases).

## F5. Market mode in C# (`MarketStatsBuilderTests`, `DashboardStatsBuilderTests`, `SaleServiceTests`)
- MS-1 parity with the old Python numbers on a fixed dataset (the 332 checks, kept as a regression fixture).
- MS-2 empty market, market with one sale, refunds via deleted sales, discount = subtotal, tips only.
- MS-3 ⚠ hourly chart uses `sold_at` (after W2), time zone = the user's, daylight-saving day.
- MS-4 cart survives app restart; × removes one; clear empties.
- MS-5 complete sale offline → queued with the cart's time; stock lowered in the product cache immediately.
- MS-6 `stock_clamped` in a reply → notice shown.
- MS-7 MarketFormat money/date formatting: negative zero, large values, cultures with comma decimals.

## F6. Products UI and media (`ProductListBuilderTests`, `PhotoShrinkerTests`, `ImageCacheServiceTests`)
- PL-1 grouping by subcategory, totals, discontinued excluded from value, sorting stable.
- PL-2 PhotoShrinker: sideways EXIF photo comes out upright; output ≤ limits; non-image refused.
- PL-3 ImageCacheService: downloads with the token, caches by fingerprint, new fingerprint → re-download; ⚠ absolute URL refused (A-19).
- PL-4 cleared on logout / account deletion.

## F7. Platform and lifecycle (manual or Appium, Phase 4 list)
- PF-A1 airplane mode mid-sale / mid-upload → change queued, no duplicate after reconnect.
- PF-A2 server down at launch → cached data shown, no crash.
- PF-A3 token revoked from another device while open → Login with message; unsent changes kept.
- PF-A4 sign out → sign in as another user → no trace of the first.
- PF-A5 backgrounded for hours / process killed by Android → returns to a working screen.
- PF-A6 photo permission denied / revoked later → clear message, rest of the app works.
- PF-A7 unsolicited `vividlyhooked://auth/callback?code=…` → ignored.
- PF-A8 Windows: token survives restart (SecureStorage unpackaged); a second Windows user account can't read it.
- PF-A9 release build: no cleartext http; debug log targets off; Google sign-in works on the store/internal-track build.
- PF-A10 large font / small screen on the sale page (UX, optional).

## F8. Stage 8 in the app (added 2026-12-02) (`FieldLimitsTests`, bUnit `SignupTests`, `LoginTests`, `AcceptTermsTests`, `AccountServiceTests`)
- UA-1 shared table: `FieldLimits.CheckUsername` gives EXACTLY the server's `check_username` sentence for every case (one list of
  inputs used by both test suites; Stage 8 checked 332 cases: the UN-1 list + 300 random strings of letters, digits, `. _ - @ + !`,
  spaces, tabs and `é`, length 0–35).
- UA-2 Signup: `bad name!` → the "can only use letters…" sentence shown and NO request sent; the hint under the box is shown.
- UA-3 Login: the label says "Username or email"; the box allows 254 characters; a 255-character paste is cut; the check sentence
  says "Username or email must be 254 characters or fewer."
- UA-4 AccountSettings: "You can sign in with <username> or your email." shown only when `HasPassword` is true (hidden for Google-only).
- UA-5 AcceptTerms: the Username box shows ONLY when `TermsNeverAccepted`; it starts with `AppState.Username`; a bad name → the
  sentence, and no request; the re-accept page has no box.
- UA-6 `AcceptTermsRequest` JSON: `Username = null` → no `"username"` key at all; `"my.shop"` → `"username": "my.shop"`.
- UA-7 `AccountService.AcceptTermsAsync("x")` on success → `MarkTermsAccepted` + one `RefreshProfileAsync` → `ProfileChanged` fires and
  MainLayout's name updates; with `null` → no profile refresh.
- UA-8 a server 400 on AcceptTerms (e.g. "That username is already taken.") → shown as-is, the page stays, nothing marked accepted.
