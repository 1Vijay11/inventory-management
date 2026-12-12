# Audit findings log (Phases 2 + 3)

*Written 2026-11-30 by Claude. **No project code was changed.** Every test ran against a throwaway copy of the schema
(`inventory_audit` database, fake users, emails + uploads written to Claude's scratchpad). Your dev database was only
**read** (row counts, no values).*

Companion docs: `01-auth-architecture-review.md` (the design review), `04-change-plan.md` (what to change, in depth),
`05-suggested-tests.md` (test ideas for the future suites).

---

## 1. Scoreboard

| | Count |
|---|---|
| Checks run | 64 (+4 info-only measurements) |
| Defence held ("PASS") | 41 |
| Defence broken ("FAIL" = proven bug) | 22 |
| Scans | bandit: 4 low, all false positives · pip-audit: 0 known vulnerabilities · NuGet: 0 vulnerable packages · `check --deploy` with production flags: clean |

### What held (keep it exactly like this)

- **2FA can't be skipped.** The challenge from `/login/` is refused (401) by every protected endpoint; garbage/expired/used
  challenges are refused; a 5-wrong-code challenge stays dead even for the right code; A's code doesn't work on B's challenge;
  20 instant resends sent 0 emails; 10 parallel right codes minted exactly 1 token. *(T-2FA-1…5, 7)*
- **Authorization is airtight.** 23 cross-user attacks (read, edit, delete, files, sales, ids hidden in bodies) → all 404/400,
  user A's data byte-for-byte unchanged, no list leaks. All **66** API URLs with no token → 401 except the public ones, zero 500s.
  Every non-exempt view refuses a user on old Terms. Extra body fields (`user`, `id`, `total`, `unit_price`) ignored;
  totals always computed from server prices. *(T-AZ-1…4)*
- **Sign-in basics**: identical reply for wrong password vs unknown user; timing difference within noise (238 vs 255 ms);
  lockout per username+IP works and the real owner can still sign in from their own IP; the 20-failure alert fires once;
  forgot-password identical for real/unknown emails; reset kills all tokens and still requires a code; unactivated accounts
  only reveal "not activated" after the right password. *(T-AUTH-1, 2, 3, 8, 9, 12, 13)*
- **Tokens**: random/truncated/SQL-ish tokens 401; logout and logout-all (with keep_current) work; the 11th device evicts the
  oldest; `is_active=False` cuts access on the next request; nobody can revoke someone else's device; old DRF tokens are refused.
  *(T-TOK-1…7)*
- **Account deletion** leaves **zero** rows pointing at the user in any table; other devices get `account_deleted`. *(T-AUTH-14)*
- **Google token checks**: forged ID tokens (unknown key id, a real Google key id with our own signature, `alg=none`) are all
  rejected by Google's **real** public keys; wrong nonce, unverified email, wrong PKCE verifier (and it burns the code), reused
  code, expired code and replayed `state` are all refused; "account already exists" never merges without the password;
  Google-only accounts get clean refusals (no crash). *(T-GOOG-1, 3–7)*
- **Uploads**: HTML-as-JPG, SVG, a 144-megapixel PNG bomb, 16 MB images, fake `.docx` zips and an EXE renamed `.pdf` are all
  refused; `../../evil.png` is stored under a random name; text files are served as `text/plain` + `nosniff`; `/media/` is 404
  with DEBUG off. *(T-FILE-2…5)*
- **Idempotency** under fire: 6 parallel creates with the same key → 1 row, 6 identical replies. Parallel duplicate SKUs → one
  201, the rest a clean 400. *(T-RACE-6, 10)*
- **Logs**: 4,300 server log lines from the whole run contain no passwords, tokens, codes or secrets. *(T-OPS-2)*


## 1b. After the fix plan (Stages 0–12, finished 2026-12-02)

Final re-test (F12 Step 3, 2026-12-02): the throwaway `inventory_audit` database dropped and rebuilt from all **41** migrations,
then every script in `retest/`.

| | Before (2026-11-30) | After (2026-12-02) |
|---|---|---|
| Checks run | 64 (+4 info) | **85** (+3 info) — more tests were added while fixing |
| Defence held (PASS) | 41 | **83** |
| Broken (FAIL) | 22 | **2, both on purpose:** T-RL-2 (B-6, accepted) and T-VOL-1 (only the CSV export is slow: B-7, CSV rework) |

| Script | Result |
|---|---|
| `t_auth.py` | 31 / 31 PASS |
| `t_verify.py` (new, Stage 9) | 15 / 15 PASS |
| `t_google.py` | 16 / 16 PASS |
| `t_race_strong.py` | PASS (≤ 5 guesses compared per code in all 6 rounds) |
| `t_api.py` | 17 PASS + 3 INFO, T-RL-2 FAIL (accepted). Includes the T-AZ matrix (every URL, every cross-user attack: still airtight) |
| `t_volume.py` | `products/` 1.7 s (was 4.3 s), 17 queries; every list ≤ 17 queries; CSV export 15 s / 8,941 queries (B-7, not touched: D9) |
| `t_logscan.py` (new, T-OPS-2) | server log 2,276 lines + Windows app log: **0 secrets** (passwords, emailed codes, tokens). Scanner self-check: 5 / 5 planted secrets found |
| `t_ops3.py` (new, T-OPS-3) | a crash inside signup with DEBUG on: the debug page shows `********`, never the typed password |

**Every one of the 22 original FAILs is fixed** except T-RL-2 (accepted). Findings not fixed on purpose: B-6, B-7, B-11, A-17,
A-13 (dropped), A-10 (deployment). **Waiting on you:** A-11 (admin account, see its row) and Phase 4 (`08-phase4-checklist.md`).

---

## 2. Proven bugs and confirmed weaknesses (worst first)

Severity: **High** (realistic takeover, data loss/corruption or credential exposure) · **Medium** · **Low**.
"Proven" = a test broke it. "Read" = confirmed by reading code (no test possible / needed).

| Id | Sev | What | Evidence |
|---|---|---|---|
| **A-1** | **High** | **Google account-linking CSRF.** An attacker's own "connect Google" ticket, put in a start link the victim opens, links the *victim's* Google identity to the *attacker's* account. The victim's later "Continue with Google" signs them into the attacker's account. No PKCE verifier needed at any point. | Proven, T-GOOG-8 → ✅ **fixed F6a–c 2026-12-01** (Google decides only after the app's PKCE proof; Connect goes through the exchange with the token + password). T-GOOG-8 PASS |
| **B-1** | **High** | **Stock is corrupted when two devices act at once.** 10 parallel 1-item sales were all recorded but stock went 20 → 14 (should be 10). 20 parallel "+1" taps → stock 9 (should be 20). Cause: read stock in Python, write it back (`product.stock_quantity = …; product.save()`). Same pattern in `sale_update`, `sale_delete`, `sale_item_delete`, `change_stock`. | Proven, T-RACE-5, T-RACE-9 → ✅ **fixed F3a 2026-11-30** (`stock.py`: row lock + one database UPDATE, never below 0). T-RACE-5, 5b, 9 PASS |
| **B-2** | **High** | **One bad change blocks the whole offline queue forever.** The app allows category/subcategory names longer than 100 characters (NameRules has no maximum); the server crashes (500) on 101+; the SyncEngine treats 5xx as "retry later" **and stops the round**, so every change queued after it never sends. Same for pattern names > 255. | Server half proven (T-SYNC-1: 100 chars → 201, 101 → 500); client half read (`SyncEngine.cs` 233–240) → ✅ **fixed F4 + F5b/c + F5e 2026-12-01** (a 5xx row waits and the queue carries on, Failed after 5; the server answers 400 not 500; the app checks every size before queueing). T-IN-1 PASS |
| **A-9** | **High (dev, while the tunnel is up)** | With `DEBUG=True` (your `.env`) a crash shows Django's debug page with the traceback, the SQL error **and the plain-text password the person typed at signup**; uploaded files are served at `/media/` without login. The fixed ngrok domain makes this reachable from the internet. | Proven, T-OPS-3 → ✅ **fixed F1 2026-11-30** (`DEBUG=False`, secrets masked on the error page even with DEBUG on, `/media/` behind `SERVE_MEDIA_LOCALLY`). T-OPS-3 PASS |
| **A-3** | Medium-High | **No per-account limits on codes.** Resend resets the try counter: **20 wrong guesses** were checked on ONE sign-in (limit says 5). 15 correct-password sign-ins from 15 IPs → 15 code emails to the owner and 75 guesses, nothing stopped it. Same shape for forgot-password (1/min per account) and signup activation emails to any address. | Proven, T-2FA-8, T-2FA-9 → ✅ **fixed F7a + F7b 2026-12-01** (resend keeps the tries; per account: 10 code emails + 5 reset emails a day, warning at 3 wrong codes, pause at 10). T-2FA-8, T-2FA-9 PASS |
| **A-2** | Medium | **"5 tries" isn't atomic.** 60 pre-connected parallel guesses: one round evaluated **11** guesses on one code while the database recorded 5 (lost updates). On a multi-worker production server the window is wider. (Single-use itself held: 1 token from 10 parallel right codes.) | Proven, T-2FA-6b → ✅ **fixed F2 2026-11-30** (`one_time.py`: claim the try first, in one conditional UPDATE). T-2FA-6b PASS (≤ 5 compared) |
| **A-4** | Medium | **Usernames aren't validated.** `<a href="https://evil.example">Verify your bank</a>` was accepted as a username and appeared as a **working link inside the HTML activation email** sent to an address the attacker chose. A 300-character username → 500. Spaces + emoji accepted. | Proven, T-AUTH-4 → ✅ **fixed F8a 2026-12-02** (3–30 characters, letters / numbers / `.` `_` `-`; the activation email itself is gone since F9b). T-AUTH-4 PASS |
| **A-8** | Medium | **A HEAD request activates an account.** Email link scanners send HEAD/GET requests automatically, so "activated" no longer proves a human read the email. | Proven, T-AUTH-11 → ✅ **fixed F9b 2026-12-02** (no activation link any more: the email is verified with a 6-digit code). T-AUTH-11 PASS |
| **A-7** | Medium | **Unactivated squatter blocks the real owner.** A stranger's never-activated account with your email → your Google sign-up gets `link_required` and asks for a password you never set. | Proven, T-GOOG-9 → ✅ **fixed F6b 2026-12-01** (an unused, never-activated account with that email is replaced). T-GOOG-9 PASS |
| **A-14** | Medium | **Crash at sign-in for legacy accounts sharing an email.** Second legacy user with the same email (no `UserSecurity` row) → 500 on `/login/`. **Your real dev DB has this exact case: 2 such users** (and 9 of 14 users have no `UserSecurity` row). | Proven, T-AUTH-15 + dev DB counts → ✅ **fixed F8b 2026-12-02** (one email finder on the unique `email_key`; `get_user_security` never crashes). T-AUTH-15 PASS; dev DB cleaned by the user |
| **B-3** | Medium | **22 of 25 malformed bodies crash the server (500)** instead of answering 400: text where numbers belong (`"sku": "abc"`, `"price": "free"`), huge integers, `categories: "abc"`, a JSON array body, names over the column size, amounts like `1e12`, `quantity: 10^9`, a dict as a market name. The market views already have the right tools (`read_money`, `read_whole_number`); the product/category views don't use them. | Proven, T-IN-1 → ✅ **fixed F5a–c 2026-12-01** (`readers.py` + `limits.py` on every product / category / pattern / market / sale view). T-IN-1 PASS (0 of 25 crash) |
| **B-7** | Medium | **CSV export is quadratic-ish.** 20,000 products → **45 seconds** and 9,000+ queries (two extra queries per product). One request ties up a server worker for the whole time. (`products/` itself: 17 queries, 4.3 s, 5.7 MB.) | Proven, T-VOL-1 → ⏸ **not fixed on purpose** (D9: CSV import + export get their own rework) |
| **A-5** | Medium | Signup says "That email can't be used. Try signing in instead." for an existing email (even in other case/spaces): tells strangers who has an account. | Proven, T-AUTH-5 → ✅ **fixed F8d 2026-12-02** (an existing email gets the same reply as a new one; a decoy code page; the owner gets a notice). T-AUTH-5 PASS |
| **A-6** | Medium | Email + right password → "Invalid credentials". The set-password email promises email sign-in works. Google-only users get an auto username (e.g. `gonly`) they never chose. | Proven, T-AUTH-7, T-GOOG-7 → ✅ **fixed F8c + F8f 2026-12-02** (sign in with username or email; a new Google account chooses its username on "One last step"). T-AUTH-7 PASS |
| **A-11** | Medium (prod) | Django admin is password-only. **Your dev DB shows a superuser account that also holds an app login token**, i.e. the admin account is used as an everyday app account. | Read + dev DB count → 🟨 **waiting on you** (F1 Step 5): dev still has `Jayden` as superuser + staff holding an app token (checked 2026-12-02). Make a separate staff-only admin account, then untick superuser/staff on `Jayden`. Admin 2FA / not routed in production = W13 |
| **A-15** | Low-Medium | Rules that live only in Python: `Bob` and `bob` signed up in parallel → **2 accounts**; 5 parallel signups with one email → 1 account but **4 × 500**; the DB accepts a 2nd Google identity for one user. | Proven, T-AUTH-6, T-GOOG-12 → ✅ **fixed F8a + F6a + F5x** (unique `lower(username)` index; one Google identity per user in the database; parallel signups → 400 / the decoy reply, never 500). T-AUTH-6, T-GOOG-12, T-RACE-10 PASS |
| **T-GOOG-11** | Low-Medium | Google accounts are **created in the browser step**: finish Google's screen, never let the app exchange the code, and an account already exists (no terms, nobody signed in). Same root cause as A-1. | Proven → ✅ **fixed F6a 2026-12-01** (the browser step only saves which Google account came back; nothing is created until the exchange). T-GOOG-11 PASS |
| **B-4** | Low-Medium | A pattern link `javascript:alert(document.cookie)` is accepted (201) and rendered as `<a href="@pattern.Url">` in `EditProduct.razor`. Only the owner sees their own links today, but it's script in the app's WebView. | Proven, T-IN-6 + read → ✅ **fixed F5b + F5e 2026-12-01** (pattern links must be http / https; Edit Product shows any other stored link as plain text). T-IN-6 PASS |
| **B-18** | Medium (correctness) | **Offline sales get the sync time, not the sale time.** `Sale.created_at` is `auto_now_add`; the app's sale time is never sent. A market recorded offline and synced at home shows every sale at the sync hour (breaks hourly charts / history). | Read → ✅ **fixed F3d 2026-11-30** (`Sale.sold_at` + `Market.started_at` from the phone, clamped to the market window, never refused). Your app test still open |
| **B-5** | Low | An idempotency key reused on a **different** endpoint replays the old reply: a subcategory create got the category's reply and was **never created**. (The app makes a fresh GUID per change, so it's a latent trap, not live.) | Proven, T-RACE-7 → ✅ **fixed F10a 2026-12-02** (422, T-RACE-7 PASS) |
| **B-6** | Low | Throttle burst: 40 parallel requests from one IP vs a 10/min limit → 15 got through (DRF's counters aren't atomic). 429s do carry `Retry-After`. | Proven, T-RL-2 → ⏸ **accepted** (coarse first layer; the limits that matter are exact database counts since F7b) |
| **B-9** | Low | No length limits on free text (market notes, product descriptions): a 2 MB note was accepted (only the 2.5 MB body cap stops it). | Proven, T-IN-3 → ✅ **fixed F5a–c + F5e 2026-12-01** (every text has a maximum: notes / descriptions ≤ 5,000, see `limits-table.md`). T-IN-3 PASS |
| **B-8** | Low | `change-stock` with an unknown action (`"explode"`) answers 200 and does nothing. Description as a JSON object is stored as text. | Proven, T-IN-1b → ✅ **fixed F5b 2026-12-01** (unknown action → 400; a non-text description is refused). T-IN-1b now INFO with nothing accepted |
| **B-10** | Low | Errors aren't always JSON: oversized body → Django's HTML "Bad Request (400)" page; 500 → HTML "Server Error" page; DRF auth errors use `{"detail"}`, ours `{"error"}`. | Proven → ✅ **fixed F5d 2026-12-01** (every `/api/` error is JSON `{error, code}`, 500s carry an `error_id` that matches the server log) |
| **B-11** | Low-Medium | CSV import (`upload_csv`, feature parked but the endpoint is live): no size limit, reads the whole file into memory, a non-UTF-8 file → 500, raw exception text (DB errors) returned to the client, not atomic, not idempotent. | Read (`services.process_csv_upload`) → ⏸ **not fixed on purpose** (D9: CSV rework) |
| **B-12** | Low | Uploads: the whole request body is received (to a temp file) before the size check runs, and photo/PDF processing is CPU-heavy with no upload-specific rate limit (only the general 1000/hour). | Read → ✅ **rate limit F10c 2026-12-02** (200/hour); the body-size cap at the proxy stays W13 (deployment) |
| **B-13** | Low | Secrets in URLs: the activation secret is in the URL path and the Google connect ticket in a query string. Production access logs (gunicorn/Render) record full URLs. (Disappears with W3/W5 in the change plan.) | Read → ✅ **fixed F9b + F6c** (activation link gone; the connect ticket and its endpoint are gone) |
| **A-12** | Low | `rest_framework.authtoken` still installed; **your dev DB still has 4 old plain-text DRF tokens** (refused by the API, but sensitive dead data). | Read + dev DB count → ✅ **fixed F1 2026-11-30** (`rest_framework.authtoken` removed, its 4 rows deleted, table gone on dev). T-TOK-7 PASS |
| **A-19** | Low | `ImageCacheService.ToFullUrl` passes absolute `http(s)://` addresses straight through, and `AuthHeaderHandler` adds the token to every request, so an absolute address would receive the token. The server only sends relative `/api/files/...` today. | Read → ✅ **fixed F10d 2026-12-02** |
| **B-14** | Low | "Only one running market" is check-then-create (5 parallel starts gave 1 market in the test, so not reproduced, but nothing in the DB enforces it). Same for "edit + sale at once" (`product.save()` rewrites the whole row; not reproduced in 8 tries). | Not reproduced, read → ✅ **fixed F3c + F3a + F3a-2** (database rule: one running market per user, 20 parallel starts → 1; stock changes never save the whole product row; an edit only sends the stock when you changed it) |
| **B-15** | Low | Unactivated accounts are never cleaned up; orphan Google accounts (T-GOOG-11) neither. | Read → ✅ **fixed F8e + F6a** (never-activated, unused accounts deleted after 7 days; no orphan Google accounts are made any more) |
| **B-16** | Low | Dev data hygiene: 5 categories with no owner (`user_id` NULL), 9 users without `UserSecurity`, 1 user without an email, 1 email shared by 2 users. | Dev DB counts → ✅ **clean 2026-12-02** (you deleted the old test accounts; owner-less categories deleted in F8e). Dev now: 2 users, both with a security row + email |
| **B-17** | Low | NuGet resolves `NLog.Targets.Network` 6.0.0 although 5.3.5 is requested (a major-version jump nobody chose). | `dotnet list` warning NU1603 → ✅ **fixed F10e 2026-12-02** (pinned 6.0.0, no NU1603) |
| **A-16/17/18** | Low | Missing notices (new Google sign-in, failed-code alert), password policy vs NIST (kept by your choice), 2FA rules per path not written down. | Read → A-16 ✅ **F7b + F7c** (wrong-code warning email, Google sign-in notice) · A-17 ⏸ kept by your choice (Q8) · A-18 ✅ **F12** (`auth/03-auth-flow-explained.md` §20) |
| ~~A-13~~ | — | ~~Absolute session limit~~: **dropped by the user** (2026-11-30). Sliding 30-day expiry stays. | Decision |

---

## 3. What still needs you (Phase 4, later)

Real Google consent screens (cancel, revoke access in Google settings, a real token for another client id = the `aud` test,
an expired real token), the A-1 demo with two throwaway Google test accounts, Windows `SecureStorage` behaviour (unpackaged app),
and app behaviour: airplane mode mid-sale/mid-upload, the B-2 queue block seen in the app, account switch on one device,
long background, permission denial, unsolicited `vividlyhooked://` callbacks. Test ids T-CLI-1…8 + T-GOOG-2/3/10 in `02-audit-plan.md`.

---

## 4. Re-running the audit

The scripts live in the repo now: **`audit/retest/`** (since F0, 2026-11-30). How to build the throwaway `inventory_audit`
database, start the audit server on port 8001 and run each script, and what results to expect today: `retest/README.md`.
The test *ideas* for the future real test suites are in `05-suggested-tests.md`.
