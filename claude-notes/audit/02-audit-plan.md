# Security & architecture audit: the phased plan

*Written 2026-11-30 by Claude. Status (same day): **answered** — all defaults except Q10 (no absolute session limit). User: no code
changes, no unit tests yet, git later. **Phases 2–3 done** → `03-findings-log.md`; change plan → `04-change-plan.md`; test ideas →
`05-suggested-tests.md`. Phase 4 waits for a session with the user; Phase 5 = building `04` when the user chooses.*
*Inputs: the user's audit brief, `Inventory_management_blazor_maui_frontend/Mobile App Launch Checklist Auth, Data & Request
Handling.md` (the "checklist"), the existing notes (`legal/01-legal-security-audit-plan.md`, `auth/`), and the Phase 1 review
(`01-auth-architecture-review.md`, findings A-1…A-19, N-1…N-3, G-1…G-5).*

## 0. Ground rules

- **Out of scope:** git history / secrets in old commits (repo gets replaced before open-source; user, 2026-11-30); the old Django
  web app's code (CLAUDE.md rule 5; see Q1 for the one gate item); iOS / Sign in with Apple (no iOS build yet, A12).
- **Read before test, test before fix.** Phases 2–4 only *find and prove*. Fixes come in Phase 5 as an agreed plan, applied in
  small steps with snippets + mini tests (working-rules §8).
- **Never test against the real dev database.** Active tests run on a throwaway database with fake users (Q2).
- **Every finding gets:** id, severity, Confirmed/To-prove, the test that proves it, the fix, and later the re-test result.
  Findings live in `03-findings-log.md` (created in Phase 2).
- **Strict standard:** "it works" isn't evidence. A rule counts as done only when a test that *tries to break it* fails to.

---

## 1. Phases at a glance

| Phase | What | Changes code? | Output | Exit when |
|---|---|---|---|---|
| **1** ✅ | Auth / 2FA / Google architecture review + this plan | no | `01-…`, `02-…` | user answers §7 |
| **2** | Static review of everything else (read-only) + automated scans | no | `03-findings-log.md` | every checklist row in §3 marked ✅/⚠️/➖ with a reason |
| **3** | Active API testing on a throwaway DB (scripts, curl, parallel requests, mocked Google) | test code only | test results per id in §4 | every 🔍 row has a pass/fail |
| **4** | Human-in-the-loop + client tests (real Google, Windows + Android debug app, network loss) | no | results appended to the log | user + Claude ran the session |
| **5** | Fix plan → fixes → re-tests | yes, in mini-steps | `04-fix-plan.md`, updated flow docs | every High/Medium fixed or accepted in writing |
| **6** | Deploy-time gate (when deployment happens; months away) | config | gate checklist ticked | the 10 pre-launch gates are all "yes" |

Order of Phase 5 fixes (proposal, refined after Phases 2–4): **A-2 atomic counters → A-1 "decide after the proof" refactor →
A-3 per-account limits → A-4 username/email escaping → A-9 dev exposure → the rest by severity.**

---

## 2. What each phase does, in detail

### Phase 2 — static review (read-only)

1. **Every API view, one by one** (`api_views.py` inventory + files + market, `services.py` parts the API calls, `files.py`,
   `media_processing.py`, `legal_views.py`, `idempotency.py`): ownership, which body fields are read (mass assignment), type /
   length / range checks, money and quantities computed on the server, list sizes, transactions, external calls inside
   transactions, error shapes.
2. **Concurrency reading:** stock changes in `sale_create` / `sale_update` / `change_stock` (read-modify-write vs `F()`), the
   idempotency wrapper (key reused on a different path), outbox replay rules on the C# side.
3. **Settings + deployment config:** `check --deploy` with `HTTPS_ONLY=True`, proxy/IP settings, upload size limits, timeouts on
   outbound calls (Google cert fetch, SMTP), `STORAGES`, logging.
4. **Database:** nullable `user` foreign keys on Category/SubCategory/Product, missing CHECKs on money fields, constraints from A-15,
   N+1 queries (SubCategory's per-row aggregate properties), count rows in the old `authtoken_token` table (A-12).
5. **MAUI client:** token handling on Windows (unpackaged app + `SecureStorage`), `AuthHeaderHandler` host check (A-19),
   `ImageCacheService.ToFullUrl`, what's written to NLog, logout/account-switch wipe, unsolicited `vividlyhooked://` callbacks,
   `HttpClient` timeouts, hardcoded secrets.
