# Audit change plan: what will change, why, and how the new logic works

*Written 2026-11-30 by Claude, after Phases 1–3 (`01-…`, `03-findings-log.md`). **Plan only: no code was written or changed.**
The user decides when each workstream gets built; when it does, it still follows the working rules (plan agreed → small steps →
snippets + mini tests → notes updated).*

**Decisions this plan is built on** (user, 2026-11-30): every recommended default in `02-audit-plan.md` §7 **except Q10**
(no absolute session limit: the sliding 30-day knox expiry stays). So: email codes stay the only 2FA (Q4); fix signup
enumeration (Q6); accept email at sign-in (Q7); keep the current password rules (Q8); admin not exposed in production + separate
staff account (Q9); Terms acceptance history table (Q11); activation by code (Q12); local cache stays unencrypted (Q13);
multi-device edits stay "last write wins" but stock must be atomic (Q14); forced-update / request ids / crash reporting are
deploy-time recommendations (Q15); git/repo hygiene and old keys wait for the new repo (Q19, user: "not now").

## How each workstream is written

**Problem** (with the proof) → **Why it matters** → **New design** (the logic step by step, in plain words) → **Data changes** →
**App changes** → **Edge cases** → **What stays the same** → **Re-tests** (ids from `03-…` / `05-…`).

## Order (dependencies first)

| # | Workstream | Fixes | Size | Depends on |
|---|---|---|---|---|
| W1 | Atomic one-time secrets | A-2 | S | — |
| W2 | Stock and money integrity | B-1, B-14, B-18 | M | — |
| W3 | Google: decide after the proof | A-1, A-7, T-GOOG-11, A-15 (Google part) | L | W1 |
| W4 | Input validation layer + one error format | B-3, B-4, B-8, B-9, B-10, A-4 (server part) | M | — |
| W5 | Sync engine resilience | B-2 | S | W4 (root cause), but can go first |
| W6 | Per-account limits and alerts | A-3, A-16 | M | W1 |
| W7 | Identity hygiene: usernames, email, sign-in by email | A-4, A-5, A-6, A-14, A-15, B-15, B-16 | M | W4 |
| W8 | Verify email by code (replaces the activation link) | A-8, B-13 (part) | M | W6, W7 |
| W9 | Dev environment, admin, leftovers | A-9, A-11, A-12, B-13 | S | — |
| W10 | Smaller hardening | B-5, B-6, B-7, B-11, B-12, B-17, A-19 | S each | W4 |
| W11 | Terms acceptance history | Q11 | S | — |
| W12 | Write the rules down | A-17, A-18 | S | after W3/W8 |
| W13 | Deploy-time gate (later) | A-10, A-11, Q15, Q18 | — | deployment |

Suggested build order: **W9 (minutes, removes the live dev exposure) → W1 → W2 → W5 → W4 → W3 → W6 → W7 → W8 → W10 → W11 → W12.**

---

## W1 · Atomic one-time secrets (A-2)

**Problem.** Every "N tries" and "works once" rule reads the row, decides in Python, then saves. 60 parallel guesses evaluated 11
guesses on one code while the database recorded 5 (T-2FA-6b). Same pattern for link-ticket password tries, Google one-time codes,
OAuth `state`, activation links.

**Why it matters.** The 5-try limit is what makes a 6-digit code safe. If parallel requests multiply it, the limit is a suggestion.

**New design: "claim first, then check".** Two small shared helpers in one new module (e.g. `inventory/one_time.py`), used by every
view that consumes a secret:

1. **Use up a try** (for codes and tickets with an `attempts` column):
   - Step 1: ask the database to add 1 to `attempts` **only if** it is still below the limit, still unused and not expired — as a
     single conditional UPDATE. The database answers "1 row changed" or "0 rows changed".
   - Step 2: if 0 rows changed → the code is dead (used, expired or out of tries) → reply `start_again`. Nothing else runs.
   - Step 3: only now compare the code (constant-time, as today).
   - Step 4: wrong → reply with tries left (read back from the row). Right → go to helper 2.
   Because the try is counted *before* the comparison and the database does the counting, 60 parallel requests can only ever get 5
   comparisons between them: the 6th UPDATE finds `attempts = 5` and changes nothing.