6. **Automated scans:** `pip-audit`, `dotnet list package --vulnerable --include-transitive`, `bandit` (Python security linter),
   `gitleaks --no-git` (current files only), `manage.py check --deploy`.

### Phase 3 — active API testing (throwaway DB)

Setup: a separate Postgres database (`inventory_audit`) built from the migrations, 3 fake users (A: password, B: password,
G: Google-only), a second `runserver` on port 8001 pointed at it, emails written to files in the scratchpad so scripts can read
codes, throttles/axes reset between suites. Google is simulated by mocking Google's token endpoint (and, for the negative tests,
by sending real-format tokens that Google's real keys must reject). Test list: §4.

### Phase 4 — human-in-the-loop + client

One session with the user (~45–60 min): real Google sign-in on Windows + Android (cancel, revoke access in Google settings,
link/unlink, "account already exists"), a live demo of A-1 with two throwaway Google test accounts, and app behaviour tests
(airplane mode mid-request, server down, 401/403 handling, sign out → sign in as another user on the same device, background
for a long time, permissions denied for photos/camera).

### Phase 5 — fixes

`04-fix-plan.md` lists each fix as a mini-step: what changes, why, the snippet, the mini test, the re-test id from §4. The user
agrees the plan first. After each step: update `project-status.md`, `decisions-log.md`, and the auth flow doc.

### Phase 6 — deploy-time gate (later)

Release-build tests (real devices, Google sign-in on the store/internal track build, APK decompiled to look for secrets,
traffic through mitmproxy), production settings, admin exposure, backups + a timed restore, monitoring/alerts, Google consent
screen to Production, email provider cost alerts. Kept as a checklist until deployment is planned.

---

## 3. The checklist, filtered for this stack

Legend: ✅ looks done (Phase 3 still proves the security ones) · ⚠️ gap (finding id) · 🔍 not known yet (Phase 2/3/4 decides)
· ➖ doesn't apply (reason given) · ⏸ deploy-time (Phase 6). Items marked **B** are borderline: my recommended default is in §7.

### 3.1 Passwords, signup, account lifecycle
| Checklist item | Status |
|---|---|
| Argon2id / framework hasher | ✅ Django `Argon2PasswordHasher` (argon2id) first; old PBKDF2 hashes upgrade at sign-in |
| Passwords never in logs | ✅ server filter (`BlankSecretsFilter`) · 🔍 C# NLog + a log grep test (T-OPS-2) |
| Email normalized | ⚠️ A-14 (`email_key` lowercased, `User.email` stored as typed, two sources of truth) |
| Unique email in the DB | ✅ `email_key unique` · ⚠️ legacy users without a row (A-14) |
| Email verified before anything sensitive | ✅ no token before activation · ⚠️ A-8 (GET activation) |
| Length / breached passwords / no composition rules | ⚠️ A-17 **B** (Q8) |
| Signup rate-limited, bot protection | ✅ 5/hour per IP · ➖ CAPTCHA (app-only API, would need a provider + privacy-policy change) **B** |
| Same error for unknown user / wrong password | ✅ "Invalid credentials" |
| Forgot password always same message | ✅ decoy challenge + background send |
| Similar timing for existing / unknown user | ✅ Django runs a dummy hash · 🔍 measured in T-AUTH-3 |
| Brute force per account AND per IP, lockout can't be abused | ⚠️ A-3 (per username+IP lockout, per-IP throttles, no account ceiling) · ✅ lockout can't target a user from another IP |
| Reset secrets long, random, single-use, expire, stored hashed | ✅ 32-byte challenge + 6-digit code, 10 min, hashed · ⚠️ A-2 (single-use race) |
| Reset logs out all sessions, voids other reset codes | ✅ |
| Reset doesn't bypass 2FA | ✅ no token issued; next sign-in needs a code · 🔍 T-AUTH-9 |
| Reset link host not from `Host` header | ✅ `PUBLIC_API_BASE` from settings |
| Email on password change | ✅ |
| Step-up for sensitive changes | ✅ password change / Google connect & disconnect / delete need password or code · ➖ email change (no such feature; rule recorded for when it exists) |
| In-app account deletion; data really gone | ✅ · 🔍 T-AUTH-14 (orphans: files, axes rows, ProcessedRequest, logs) |
| Disabling an account kills sessions at once | ✅ knox checks `is_active` every request · 🔍 T-TOK-5 |

### 3.2 Two-factor auth
| Checklist item | Status |
|---|---|
| Password step gives only a limited pending token | ✅ W1 |
| Every protected endpoint rejects the pending token | ✅ by design · 🔍 T-2FA-1 |
| Code bound to the same attempt/user | ✅ challenge → row → user · 🔍 T-2FA-4 |
| Skipping the 2FA screen gets nothing | ✅ · 🔍 T-2FA-1/2 |
| TOTP preferred, secret encrypted, drift window, no replay | ➖ email codes by design (§4.3 of the review) **B** (Q4) |
| Emailed codes: crypto RNG, 5–10 min, single-use, hashed, new one voids old | ✅ · ⚠️ A-2 (single-use under races) |
| Constant-time compare | ✅ |
| Attempts limited per token AND per account | ⚠️ A-2, A-3 |
| Resend limited | ✅ 60 s + 5 per challenge + 5/hour per IP · ⚠️ A-3 (no per-account cap; resend resets attempts) |
| Failed codes logged + alert after a threshold | ✅ logged · ⚠️ A-3/A-16 (no alert) |
| 2FA setup confirmation, backup codes, disable rules | ➖ always on for password accounts, email-based, can't be disabled |
| Recovery path when the user loses their email account | ⚠️ needs a written support procedure (identity checks) in `legal/internal/` request procedures **B** |
| "Remember this device" | ➖ the 30-day knox token *is* the remembered device, and it's server-side + revocable ✅ |
| Emails on new device / Google sign-in | ⚠️ A-16 |
| Google + 2FA decision written down | ⚠️ A-18 |

### 3.3 Google sign-in and linking
| Checklist item | Status |
|---|---|
| ID token verified on the server, signature/iss/exp/aud | ✅ `verify_oauth2_token` · 🔍 T-GOOG-1…3 |
| Identify by `sub`, trust email only if `email_verified` | ✅ |
| Issue our own token, nonce | ✅ |
| No silent merge; reverse case; no merge into unverified accounts | ✅ · ⚠️ A-7 (squatting blocks the victim) |
| Linking can't be done by someone else | ⚠️ **A-1** (linking in the browser leg) |
| Google-only users: change/forgot password, delete don't crash or bypass | ✅ · 🔍 T-GOOG-7 |
| Can't unlink the last way in | ✅ |
| Separate identities table, unique (provider, subject) | ✅ · ⚠️ A-15 (no unique (user, provider)) |
| Separate Android/iOS/web client IDs; **release SHA-1 fingerprints** | ➖ **doesn't apply to this design**: the server-side browser flow only uses the *Web* client; Android fingerprints matter only for native Google Sign-In. (Re-check if the flow ever changes.) |
| Consent screen moved to Production | ⏸ (A11) |
| Minimal scopes | ✅ `openid email` (checklist suggests `profile` too; not needed) |
| Apple guideline 4.8 | ➖ no iOS yet (A12) |
| Cancel / no network / no Play Services handled | ✅ cancel · 🔍 Phase 4 (no network mid-flow) |
| User revokes the app in Google settings, then signs in again | ✅ we keep no Google tokens · 🔍 Phase 4 |