2. **Use it once** (for every "works once" secret: codes, tickets, app codes, OAuth state, activation):
   - Step 1: a conditional UPDATE that sets `used_at = now` **only if** `used_at` is still empty.
   - Step 2: "1 row changed" → this request owns it, continue. "0 rows" → someone else got there first → `start_again`.

**Where it's used.** `login_verify`, `password_set`, `password_reset`, `account_delete` (code path), `google_link_confirm`
(password tries + use once), `google_exchange` (use once before PKCE, as today but atomic), `google_callback` (state use once),
activation (until W8 removes it).

**Data changes.** None (same columns). Optional: an index on `(challenge_hash)` already exists via `unique=True`.

**App changes.** None.

**Edge cases.** Right code arriving as the 6th parallel request → refused (correct: the limit was spent). Two parallel right codes →
one token, the other `start_again` (already true today; now guaranteed rather than lucky).

**Stays the same.** Every message, status code and limit number.

**Re-tests.** T-2FA-3, T-2FA-6/6b, T-2FA-7, T-AUTH-10, T-GOOG-5, plus new "parallel link-confirm passwords".

---

## W2 · Stock and money integrity (B-1, B-14, B-18)

**Problem.** Stock is read into Python, changed, and the whole product row is saved back. Two devices at once lose updates:
10 sales → stock 20 → 14 (should be 10); 20 "+1" taps → 9 (T-RACE-5/9). `product.save()` also rewrites name/price with the values
read earlier, so a sale could undo a price edit made at the same moment (not reproduced, same root cause). "Only one running market"
is a Python check. Offline sales get the sync time instead of the sale time.

**Why it matters.** Stock and sales are the product. Market mode is explicitly multi-device (phone at the stall, tablet, PC), and the
outbox replays batches of sales quickly after reconnecting: exactly the parallel pattern that loses updates.