### 3.4 Tokens, sessions, storage on device
| Checklist item | Status |
|---|---|
| Short access token + rotating refresh token, JWT settings | ➖ opaque, hashed, server-side knox tokens: revocation is instant, so the refresh-token machinery adds risk without benefit (review §4.3) · ⚠️ A-13 absolute lifetime **B** (Q10) |
| Tokens stored hashed with user/device/created/expiry | ✅ knox hash + `DeviceSession` |
| Logout revokes server-side; logout-all; password change triggers it; device list | ✅ |
| User still exists / not disabled checked | ✅ every request |
| Keychain/Keystore storage | ✅ Android · 🔍 Windows unpackaged `SecureStorage` (Phase 2) |
| No secrets in the app bundle | ✅ no Google secret/ID in the app · 🔍 scan (Phase 2) + APK decompile (Phase 6) |
| App-switcher snapshot protection | ➖ **B** (inventory data, not banking; Android `FLAG_SECURE` would also block the user's own screenshots) |
| Logout clears tokens + cached data; next user sees nothing | ✅ token + per-user cache files · ⚠️ cache kept on disk when there are unsent changes (deliberate) **B** (Q13) |
| Fresh install finds old tokens (iOS Keychain) | ➖ no iOS; Android `allowBackup=false` ✅ |
| One refresh at a time, no 401 loops | ➖ no refresh · ✅ concurrent 401s clear the token once |
| 401 vs 403 handled differently | ✅ |
| Resumed after days | ✅ by design · 🔍 Phase 4 |

### 3.5 API: authorization, validation, rate limiting, errors
| Checklist item | Status |
|---|---|
| Every record access checks ownership; user id from the token only | ✅ W8 · 🔍 T-AZ matrix |
| Mass assignment blocked; responses minimal | ✅ hand-picked fields, explicit serializer fields · 🔍 Phase 2 + T-AZ-4 |
| Admin endpoints role-checked | ➖ no admin API · ⚠️ Django admin A-11 |
| Default deny | ✅ W7 |
| Server-side input validation (type/length/range/format) | 🔍 Phase 2 (helpers `read_money`, `read_whole_number` exist) |
| ORM only, no string SQL | 🔍 Phase 2 grep (`raw`, `extra`, `cursor`) |
| Max body / string / array / page size | 🔍 lists are unpaginated (one user's data) **B** · upload caps exist (K2) |
| File uploads (size, content type, random names, private, re-encoded) | ✅ K1/K2/K3b · 🔍 T-FILE |
| Stored XSS in admin / web views / **emails** | ✅ admin escapes · ⚠️ A-4 (HTML emails) |
| SSRF | 🔍 does the server ever fetch a user's pattern URL? (Phase 2) |
| No negative quantities, no client prices, server computes totals | 🔍 Phase 2 + T-IN-5 |
| Rate limits on auth + general + shared storage | ✅ DB cache, 1000/hour default |
| 429 + `Retry-After` | ✅ DRF throttles · ⚠️ hand-made 429s (`login_resend`, etc.) have no header (Low) |
| Careful with IPs / CGNAT / `X-Forwarded-For` | ✅ `NUM_PROXIES` from env · ⏸ set correctly on Render · ⚠️ A-3 |
| Expensive endpoints limited | ✅ export 3/day · 🔍 CSV upload |
| Consistent error format, right status codes | ⚠️ Low: `{"error"}`, `{"detail"}` (DRF auth errors), `{"status","error"}` mixed **B** |
| 404 not 403 for others' records | ✅ |
| No stack traces in production | ⏸ DEBUG off in prod · ⚠️ A-9 (dev tunnel) |
| Timeouts on outbound calls | ✅ Google token swap 10 s · ⚠️ Low: Google cert fetch default timeout · ⏸ `EMAIL_TIMEOUT`, DB statement timeout |
| API versioning / old app versions | ⚠️ none · **B** (Q15: app-version header + "update required" reply) |
| CORS | ➖ no browser clients; `corsheaders` not installed ✅ |

### 3.6 Database and data integrity
| Checklist item | Status |
|---|---|
| PKs, deliberate `ON DELETE` | ✅ mostly · 🔍 nullable `user` FKs on Category/SubCategory/Product (Phase 2) |
| UNIQUE / NOT NULL / CHECK | ✅ product checks · ⚠️ A-15 · 🔍 money fields on Sale/SaleItem/Expense have no `>= 0` CHECK |
| Money as DECIMAL, UTC timestamps | ✅ |
| Case sensitivity decided | ⚠️ A-15 (usernames) |
| Soft delete | ➖ hard delete on purpose |
| Indexes, N+1 | ✅ FK indexes · ⚠️ likely N+1 in `subcategory_list` (3 aggregate queries per row) — Phase 2/3 |
| Pagination, 100k-row volume test | **B** (Q16) |
| Pooling, query timeouts | ⏸ |
| Multi-step writes in transactions; no email/HTTP inside them | ✅ market writes + idempotency wrapper · 🔍 file writes inside the wrapper (files aren't rolled back) |
| Versioned migrations, separate dev/prod DBs | ✅ (dev = local Postgres) · ⏸ least-privilege DB user |
| Backups + tested restore, encryption, know where PII is | ⏸ restore test · ✅ data map in `legal/01-…` |

### 3.7 Concurrency
| Checklist item | Status |
|---|---|
| Check-then-act made atomic | ⚠️ A-2 (auth) · 🔍 stock decrement under two devices selling at once (T-RACE-5) |
| Double-tap / idempotency keys / safe retries | ✅ `@idempotent` + outbox keys · 🔍 T-RACE-6/7 |
| Background/scheduled jobs safe twice, single run | ✅ cleanup is idempotent; `cache.add` lock |
| Lost updates across devices (optimistic concurrency) | ⚠️ last write wins (known design) **B** (Q14) |
| Other device sees changes; delete-while-editing gives a clean error | ✅ refresh on open; M9 `IsGoneOnServer` · 🔍 Phase 4 |
| Offline queue ordered + idempotent; client-made ids | ✅ outbox + negative ids + keys |
| Phone clock not trusted | ✅ server sets times · 🔍 offline sales get the *sync* time, not the sale time (correctness, Phase 2 note) |
| Push tokens, thundering herd, shared caches | ➖ no push; ⏸ `Cache-Control: private, no-store` on API + file responses if a CDN sits in front |
| Load test | **B** (Q16) |

### 3.8 Mobile-client failure modes
| Checklist item | Status |
|---|---|
| Timeouts, loading/error/empty states | 🔍 Phase 4 (`HttpClient` default timeout is 100 s) |
| Slow / flaky / airplane mode / request finishing after leaving the screen | 🔍 Phase 4 |
| Search debounce | ➖ search runs locally in C# |
| HTTPS only in release | ✅ Android (no cleartext outside Debug) · ⏸ release `BaseUrl` placeholder |
| Forced update, additive API changes, feature flags | ⚠️ none **B** (Q15) |
| Unknown fields don't crash | ✅ System.Text.Json ignores unknown properties · 🔍 unknown enum values |
| Lifecycle (killed process, days in background) | 🔍 Phase 4 |
| Deep links to others' items / logged-out | 🔍 only `vividlyhooked://auth`; unsolicited callback test (Phase 4) |
| Permissions denied (camera/photos) | 🔍 Phase 4 |
| Rotation, dark mode, fonts, cheap phones, time zones | ➖ UX, not this audit **B** (except time zones in market stats: Phase 2 correctness note) |
| Release build tested, debug stuff removed, crash reporting, store forms | ⏸ (Logazmic + debug URLs already `#if DEBUG` ✅) |

### 3.9 Security hygiene, ops, monitoring
| Checklist item | Status |
|---|---|
| No secrets in git | ✅ `.env` ignored · 🔍 `gitleaks --no-git` on current files · ⚠️ G-1 uploads tracked, G-4 unused keys · ➖ history (excluded) |
| Rotate/per-environment keys, know how to rotate | ⏸ (breach plan has the sign-everyone-out command ✅) |
| Dependency scanning, lockfiles | ✅ pip-audit + dotnet audit (2026-11-24) · 🔍 re-run · ⚠️ G-2 · ⏸ Dependabot on the new repo |
| Production framework settings | ✅ `HTTPS_ONLY` block · ⏸ |
| Admin not at default URL, strong auth, 2FA, IP-limited | ✅ `ADMIN_URL` · ⚠️ A-11 |
| Request IDs in logs + error messages | ⚠️ none **B** (Q15) |
| Security events logged | ✅ AuthEvent · ⚠️ Low: permission-denied / rate-limit hits not logged |
| Logs free of secrets; retention; not world-readable | ✅ filter · 🔍 T-OPS-2 · ⏸ retention on Render |
| Uptime, alerts, cost alerts, CI/CD, rollback | ⏸ |
| Breach plan; Terms/Privacy match reality | ✅ L3 internal docs + L2 drafts |

### 3.10 The 10 pre-launch gates, today
| # | Gate | Today |
|---|---|---|
| 1 | No protected request with only a password | ✅ API (prove T-2FA-1) · ⚠️ A-10 old web app, A-11 admin |
| 2 | Google tokens verified incl. `aud`, users keyed by `sub` | ✅ (prove T-GOOG) · ⚠️ A-1 linking |
| 3 | Every endpoint checks ownership | ✅ by reading (prove T-AZ) |
| 4 | Argon2, Keystore, no secrets in bundle/git | ✅ · 🔍 Windows storage, bundle scan |
| 5 | Auth + email sends rate-limited with shared storage | ✅ per IP · ⚠️ A-2, A-3 |
| 6 | Tokens revocable, revoked on logout + password change | ✅ (rotation ➖ by design) |
| 7 | Unique constraints + atomic updates against double submits / races | ⚠️ A-2, A-15 · 🔍 stock |
| 8 | Backups + tested restore | ⏸ |
| 9 | Debug off, no stack traces, crash reporting + alerts | ⏸ · ⚠️ A-9 (dev) |
| 10 | Release build tested on real devices incl. Google | ⏸ |

---

## 4. Test catalogue (Phases 3–4)

Each test: the attack, the pass condition. "Script" = Python/curl against the throwaway server; "mock" = Google simulated.

**2FA and sign-in (script)**
| Id | Test | Pass |
|---|---|---|
| T-2FA-1 | Right password → use `challenge_token` as `Authorization: Token` on every protected endpoint | 401 everywhere |
| T-2FA-2 | Call `login/verify/` with no/garbage/expired/used challenge | `start_again`, no token |
| T-2FA-3 | 6 wrong codes on one challenge | 6th refused, must sign in again |
| T-2FA-4 | User A's correct code with user B's challenge | refused |
| T-2FA-5 | 20 fast resends | 60 s rule + 5-per-challenge cap + IP limit hold; ≤ 5 emails |
| T-2FA-6 | **Race:** 30 parallel wrong guesses on one challenge (A-2) | ≤ 5 counted guesses evaluated |
| T-2FA-7 | **Race:** 2 parallel verifies with the right code | exactly 1 token |
| T-2FA-8 | Resend 5× then guess 5× each (A-3) | total guesses per sign-in ≤ the agreed cap |
| T-2FA-9 | New `/login/` repeatedly from rotating IPs (simulated via `NUM_PROXIES` + header) (A-3) | per-account cap stops it |
| T-AUTH-1 | Wrong password vs unknown username | identical body + status |
| T-AUTH-2 | 50 wrong passwords, one account, one IP / many IPs | lockout per IP; alert at 20; owner can still sign in from own IP |
| T-AUTH-3 | Timing: unknown user vs wrong password (200 samples each) | medians within noise |
| T-AUTH-4 | Signup: HTML/script/emoji/300-char username (A-4) | 400, no 500, no HTML in the email |
| T-AUTH-5 | Signup with an existing email, different case/spaces (A-5, A-14) | refused (message per Q6), no duplicate |
| T-AUTH-6 | 2 parallel signups, same email / `Bob` vs `bob` (A-15) | exactly 1 account |
| T-AUTH-7 | Sign in with **email** + password (A-6) | matches the Q7 decision |
| T-AUTH-8 | Forgot password: real vs unknown email | same body, similar timing, email only for real |
| T-AUTH-9 | Reset password, then sign in | code still required; all old tokens dead |
| T-AUTH-10 | **Race:** parallel wrong reset codes; parallel right code (A-2) | ≤ 5 counted; one reset |
| T-AUTH-11 | Activation link opened twice / expired / by HEAD request (A-8) | single use; behaviour per Q12 |
| T-AUTH-12 | Unactivated account: password login | 403 `not_activated` only with the right password |
| T-AUTH-13 | Password change on device A | B's token → 401; A stays signed in; email sent |
| T-AUTH-14 | Delete account | 0 rows left for that user in every table; files gone; other devices get `account_deleted` |

**Google (mock + real-format tokens)**
| Id | Test | Pass |
|---|---|---|
| T-GOOG-1 | Callback receives an ID token signed by *our own* key / edited payload | rejected (signature) |
| T-GOOG-2 | Real Google-signed token for a different client id (OAuth Playground, Phase 4) | rejected (`aud`) |
| T-GOOG-3 | Captured real token replayed after expiry / into another attempt | rejected (`exp` / nonce) |
| T-GOOG-4 | `email_verified=false` | `email_not_verified`, no account |
| T-GOOG-5 | Exchange with wrong verifier / reused code / code > 60 s | refused, code burned |
| T-GOOG-6 | Email matches an activated password account | 409 `link_required`, no merge |
| T-GOOG-7 | Google-only user: change password, disconnect, delete, set password | correct refusals / code paths, no 500 |
| T-GOOG-8 | **A-1 PoC:** attacker's connect ticket + victim's Google identity via the attacker's start URL | today: victim's `sub` linked to attacker (proves A-1); after fix: no link |
| T-GOOG-9 | Squatter (unactivated) account + victim Google sign-in (A-7) | per fix: victim gets an account |
| T-GOOG-10 | Unsolicited `vividlyhooked://auth/callback?code=…` to the app (Phase 4) | app ignores it (`app_state`) |

**Tokens (script)**
| Id | Test | Pass |
|---|---|---|
| T-TOK-1 | Expired / random / truncated / deleted token | 401 |
| T-TOK-2 | Logout, reuse the token | 401 |
| T-TOK-3 | Logout-all with/without `keep_current` | right tokens die |
| T-TOK-4 | 11th device sign-in | oldest token dies |
| T-TOK-5 | Admin sets `is_active=False` | next request 401 |
| T-TOK-6 | Revoke another user's device id | 404 |
| T-TOK-7 | Old DRF `authtoken` token (if rows exist, A-12) | 401 |

**Authorization matrix (script, generated)** — for **every** URL in `api_url.py`:
| Id | Test | Pass |
|---|---|---|
| T-AZ-1 | No token | 401 (except the documented public ones) |
| T-AZ-2 | User B's token with user A's ids (GET/PUT/POST/DELETE, incl. ids inside bodies: `market_id`, `category_ids`, `sub_category_id`, sale lines' product ids) | 404, A's data unchanged |
| T-AZ-3 | Terms not accepted | 403 `terms_required` on every non-exempt view (cross-check with W001 list) |
| T-AZ-4 | Extra body fields (`user`, `user_id`, `id`, `total`, `line_total`, `unit_price_snapshot`, `is_active`, `started_at`) | ignored |

**Input + files (script)**
| Id | Test | Pass |
|---|---|---|
| T-IN-1 | Huge / empty / emoji / quotes / `<script>` strings in every text field | 400 or stored safely, never 500 |
| T-IN-2 | Negative / zero / huge / non-numeric / `NaN` / `1e999` numbers (price, quantity, discount, tip, sku) | 400 |
| T-IN-3 | Wrong JSON types (list for string, object for number), invalid JSON, 10 MB body | 400/413 |
| T-IN-4 | Sale with 10,000 lines / duplicate product lines | capped or handled |
| T-IN-5 | Client-sent prices/totals vs server-computed | server values win |
| T-FILE-1 | 500 MB upload; quota exceeded | refused early, nothing stored |
| T-FILE-2 | Script/HTML/SVG/polyglot renamed `.jpg` / `.pdf`; zip; macro document | refused |
| T-FILE-3 | Path traversal in file names / `file_label` | random stored names, no traversal |
| T-FILE-4 | Download another user's file id / old `/media/` path (A-9) | 404 (prod) |

**Concurrency, rate limits, ops (script)**
| Id | Test | Pass |
|---|---|---|
| T-RACE-1…4 | The A-2 races above (codes, tickets, app codes, activation) | single use / capped |
| T-RACE-5 | Two devices sell the last 1 in stock at the same moment | one succeeds or stock stays ≥ 0 and consistent |
| T-RACE-6 | Same create sent twice in parallel with the same `Idempotency-Key` | one record, same reply twice |
| T-RACE-7 | Same key reused on a *different* endpoint | refused (after fix) |
| T-RL-1 | Hammer login / signup / reset / resend / Google steps | 429 + wait time in body |
| T-RL-2 | Burst of 50 parallel requests vs a 10/min limit | ≤ ~10 get through |
| T-VOL-1 | 20k products for one user: time `products/`, `subcategories/`, count queries | per Q16 |
| T-OPS-1 | Force a 500 with `DEBUG=False` | generic error, logged server-side |
| T-OPS-2 | Grep server + app logs after the whole run for passwords, codes, tokens, challenges, tickets | nothing found |

**Client (Phase 4, with the user)**: T-CLI-1 airplane mode mid-sale/mid-upload · T-CLI-2 server down at launch · T-CLI-3 token
revoked from another device while the app is open · T-CLI-4 sign out → sign in as user B on the same device (no trace of A) ·
T-CLI-5 app backgrounded for hours / process killed · T-CLI-6 photo permission denied / revoked · T-CLI-7 terms bumped while
open · T-CLI-8 account deleted on another device.

---

## 5. Tooling: what I can do, what I'd need

**Can do now, nothing to install:** read everything; run Python against Django (test client, `manage.py shell`, rolled-back
transactions, as done for earlier steps); start a second `runserver` and hit it with `curl` / Python (incl. truly parallel requests
from threads); inspect and query the database via Django or `psql`; `manage.py check --deploy`; `dotnet build`;
`dotnet list package --vulnerable`; grep-based secret search; mock Google's endpoints in scripts.

**Would install (into a separate tools environment in my scratchpad, NOT the project's `venv` or `requirements.txt`):**
`bandit` (Python security linter), `pip-audit` (if the project venv doesn't have it any more), `gitleaks` (single binary, scans the
current files with `--no-git`). Optional: `waitress` (multi-threaded server, if `runserver` hides a race).

**Needs you, not a plugin:**
- One **throwaway database**: I'd run `createdb inventory_audit` (needs your local Postgres user to have CREATEDB) or you run it once.
- **Two throwaway Google accounts** added as test users on the Google consent screen (Phase 4).
- Being at the keyboard for Phase 4 (Google consent screens can't and shouldn't be automated with your real accounts).
- Later (Phase 6): **mitmproxy** (to watch the real app's traffic), **jadx** (to decompile a release APK), an Android device.

**MCP servers / plugins:** none required. A Postgres MCP would only duplicate what Django + `psql` already give me. The browser
extensions available here could click through Google's screens, but that would mean driving your real Google session, so I'd
rather you do those clicks yourself in Phase 4.

---

## 6. Borderline items (my default in brackets; confirm or change in §7)

CAPTCHA on signup [no] · app-switcher snapshot blocking [no] · consistent error format across the API [later, Low] · pagination
[no, single-user data; volume test instead] · UX checklist items (rotation, dark mode, fonts, cheap phones) [out] · logging
permission-denied/rate-limit hits [yes, small] · written "lost access to my email" support procedure [yes, in `legal/internal/`].

---

## 7. Questions for the user (answer "defaults OK" or list the ones you want different)

| # | Question | My recommendation |
|---|---|---|
| Q1 | Old web app: add one gate item "its URLs are not mounted in production" (no code change, no review of it)? | **Yes**: as long as it's live, a password alone opens an account (A-10) |
| Q2 | Active tests on a separate throwaway database `inventory_audit` with fake users (never your dev data)? | **Yes** |
| Q3 | Test code: throwaway scripts in my scratchpad, or a permanent `inventory/tests/` suite you review and can re-run? | **Permanent suite for the security must-tests** (2FA, tokens, authz matrix, races); throwaway for the rest |
| Q4 | Keep email codes as the only 2FA (no authenticator app / backup codes), as a documented trade-off? | **Keep** |
| Q5 | Finish Phases 2–4 before fixing anything, or fix each High as soon as it's proven? | **Finish first**, except anything Critical (fixed immediately) |
| Q6 | Signup email enumeration (A-5): fix ("check your email" + notice to the owner) or accept? | **Fix** |
| Q7 | Email at sign-in (A-6): accept email as well as username, or remove the promise? | **Accept email** |
| Q8 | Password rules (A-17): keep yours / NIST-style (length only) / add a breached-password check? | **Keep yours, no breach check** (it's an outside service + Privacy Policy change) |
| Q9 | Django admin in production (A-11): not exposed / IP allow-list / add 2FA? And is your superuser also your everyday app account? | **Not exposed**; separate staff account |
| Q10 | Absolute session limit (A-13): none, or sign in again every 180 days? | **180 days** (tiny change) |
| Q11 | Terms consent: keep only the latest acceptance, or add an append-only history table? | **History table** (legal proof of each version) → ✅ built F11 2026-12-02 (`TermsAcceptance`, migration 0041) |
| Q12 | Activation: keep the link (GET page with a POST button) or switch to the 6-digit code screen (removes `ActivationLink`)? | **Switch to the code** (one way to prove an inbox) |
| Q13 | Local SQLite cache stays unencrypted (OS sandbox protects it), kept on logout only when changes are unsent: accept? | **Accept + document** |
| Q14 | Multi-device "last write wins": test + document only, or plan version columns now? | **Test + document**; stock changes must be atomic (fixed if T-RACE-5 fails) |
| Q15 | App-version header + "update required", request ids, crash reporting: plan them for Phase 6, or leave out? | **Phase 6 recommendations**, nothing built now |
| Q16 | Volume/load: one volume test (20k products, query counts) now; real load test only after deploy? | **Yes** |
| Q17 | OK to book one ~45–60 min session for Phase 4 with 2 throwaway Google test accounts? | **Yes** |
| Q18 | Release-build items (APK decompile, mitmproxy, release Google sign-in) deferred to Phase 6? | **Yes** (ApplicationId + release URL are still placeholders) |
| Q19 | Current-tree hygiene: untrack `media/` (G-1) and remove unused `SQUARE_*` keys (G-4) now, or in the new-repo audit? | **G-4 now, G-1 with the new repo** |
| Q20 | Fix working mode: same as auth (Claude applies, sends every snippet, small steps, mini tests)? | **Yes** |