**New design.**
1. **Stock changes are done by the database, not Python.** Every place that changes stock (`sale_create`, `sale_update`,
   `sale_delete`, `sale_item_delete`, `change_stock`) says to the database "stock = stock − N for product X" as one statement
   (Django's `F()` expression), instead of "stock = the number I read earlier − N". Two parallel sales then both subtract.
2. **Never save the whole product row for a stock change.** Only the stock column is written. A price edit on another device can't
   be undone by a sale.
3. **Oversell rule made explicit.** Today stock silently stops at 0 (`max(0, …)`). Keep that behaviour (a stall can sell an item that
   was miscounted; refusing a real sale is worse), but do it in the database: "stock = greatest(stock − N, 0)". Record that it
   happened (the reply says `stock_clamped: true` for that line) so the app can show "stock for X was already 0".
4. **Reading stock for the reply:** after the update, read the fresh value back and return that (the app's cache needs the truth).
5. **Snapshot "+1" in `change_stock`:** the market snapshot's `stock_at_start` is also changed with an `F()` update.
6. **One running market per user, enforced by the database:** a partial unique constraint "only one row per user where
   `is_active` is true". A second parallel start then fails at the database; the view turns that into the same friendly 400
   ("You already have a running market") instead of a 500.
7. **Sale time from the device, checked by the server (B-18).** The app already knows when the sale happened. New optional field
   `sold_at` on `sales/create/`:
   - Server rules: if missing → now (old app versions keep working). If present: must not be more than 5 minutes in the future
     (clock skew allowance), must not be before the market's `started_at` minus 5 minutes, must not be after `ended_at` if the
     market has ended… except sales queued offline before the end, so the rule is "not after `ended_at` + 24 hours". Outside those
     bounds → clamp to the nearest bound and log it (never reject a real sale over a clock problem).
   - Stored in a new `Sale.sold_at` column; `created_at` stays as "when the server received it" (audit value). Stats use `sold_at`.
   - Why this doesn't break the checklist's "don't trust the phone clock" rule: that rule is about **security** (expiry, ordering of
     auth events). `sold_at` is business data the user could type anyway; the server still owns `created_at`.
8. **Money and quantity limits in the database:** CHECK constraints `quantity >= 1`, money columns `>= 0` on Sale, SaleItem,
   MarketExpense (Product already has them). W4 makes the views refuse bad values first; the constraints are the last line.

**Data changes.** Migration: partial unique constraint on Market; CHECK constraints; new `Sale.sold_at` (nullable at first, filled
from `created_at` for old rows, then made required). Before adding the constraint, check no user has 2 running markets.

**App changes.** Send `sold_at` (the cart's completion time, in UTC) with each sale; read `stock_clamped` and show a small notice;
stats builders use `sold_at` when present (fall back to `created_at`).

**Edge cases.** Sale of a deleted product (product id gone) → unchanged behaviour (400 "doesn't exist"). Sale update that adds
quantity → also an `F()` update. Two devices editing the *same sale* → still last write wins for payment/discount (Q14), but stock
stays right because each difference is applied atomically.

**Stays the same.** Prices always from the server, discount ≤ subtotal rule, transaction around each sale, all reply shapes (plus
the new optional fields).

**Re-tests.** T-RACE-5, T-RACE-5b, T-RACE-8, T-RACE-9, new T-RACE-11 (parallel sale update + delete), T-AZ-4, stats parity tests.

---

## W3 · Google: decide after the proof (A-1, A-7, T-GOOG-11, A-15 Google part)

**Problem.** Account decisions happen in `google_callback` (the browser leg) before the app proves with its PKCE verifier that it
started the flow. Proven: an attacker's connect ticket links the victim's Google to the attacker's account (T-GOOG-8); accounts are
created even if no app ever finishes (T-GOOG-11); an unactivated squatter blocks the real owner (T-GOOG-9); the DB allows two Google
identities per user (T-GOOG-12).

**Why it matters.** A-1 is the only finding that puts one user inside another user's account. Fixing the order also removes moving
parts.

**New design: the browser leg only *learns*, the exchange *decides*.**

*Sign-in (and sign-up) with Google, new flow:*
1. App makes its PKCE verifier + challenge and `app_state` (unchanged) and opens `google/start/?app_challenge&app_state`. **No
   `link_ticket` parameter exists any more.**
2. `google/start/` saves an OAuthAttempt (state hash, nonce, Google verifier, app challenge, app state, Windows state) and redirects
   to Google (unchanged, minus `link_user`).
3. `google/callback/`: use up the state (W1 helper), swap Google's code (client secret), verify the ID token + nonce +
   `email_verified` (all unchanged). Then **only** save an AppLoginCode holding: Google `sub`, Google email, the app's challenge,
   60 s expiry. **No user lookup, no account creation, no linking.** Redirect to the app with the one-time code.
4. App posts `google/exchange/` with code + verifier (+ device name/platform).
5. `google/exchange/`: use the code once (W1), check PKCE. **Now** decide, in this order:
   - a. `sub` already linked to a user → sign that user in (token). *(was in callback)*
   - b. Email belongs to an **activated** account → 409 `link_required` + a `confirm` LinkTicket (unchanged behaviour; the person
     must type that account's password at `google/link/confirm/`).
   - c. Email belongs to an **unactivated** account (never proved the inbox, never signed in, so it can hold no data) → delete that
     account (log `squatter_replaced` with `needs_attention`), then continue as d. *(fixes A-7)*
   - d. Nobody has this email → create the account (activated, no Terms yet → Accept Terms page, as today) and sign in.
   Every account change now happens **after** the PKCE proof, by the app that started the flow.

*Connect Google from Settings (signed in), new flow:*
1. App asks for the user's password **in the app** (as today), but doesn't trade it for a ticket.
2. App runs the same browser trip (steps 1–3 above). The callback still only learns `sub` + email.
3. App posts `google/exchange/` **with its own `Authorization: Token …` header**, plus `intent: "connect"` and the password.
4. Exchange: code once + PKCE (as above) → it's a signed-in request with intent connect → re-check the password (same
   `check_password`, axes applies) → rules: `sub` already linked to someone else → `already_linked_elsewhere`; this user already
   has a Google identity → `already_connected`; otherwise link it to **`request.user`** (the account whose token made this request),
   send the "Google was connected" notice. Reply `{"status": "linked"}`.
   An attacker can no longer pre-load "link to me" into a URL: the link target is whoever's token is on the exchange request, and
   only the app that started the trip has the verifier.
   *Google-only users can't reach this (they already have Google).*

*What gets deleted:* the `connect` kind of LinkTicket and `google/link-ticket/` endpoint; `OAuthAttempt.link_user`; the
`AppLoginCode.result` values `signed_in`/`linked` (the code just carries the Google identity).

**Data changes.** Migration: drop `OAuthAttempt.link_user`; AppLoginCode keeps `google_sub` + `google_email` for every code;
**unique constraint (user, provider)** on SocialIdentity (T-GOOG-12); remove `connect` tickets. Expired rows are swept by the
existing cleanup job.

**App changes.** `AuthService`: `RunGoogleBrowserAsync` stops passing a link ticket; `ConnectGoogleAsync` sends the exchange with
the token header (it already has one through `AuthHeaderHandler`), `intent` and password; the separate "get link ticket" call goes.
`LinkGoogle.razor` (confirm flow) unchanged.

**Edge cases.** User cancels on Google → unchanged (`error=cancelled`). Exchange arrives with a token for user X but the browser
trip was started by another install → impossible to complete without that install's verifier. Squatter deletion only when the
existing account is unactivated **and** has never signed in (`last_login` empty) **and** has no products/markets (belt and braces).
Two parallel exchanges for a new email → the unique email key makes the second fail; turn that into "try again" rather than 500.

**Stays the same.** Everything Google verifies, PKCE on both legs, `state`/nonce, `email_verified`, the confirm-with-password path,
the scopes, the Windows `state` passthrough, the one-time code's 60 seconds.

**Re-tests.** T-GOOG-1…12 (T-GOOG-8 must now show "no link"; T-GOOG-9 must give the owner an account; T-GOOG-11 must show no
account until exchange), Phase 4 live Google session.

---

## W4 · Input validation layer + one error format (B-3, B-4, B-8, B-9, B-10, A-4 server part)

**Problem.** 22 of 25 malformed bodies crash with 500 (T-IN-1). Text fields have no maximum except the DB column (so 101-char category
→ 500, which also feeds B-2). `javascript:` links accepted. Unknown `change-stock` action → 200. Errors come back in three shapes, two
of them HTML.

**Why it matters.** A 500 is a lie ("the server broke") about a client mistake: the app retries it forever (B-2), it pollutes logs,
and with DEBUG on it leaks (A-9). Validation is also where most future bugs get caught for free.

**New design.**
1. **One small "readers" module** (copying the good pattern already in market mode: `read_money`, `read_whole_number`). Each reader
   takes the raw value + its limits and returns either the clean value or an error message. Readers: text (trimmed, min/max length,
   no control characters), whole number (min/max, refuses booleans and floats with decimals), money (2 decimals, min/max), yes/no
   (only real true/false), id list (list of whole numbers, max length), web link (only `http://` / `https://`, max 500).
2. **One limits table** (in the plan below and later in code, the same numbers on server and app, like `UploadRules`):

   | Field | Rule |
   |---|---|
   | category / subcategory name | 3–100 characters (= the column) |
   | product name | 3–255 |
   | SKU | whole number 0–2,147,483,647 |
   | price | money 0–9,999.99 (the column holds 4 digits + 2 decimals) |
   | stock | whole number 0–1,000,000 |
   | description, pattern description | 0–5,000 characters |
   | pattern name | 1–255; pattern link: http/https only, ≤ 500 |
   | market name | 1–255; market notes 0–5,000 |
   | expense description | 1–255; amount money 0–999,999.99 |
   | discount / tip | money 0–99,999.99, and sale total must fit 999,999.99 |
   | sale quantity | 1–10,000 per line; at most 200 lines per sale |
   | category id list | at most 100 ids |
   | `change-stock` action | exactly `add` or `minus`, else 400 |

3. **Every write view reads its body through the readers first** and answers 400 `{"error": "..."}` on the first problem, before
   touching the database. A JSON body that isn't an object → 400 "Body must be a JSON object".
4. **One error format for the whole API**: the existing exception handler is extended so DRF's own errors (`{"detail"}`, 401, 404,
   405, 415, throttles) come out as `{"error": "...", "code": "..."}`; Django-level errors on `/api/` (oversized body 400, any 500)
   also return JSON via an API-specific handler (the HTML pages stay for the browser pages). 500 replies say only "Something went
   wrong on our side" + a short error id that also appears in the server log (first step toward Q15's request ids).
5. **Database as the last line**: CHECK constraints from W2; text columns already cap length.

**App changes.** `NameRules` gets the **maximum** lengths from the table (fixes the B-2 root cause on the app side: the user is told
before the change is queued, exactly like `UploadRules` does for files). Add/Edit Product enforce the same numbers. `EditProduct.razor`
only makes a link clickable if it starts with http(s) (B-4 display side).

**Edge cases.** Old app versions that sent numbers as strings (`"12.5"`): money/whole-number readers accept numeric strings, as
`read_money` does now. Existing over-long data in the DB (if any) is untouched; the rule applies to new writes.

**Stays the same.** All happy-path replies; the market views (already mostly right) just switch to the shared readers.

**Re-tests.** T-IN-1 (expect 0 × 500), T-IN-2…6, T-SYNC-1 (101 chars → 400, not 500), new per-field boundary tests (05).

---

## W5 · Sync engine resilience (B-2)

**Problem.** A change that always gets a 5xx is retried forever and stops the whole round, so nothing queued behind it ever syncs.

**Why it matters.** The offline queue is the app's promise that nothing is lost. One poisoned entry silently breaks that promise for
every later change, and the user isn't told (the entry stays Pending, not Failed).

**New design.**
1. Keep "5xx = maybe temporary, retry", but count it: each entry already has `AttemptCount`; add a separate **server-error count**
   (consecutive 5xx for that entry).
2. **Back off** between retries of that entry (e.g. 1 min, 5 min, 15 min, 1 h), so a struggling server isn't hammered.
3. After **5 consecutive** 5xx on the same entry → mark it **Failed** with "The server couldn't save this change" → it appears on the
   Sync Issues page (Retry / Discard), exactly like other failures.
4. **Don't stop the round for one entry's 5xx** — skip it and continue with entries that don't depend on it (the existing blocking
   rules already know dependencies: e.g. a sale of a product whose create failed stays blocked). Stop the round only when several
   different entries in a row get 5xx (that's "server is down", not "this entry is bad").
5. With W4, bad input becomes a 400 → Failed straight away with the server's message, so poisoned entries become rare; W5 is the
   safety net for real server bugs.

**Data changes.** One new column on the outbox table in the app's SQLite (`ServerErrorCount`, `NextAttemptAt`), added by the existing
`LocalDatabaseService` table creation (old rows default to 0 / now).

**Edge cases.** Server down for an hour → many entries each get 1–2 errors, the "several in a row" rule stops the round, nothing is
marked Failed prematurely (counts reset on any non-5xx reply). Retry from Sync Issues resets the counters.

**Re-tests.** New client tests: 5xx once then 200; 5xx forever → Failed after 5 with later entries still sent; server down →
nothing Failed; dependency blocking preserved (05, SyncEngine section).

---

## W6 · Per-account limits and alerts (A-3, A-16)

**Problem.** Resend resets attempts (20 guesses on one sign-in proven); every new sign-in with the right password gives 5 more
guesses and an email; limits are per IP only (15 sign-ins from 15 IPs → 15 emails). No alert on failed codes.

**Why it matters.** The email code is the second factor. Someone who already has the password should get a *small, fixed* number of
guesses per day, and the owner should be told loudly.

**New design.** All counting uses tables that already exist (`EmailCode`, `AuthEvent`), so no new table.
1. **Resend no longer resets tries.** A resend makes a new code but the challenge's total budget is kept: max 5 wrong guesses per
   challenge, full stop (a resent code inherits the attempts used).
2. **Per-user daily caps** (rolling 24 h), checked before sending any code email or accepting any guess:

   | What | Cap per user per 24 h | When hit |
   |---|---|---|
   | code emails (all purposes: sign-in, reset, set password, delete) | 10 | reply as today's "please wait" / decoy for forgot-password; no email |
   | wrong codes (all purposes) | 10 | **code sign-in frozen for that user for 24 h** (password sign-in answers "Sign-in is paused for your safety — check your email"; forgot-password still allowed but obeys the email cap) |
   | activation/verification emails to one address | 3 | silent (same reply) |

3. **Alerts.** When wrong codes reach 3 in 24 h → email the owner "Someone entered your password correctly but not the code we
   sent. If this wasn't you, change your password." (once per 24 h). When the freeze triggers → `needs_attention` AuthEvent + email.
4. **Unfreeze.** Automatic after 24 h, or immediately by a successful password **reset** (proves inbox + sets a new password, which
   is the right reaction anyway).
5. **Per-IP limits stay** as the first layer (they stop sprays across many accounts).
6. New-sign-in notice (A-16): after a **Google** sign-in on a new device, email "New sign-in to your account on <device>". Password
   sign-ins already email a code, which serves as the notice.

**Edge cases.** The freeze could be abused to annoy someone who doesn't know the password? No: wrong codes can only be entered after
the correct password (the challenge only exists then), so only someone with the password can trigger it, and that's exactly when
freezing is right. Shared office IP / CGNAT: unaffected, caps are per account.

**App changes.** Show the new "paused" message on Login/VerifyCode (server text is shown as-is today, so maybe nothing).

**Re-tests.** T-2FA-5, T-2FA-8 (expect ≤ 5), T-2FA-9 (expect ≤ 10 emails), new freeze/unfreeze tests, alert-email tests.

---

## W7 · Identity hygiene: usernames, email, sign-in by email (A-4, A-5, A-6, A-14, A-15, B-15, B-16)

**Problems.** Unvalidated usernames (HTML in emails, 300 chars → 500); signup reveals registered emails; email sign-in promised but
refused; legacy users without `UserSecurity` crash when they share an email; `Bob`/`bob` duplicates; unactivated accounts never
cleaned up; messy dev data.

**New design.**
1. **Username rules** (signup and the Google auto-username): 3–30 characters, letters, numbers and `. _ -` only (Django's own
   username validator family), case-insensitively unique **in the database** (a unique constraint on the lowercased username), so
   the parallel `Bob`/`bob` race ends in one account + a friendly "taken" (catch the database's refusal instead of 500).
2. **Every email escapes what it inserts** (usernames, Google emails, device names) and builds HTML with Django's safe formatting.
   Belt and braces with rule 1.
3. **Signup never says whether an email exists** (Q6):
   - Same reply for every valid signup: 201 "Check your email for a code" (W8).
   - New email → the account is created and a verification code is sent (W8).
   - Email already registered → **no** account; the existing owner gets "Someone tried to create an account with your email. If it
     was you, sign in or reset your password." (max 1 per day, W6 cap). The person who tried just never receives a code.
   - Username taken → still says so (usernames are public by nature; that's normal).
4. **Sign in with username *or* email** (Q7): `/login/` looks at what was typed. Contains `@` → find the user by `email_key`
   (lowercase) → use that user's username for the normal password check. Not found → the same dummy-hash path and the same
   "Invalid credentials" (no new leak, same timing). Axes keys on what was typed, so lockouts stay per typed name + IP.
   The Account page shows the username clearly ("You can sign in with jayden.b or your email").
5. **One source of truth for email** (A-14): a one-time data migration creates a `UserSecurity` row for every user that lacks one.
   Where two legacy users share an email (your dev DB has one such pair), the migration **doesn't guess**: it lists them and the
   owner decides by hand (keep one email, blank the other) before the migration runs. Afterwards one helper finds users by email
   and every `User.email` fallback is removed. `User.email` is kept equal to the address (for Django admin/emails) but never
   searched.
6. **Housekeeping** (cleanup job): delete accounts that are unactivated and older than 7 days (they never proved anything and can't
   have data); same for Google-created accounts that never accepted the Terms after 30 days and have no data (optional, Q later).
7. **Dev data list for the owner** (B-16), done by hand once: 5 categories with no owner (delete or assign), the 2 users sharing an
   email (fix as in step 5), the user with no email, 4 old DRF tokens (W9).

**Data changes.** Unique index on lower(username); `UserSecurity` backfill migration; no column changes.

**App changes.** Login label "Username or email"; Signup shows the username rules up front (same table both sides); the "check your
email" message wording for the new signup reply.

**Re-tests.** T-AUTH-4 (expect 400 + escaped emails), T-AUTH-5 (expect same 201), T-AUTH-6 (one account, no 500), T-AUTH-7 (expect
code_required), T-AUTH-15 (expect no 500), timing test for email vs username sign-in.

---

## W8 · Verify the email with a code instead of a link (A-8, B-13 part, Q12)

**Problem.** Activation is a GET link; a HEAD request (what link scanners send) activates (T-AUTH-11). The secret also sits in a URL
path (access logs). It's a second, different way to prove an inbox next to the 6-digit codes.

**New design: one way to prove an inbox — the 6-digit code.**
1. Signup (valid) → 201 `{"status": "code_required", "challenge_token", "email_hint", "resend_in"}` — the same shape as `/login/`.
   An `EmailCode` with `purpose = "verify_email"` is created (same table, same W1/W6 rules: 10 min, 5 tries, caps).
2. The app opens the existing **VerifyCode** page (re-used, with "Verify your email" wording).
3. `signup/verify/` (or `login/verify/` with the purpose) → right code → account marked activated **and signed in** (token), because
   the person has just proved the inbox *and* chose the password a minute ago: exactly the two things a normal sign-in proves. One
   less step than today (no "go back to the app and sign in").
4. Leaving the screen: the challenge lives only in the app's memory (as today). If they come back later, signing in with
   username/email + password on an unactivated account sends a fresh verification code (instead of today's "check your email for the
   link"). So "lost the code" always recovers by just signing in.
5. Existing unactivated accounts (made with links) recover the same way (step 4). Old links stop working; the page says "Open the app
   and sign in to get a code".
6. Delete: `ActivationLink` table, `activate/<secret>/` page, `activate/resend/` endpoint (replaced by login → new code, and the
   normal resend on the code page).

**App changes.** Signup → VerifyCode instead of CheckEmail; CheckEmail page retired (or kept as the "paused" page from W6); copy
changes.

**Edge cases.** Typo in the email at signup → the code never arrives; the account is never activated → removed after 7 days (W7),
so the email/username become free again. Someone signs up with your email → you receive a code you didn't ask for (+ the W7 notice
wording covers it), and the account dies in 7 days.

**Re-tests.** New signup-verify tests; T-AUTH-11 becomes "HEAD/GET on old link does nothing"; T-AUTH-12 (sign-in on an unactivated
account → code_required with purpose verify_email).

---

## W9 · Dev environment, admin, leftovers (A-9, A-11, A-12, B-13)

1. **DEBUG off whenever the ngrok tunnel runs** (the tunnel is only needed for Google tests). Simplest rule: `.env` stays
   `DEBUG=False`; turn it on only for a local-only session. Optionally protect the tunnel itself with ngrok's basic-auth or IP
   allow-list so random scanners can't reach the dev server at all.
2. **Mark secrets as sensitive in error reports.** Every auth view that handles a password, code, token or ticket gets Django's
   "sensitive variables / sensitive POST parameters" markers. Then even a debug page or a future crash report (Sentry, Q15) shows
   `********` instead of the password (T-OPS-3 showed it in clear).
3. **`/media/` only served in local development, deliberately**: the `static(MEDIA_URL…)` line only when an explicit
   `SERVE_MEDIA_LOCALLY` flag is on (not tied to DEBUG). The app never uses `/media/` any more (K1), so it can probably go entirely.
4. **Admin** (Q9): create a separate staff superuser used *only* for admin; remove superuser rights from the everyday account (your
   dev DB shows the superuser also signs in to the app). In production: admin not routed at all (decided at deploy, W13).
5. **Remove the old DRF token app**: delete the 4 rows, remove `rest_framework.authtoken` from `INSTALLED_APPS` and the unused import,
   run its migrations back to zero.
6. **Secrets out of URLs** happen automatically: W3 removes `link_ticket` from the start URL, W8 removes activation links.

**Re-tests.** T-OPS-3 (DEBUG off → generic error; DEBUG on → password masked), T-FILE-4, T-TOK-7.

---

## W10 · Smaller hardening (one line each, all Low)

| Id | Change | Why |
|---|---|---|
| B-5 | Idempotency store also records method + path; same key on a different endpoint → 422 "This request id was already used for something else". Key must look like a UUID (≤ 64 chars). | T-RACE-7: a reused key silently skipped a create. |
| B-6 | Leave DRF throttles as the coarse layer; the exact limits that matter (codes, emails) move to W6's database counts, which are atomic. | Throttle bursts let 15/10 through; acceptable once W6 exists. |
| B-7 | CSV export: load categories/subcategory together with the products (prefetch), or remove the endpoint while CSV is parked. Same check for any list that touches related rows. | 45 s / 9,000+ queries for 20k products. |
| B-11 | CSV import: while parked, **remove the route** (the app doesn't call it). When it comes back: size cap, UTF-8 error → 400, one transaction, generic row errors (no raw DB text), idempotent. | Live, unused, crashy endpoint. |
| B-12 | Uploads: a per-user upload throttle (e.g. 60/hour) and, at deploy, a request size cap at the proxy (e.g. 30 MB) so huge bodies are refused before Django reads them. | CPU-heavy processing, body read before checks. |
| B-17 | Pin `NLog.Targets.Network` to the version actually wanted (or remove it from Release if only Logazmic/Debug uses it). | Major-version drift nobody chose. |
| A-19 | `AuthHeaderHandler` adds the token only when the request's host is the API host; `ImageCacheService.ToFullUrl` refuses absolute addresses. | The token must never leave for another host. |
| B-10 | Covered by W4 (one JSON error format). | |
| products list size | Note only: the app downloads every product on each refresh (4.3 s / 5.7 MB at 20k). Fine for today's sizes; when it isn't, add "changed since" (delta) sync. | Scaling, not a bug. |

---

## W11 · Terms acceptance history (Q11)

**Problem.** `UserSecurity` keeps only the latest acceptance; re-accepting overwrites the proof of what was accepted before.

**New design.** New append-only table "terms acceptance": user, version, accepted at, IP, 18+ confirmed, how (signup / Google first
time / re-accept). Every acceptance adds a row; nothing is ever edited (admin read-only like AuthEvent). `UserSecurity.terms_version`
stays as the quick "current?" check used by `HasAcceptedTerms` (no extra query per request). Deleted with the account (CASCADE)
like everything else; the Privacy Policy already says consent records live as long as the account. Backfill: one row per existing
`UserSecurity` acceptance. Export (`account/export/`) lists the history.

**Re-tests.** Accept twice → 2 rows; export contains both; delete → 0 rows.

---

## W12 · Write the rules down (A-17, A-18)

Add to `auth/03-auth-flow-explained.md` a "who counts as proven" table: password sign-in = password + email code; Google sign-in =
Google (its own 2FA); account-exists link = Google + password; verify email = code; reset = code (then normal sign-in). Plus the
password policy as chosen (12+, mixed characters, common-password check; no breach check by decision Q8), the per-account caps (W6),
and session policy (30 days sliding, no absolute limit, decision 2026-11-30).

---

## W13 · Deploy-time gate (later, listed so nothing is forgotten)

Old web app URLs not mounted in production (A-10, Q1) · admin not routed / IP-restricted (A-11) · `HTTPS_ONLY=True`,
`TRUSTED_PROXY_HOPS` correct for Render · `check --deploy` clean · proxy body-size cap (B-12) · `EMAIL_TIMEOUT` + DB statement
timeout · Google consent screen to Production · release build tested on real devices incl. Google sign-in (Q18) · APK decompiled
and scanned for secrets · traffic checked through mitmproxy · backups with a **timed restore** · uptime + error alerts + email cost
alert · Q15 recommendations (app-version header + "update required", request ids in logs and error replies, crash reporting with
PII scrubbing) · rotate every secret into production-only values.

---

## Re-test map (after each workstream, run these)

| Workstream | Must pass |
|---|---|
| W1 | T-2FA-3, 6, 6b, 7 · T-AUTH-10 · T-GOOG-5 |
| W2 | T-RACE-5, 5b, 8, 9, 11 · T-AZ-4 · stats parity |
| W3 | T-GOOG-1…12 · Phase 4 Google session |
| W4 | T-IN-1…6 · T-SYNC-1 · field boundary suite |
| W5 | SyncEngine 5xx suite |
| W6 | T-2FA-5, 8, 9 · freeze/unfreeze · alert emails |
| W7 | T-AUTH-4, 5, 6, 7, 15 · email-sign-in timing |
| W8 | signup-verify suite · T-AUTH-11, 12 |
| W9 | T-OPS-3 · T-FILE-4 · T-TOK-7 |
| everything | the full authorization matrix (T-AZ-1…4) and T-OPS-2 log scan, every time |
