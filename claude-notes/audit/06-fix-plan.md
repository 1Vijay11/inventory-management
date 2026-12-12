# Audit Fix Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (this project's working rules: Claude applies each
> mini-step, sends every snippet with what/where/why, the user reviews before the next one). Steps use checkbox (`- [ ]`) syntax.

**Goal:** Fix every bug proven in the audit (`03-findings-log.md`) without breaking the app, in small reviewable mini-steps.

**Architecture:** Mostly small, focused new modules on the Django side (`one_time.py`, `stock.py`, `readers.py`, `limits.py`,
`user_limits.py`, `account_rules.py`) that the existing views call, so `api_views.py` gets *shorter* checks, not bigger ones. Database
rules (constraints) back up every Python rule. App changes copy existing patterns (`UploadRules`-style shared limits, the outbox).

**Tech Stack:** Django 5.2 + DRF 3.18 + knox 6 + axes 9 + Postgres (backend); .NET 10 MAUI Blazor + sqlite-net (app).

**Spec:** `04-change-plan.md` (the why and the full new flows, workstreams W1–W13) + `03-findings-log.md` (the proof). This plan is
the *how* and the *order*. Read both.

## Global Constraints

- Working rules apply to every step: plan agreed first; Claude applies the change **and sends the snippet** (what, where, what it
  replaced, why); one mini-step at a time; the user reviews before the next.
- Simple readable code: plain `if`/`for`, one job per function, comments say *why*. Copy existing patterns (`read_money`,
  `UploadRules`, `log_auth_event`, the outbox statuses).
- Never touch the old web app (`inventory/views.py`, `urls.py`, `forms.py`, `templates/inventory/`).
- No git operations unless the user asks. No unit-test files yet: each step has a **mini test** (a curl/Postman call, a re-run of an
  audit script, or an app click-through) with the expected result written down.
- Every mini test runs on the throwaway database `inventory_audit` first. Every migration is also tried on a **copy of the dev
  database** (`inventory_devcopy`, made from it with Postgres `CREATE DATABASE … TEMPLATE`) before the real dev database.
- Every migration is reversible (has a working "backwards"), and a data migration that finds data it can't fix **stops with a clear
  message** instead of guessing.
- Reply shapes stay backward compatible unless a step says otherwise: keep the keys the app reads today (`error`, `status`,
  `resend_in`, `attempts_left`, `challenge_token`, `email_hint`, `terms_required`, `account_deleted`).
- After every task: update `project-status.md`, add to `decisions-log.md`, update the matching flow doc (listed in the task).

## Decisions to confirm before building (my default in **bold**)

| # | Decision | Default |
|---|---|---|
| D1 | Selling more than the stock | **Allowed, stock stops at 0, the app shows "stock for X was already 0"** (refusing a real sale at a stall is worse) |
| D2 | Sale time from the device (`sold_at`) bounds | **≤ 5 min in the future; ≥ market start − 5 min; ≤ market end + 24 h; outside → clamped + logged, never refused** |
| D3 | Field limits | **The table in `04-change-plan.md` W4** (category 3–100, product name 3–255, notes/descriptions ≤ 5,000, quantity 1–10,000, ≤ 200 lines/sale…) |
| D4 | Per-user code limits | **10 code emails / 24 h, 10 wrong codes / 24 h → code sign-in paused 24 h (a password reset lifts it), warning email at 3 wrong codes** |
| D5 | Username rules | **3–30 characters, letters, numbers, `.` `_` `-`; unique ignoring capitals.** Existing usernames keep working (dev DB has none that break the rule) |
| D6 | After the signup code is right | **Signed in straight away** (they proved the inbox and chose the password a minute ago) |
| D7 | Housekeeping | **Delete unactivated accounts after 7 days** (never signed in, no data). Skip the "Google account never accepted Terms" rule for now |
| D8 | Squatter replacement (Google sign-in meets an unactivated account with the same email) | **Replace only if: not activated AND never signed in AND no products/markets** |
| D9 | CSV import/export endpoints | **User, 2026-11-30: skip entirely.** CSV import + export will be completely reworked as its own feature; this plan doesn't touch `upload_csv`, `export_products_csv` or `services.process_csv_upload`. B-7 and B-11 go into the CSV rework's plan |
| D10 | Sync engine waits after a server error | **30 s, 2 min, 5 min, 15 min; Failed after 5 errors on the same change; a round stops after 3 *different* changes in a row get server errors** |
| D11 | Keep the audit scripts for re-tests | **Copy them to `claude-notes/audit/retest/`** (tooling, not app code) |
| D12 | Error reply shape | **`{"error": "...", "code": "..."}` everywhere, keeping every existing extra key** |

## Model, effort and chat guide (user asked 2026-11-30: save tokens)

Switch with `/model` and `/effort` at the start of each chat. Rule of thumb: **the plan already made the hard decisions**, so a
mid-tier model can type most steps; pay for the top model only where a mistake is subtle (concurrency, security logic, data
migrations) or where many files must stay consistent.

| Task | Model | Effort | Why |
|---|---|---|---|
| F0 copy scripts, make test DBs | Sonnet | low | mechanical |
| F1 dev exposure, old token app | Sonnet | medium | small edits, but decorators must go in the right place |
| F2 atomic one-time helpers | **Opus** | high | concurrency: easy to write something that looks right and isn't |
| F3a stock via the database | **Opus** | high | concurrency + transactions + every stock-changing view |
| F3b app notice | Sonnet | low | one list, one message |
| F3c constraints + pre-check migration | **Opus** | medium | migration that must stop cleanly on bad data |
| F3d `sold_at` (server + app + stats) | Sonnet | high | many files, clear rules |
| F4 sync engine | **Opus** | high | state machine with blocking rules; a bug loses changes |
| F5a readers + limits | Sonnet | medium | clear signatures |
| F5b / F5c views use readers | Sonnet | medium | repetitive, pattern set by F5a |
| F5d error format | Sonnet | high | must not break the app's parsing (Review Focus 3) |
| F5e app limits | Sonnet | low | numbers from the table |
| F6a–c Google refactor | **Opus** | high | the security-critical change; keep it in ONE chat |
| F7a resend | Haiku or Sonnet | low | one line removed |
| F7b per-account caps | **Opus** | medium | pause/unpause logic and edge cases |
| F7c Google notice | Sonnet | low | one email |
| F8a username rules + unique index | Sonnet | high | RunSQL migration on Django's own table |
| F8b email backfill | **Opus** | medium | data migration on real accounts |
| F8c sign-in by email | Sonnet | medium | must keep timing + same errors |
| F8d signup same reply | Sonnet | medium | after F9a |
| F8e cleanup | Sonnet | low | one more rule in cleanup.py |
| F9a–c verify by code | Sonnet | high | many files, flow already designed (Opus if anything feels unclear) |
| F10a idempotency | Sonnet | medium | small model change |
| F10c–e small hardening | Sonnet | low | small |
| F11 terms history | Sonnet | medium | model + backfill + export |
| F12 docs + final re-test | Sonnet | medium | running scripts, writing notes |
| Reviewing a finished stage (optional) | **Opus** | high | one fresh look per stage catches what the typing model missed |

**When to start a new chat** (everything Claude needs is in `claude-notes/`, so a fresh chat costs little and keeps answers sharp):
- **Always at a stage boundary** (after F1, F2, F3, F4, F5, F6, F7, F8, F9, then F10–F12 together), once `project-status.md`
  is updated.
- **Mid-stage** if the chat was summarised ("compacted") or you've gone back and forth a lot on one step.
- **Never in the middle of F6** (Google): its three tasks depend on each other; start it fresh and finish it in one chat.
- Opening message for each new chat: *"Read CLAUDE.md, then `claude-notes/audit/06-fix-plan.md` and `project-status.md`. We're
  doing Task Fx."*

## Review Focus (most likely to bite, with the test that pins each)

1. **Changes queued on the phone before an update, sent after it** (sales without `sold_at`, an old app calling the removed
   `google/link-ticket/`). Expected: old sales sync with server time; the old connect call gets a clean 404 message, nothing stuck.
   → pinned in F3d step 6 and F6d step 6.
2. **Existing data that breaks a new database rule** (two running markets, negative money, `Bob`/`bob`, two users sharing an email).
   Expected: the migration stops with a list of offending rows, nothing half-applied. → pinned in F3c step 2, F8a step 3, F8c step 2.
3. **The error-format change breaking the app's parsing.** The app string-matches `account_deleted` / `terms_required` and reads
   `error`, `resend_in`, `attempts_left`. Expected: every app flow still shows the same messages. → pinned in F5d step 5.
4. **A phone with the wrong date** (year 2019 or 2031) recording sales. Expected: clamped to the market window, never refused, never a
   500. → pinned in F3d step 5.
5. **People mid-flow when a change lands** (an unactivated account holding an old activation link; a sign-in challenge issued before
   W6). Expected: the old link page says "open the app and sign in to get a code"; old challenges keep working until they expire.
   → pinned in F9b step 4 and F7a step 3.

---

## Stage 0: Preparation

### Task F0: Keep the re-test scripts and make the two test databases

**Files:**
- Create: `claude-notes/audit/retest/` (copies of `audit_settings.py`, `lib.py`, `orm.py`, `t_auth.py`, `t_race_strong.py`, `t_api.py`, `t_google.py`, `t_volume.py`, `create_db.py`) + `README.md` (how to run, how to rebuild the throwaway DB)

- [x] **Step 1:** Copy the scripts from the scratchpad; README says: start the audit server (`audit_settings`, port 8001), run each script, compare with `03-findings-log.md`.
- [~] **Step 2: Mini test (baseline).** *(2026-11-30, during F1: `t_auth.py` run on the existing audit DB, FAIL list matches exactly. Start of F3a: `t_api.py` run (DB not rebuilt): T-IN-1, 6, T-RACE-5, 7, 9, T-RL-2 FAIL as expected; also T-IN-3 (= B-9, F5), T-RACE-5b (= B-1, F3a) and T-RACE-10 (parallel same SKU → 500s; the log counts it as held by the database, the 500 → 400 belongs to F5) FAIL, all known.)* Rebuild `inventory_audit` from migrations, run `t_auth.py` + `t_api.py`. Expected: the same FAIL list as `03` (T-2FA-8, 9, T-AUTH-4…7, 11, 15, T-IN-1, 6, T-RACE-5, 7, 9, T-RL-2).
- [x] **Step 3:** *(done 2026-11-30 at the start of F1: 14 users, 280 products, 18 markets, 52 sales, same as dev.)* Make `inventory_devcopy` from the dev DB (`CREATE DATABASE inventory_devcopy TEMPLATE inventory_data_base`, with runserver stopped). Expected: same row counts as dev.

---

## Stage 1: Close the live dev exposure (W9) — minutes

### Task F1: DEBUG off, passwords masked in error pages, `/media/` behind a flag, old token app removed, separate admin account

**Files:**
- Modify: `Inventory_management_django_backend/.env` (user: `DEBUG=False`)
- Modify: `inventory/api_views.py` (auth views + `check_password`, `check_new_password`: sensitive-variable markers)
- Modify: `inventory-management-webapp/urls.py:38` (the `+ static(MEDIA_URL…)` line only when `settings.SERVE_MEDIA_LOCALLY`)
- Modify: `inventory-management-webapp/settings.py` (`SERVE_MEDIA_LOCALLY = os.getenv("SERVE_MEDIA_LOCALLY", "False") == "True"`; remove `rest_framework.authtoken`)
- Modify: `inventory/api_views.py:24` (remove the unused `Token` import)
- Flow doc: `auth/03-auth-flow-explained.md` (short "dev safety" note)

- [x] **Step 1:** `.env` → `DEBUG=False`. Mini test: crash request (300-char username signup) on dev → generic "Server Error", no traceback.
- [x] **Step 2:** *(2026-11-30: Django only hides marked values when DEBUG is off, so the test still showed the password. User chose to add `inventory/error_page_filter.py` (filter always on) + `DEFAULT_EXCEPTION_REPORTER_FILTER` in settings. Now `********`.)* Add Django's `@sensitive_variables(...)` (innermost decorator, directly above `def`) to every view/helper holding `password`, `password_confirm`, `current_password`, `new_password`, `new_password_confirm`, `code`, `raw_challenge`, `raw_ticket`, `raw_code`, `verifier`, `raw_token`. (Not `sensitive_post_parameters`: it refuses DRF's request object.) Mini test: audit server with `AUDIT_DEBUG=True`, same crash → the debug page shows `********` for the password (T-OPS-3).
- [x] **Step 3:** Media line behind `SERVE_MEDIA_LOCALLY` (default off). Mini test: `/media/<file>` with DEBUG on → 404 (T-FILE-4).
- [x] **Step 4:** *(2026-11-30: also changed T-TOK-7 in `retest/t_auth.py`, which imported the removed model.)* Old DRF tokens: `python manage.py migrate authtoken zero` (deletes the table and its 4 rows), then remove the app from `INSTALLED_APPS` and the import. Mini test: `manage.py check` clean; T-TOK-1 still passes.
- [ ] **Step 5 (user, in admin):** create a staff-only superuser; untick superuser/staff on the everyday account. Mini test: dev DB "app tokens belonging to superusers" = 0.

---

## Stage 2: Atomic one-time secrets (W1)

### Task F2: Claim-first helpers used by every code, ticket and one-time secret

**Files:**
- Create: `inventory/one_time.py`
- Modify: `inventory/api_views.py`: `login_verify`, `password_set`, `password_reset`, `account_delete` (code path), `google_link_confirm`, `google_exchange`, `google_callback`, `activate_account`
- Flow doc: `auth/03-auth-flow-explained.md` (§ codes: "a try is counted before the code is checked")

**Interfaces — Produces:**
- `use_attempt(model, row_id: int, max_attempts: int) -> bool` — one conditional UPDATE: `attempts + 1` only where `attempts < max_attempts`, `used_at` empty, `expires_at` in the future. True = this request may compare once.
- `use_once(model, row_id: int) -> bool` — one conditional UPDATE: `used_at = now` only where `used_at` is empty. True = this request owns the secret.

- [x] **Step 1:** *(2026-11-30: written; ORM check on the audit DB, rolled back, 6/6: 5 of 7 tries granted, attempts = 5, expired/used rows get no try, use_once True then False.)* Write `one_time.py` (two functions, each a single `filter(...).update(...)` and a "rows changed == 1" check, with a why-comment).
- [x] **Step 2:** *(2026-11-30: applied; a lost claim replies with each view's existing "This code has expired…" start_again.)* The four code views: after finding the row → `use_attempt` (False → `start_again`) → compare → wrong: read `attempts` back for `attempts_left` → right: `use_once` (False → `start_again`) → continue as today. Remove the old `row.attempts += 1; row.save()` and `row.used_at = …; row.save()` lines.
- [x] **Step 3: Mini test.** *(2026-11-30: T-2FA-6b PASS, 6 rounds, compared = attempts_in_db every round, max 5 (script now counts
  every reply that compared a code); `t_auth.py` T-2FA-3, 6, 7, T-AUTH-10 PASS, FAIL list = only the known bugs; extra HTTP check of
  `password_set` + `account_delete` code path 7/7.)* `t_race_strong.py` → T-2FA-6b: max wrong guesses evaluated ≤ 5 every round, `attempts_in_db` = guesses evaluated. `t_auth.py` → T-2FA-3, 7, T-AUTH-10 still PASS.
- [x] **Step 4:** *(2026-11-30: applied; also `google_start`'s connect ticket → `use_once` (same pattern, "every one-time secret"). In
  `google_link_confirm` the ticket claim is inside the existing `transaction.atomic()`, before the SocialIdentity is created.)* `google_link_confirm` (password tries via `use_attempt`, ticket via `use_once`), `google_exchange` (`use_once` before PKCE), `google_callback` (state `use_once`), `activate_account` (`use_once`).
- [x] **Step 5: Mini test.** *(2026-11-30: T-GOOG-5, T-GOOG-6 PASS; new T-GOOG-6c (20 parallel wrong passwords → 5 checked, DB 5) and
  T-GOOG-6d (10 parallel right passwords → 1 token, 1 Google link) PASS; only FAILs T-GOOG-9, 11 (known, F6). T-GOOG-6 first failed
  on stale data (its fixed Google id was linked by the 07:16 audit run) → ids in 6/6c/6d now unique per run. Extra: 10 parallel opens
  of one activation link → 1 activated, 9 "Already used". `t_auth.py` re-run after Step 4: same 8 known FAILs.)* `t_google.py` → T-GOOG-5, T-GOOG-6 PASS; new: 20 parallel wrong passwords on one confirm ticket → ≤ 5 checked.

---

## Stage 3: Stock and money integrity (W2)

### Task F3a: Stock changes done by the database

**Files:**
- Create: `inventory/stock.py`
- Modify: `inventory/api_views.py`: `change_stock` (1830–1880), `sale_create` (2958–2983), `sale_update` (3059–3078), `sale_delete` (3094–3101), `sale_item_delete` (3140–3145)
- Flow doc: `market-mode/02-backend-endpoints.md` (new reply key), `market-mode/05-cache-flow-explained.md`

**Interfaces — Produces:**
- `remove_stock(product_id: int, quantity: int) -> tuple[int, bool]` — `stock = greatest(stock − quantity, 0)` in one UPDATE; returns (new stock read back, was it clamped).
- `add_stock(product_id: int, quantity: int) -> int` — `stock = stock + quantity` in one UPDATE; returns new stock.
- `add_to_snapshot(market_id: int, product, quantity: int) -> None` — get-or-create the snapshot row, then `stock_at_start + quantity` via `F()`.

- [x] **Step 1:** *(2026-11-30: `inventory/stock.py` written; `remove_stock` locks the one row, reads, does the `Greatest(F()-q, 0)` update, reads back.)* Write `stock.py` (Django `F()` + `Greatest`; "clamped" = the stock read before was lower than the quantity, read inside the same transaction with `select_for_update` on that one product row).
- [x] **Step 2:** *(2026-11-30: also every stock loop now runs in product-id order (sale_create `sorted(...)`, sale_update/sale_delete `order_by('product_id')`) so two sales locking the same products in opposite orders can't deadlock. `change_stock` "minus" uses `remove_stock(…, 1)`: clamped = stock was 0 → the same 400 "Cannot go below 0".)* Replace every `product.stock_quantity = …; product.save()` in the five views with the helpers. No view saves the whole product row for a stock change any more.
- [x] **Step 3:** `sale_create` / `sale_update` replies gain `"stock_clamped_product_ids": [..]` (empty list normally). `change_stock` keeps its reply shape; its snapshot `+1` uses `add_to_snapshot`.
- [x] **Step 4: Mini test.** *(2026-11-30: baseline `t_api.py` first (F0 never ran it): T-RACE-5 FAIL (20 → 13), 5b FAIL (3/8 undone), 9 FAIL (10). After: all three PASS, every other result unchanged. Extra script 10/10 on the stock checks: clamp reply, normal sale `[]`, minus at 0 same 400, 20 parallel taps on a product with no snapshot → stock 20 + ONE snapshot at 20, 10 two-product sales in opposite orders → no deadlock, parallel sale edits + deletes exact, sale_update clamp listed, parallel line deletes exact. Idempotent replay: stock taken once + list replayed; replay body differs only in `created_at` precision (pre-existing, not F3a).)* `t_api.py` → T-RACE-5: 10 parallel sales, stock 20 → exactly 10. T-RACE-9: 20 parallel taps → exactly 20. T-RACE-5b: edit survives 8/8. Sale of 3 when stock is 1 → stock 0, reply lists the product id.

### Task F3a-2: A product edit only sends the stock when the user changed it (user picked option b, 2026-11-30)

Found during F3a: the edit sends the whole form, so a queued edit *sets* stock to what that phone last saw and wipes sales made
elsewhere in between. Fix in the app only: stock is sent only when the user typed a different number.

**Files:**
- Modify: `Models/Products/CreateProductRequest.cs` (`int? StockQuantity` + `[JsonIgnore(Condition = WhenWritingNull)]`, so "not
  changed" leaves the key out; the server's `update_product` already only touches stock when the key is there; sending `null`
  would be a 400)
- Modify: `Components/Pages/EditProduct.razor` (remember `_stockWhenLoaded`; on save send `_stock` only if different, else `null`)
- Modify: `Services/Products/ProductService.cs` (`BuildProductFromRequestAsync`: `null` → 0 for the build; `UpdateProductAsync`:
  `null` → keep the cached row's stock)
- Add Product unchanged (always sends stock). Edits queued before this update still carry a number and behave as before.

- [x] **Step 1:** *(2026-11-30: applied; Windows build 0 errors, no new warnings.)* The three changes. Windows build 0 errors.
- [x] **Step 2: Mini test.** *(2026-11-30: throwaway console app compiling the real `CreateProductRequest.cs`: 5/5 (null → no key, 7 and 0 → key, outbox round trip keeps null, an old queued payload with 5 still sends 5). Server (audit DB): edit without the key after a 3-item sale → stock 7 kept, name + price changed; with 12 → 12.)* Serialize an edit with `StockQuantity = null` using the app's JSON settings → no `stock_quantity` key;
  with a number → key present; an old queued payload (number) still reads back. Server (audit DB): an edit body without
  `stock_quantity` after a sale keeps the sale's stock; with it → sets it.

### Task F3b: App shows "stock was too low" (REDESIGNED 2026-11-30, user picked "phone check + log")

*Why redesigned:* since M9 a sale is saved on the phone and queued; the server's `stock_clamped_product_ids` only arrives in the
background sync, after the page has closed. So the phone checks its OWN cached stock when the sale is saved (instant, offline too),
and the server's list is only written to the log when the sale syncs.

**Files:**
- Modify: `Services/Sales/SaleService.cs`: new `BuildStockNoticeAsync(stockChanges)` (cached stock lower than what's taken off →
  product name in the sentence), called in `CreateSaleAsync` and `UpdateSaleAsync` BEFORE `AdjustCachedStockAsync`; both return a
  4th value `string? StockNotice` (+ `ISaleService.cs`)
- Modify: `Components/Pages/Market/SaleNew.razor` + `SaleEdit.razor`: success message gets the notice added
- Modify: `Models/Markets/MarketRequests.cs` (`SaleWithItemsResponse.StockClampedProductIds`), `Services/offline/MarketSyncSteps.cs`
  (CreateSale / UpdateSale: log the list when not empty)

- [x] **Step 1:** *(2026-11-30: applied; Windows build 0 errors, same 21 warnings as before. A real clamped reply from the audit
  server (`"stock_clamped_product_ids":[20069]`) parsed by the app's own `SaleWithItemsResponse` → `[20069]`; a reply without the key → empty list.)* The changes. Windows build 0 errors.
- [ ] **Step 2: Mini test.** Windows app on the audit server (user): product with stock 1, sell 3 → sale saved, green bar
  "Sale completed — $X. Stock for <name> was lower than the amount sold — check your count.", inventory shows 0; app log shows the
  server's list after sync. Edit a sale up past the stock → "Sale updated." + the same notice. A normal sale → no notice.

### Task F3c: Database rules for markets, money and quantities

**Files:**
- Modify: `inventory/models.py` (Market: partial `UniqueConstraint(fields=["user"], condition=Q(is_active=True), name="one_running_market_per_user")`; Sale: CHECKs subtotal/discount/tip/total ≥ 0; SaleItem: quantity ≥ 1, unit price/line total ≥ 0; MarketExpense: amount ≥ 0)
- Create: migration `0033_…` (with a pre-check step)
- Modify: `inventory/api_views.py` `market_create` (catch the database's refusal → the same 400 as today)

- [x] **Step 1:** *(2026-11-30: 9 constraints: `one_running_market_per_user`, `sale_subtotal/discount/tip/total_gte_0`, `saleitem_quantity_gte_1`, `saleitem_unit_price_gte_0`, `saleitem_line_total_gte_0`, `expense_amount_gte_0`.)* Add the constraints to the models.
- [x] **Step 2:** *(2026-11-30, later: user said all dev data is test data, Claude may fix it → Sale 20 discount 34.00 → 0.00, total → 8.00 on devcopy + dev; then 0033 applied devcopy → dev, rules confirmed in Postgres.)* *(2026-11-30: migration `0033_market_and_money_rules` = `RunPython(check_existing_rows, noop)` + the 9 generated AddConstraints. Audit DB with 4 planted bad rows → stopped, listed all 4, 0033 still unapplied; rows removed → applied; backwards + forwards OK. **`inventory_devcopy` → stopped: Sale 20 (market 6, user 1, 2026-06-06, Blue Whale $6, discount $34, total −$26).** Dev DB NOT migrated: waits for the user to fix Sale 20 by hand, then devcopy → dev.)* The migration's first operation counts offending rows (users with 2+ running markets, negative money, quantity < 1) and stops with the list if any exist (Review Focus 2). Mini test: run on `inventory_devcopy` → applies (or lists rows to fix by hand).
- [x] **Step 3:** *(2026-11-30: the `try` wraps the whole `transaction.atomic()` block; only an IntegrityError naming `one_running_market_per_user` becomes the 400, any other is re-raised.)* `market_create`: wrap the create in a try; the uniqueness refusal → `{"error": "You already have a running market. End it before starting a new one."}`, 400.
- [x] **Step 4: Mini test.** *(2026-11-30: 20 parallel starts, without keys and with 20 different keys → 1 running, 1 × 201, 19 × 400, 0 × 500. The except path forced directly (pre-check made to answer "none running") → 400, still 1 running. Start/refuse/end/start 201/400/200/201. ORM: negative total, quantity 0, negative expense refused; a $0 sale allowed. `check`, `makemigrations --check` clean; `t_api.py` same results as after F3a.)* T-RACE-8 with 20 parallel starts → 1 running market, others 400, no 500.

### Task F3d: Sale time from the device (`sold_at`)

**Files:**
- Modify: `inventory/models.py` (`Sale.sold_at = DateTimeField(null=True)` first)
- Create: migrations `0034_sale_sold_at` (add + fill from `created_at`), `0035_sale_sold_at_required` (make it required)
- Modify: `inventory/api_views.py` (`sale_create`: read it; `sale_to_json`: add `sold_at`), new helper in `inventory/readers.py` (or market section until F5a): `read_sold_at(value, market) -> datetime`
- Modify app: `Models/Markets/MarketRequests.cs` (`CreateSaleRequest.SoldAt`), `Models/Offline/MarketPayloads.cs` (`SalePayload.SoldAt`), `Models/Markets/MarketModels.cs` (`SaleModel.SoldAt`), `Models/Markets/MarketCacheEntries.cs` (cache column), `Services/Sales/SaleService.cs` (set `SoldAt = DateTime.UtcNow` when the cart is completed, stored in the payload so a retry sends the same time), `Services/Markets/MarketStatsBuilder.cs:50,171` + `DashboardStatsBuilder.cs:211` (use `SoldAt`)
- Flow doc: `market-mode/02-backend-endpoints.md`, `market-mode/04-stats-in-csharp.md`

**Revised 2026-11-30 (user picked "market sends its start too"):** with D2's "≥ market start − 5 min", a market started OFFLINE
(server `started_at` = sync time) would clamp every offline sale to the sync time. So `markets/create/` also takes the phone's
`started_at`, and sales are checked against that.
- `Market.started_at`: `auto_now_add=True` → `default=timezone.now` (so a given value can be saved); `Sale.sold_at` ends as
  `default=timezone.now` (required, but any other code that makes a Sale still works).
- New helpers (market section of `api_views.py`, move to `readers.py` in F5a): `read_device_time(value)` (text → aware datetime,
  or None if missing / not a date; no time zone → UTC), `read_market_started_at(value)` (inside now − 7 days … now + 5 min, else
  **now**: a phone in 2019 shouldn't start a market 7 days ago), `read_sold_at(value, market)` (D2: missing/garbage → now; outside
  `market.started_at − 5 min` … `now + 5 min` (and `ended_at + 24 h` if ended) → **nearest bound** + `logger.info`).
- App: `StartMarketRequest.StartedAt` + `CreateSaleRequest.SoldAt` as `DateTime?` left out of the JSON when null (an old queued
  payload has none → server time, Review Focus 1); `SaleModel.SoldAt` + `SaleCacheEntry.SoldAt` (`DateTime?`); `SaleModel.SaleTime`
  (`SoldAt ?? CreatedAt`, `[JsonIgnore]`) used by the stats builders, MarketDetail (time column, sort, search) and SaleEdit.
- Not in scope: `ended_at` of a market ended offline is still the sync time (noted for later).

- [x] **Step 1:** *(2026-11-30: 0034 = add `sold_at` (nullable) + `Market.started_at` → `default=timezone.now` + `fill_sold_at` (one UPDATE); 0035 = `sold_at` required, `default=timezone.now`. Audit DB: 3,111 sales filled, 0 empty; backwards + forwards OK. Applied devcopy → dev: 52 / 52 filled.)* Model + migration 0034 (fill existing rows: `sold_at = created_at`).
- [x] **Step 2:** *(2026-11-30: `read_device_time`, `read_market_started_at`, `read_sold_at` in the market section; every time handed back in UTC.)* `read_sold_at`: missing → now; not a date → now; outside D2 bounds → nearest bound + `logger.info`. Never an error reply.
- [x] **Step 3:** *(2026-11-30: also `market_create` reads `started_at`.)* `sale_create` saves it; every sale reply includes `sold_at`. Migration 0035 makes it required.
- [x] **Step 4:** *(2026-11-30: `StartMarketRequest.StartedAt`, `CreateSaleRequest.SoldAt` (left out when null), `SaleModel.SoldAt` + `SaleTime`, `SaleCacheEntry.SoldAt`; `SaleService` sets one `soldAt` for cache + payload; `MarketService` sends the local start; 8 places use `SaleTime`. Windows build 0 errors.)* App sends and stores `SoldAt`; stats use it (fall back to `CreatedAt` if an old cached row has none).
- [~] **Step 5: Mini test (Review Focus 4).** *(2026-11-30, server part done: 18/18 (market start: 3 h ago kept; missing/2019/2031/garbage/month 13/number/8 days ago → now. Sale: 2 h ago kept; next year → now + 5 min; 2019 → market start − 5 min; garbage/month 13/dict/missing → now; no zone = UTC; +02:00 → same moment in UTC). Wire: the app's real request classes → server → `SaleModel`: start + sale times kept to the microsecond, kind Utc. **App part is the user's.**)* Postman: `sold_at` = next year / 2019 / garbage → 201, clamped / now. App: go offline, record a sale, wait 10 min, reconnect → hourly chart counts it at the recording time.
- [x] **Step 6: Mini test (Review Focus 1).** *(2026-11-30: the app's own JSON for an old queued sale (no SoldAt) → no key → 201, server time; old queued start → server time.)* A sale body with no `sold_at` (old app) → 201, `sold_at` = server time.

---

## Stage 4: Sync engine resilience (W5)

### Task F4: Server errors back off, then become a Sync Issue; one bad change never blocks the rest — ✅ DONE 2026-12-01 (see "F4 REVISED" below)

**Files:**
- Modify: `Models/Offline/OutboxEntry.cs` (`int ServerErrorCount`, `DateTime? NextAttemptAt`; sqlite-net adds the columns on the existing table)
- Modify: `Services/offline/OutboxService.cs` (`GetNextPendingAsync` skips entries whose `NextAttemptAt` is in the future; Retry resets both new fields)
- Modify: `Services/offline/SyncEngine.cs:233-240` (5xx branch) + `DrainAsync` (count of different entries in a row with 5xx)
- Flow doc: `cache-flow-complete.md` (new "server errors" section), `market-mode/06-offline-write-cache.md`

**Interfaces — Produces:** `SyncEngine.ServerErrorWaits = { 30 s, 2 min, 5 min, 15 min }`, `MaxServerErrorsPerEntry = 5`, `MaxDifferentEntriesFailingInARow = 3` (one place, D10).

- [ ] **Step 1:** New fields on `OutboxEntry` + `GetNextPendingAsync` filter.
- [ ] **Step 2:** 5xx branch: `ServerErrorCount++`; if it reaches 5 → `Failed`, `LastError = "The server couldn't save this change (error N)."`, return true (carry on); else → `Pending`, `NextAttemptAt = now + wait[count-1]`, return true (carry on with others). Any non-5xx reply resets `ServerErrorCount` to 0.
- [ ] **Step 3:** `DrainAsync`: if 3 *different* entries in a row hit 5xx → stop the round (server is down). Existing dependency blocking unchanged (a sale of a product whose create failed stays blocked).
- [ ] **Step 4: Mini test (before F5 fixes the 500).** Temporarily set the waits to 5 s. Offline: create a category with 101 characters, then a product and a second category. Online → the product + second category sync at once; the long one shows on Sync Issues as Failed after 5 tries. Server stopped completely → nothing becomes Failed. Put the waits back.

### F4 REVISED (2026-12-01, after reading the code) — approved by the user 2026-12-01

**Why the steps above aren't enough.** Today a 5xx stops the round, so the queue is always sent strictly oldest-first: a create is
always sent before anything that uses it. Once a 5xx row *waits* and the round *carries on*, rows behind it can overtake it, and
the blocking rules don't know about this new "waiting" state (they only look at Failed / Blocked):
1. Category `-5` create gets a 500 and waits → the product using category `-5` is sent anyway with `-5` in it → refused → Failed.
2. Market `-2` create waits → its sales / expenses / End are sent with market `-2` → 404 → Failed **and marked "gone"**; Discard
   would then delete the market from the phone. That loses data.
3. Rename category to "A" waits, rename to "B" goes through → later "A" is retried and wins → the server ends with the OLD name.
   Same for two product edits or two sale edits.

**Fix: "waiting after a server error" counts as stuck.** A row is *waiting* when it's Pending and its `NextAttemptAt` is in the
future. Two small rule changes, both in `OutboxService`:
- `HasStuckCreateAsync` and `HasProductProblemAsync` treat a waiting row like Failed / Blocked (fixes 1 and 2: products, sales,
  expenses and negative-id rows wait behind it, exactly like they already wait behind a Failed create).
- New `HasEarlierWaitingRowAsync(entry)`: an earlier row about the *same thing* is waiting → this row waits too (fixes 3: order
  per thing is kept). The engine checks it next to the other blocking checks and sets the row Blocked; `UnblockAllAsync` already
  re-checks Blocked rows every round, so they go by themselves once the waiting row is sent.

**"Server is down" shouldn't fail anyone's changes.** In the plan above, during a long outage where the server answers 502/503
(a deployed server behind a proxy, not "connection refused"), the *same oldest rows* are retried first every round, so they'd
reach 5 errors and turn Failed after ~22 min. Fix: when 3 different rows in a row get a 5xx in one round, the engine decides
"the server is down, not these changes": it **undoes** those 3 rows' error counts (back to Pending, no wait, so they're first again
later) and **pauses the whole queue** using the same waits (30 s, 2 min, 5 min, 15 min, then every 15 min). Any non-5xx reply ends
the pause ladder. Result: an outage never turns changes into Sync Issues; one change the server keeps refusing while others go
through does.
- Known limit: with only 1–2 rows queued the engine can't tell "server down" from "bad change", so those still turn Failed after 5
  errors (~22 min). The user taps Retry. Accepted (D10 already says 5).
- How the engine notices a 5xx without changing every `return true/false`: `DrainAsync` remembers `ServerErrorCount` before sending
  and compares after (it only goes up on a 5xx; every other reply resets it to 0).

**Revised mini-steps** (each builds and is harmless on its own; nothing ever *waits* until step 3):
- [x] **R1** ✅ 2026-12-01 `OutboxEntry`: `ServerErrorCount`, `DateTime? NextAttemptAt` (sqlite-net adds both columns; old rows get 0 / null).
  `OutboxService`: `IsWaitingAfterServerError(entry)` helper; `GetNextPendingAsync` skips waiting rows (plain `foreach`);
  `RetryAsync` resets both fields.
- [x] **R2** ✅ 2026-12-01 Blocking rules learn "waiting": `HasStuckCreateAsync`, `HasProductProblemAsync`, new `HasEarlierWaitingRowAsync` +
  the engine check in `SendEntryAsync`.
- [x] **R3** ✅ 2026-12-01 `SyncEngine` 5xx branch: count, wait `ServerErrorWaits[count-1]`, Failed with "The server couldn't save this change
  (error N)." at 5, return true (carry on). Any other reply resets count + wait. `NextAttemptAt` cleared when a row is sent.
  Constants in one place: `ServerErrorWaits`, `MaxServerErrorsPerEntry = 5`, `MaxDifferentEntriesFailingInARow = 3`.
- [x] **R4** ✅ 2026-12-01 `DrainAsync`: the 3-in-a-row "server down" rule (undo + pause ladder).
- [x] **R5** ✅ 2026-12-01 (test a passed; b skipped by the user; c not run; waits put back) Mini test (Claude: build; user: app). Waits temporarily 5 s:
  a) Offline: category with 101 characters, then a product using it, then a second category, then a product edit of an existing
     product. Online → second category + edit sync at once; the product using the long category stays waiting (not Failed, not
     sent); the long category turns Failed on Sync Issues after 5 tries; Discard it → the product goes (without that category).
  b) Server stopped (connection refused) → nothing becomes Failed (unchanged path).
  c) Optional, server answering 500 to everything (Claude adds a temporary line to Django on the AUDIT server only): 3+ rows queued
     → log says "server looks down, pausing"; nothing turns Failed; restore Django → everything syncs.
  Put the waits back. Then notes: `cache-flow-complete.md` "Server errors" section, `06-offline-write-cache.md`, status, decisions.

---

## Stage 5: Input validation and one error format (W4)

### Task F5a: The readers and the limits table

**Files:**
- Create: `inventory/limits.py` (one dict per field from D3, e.g. `CATEGORY_NAME = (3, 100)`), `inventory/readers.py`
- Flow doc: new `audit/limits-table.md` (the same numbers the app uses; app + server must match)

**Interfaces — Produces** (every reader returns `(value, error)`; `error` is `None` or the sentence to show — same idea as the app's `(bool Success, X? Result, string? Error)`):
- `read_text(value, label: str, min_length: int, max_length: int, required: bool = True) -> tuple[str | None, str | None]`
- `read_whole_number(value, label: str, minimum: int, maximum: int) -> tuple[int | None, str | None]` (refuses `true`/`false` and decimals; accepts `"12"`)
- `read_money(value, label: str, minimum: Decimal, maximum: Decimal) -> tuple[Decimal | None, str | None]` (2 decimals; accepts `"12.5"`; refuses NaN/Infinity)
- `read_yes_no(value, label: str) -> tuple[bool | None, str | None]` (only real `true`/`false`)
- `read_id_list(value, label: str, max_items: int) -> tuple[list[int] | None, str | None]`
- `read_web_link(value, label: str) -> tuple[str | None, str | None]` (`http://` / `https://` only, ≤ 500)
- `body_as_dict(request) -> tuple[dict | None, Response | None]` (a body that isn't a JSON object → 400 `"The request body must be a JSON object."`)
- `read_sold_at` moves here from F3d.

- [ ] **Step 1:** Write `limits.py` + `readers.py`.
- [ ] **Step 2: Mini test.** A throwaway script feeds every value from the T-IN-1 table to the matching reader → every one returns an error sentence, none raises.

### F5a REVISED (2026-12-01, after reading the code + F5e) — approved 2026-12-01 (all defaults), ✅ DONE 2026-12-01

**What changed since the plan above was written.** F5e came first, so `audit/limits-table.md` is now the master list and the app's
`FieldLimits.cs` already uses its numbers AND its sentences. The server must now copy those, word for word. Reading the code also
turned up 4 small things the plan above didn't cover (decisions R1–R4 below).

**What F5a does and doesn't do.** F5a only *writes* the tools (`limits.py`, `readers.py`) and moves the 3 time readers into them.
**No view reads its body through the new readers yet**: product views switch in F5b, market views in F5c. So after F5a the app
behaves exactly the same; the only thing a user could notice is the new password cap (Step 4).

#### Decisions (my default in **bold**)

| # | Question | Default | Why |
|---|---|---|---|
| R1 | What sentence does a reader give for the wrong *kind* of value (`"sku": "abc"`, `"price": "free"`, a list as a name)? | **The same sentence as "out of range"**: `SKU must be a whole number from 0 to 2,147,483,647.`, `Price must be from 0.00 to 9,999.99.`; text that isn't text → `Product name must be text.` | One sentence per field, and it already tells the person what *is* allowed. The app never sends the wrong kind (only someone going around the app does), so no extra wording is needed. |
| R2 | Control characters in text (W4 said "refuse them") | **Refuse only the NUL character (`\u0000`)**, on the server AND in the app's `CheckText` (Step 5). Allow everything else, including line breaks and tabs. | Postgres can't store NUL: today a name with `\u0000` crashes with a 500. Other control characters store fine and Blazor shows text safely. Refusing tabs/line breaks would bounce real pastes as Sync Issues. |
| R3 | Where the password cap of 128 goes | **A new Django password validator** (`PasswordMaxLength` in `password_rules.py`, added to `AUTH_PASSWORD_VALIDATORS`). Covers signup, change, set and reset. **Sign-in is left alone.** | One line in settings, and every place that sets a new password already runs the validators. At sign-in a password over 128 is just a wrong password (axes still counts it); refusing it there could lock out an old account whose password is longer. |
| R4 | How views call the readers | **`from . import readers`, then `readers.read_text(...)`** | `api_views.py` already has an old `read_money(value)` and `read_whole_number(value)` (market views, deleted in F5c). Same names, different inputs. The `readers.` in front avoids the clash during F5b, and it shows where each function lives. |

#### The rules each reader follows (so they match `FieldLimits.cs`)

Every reader returns `(value, error)`: `error` is `None` when fine, else the sentence. Never raises.

- **`read_text(value, label, min_length, max_length)`**
  1. `None` counts as `""` (a field left out = empty).
  2. Not a string (number, list, dict, true/false) → `{label} must be text.`
  3. Trim spaces before/after (user rule: they're never saved).
  4. Contains `\u0000` → `{label} contains a character that can't be saved.` (R2)
  5. Too short → `{label} can't be empty.` (min = 1) or `{label} must be at least {min} characters.`
  6. Too long → `{label} must be {max} characters or fewer.`
  7. Return the trimmed text.
  - No `required` flag (the plan above had one): `min_length=0` already means "may be empty", same as the app.
  - Lengths: Python counts an emoji as 1 character, C# as 2. So the app is a little *stricter* than the server, never looser. A
    value the app accepts can't bounce off the server. Postgres counts the same way as Python.
- **`read_whole_number(value, label, minimum, maximum)`**
  1. `true` / `false` → refused (Python treats them as 1 / 0, so they need their own check).
  2. An int → fine. A float with nothing after the point (`12.0`, `1e12`) → turned into an int. A float with decimals (`12.7`) →
     refused (today's `int(12.7)` quietly makes it 12).
  3. A string → `int(...)` tries it (`"12"` is fine). Old app versions sent numbers as strings, so this stays.
  4. Anything else, or outside minimum–maximum → `{label} must be a whole number from {min} to {max}.` (numbers written `1,000,000`)
- **`read_money(value, label, minimum, maximum)`**
  1. `true` / `false` → refused.
  2. `Decimal(str(value))`. Not a number, NaN or Infinity → refused.
  3. Round to cents (`quantize`, halves to the even cent, the same as the app's `Math.Round`). A giant number like `1e400` makes
     the rounding fail: caught and refused, not a 500.
  4. Then check minimum–maximum, the same order as the app (it rounds, then checks).
  5. Every refusal → `{label} must be from {min} to {max}.` (written `0.00` and `9,999.99`)
- **`read_yes_no(value, label)`**: only real `true` / `false`, else `{label} must be true or false.` (A missing field keeps its
  default in the view, as now.)
- **`read_id_list(value, label, max_items, too_many_sentence)`**: must be a list → else `{label} must be a list of ids.`; more than
  `max_items` → `too_many_sentence` (passed in, so the product view can use the app's exact words `A product can have at most 100
  categories.`); every item goes through the whole-number rule, 1 or more.
- **`read_web_link(value)`**: `read_text(value, "Link", 1, 500)` first (`Link can't be empty.` / `Link must be 500 characters or
  fewer.`), then must start with `http://` or `https://` (any capitals) → else `Link must start with http:// or https://.`
- **`body_as_dict(request)`** → `(data, None)`, or `(None, Response 400 "The request body must be a JSON object.")` when the body is
  a JSON list/number/string. A multipart upload (patterns) is also a dict, so it passes. Broken JSON is already a 400 from DRF.

#### Mini-steps

- [x] **Step 1: ✅ 2026-12-01 (mini test: prints `100 9999.99 2147483647 128`) `inventory/limits.py`.** One constant per row of `limits-table.md`, the same names as `FieldLimits.cs` in Python
  style (`PRODUCT_NAME_MIN = 3`, `PRODUCT_NAME_MAX = 255`, …, `PASSWORD_MAX = 128`). Only what the server uses: no search box
  or money-text-box sizes. Top comment: "change a number here, in `FieldLimits.cs` and in `limits-table.md` together".
  *Mini test:* `python manage.py shell -c "from inventory import limits; print(limits.CATEGORY_NAME_MAX)"` → `100`.
- [x] **Step 2: ✅ 2026-12-01 (`check` clean + 9-value smoke test; `limits.py` also got `ID_MIN` / `ID_MAX`, ids are BigAutoField) `inventory/readers.py`.** The 7 functions above + 2 small helpers that write numbers the same way as the app
  (`1,000,000`, `9,999.99`). Nothing imports it yet.
  *Mini test:* `manage.py check` clean.
- [x] **Step 3: ✅ 2026-12-01 (`check` clean; `t_api.py` verdicts same as the last run, only T-RACE-10 FAIL→PASS from earlier work; time checks 5/5) Move the 3 time readers.** `read_device_time`, `read_market_started_at` and `read_sold_at` go from `api_views.py` into
  `readers.py` without being changed (+ their imports and a logger). The 2 places that call them (`market_create`, `sale_create`)
  become `readers.read_market_started_at(...)` / `readers.read_sold_at(...)`. Imports in `api_views.py` that nothing uses any more
  are removed.
  *Mini test:* `manage.py check` clean; `t_api.py` on the audit DB gives the same results as before; the F3d checks (start a market
  with a time from yesterday, a sale with a year-2019 time) give the same times as before.
- [x] **Step 4: ✅ 2026-12-01 (5/5 on the audit server; validator placed FIRST in the list so its sentence leads) Password cap (R3).** `PasswordMaxLength` in `password_rules.py` (refuses more than `limits.PASSWORD_MAX` with
  `Password must be 128 characters or fewer.`) + one line in `AUTH_PASSWORD_VALIDATORS`.
  *Mini test (audit DB):* signup with a 129-character password → 400 with that sentence; 128 characters (meeting the other rules) →
  goes through; sign-in with a 200-character password → the normal "wrong password" reply, not an error.
- [x] **Step 5: ✅ 2026-12-01 (Windows build 0 errors; checker test 77/77 = 71 + 6 new) App: NUL in `FieldLimits.CheckText` (R2).** After trimming: contains `'\0'` → `{label} contains a character that
  can't be saved.` Add the sentence to `limits-table.md` and remove the "Open points for F5a" section (both answered).
  *Mini test:* Windows build 0 errors; the throwaway checker test (scratchpad `limitcheck`) + 2 new cases (`"Bu\0nny"` refused,
  `"Bunny"` OK).
- [x] **Step 6: ✅ 2026-12-01 (206/206, 9 giant inputs in 38 ms; scratchpad `t_f5a6_readers.py`) Mini test of the readers (the one in the plan above, made concrete).** Throwaway script in the scratchpad, run with
  `manage.py shell`. It feeds each reader:
  - every bad value from T-IN-1 (`"abc"`, `"free"`, `"lots"`, `2**40`, `"C" * 300`, `12345` as a name, `["list"]`, `{"a": 1}`,
    `"banana"` as yes/no, `"abc"` as an id list, a 600-character link, `1e12`, `1e9`, `10**9`, `{"x": 1}`);
  - plus the hard cases: `None`, `true`/`false`, `NaN`, `Infinity`, `1e400`, a 5,000-digit string, `12.7`, a 1,000,000-character
    string, `"\u0000"`, `"javascript:alert(1)"`;
  - plus each limit and limit + 1 for every field in `limits.py`.
  Expected: every bad value → `(None, sentence)` with the sentence exactly as in `limits-table.md`; good values come back cleaned
  (`" Bunny "` → `"Bunny"`, `"12"` → `12`, `12.0` → `12`, `12.5` → `Decimal("12.50")`, `"HTTPS://x"` accepted); nothing raises; the
  1,000,000-character cases take well under a second.
- [x] **Step 7: ✅ 2026-12-01 Notes.** `project-status.md`, `decisions-log.md` (R1–R4), `limits-table.md` (server file names now real).

**Files touched:** new `inventory/limits.py`, new `inventory/readers.py`; `inventory/api_views.py` (3 functions out, 2 calls,
imports); `inventory/password_rules.py`; `settings.py` (1 line); app `Services/offline/FieldLimits.cs` (1 check). No migration.

### Task F5b: Product, category, subcategory and pattern views use the readers

**Files:** Modify `inventory/api_views.py`: `change_stock` (unknown action → 400), `edit_category`, `edit_subcategory`, `create_product`, `create_category`, `create_subcategory`, `update_product`, `add_pattern`, `add_pattern_files` (names/links through the readers).

- [x] **Step 1:** ✅ done through "F5b REVISED" below. Each view: `body_as_dict` first, then one reader per field, first error → 400, then the existing logic.
- [x] **Step 2: Mini test.** ✅ done (see "F5b REVISED" Step 5). `t_api.py` → T-IN-1 product/category rows: 0 × 500. T-SYNC-1: 101-char category → 400 with "Category name must be 100 characters or fewer." T-IN-6: `javascript:` link → 400. Happy paths (create/update/delete product in the app) unchanged.

### F5b REVISED (2026-12-01, after reading the 9 views) — approved 2026-12-01 (user changed P1: NO title-casing, see below) — ✅ DONE 2026-12-01 (user's app test: "it all works")

**What F5b does.** Each of the 9 views reads its request body through `readers` (F5a) before touching the database. Bad input
becomes a **400 with the sentence from `limits-table.md`** instead of a 500. The good-input behaviour (duplicate checks, title-casing,
SKU "next available" message, categories only if they belong to the user) stays exactly as it is. `api_views.py` changes, plus (P1) the app
stops copying the server's title-casing (`NameRules.cs` + 2 services), plus one row in `limits-table.md`. No migration.

**How the app sees it.** The app sends only valid values (F5e), so a normal user can't hit any new refusal. The 5 old sentences
that change wording are shown in the table below; the app never matches on them (checked: it only shows the server's `error` text).

#### Findings from reading the views (so the plan isn't a guess)

1. **`.title()` can make a name LONGER** (checked in Python: `"ß".title()` = `"Ss"`; 100 × `ß` becomes 101 characters, which
   overflows the 100-character column → 500). **The user decided (2026-12-01) to remove title-casing altogether** (P1): names are
   stored exactly as typed, apart from trimming. That also removes this bug. The app copies the server's title-casing
   (`NameRules.ToServerTitleCase`, used by the category + subcategory services so the phone shows the name the server will save), so
   it must stop too, or phone and server would disagree.
2. **`@idempotent` never reads the body** (grep of `idempotency.py`), so a JSON list body reaches `body_as_dict` fine.
3. **A multipart body (pattern upload) is a `QueryDict`, which IS a dict**, so `body_as_dict` lets it through.
4. **The app uses `patterns/add/` (`add_pattern`)**, not the batch `patterns/` (`add_pattern_files`); the batch view stays for the
   API and gets lighter checks (P4).
5. `update_product` is a **partial update** (a field that's not in the body is left alone), so each reader only runs `if "x" in data`.

#### Decisions (my default in **bold**)

| # | Question | Default |
|---|---|---|
| P1 | Category / subcategory names and `.title()` | **USER'S DECISION: no title-casing, names are stored exactly as typed (trimmed).** Someone may want `iPhone cases` or an acronym with a lowercase first letter. Server: the 4 `.title()` calls go. App: `NameRules.ToServerTitleCase` is deleted and its 4 call sites use the trimmed name. Names already stored keep their capitals; the duplicate check still ignores capitals (`iexact`). CSV import's `.title()` (D9, separate rework) and the market stats' colour names are left alone. |
| P2 | `update_product` today **ignores** an empty or missing `name` (`if name:`) | **A `name` that IS in the body must be valid (3–255), an empty one is refused.** A name that's not in the body is still left alone. The app always sends a real name. |
| P3 | `sub_category` | **`null` = no subcategory (as now). Any other value must be an id ≥ 1.** Today `0` also meant "none"; the app only ever sends `null` or a real id (`int?`). |
| P4 | `add_pattern_files` (batch form upload) | **Check every name (1–255) and every link (`read_web_link`) before anything is saved, one bad row = nothing saved** (same idea as the K1 file checks). Rows with an empty name or empty link are still silently skipped, as now. No limit on the number of rows (the 1 GB quota and the K1 per-file limits already bound files; link rows are tiny). |
| P5 | `add_pattern` with an unknown `type` (today anything that isn't `"link"` means file) | **`type` must be `"link"` or `"file"` (missing = `"file"`, as now), else 400.** |
| P6 | `change_stock` unknown action (B-8: answers 200 and does nothing) | **400 `Action must be "add" or "minus".`** (the app only sends those two). New sentence goes into `limits-table.md`. |

#### The field rules per view (limits come from `limits.py`)

| View | Field | Reader and limits | Sentence (label) |
|---|---|---|---|
| all 9 | whole body | `body_as_dict` | `The request body must be a JSON object.` |
| `create_product` | `name` | `read_text` 3–255 | `Product name …` |
| | `sku` | `read_whole_number` 0–2,147,483,647 | `SKU …` |
| | `price` | `read_money` 0–9,999.99 | `Price …` |
| | `stock_quantity` | `read_whole_number` 0–1,000,000 | `Stock …` |
| | `description`, `patternDescription` | `read_text` 0–5,000 | `Description …`, `Pattern notes …` |
| | `discontinued` | `read_yes_no`, default `False` when missing | `Discontinued …` |
| | `categories` | `read_id_list` ≤ 100 (then only the user's) | `Categories …`, `A product can have at most 100 categories.` |
| | `sub_category` | `read_whole_number` as an id (P3) | `Subcategory …` |
| `update_product` | the same fields, each only `if "x" in data` (P2: `name` present = must be valid) | | |
| `create_category`, `edit_category` | `name` | `read_text` 3–100, saved as typed (P1) | `Category name …` |
| `create_subcategory`, `edit_subcategory` | `name` | same | `Subcategory name …` |
| `add_pattern` | `name` | `read_text` 1–255 | `Pattern name …` |
| | `type` | `"link"` / `"file"` (P5) | `Type must be "link" or "file".` |
| | `url` (link) | `read_web_link` | `Link …` |
| `add_pattern_files` | each name / each link | as above (P4) | `Pattern name …`, `Link …` |
| `change_stock` | `action` | `"add"` / `"minus"` (P6) | `Action must be "add" or "minus".` |

**Wording changes** (all good-path text stays): `Name must be at least 3 characters.` (edit category / subcategory) →
`Category name …` / `Subcategory name …`; `Product name must be under 255 characters.` → `… must be 255 characters or fewer.`;
`Price cannot exceed $9,999.99.` / `Price must be 0 or greater.` → `Price must be from 0.00 to 9,999.99.`; `Name is required` →
`Pattern name can't be empty.`; `URL is required` → `Link can't be empty.`.

#### Mini-steps (each one has its own mini test, same pattern as F5a)

- [x] **Step 1: ✅ 2026-12-01 (server 69/69 on the audit DB, `check` clean, Windows build 0 errors; scratchpad `t_f5b1_small_views.py`) The small views + no title-casing.** Server: `change_stock` (P6), `create_category`, `edit_category`,
  `create_subcategory`, `edit_subcategory` (readers, and the 4 `.title()` calls removed, P1) + the `limits-table.md` row for the
  stock action. App: delete `NameRules.ToServerTitleCase`, the 4 call sites (`CategoryService` ×2, `SubCategoryService` ×2) use the
  trimmed name, fix the comments that mention it.
  *Mini test (audit server restarted):* a scratchpad script: 101-char name → 400 with the exact sentence on all 4; 100 × `ß` → saved
  as typed (no 500); `"  iPhone cases  "` creates `iPhone cases` and `"mini hats"` stays `mini hats`; duplicate (also with other
  capitals) still "already exists"; `12345` / `{"x":1}` / `[]` body → 400; stock action `"explode"` → 400, `"add"` / `"minus"`
  unchanged (stock +1 / −1). App: Windows build 0 errors; throwaway check that the phone's name = what the server saved.
- [x] **Step 2: ✅ 2026-12-01 (76/76 on the audit DB, `check` clean; scratchpad `t_f5b2_create_product.py`) `create_product`.** All fields from the table, keeping the SKU-taken message.
  *Mini test:* the 10 T-IN-1 `products/create/` rows + a list body → 400 each; a good product still creates and replies the same JSON.
- [x] **Step 3: ✅ 2026-12-01 (73/73 on the audit DB, `check` clean; scratchpad `t_f5b3_update_product.py`) `update_product`.** Same readers, partial-update rules (P2, P3).
  *Mini test:* the 4 T-IN-1 `update` rows → 400; a change of only the name leaves price / stock alone; changing only stock works;
  SKU changed to a taken one → the same message; categories `[]` clears them; `sub_category: null` clears it.
- [x] **Step 4: ✅ 2026-12-01 (51/51 on the audit DB, `check` clean; scratchpad `t_f5b4_patterns.py`) `add_pattern` + `add_pattern_files`** (P4, P5).
  *Mini test:* the 2 T-IN-1 pattern rows + T-IN-6 (`javascript:` link → 400); a good link and a good file still save; a batch with
  one bad link saves nothing.
- [x] **Step 5: Whole-suite mini test + notes.** *(2026-12-01: ✅ the user's app click-through passed ("it all works"). Automated part: `t_api.py` on the audit server: T-IN-1 now has only the
  **4** market rows still crashing (I had guessed 3: expense 1e12, two `sales/create/` rows, market name as an object; all F5c), T-IN-6
  PASS, T-RACE-5 / 5b / 8 / 9 / 10 and every T-AZ / T-FILE PASS as before. Still FAIL as known: T-IN-3 (F5d), T-RACE-7 (F10a),
  T-RL-2. **T-RACE-6 failed once: a flaky race that was already there, not caused by F5b** (measured: old code 17 / 100 rounds,
  new code 12 / 100; see decisions-log; F10a must fix it). **Still to do: the user's click-through in the app** (add a product, edit it,
  rename a category, add a link pattern, change stock with the +/− buttons).* Notes: `project-status.md`, `decisions-log.md`, `limits-table.md`.

**Files touched:** `inventory/api_views.py`; app `Services/offline/NameRules.cs`, `Services/Categories/CategoryService.cs`,
`Services/SubCategories/SubCategoryService.cs` (P1 only); `limits-table.md` notes.

### Task F5c: Market views use the shared readers

**Files:** Modify `inventory/api_views.py`: `market_create`, `market_update`, `market_expense_create`, `sale_create`, `sale_update` (replace the old `read_money`/`read_whole_number`, add the D3 maximums: amount, discount/tip, quantity 1–10,000, ≤ 200 lines, total must fit 999,999.99); delete the old two helpers.

- [ ] **Step 1:** Swap in the readers.
- [ ] **Step 2: Mini test.** T-IN-1 market rows (expense 1e12, tip 1e9, quantity 10⁹, dict market name) → 400, 0 × 500. Market flow in the app unchanged.

### F5c REVISED (2026-12-01, after reading the 5 market views + the app's money checks) — approved 2026-12-01 (all defaults S1–S5) — ✅ DONE 2026-12-01 (user's app test: "the click-through worked")

**What F5c does.** The 5 market views read their bodies through `readers` (F5a) before touching the database, the same way F5b did for
products. Bad input becomes a **400 with the sentence from `limits-table.md`** instead of a 500. At the end the two old helpers
`read_money(value)` and `read_whole_number(value)` are **deleted** from `api_views.py`. Only `api_views.py` changes (+ notes). No app
change, no migration.

**What the 4 remaining T-IN-1 crashes are** (read from the code, so the fix is aimed, not guessed):
1. `market-expenses/create/` amount `1e12`: no maximum, the column holds 999,999.99.
2. `sales/create/` tip `1e9`: no maximum, the total column overflows.
3. `sales/create/` quantity `10**9`: no maximum, `line_total` overflows.
4. `markets/<id>/update/` name `{"x": 1}`: `.strip()` on a dict.
(The 5th row, `items: "notalist"`, already answers 400.) No GET view reads query parameters, so nothing else is exposed.

#### Findings from reading the views

1. **`market_id` / `product_id` are read with the old `read_whole_number`, which turns a bad value into `None`.**
   `get_object_or_404(Market, id=None)` then answers 404 ("not found"), and `id=2**70` goes to the database and crashes. A 404 on a
   sale or expense means to the app "this market is gone on the server" (M9: Failed + `IsGoneOnServer`, blocks the rest). A value
   that isn't an id at all should not look like that.
2. **A sale's money can overflow in 3 places:** subtotal (sum of price × quantity: up to 9,999.99 × 10,000 × 200 ≈ 2 × 10^10, the
   column holds 999,999.99), discount and tip (no maximum), and the total (`subtotal − discount + tip` can pass 999,999.99 even when
   each part fits). The app already refuses all of these (F5e `CheckSaleMoney`); the server must too.
3. **The item list has no size limit:** one request could carry a million items. Duplicates of one product are merged, so the number
   of *lines* after merging is small, but the loop before merging is not.
4. `PAYMENT_METHODS` and `CUSTOMER_TYPES` are tuples, so `data.get(...) not in PAYMENT_METHODS` is safe for any value (list, dict,
   number): no change needed there.
5. `market_update` and `sale_update` are partial updates, so each reader only runs `if "x" in data`, and (as in F5b Step 3) every
   field is read before anything is saved.

#### Decisions (my default in **bold**)

| # | Question | Default |
|---|---|---|
| S1 | How many items may one `sales/create/` list hold? | **At most 200 entries** (`limits.SALE_LINES_MAX`), else 400 `A sale can have at most 200 different products.` The app sends one entry per product, so a real sale never gets near it. A quantity-merge of repeated products still happens, and the merged quantity per product must stay ≤ 10,000. |
| S2 | A `market_id` / `product_id` that is not an id (text, `null`, a list, a huge number, 0 or negative) | **400** with `Market id must be a whole number from 1 to 9,223,372,036,854,775,807.` (same for `Product id`). A valid-looking id that doesn't exist or isn't yours stays **404** for a market and `Product N doesn't exist.` (400) for a product, exactly as now. So the app's "gone on the server" logic only ever sees real "gone" cases. |
| S3 | Sentences | **The table below**: the app's words wherever the app has a matching check, the existing server sentence everywhere else. |
| S4 | Order of the money checks on the server | **Discount more than the subtotal first** (existing sentence `Discount can't be more than the subtotal.`), then total must fit. The app checks the total range first, so in that one corner the app says "Total must be from 0.00 to 999,999.99." where the server says the discount sentence. The app never sends it, so only API users see either. |
| S5 | `Item <key> isn't part of this sale.` in `sale_update` echoes the key the caller sent | **Shown only up to 30 characters** (a 1,000,000-character key shouldn't be echoed back). |

#### The field rules per view (limits from `limits.py`)

| View | Field | Reader and limits | Sentence (label) |
|---|---|---|---|
| all 5 | whole body | `body_as_dict` | `The request body must be a JSON object.` |
| `market_create` | `name` | `read_text` 1–255 | `Market name can't be empty.` / `… must be 255 characters or fewer.` |
| | `notes` | `read_text` 0–5,000 (left out = empty) | `Notes must be 5000 characters or fewer.` |
| | `started_at` | `readers.read_market_started_at` (unchanged, never refused) | |
| `market_update` | `name` (only if sent) | `read_text` 1–255 | `Market name …` |
| | `notes` (only if sent) | `read_text` 0–5,000 | `Notes …` |
| `market_expense_create` | `market_id` | `read_whole_number` as an id (S2), then 404 if not yours | `Market id …` |
| | `description` | `read_text` 1–255 | `Description can't be empty.` / `… 255 characters or fewer.` |
| | `amount` | `read_money` 0–999,999.99 | `Amount must be from 0.00 to 999,999.99.` |
| `sale_create` | `market_id` | as above, then must be running (unchanged sentence) | `Market id …` |
| | `payment_method`, `customer_type` | unchanged | |
| | `discount_amount`, `tip_amount` | `read_money` 0–99,999.99 (left out = 0; `null` refused) | `Discount …`, `Tip …` |
| | `items` | list, 1–200 entries (S1), each an object | `A sale needs at least one item.`, `A sale can have at most 200 different products.` |
| | item `product_id` | `read_whole_number` as an id (S2) | `Product id …` |
| | item `quantity` | `read_whole_number` 1–10,000; the merged total per product too | `Quantity must be a whole number from 1 to 10,000.` / `Quantity of '<name>' must be a whole number from 1 to 10,000.` |
| | money that must fit | subtotal ≤ 999,999.99, discount ≤ subtotal (S4), total ≤ 999,999.99 | `Subtotal must be from 0.00 to 999,999.99.`, `Discount can't be more than the subtotal.`, `Total must be from 0.00 to 999,999.99.` |
| | `sold_at` | `readers.read_sold_at` (unchanged, never refused) | |
| `sale_update` | `payment_method`, `customer_type` | unchanged | |
| | `discount_amount`, `tip_amount` (only if sent) | `read_money` 0–99,999.99 | `Discount …`, `Tip …` |
| | `quantities` | an object (unchanged sentence); each key a whole number that is one of this sale's lines (S5); each value `read_whole_number` 1–10,000 | `Item <key> isn't part of this sale.`, `Quantity must be a whole number from 1 to 10,000.` |
| | money that must fit | same three checks as `sale_create`, on the NEW subtotal | |

**Wording changes** (the app never matches on the text; checked in F5b): `Market name is required.` → `Market name can't be empty.`;
`Market name must be under 255 characters.` → `… must be 255 characters or fewer.`; `Description is required.` → `Description can't be empty.`;
`Amount must be a number, 0 or more.` → `Amount must be from 0.00 to 999,999.99.`; `Discount / Tip must be a number, 0 or more.` →
`Discount / Tip must be from 0.00 to 99,999.99.`; `Each item needs a product_id.` → `Product id must be a whole number from 1 to …`;
`Each item's quantity must be 1 or more.` and `Each quantity must be 1 or more. To remove a line, delete the item.` → `Quantity must be a
whole number from 1 to 10,000.` (the "delete the item" hint goes: the app has its own wording).

#### Mini-steps (each with its own mini test, same pattern as F5a / F5b)

- [x] **Step 1: ✅ 2026-12-01 (79/79 on the audit DB, `check` clean; scratchpad `t_f5c1_markets.py`) `market_create`, `market_update`, `market_expense_create`.**
  *Mini test:* scratchpad script: name / notes at the limit and limit + 1, name `{"x": 1}` (T-IN-1) → 400, empty and missing name,
  trimming, a running market still blocks a second start, `started_at` handling unchanged; expense amount `1e12` (T-IN-1), 999,999.99
  OK, 1,000,000 refused, `"abc"`, `null`, negative, description 255 / 256; `market_id` `"abc"`, `null`, `2**70`, `0`, `-1` → 400 (S2),
  a real id that isn't mine → 404; list / text / number bodies → 400; update: only name / only notes / `{}` change what they should,
  one bad field changes nothing.
- [x] **Step 2: ✅ 2026-12-01 (89/89 on the audit DB, `check` clean; scratchpad `t_f5c2_sale_create.py`) `sale_create`.**
  *Mini test:* tip `1e9` and quantity `10**9` (T-IN-1) → 400; 201 items → 400, 200 OK; quantity 10,000 OK / 10,001 refused; the same
  product twice summing past 10,000 → `Quantity of '<name>' …`; a subtotal over 999,999.99 → `Subtotal …`; a total over it → `Total …`;
  discount more than the subtotal → the old sentence; discount / tip at 99,999.99 OK and +0.01 refused; `market_id` / `product_id`
  malformed → 400, real-but-foreign → 404 / `Product N doesn't exist.`; wrong kinds for payment, customer, items, an item that isn't an
  object; a normal sale still creates with the same reply (totals, stock taken off, `stock_clamped_product_ids`); refused requests
  change no stock.
- [x] **Step 3: ✅ 2026-12-01 (63/63 on the audit DB, `check` clean; scratchpad `t_f5c3_sale_update.py`) `sale_update`.**
  *Mini test:* partial updates (only discount / only quantities / `{}`); quantity 0, 10,001, `"abc"`, `true`; a key that isn't a line
  (also a 1,000,000-character key, echo cut at 30); `quantities` as a list; money over the limits on the new subtotal; one bad field =
  nothing changed (stock too); stock still follows a quantity change (more sold → less stock, fewer → stock back).
- [x] **Step 4: ✅ 2026-12-01 (helpers deleted, `t_api.py` T-IN-1 PASS 0 × 500; the user's app click-through worked).** Delete the two old helpers + whole-suite test + notes. `grep` proves no caller of `read_money(` /
  `read_whole_number(` without `readers.` is left, then both functions go. Run `t_api.py` on the audit server: **T-IN-1 must be PASS
  (0 × 500)**, every earlier PASS unchanged, known FAILs only T-IN-3 (F5d), T-RACE-6 flaky + T-RACE-7 (F10a), T-RL-2. Then **your**
  app click-through: start a market, record a sale, edit that sale (quantity, discount, tip), add an expense, change market notes,
  end the market. Notes: `project-status.md`, `decisions-log.md`, `limits-table.md`, the market flow docs if a sentence they quote changed.

**Files touched:** `inventory/api_views.py` only (+ notes).

**FINDING RESOLVED 2026-12-01 (found in F5c Step 2, fixed with the user's OK): `total_value` overflow.**
`ProductDetailSerializer.total_value` was `DecimalField(max_digits=10)`: at most 99,999,999.99. The limits table allows price
9,999.99 × stock 1,000,000 (≈ 9.99 billion). Probe: price × stock of 100,009,899.99 answered **500 on create AFTER the product was
saved**, and then **`GET products/` answered 500 for that whole account**. Own account only, possible before F5 (stock had no
maximum). **Fix:** `max_digits=20` on `ProductDetailSerializer.total_value` (the one that crashed) and, for consistency, on
`SubCategorySerializer.total_value`. **Correction to my first note:** a subcategory's total was never part of the crash, because
`GET subcategories/` lists only id + name and `change_stock` sends its own float; the subcategory serializer is only used by
`create_subcategory` (always 0). **Proof:** audit server `t_total_value_fix.py` 11/11 (create, detail, list, +/− stock reply with
exact values, a subcategory worth 29,999,970,000 in `change_stock`, 3 huge products in one list); the app's real
`ProductDetailResponse` parses `total_value` 9,999,990,000 and a 19-digit decimal (throwaway console, 5/5).

### F5x (2026-12-01, found in F5c Step 4) — unique-value races answer 500 instead of 400 — APPROVED by the user 2026-12-01 — ✅ DONE 2026-12-01

**What happens.** Two requests that want the same unique value at the same instant (same SKU, same category / subcategory name) both pass
the "is it free?" check, both try to save, and the database's own uniqueness rule refuses the second one. The view doesn't catch that
refusal, so the person gets a **500**. `t_api.py` T-RACE-10 (4 parallel creates, same SKU) shows it: `[500, 201, 400, 400]`. Probe on the
audit server (6 parallel requests, 25 rounds, no idempotency key): `create_product` 1 round with a 500, `create_subcategory` 2,
`update_product` (same new SKU) 1, `create_category` 0, `edit_category` 0 (`edit_subcategory` not measured: my probe hit the per-user
rate limit). **Not caused by F5b / F5c**: it was a known FAIL at F0 and my F3a note says "the 500 → 400 belongs to F5"; I didn't put it
into the F5b plan, and the 3 PASSes in my earlier runs were timing luck.

**The trap in the obvious fix.** If every view just catches the refusal and answers 400, a *same-key retry* that races the winner
gets a 400 where it now gets the winner's saved 201 replayed (that replay IS how `idempotency.py` handles an `IntegrityError` today).
So T-RACE-6 would get worse. The two fixes must go together.

**Proposed fix (small, `api_views.py` + `idempotency.py`):**
1. `idempotency.py`: after the view answers with a non-2xx, look the key up AGAIN; if the winner has stored it by now, replay that
   answer. (Same transaction commits the category AND the key, so a loser that saw the "already exists" can always find the key.)
   This also closes the T-RACE-6 flake found in F5b Step 5 (measured 12–17 % of rounds), so F10a no longer needs to fix that part.
2. Wrap the save in `try: with transaction.atomic(): ... except IntegrityError:` (the pattern `market_create` already uses) in
   `create_product`, `update_product` (SKU), `create_category`, `create_subcategory`, `edit_category`, `edit_subcategory`, answering
   the SAME sentence as the existing check (`SKU N is already taken. Next available: M`, `"X" already exists as a category.` ...).
- **Tests:** T-RACE-10 over 100 rounds → 0 × 500; T-RACE-6 over 100 rounds → 0 non-2xx (was 12–17 / 100); the 6-view probe → 0 × 500
  (pace it under the rate limit); every F5b / F5c scratch test still passes; `t_api.py` whole suite.
- **Files:** `inventory/api_views.py`, `inventory/idempotency.py`. No migration, no app change.

**RESULT (2026-12-01).** Probe `t_f5x_probe.py` (6 parallel requests per round, a fresh user per section), same rounds before / after:
create_product same sku 6 → 0 of 100 rounds with a 500; create_category 2 → 0; create_subcategory 3 → 0; update_product same new sku
2 → 0 of 50; edit_category 4 → 0; edit_subcategory 1 → 0; same-key replay (the T-RACE-6 flake) categories 22 → 0, subcategories
19 → 0, products 29 → 0 of 100. **Total bad rounds 88 → 0.** `t_f5x_sentences.py` 18/18: in 40 rounds per view exactly one winner,
every loser a 400 with the right sentence, same-key retries all get the identical 201 and one row exists, a real 400 under a key
is never stored (the same key works once the request is fixed). Regression: all earlier scratch tests unchanged (69, 76, 73, 51,
79, 89, 63, 11); whole `t_api.py`: **T-RACE-10 PASS**, T-RACE-6 PASS, T-IN-1 PASS, only T-IN-3 / T-RACE-7 / T-RL-2 still FAIL.
Code: `sku_taken_response()` helper (one place for the SKU sentence), `try: with transaction.atomic(): ... except IntegrityError:`
in 6 views (re-checks that the value really exists, else re-raises: a different database refusal is never hidden),
`idempotency.py` replays the stored answer when a non-2xx answer lost a race.

### Task F5d: One JSON error format

**Files:**
- Modify: `inventory/api_views.py` `api_exception_handler` (every DRF error → `{"error", "code"}`, keeping existing extra keys)
- Create: `inventory/error_views.py` (`api_aware_bad_request(request, exception)`, `api_aware_server_error(request)`: JSON for `/api/` paths, Django's normal page otherwise; the 500 reply carries a short `error_id` that is also written to the log with the traceback)
- Modify: `inventory-management-webapp/urls.py` (`handler400`, `handler500`)

- [ ] **Step 1:** Exception handler mapping (401 `not_authenticated`, 403 `forbidden`, 404 `not_found`, 405 `method_not_allowed`, 415 `unsupported_media_type`, 429 `throttled` + existing `resend_in`).
- [ ] **Step 2:** `error_views.py` + the two handlers.
- [ ] **Step 3: Mini test.** 3 MB body → JSON 400; forced 500 (temporary bad view on the audit server only) → JSON with `error_id`, the same id in the log.
- [ ] **Step 4:** App: no change expected (services already read `error`). 
- [ ] **Step 5: Mini test (Review Focus 3).** On the app: wrong password, wrong code (attempts left shown), resend countdown, terms bump → Accept Terms page, delete account on device A → device B wipes. All messages exactly as before.

### Task F5e: Full form validation in the app: every field, every form (EXPANDED 2026-12-01, user asked)

> **Order (user, 2026-12-01): F5e is done straight after F4, before F5a.** So Step 1 writes `audit/limits-table.md`.

**Why it grew.** The user pasted a 6.7-million-character category name in the F4 test. The form took it, the cache and the outbox
saved it (42 MB database), product 1320 listed it, and the app hung at ~4 GB of memory: unusable until Claude cleaned the cache by
hand. The old F5e only covered category names and Add/Edit Product. **Goal (user's words): nothing over a limit can ever be typed or
saved through the app UI; the only way to send bad data to the server is to go around the app.** The server's readers (F5a–F5c)
stay as the guard for that case.

**Three layers, same numbers everywhere** (copying the `UploadRules` idea: one C# file mirrors the server's table):
1. **The box itself:** every text box / text area gets `maxlength`, every number box gets `min` / `max`. You can't type or paste
   past the limit (the browser cuts a paste off at `maxlength`). This is what stops the 6.7-million-character paste.
2. **The Save button:** every form checks every field before saving and shows the usual red message (first problem only, like now).
3. **The service, before the cache or outbox:** every service write method checks again with the same rules and returns the usual
   `(false, null, "message")`. This is the real guarantee: even a field a page forgot, or a future page, can't put an over-long value
   into the cache or the queue. (The F4 incident got past the page AND the service.)

**Files:**
- Create: `Services/offline/FieldLimits.cs`: one `const` per field (numbers below) + small checkers returning `string?` (null = OK):
  `CheckText(value, label, min, max)`, `CheckWholeNumber(...)`, `CheckMoney(...)`, `CheckWebLink(value)`. Plain `if`s, same
  sentences as the server's readers (e.g. "Category name must be 100 characters or fewer.").
- Modify: `NameRules.cs` (uses `FieldLimits` for min and max).
- Modify services (layer 3): `CategoryService`, `SubCategoryService` (create, rename), `ProductService` (create, update, add pattern),
  `MarketService` (start, notes, add expense), `SaleService` (create, update: discount, tip, quantities, number of lines).
- Modify pages (layers 1 + 2): every field in the table.
- If F5a isn't done yet, Step 1 also writes `audit/limits-table.md` (F5a then reads its numbers from there).

**Every field in the app** (numbers = D3 / W4 table; new ones marked *new*):

| Page | Field | Limit |
|---|---|---|
| AddProduct / EditProduct | product name | 3–255 |
| | SKU | whole number 0–2,147,483,647 |
| | price | money 0–9,999.99 |
| | stock | whole number 0–1,000,000 |
| | description, pattern notes | 0–5,000 |
| | pattern link name | 1–255; link: http/https only, ≤ 500 |
| | new category / new subcategory, inline rename boxes | 3–100 |
| MarketStart | market name | 1–255 |
| | notes | 0–5,000 |
| MarketDetail | notes | 0–5,000 |
| | expense description | 1–255; amount money 0–999,999.99 |
| SaleNew / SaleEdit | discount, tip | money 0–99,999.99 (total must fit 999,999.99) |
| | quantity (SaleEdit) | 1–10,000; at most 200 lines per sale |
| Search boxes (Home, SaleNew, MarketDetail ×2) | search text | *new*: ≤ 100 (never saved, but a giant paste would freeze the list filter) |
| Login / Signup / LinkGoogle | username | *new*: ≤ 30 (D5; full username rules come in F8a) |
| | email | *new*: ≤ 254 (the email standard's maximum) |
| | password, confirm | *new*: ≤ 128 (server gets the same cap in F5a, so the app and server agree) |
| VerifyCode / ForgotPassword / AccountSettings | code | *new*: exactly 6 digits, `inputmode="numeric"`, `maxlength="6"` |
| AccountSettings | current / new password, delete password | *new*: ≤ 128 |
| | "type DELETE" box | *new*: `maxlength="6"` |

Also from the old F5e: `EditProduct.razor` shows a stored link that isn't http(s) as plain text, not a clickable `<a href>`.

- [x] **Step 1:** ✅ 2026-12-01 `FieldLimits.cs` (+ `limits-table.md` if F5a isn't done) and `NameRules` uses it. (Build 0 errors.)
- [x] **Step 2:** ✅ 2026-12-01 (build 0 errors; throwaway check 55/55) Services check before the cache / outbox (layer 3). Mini test: build; a short throwaway check calls each checker
  with limit, limit + 1 and a 1,000,000-character string → correct message, nothing thrown.
- [x] **Step 3:** ✅ 2026-12-01 (build 0 errors; checker test 57/57; + every text trimmed, user asked) Product pages (AddProduct, EditProduct, incl. category / subcategory boxes + the link display fix): layers 1 + 2.
- [x] **Step 4:** ✅ 2026-12-01 (build 0 errors) Market pages (MarketStart, MarketDetail, SaleNew, SaleEdit) + search boxes.
- [x] **Step 5:** ✅ 2026-12-01 (build 0 errors; checker test 71/71) Auth pages (Login, Signup, LinkGoogle, VerifyCode, ForgotPassword, AccountSettings).
- [x] **Step 6: ✅ 2026-12-01 (user: "it all seems to work") Mini test (user, app).** Paste a 10,000-character text into every box in the table → each stops at its limit.
  Type one character over (e.g. in the inline rename) → Save shows the message, nothing is queued (outbox count unchanged). Normal
  saves on every page still work. The F4 R5 test a) can no longer be set up through the UI (the 101st character can't be typed).

---

### F5d REVISED (2026-12-01, after reading the server's error paths AND everything the app reads from a reply) — approved 2026-12-01 (all defaults E1–E6)

**What F5d does.** Every error reply from `/api/` has the same shape: `{"error": "<a sentence a person can read>", "code": "<a short word>"}`,
plus every extra key it already has today (`status`, `resend_in`, `attempts_left`, `challenge_token`, `email_hint`, `link_ticket`...).
Today there are four shapes: our own `{"error"}`, DRF's `{"detail"}`, Django's **HTML** pages (a 3 MB body, an unknown `/api/` URL,
any crash), and the 429 rate-limit reply. Only the server changes (+ the audit tooling). No app change, no migration.

#### What the audit server answers TODAY (probed, status / type / start of the body)
| Case | Today |
|---|---|
| no token / garbage token / wrong scheme | 401 JSON `{"detail": "Authentication credentials were not provided." / "Invalid token."}` |
| a missing / someone else's object | 404 JSON `{"detail": "No Product matches the given query."}` |
| wrong method | 405 JSON `{"detail": "Method \"DELETE\" not allowed."}` |
| wrong content type | 415 JSON `{"detail": "Unsupported media type ..."}` |
| broken JSON | 400 JSON `{"detail": "JSON parse error - ..."}` |
| **3 MB body** | **400 HTML** (Django's "Bad Request" page) |
| **unknown URL under `/api/`** | **404 HTML** |
| a crash | **500 HTML** (and nothing ties it to a log line) |
| rate limit | 429 JSON `{"error", "resend_in"}` (already ours) |
| our own views | 400 JSON `{"error": "..."}` (already ours; no `code`) |
| terms not accepted / account deleted | 403 `{"status": "terms_required", "error"}` / 401 `{"status": "account_deleted", ...}` (already ours; the app does a text match on these two words) |
| axes lockout | 429 `{"status": "locked_out", "error"}` |

#### What the app reads (so nothing breaks: Review Focus 3)
- **It never reads `detail`.** Today a DRF error shows the app's own fallback ("Something went wrong (HTTP 401)"); after F5d the
  44 spots written `info?.Error ?? "Something went wrong..."` simply show our sentence instead. Better, never worse.
- It reads `error`, `status`, `email_hint`, `challenge_token`, `resend_in`, `attempts_left`, `link_ticket` through `AuthStatusResponse`
  (`ReadJsonAsync`, which swallows a body it can't parse). **That class has no `Code` property, so a new `code` key is ignored**
  (System.Text.Json ignores unknown keys; step 4 proves it with the real class).
- It does a plain text search for `"account_deleted"` and `"terms_required"` in the body (`AuthHeaderHandler`), and `Status ==
  "terms_required"` in `SyncEngine`. Those keys stay exactly as they are; the new `code` just repeats the word.
- It reacts to 401 / 403 / 404 / 429 / 5xx **by status number**, never by the body: all status numbers stay as they are.
- The one `"code"` in `AuthService.cs` is the Google sign-in answer in the app's own redirect, not a server reply.

#### Decisions (my default in **bold**)
| # | Question | Default |
|---|---|---|
| E1 | How does every reply get a `code`, including our ~hundreds of hand-written `Response({"error": ...})`? | **One small JSON renderer** (`inventory/renderers.py`, ~20 lines, set first in `DEFAULT_RENDERER_CLASSES`): for any reply with status 400 or more whose body is an object with an `error` and no `code`, it adds one. `code` = the reply's own `status` word if it has one (`not_activated`, `terms_required`, `account_deleted`, `locked_out`...), else a default for the HTTP status (400 `bad_request`, 401 `not_authenticated`, 403 `forbidden`, 404 `not_found`, 405 `method_not_allowed`, 409 `conflict`, 415 `unsupported_media_type`, 429 `throttled`). The alternative (editing every `Response(...)` in a 3,500-line file) is far more change for the same result. Success replies (2xx) are never touched. |
| E2 | DRF's `{"detail": ...}` | **Turned into `{"error": <sentence>, "code": <DRF's own code>}`** in `api_exception_handler`. Sentences: 401 `Please sign in again.`, 403 `You don't have permission to do that.`, 404 `Not found.`, 405 `That kind of request isn't allowed here.`, 415 `The request must be sent as JSON.`, bad JSON `The request body isn't valid JSON.`; anything else keeps DRF's own text. The 429 reply keeps its sentence and `resend_in`, gains `code: "throttled"`. |
| E3 | Django-level errors (the HTML ones) | **Under `/api/` they answer JSON; everywhere else Django's normal pages stay.** New `inventory/error_views.py` + `handler400`, `handler404`, `handler500` in `urls.py`: a too-big body → 400 `That request is too big.` (`request_too_big`), anything else → 400 `That request couldn't be understood.` (`bad_request`), unknown URL → 404 `Not found.`, a crash → 500 `Something went wrong on our side. Please try again.` Admin, the legal pages and the old web pages are not touched. Known side effect: the two browser pages under `/api/` (the activation link, the Google callback) would show a JSON message instead of an HTML one if Django itself fails on them (their own messages are unchanged). |
| E4 | The 500 reply | **Carries a short `error_id` (8 hex characters)**, and the same id is written to the log in one line (`error_id=... POST /api/x ValueError`) right after Django's own traceback line, so you can match them. Nothing internal (no exception text, no path other than the URL) is ever in the reply. |
| E5 | How to force a 500 to test it | **Tooling only:** a tiny `audit_urls.py` in `claude-notes/audit/retest/` that includes the real URLs plus one route that raises, and `audit_settings.py` points `ROOT_URLCONF` at it. The real app gets no crash route. |
| E6 | The `T-IN-3` script | It POSTs a 3 MB body to a PUT-only URL, so it gets 405 today and can never PASS. **Fix the script** (use PUT, and check the new JSON reply) as part of Step 2. |

#### Mini-steps (each with its own mini test)
- [x] **Step 0: ✅ 2026-12-01 (audit DB rebuilt; `createcachetable` is needed after a rebuild: add it to the retest README).** Baseline: `t_auth.py` 31 results / 8 known FAILs (T-2FA-8, 9, T-AUTH-4, 5, 6, 7, 11, 15); `t_google.py` 12 / 4 FAILs (T-GOOG-8, 9, 11, 12); `t_api.py` 21 / 3 FAILs (T-IN-3, T-RACE-7, T-RL-2). Plus a fingerprint of 29 REAL replies (`t_f5d_fingerprint.py`) taken before any change, to compare byte for byte afterwards. Before any change: `t_auth.py`, `t_google.py`, `t_api.py` on the audit DB (rebuild it first: `t_google` uses
  fixed ids), keep the verdict lists. Expected: only the known FAILs (the F6-era Google ones, T-IN-3, T-RACE-7, T-RL-2).
- [x] **Step 1: ✅ 2026-12-01 (65/65 on `t_f5d_compare.py`; `check` clean) `renderers.py` + `api_exception_handler` + the lockout reply.** Settings: `DEFAULT_RENDERER_CLASSES`.
  *Mini test (scratchpad `t_f5d_shapes.py`, extended):* every row of the table above → `{"error", "code"}` with the expected pair;
  hand-written 400 / 403 / 409 replies gain a `code` and keep every old key **byte for byte** (compare JSON before / after on ~20
  real replies: login wrong password, wrong code with `attempts_left`, resend with `resend_in`, not-activated with `email_hint`,
  terms_required, account_deleted); every 2xx body identical before / after.
- [x] **Step 2: ✅ 2026-12-01 (fingerprint compare 65/65, crashes + pages 22/22; `check` clean) `error_views.py`, the three handlers, `audit_urls.py`.**
  *Mini test:* a 3 MB body → JSON 400 `request_too_big`; an unknown `/api/` URL → JSON 404; the forced crash → JSON 500 with
  `error_id`, and **the same id is in the server log**; an unknown URL OUTSIDE `/api/`, the legal pages, the admin login and the
  `/api/activate/<bad secret>/` page still answer HTML exactly as before; T-IN-3 (fixed script) PASS.
- [x] **Step 3: ✅ 2026-12-01 (119/119 with the app's real `ReadJsonAsync` + `AuthStatusResponse` on the 29 raw server bodies; throwaway console) Prove the app reads it.** Throwaway console with the app's REAL `AuthStatusResponse` (and the same `JsonOptions` /
  `ReadJsonAsync` rules): replies with a `code` parse into the same fields; the `"account_deleted"` / `"terms_required"` text
  match still finds its word in the new bodies; an HTML or `{"error", "code"}` body never throws.
- [x] **Step 4: ✅ 2026-12-01 (audit DB rebuilt first).** Verdicts vs the Step 0 baseline: `t_auth` 31 → 31, `t_google` 12 → 12, `t_api` 21 → 21: **identical, except T-IN-3 FAIL → PASS (intended)**; all 9 scratch tests = expected counts with 0 tracebacks; race probe 0 bad rounds. Whole regression. Rebuild the audit DB, `t_auth.py` + `t_google.py` + `t_api.py` + every scratch test (69, 76, 73, 51,
  79, 89, 63, 11, 18, probe 0): **identical verdicts to Step 0**.
- [ ] **Step 5: Your app test (Review Focus 3), the one thing I can't do:** wrong password (message as before); wrong code (the
  attempts-left message); the resend countdown; change the terms version → Accept Terms page opens; delete the account on
  device A → device B wipes itself; plus one normal save on each page. **Every message exactly as before.**

**Files touched:** new `inventory/renderers.py`, new `inventory/error_views.py`; `inventory/api_views.py` (`api_exception_handler`,
one line in `lockout_response`); `inventory-management-webapp/settings.py` (1 line) and `urls.py` (3 lines); audit tooling
`audit_urls.py` (new), `audit_settings.py` (1 line), `t_api.py` (T-IN-3). Flow doc: `auth/03-auth-flow-explained.md` gets a short "error replies" section.

---

## Stage 6: Google — decide after the proof (W3)

### Task F6a: Callback only learns; the database refuses a 2nd Google identity — ✅ DONE 2026-12-01

**Files:**
- Modify: `inventory/models.py` (`SocialIdentity`: `UniqueConstraint(fields=["user", "provider"], name="one_identity_per_provider_per_user")`; `OAuthAttempt`: remove `link_user`; `AppLoginCode`: remove `result` and `user`, keep `google_sub`/`google_email` for every code)
- Create: migration `0036_…` (pre-check: users with 2+ Google identities → stop with list)
- Modify: `inventory/api_views.py` `google_start` (no `link_ticket`), `google_callback` (steps 5a/5b removed: save the AppLoginCode with the Google identity and redirect)
- Flow doc: `auth/03-auth-flow-explained.md` (Google section rewritten with the new diagram from `04` W3)

- [x] **Step 1:** Models + migration. *(0036: the pre-check stopped on the audit DB's planted 2nd identity (user 29), listed it,
  nothing applied; row removed → applied; backwards with 11 code rows in the table + forwards OK (G8); devcopy → dev applied.)*
- [x] **Step 2:** `google_start` / `google_callback` simplified. *(Tested together with F6b: the exchange read the removed fields.)*
- [x] **Step 3: Mini test.** *(T-GOOG-11 PASS (rewritten: no account or link after the callback, the code row carries the Google
  id, the account appears at the exchange); T-GOOG-12 PASS (rewritten: a user with one identity, the 2nd refused); 1, 3, 4, 5 PASS.)*
  `t_google.py` → T-GOOG-11: after the callback, no account exists. T-GOOG-12: a 2nd identity for one user is refused by the database. T-GOOG-1, 3, 4 still PASS.

### Task F6b: Exchange decides who it is — ✅ DONE 2026-12-01

**Files:** Modify `inventory/api_views.py`: replace `find_or_create_google_user` with `decide_google_account(request, google_sub: str, google_email: str) -> tuple[str, User | None]` (results `"signed_in"` or `"link_required"`), called from `google_exchange` after PKCE.

- [x] **Step 1:** *(+ G4 extra squatter rules, G5 races, G6 body checks, G11 "look again".)* Order: known `sub` → that user; activated account owns the email → `link_required` (existing confirm ticket, unchanged); unactivated account owns it and passes D8 → delete it (`log_auth_event "squatter_replaced"`, needs_attention) then create; nobody → create (activated, no Terms yet).
- [x] **Step 2: Mini test.** *(T-GOOG-6, 6c, 6d, 7 PASS; T-GOOG-9 → 200 + token, squatter deleted, `squatter_replaced` logged;
  T-GOOG-9b: product / staff / signed in / no security row → 409 and kept; T-GOOG-13 races: 0 × 500; T-GOOG-14 broken bodies → 400;
  race probe 30 rounds × 4 parallel: 5 × 409 + 8 × 400 before G11 → 120 × 200 after.)* T-GOOG-6 (no merge without password) PASS; T-GOOG-9 → the owner gets an account (200 + token); a squatter *with* a product is NOT replaced (409).

### Task F6c: Connect Google from Settings through the exchange — ✅ DONE 2026-12-01 (Step 4 = the user's app test)

**Files:**
- Modify: `inventory/api_views.py` `google_exchange` (accepts an optional token: remove `@authentication_classes([])` so the default token check runs, keep `AllowAny`; if `request.user` is signed in and `intent == "connect"` → `check_password` → link to `request.user` with the existing rules + notice email → `{"status": "linked"}`)
- Delete: `google_link_ticket` view, its URL in `api_url.py:27`, its name in `checks.py` exempt list; `make_link_ticket(kind="connect")` path
- Modify app: `Services/Account/AuthService.cs` `RunGoogleBrowserAsync()` (no `linkTicket` parameter), `ConnectGoogleAsync(password)` (no `google/link-ticket/` call; exchange body gets `Intent = "connect"` + `Password`), `GoogleExchangeRequest` (two new optional properties)

- [x] **Step 1:** Server change. *(+ migration 0037 (G7): 3 leftover connect tickets deleted on the audit DB, back + forward OK,
  devcopy → dev applied.)*
- [x] **Step 2:** App change. *(Windows build 0 errors; wire check with the app's real request / reply classes 3/3.)*
- [x] **Step 3: Mini test.** T-GOOG-8 → the victim's identity is NOT linked; the attacker's start URL no longer accepts a ticket.
  *(PASS: old URL 404, victim's Google linked to nobody, the victim lands in their own new account. T-GOOG-15 a–i PASS.)*
- [ ] **Step 4: Mini test (USER, needs real Google).** In the app (Phase 4 style): Settings → Connect Google with the right password → linked + notice; wrong password → refused, axes counts it.
  *(Server half proven by T-GOOG-15 d/e: wrong password 400 + counted, right → linked + notice email.)*
- [x] **Step 5:** `check` shows no W001 warning. *("no issues"; `makemigrations --check`: no changes.)*
- [x] **Step 6: Mini test (Review Focus 1).** Old app build calling `google/link-ticket/` → 404 → the app shows its normal "couldn't connect" message.
  *(JSON 404 `{"error": "Not found.", "code": "not_found"}`; the old `ConnectGoogleAsync` shows `info.Error`, i.e. "Not found." (G10).)*

### F6 REVISED (2026-12-01, after reading the code) — user said "refactor according to the plan, give feedback and concerns, but continue"

The user asked Claude to carry F6a–c through without stopping for approval, so the decisions below are **Claude's rulings**
(same idea as the D/R/P/S/E tables before): each says what it costs if it's wrong. Nothing here changes the W3 design.

#### Findings from reading the code

1. `GoogleThrottle` is an `AnonRateThrottle`, which **skips signed-in requests**. Once the exchange reads the token (F6c), a
   connect exchange would have no rate limit at all. The old `google/link-ticket/` had `SensitiveActionThrottle` (20/hour per user).
2. The app signs you out on **any 401 it gets while it sent a token** (`AuthHeaderHandler`). So a wrong password on the connect
   exchange must be **400**, never 401 (the old link-ticket endpoint already used 400).
3. `google_exchange` reads `request.data.get(...)` and `.strip()` directly: a list body or a number `code` crashes (500).
4. Going backwards, migration 0036 must re-add `AppLoginCode.result` (NOT NULL, no default) to a table that may have rows → fails.
5. Dev DB (read-only look, 2026-12-01): no user with 2+ Google identities, no open attempts / codes / tickets, but **3 users
   share one email** (`User.email`, the known F8b problem). `find_account_by_email` returns only one of them.
6. `LinkTicket.user` is only used by the `connect` kind, which F6c deletes.
7. Connect errors (`already_linked_elsewhere`, `already_connected`) used to come back in the browser redirect; now they are found
   in the exchange, so they come back as JSON.

#### Rulings (Claude's defaults; cost if wrong in brackets)

| # | Ruling |
|---|---|
| G1 | An old `link_ticket` on `google/start/` is simply **ignored** (no code reads it). The trip is a normal sign-in whose code only the starter's verifier can use, and the callback no longer links anything. [none for security; an old link would just act as a sign-in] |
| G2 | Connect order in the exchange: code once + PKCE → must be signed in → **`SensitiveActionThrottle`** (finding 1; while building it moved BEFORE the "already has Google" check, so every connect attempt counts, like every call to the old link-ticket did) → **already has Google? stop** (no password try wasted, same order as the old link-ticket) → password (`check_password`, axes) → Google id linked to someone else? stop → link + notice email → `{"status": "linked"}`. Wrong password = **400** (finding 2). [a different order only changes which message shows first] |
| G3 | Connect errors are JSON `{"status": "<word>", "error": "<sentence>"}` from the exchange (the renderer adds `code`). The app shows `error` like every other reply; the two redirect error words are removed from `RunGoogleBrowserAsync`. [none: server and app ship together, no released builds] |
| G4 | Squatter replacement = D8 (**not activated AND never signed in AND no products/markets**) **plus**: never a staff/superuser, never an account with **no `UserSecurity` row** (we can't prove it's unactivated), never one with a Google link. After a replacement the email is **looked up again** (finding 5); anyone still holding it → `link_required`. [a real squatter left in place → owner sees the password page, as today] |
| G5 | Two exchanges racing to create the same account / username / identity → the database refuses one (`IntegrityError`) → the usual "Google sign-in failed. Please try again." (400), never 500. Retrying finds the account (step a). [the loser taps the button again] |
| G6 | The exchange body goes through `readers.body_as_dict`; `code`, `code_verifier`, `intent`, `password` must be text (finding 3). [none] |
| G7 | F6c's migration **0037** removes `LinkTicket.user` and deletes any leftover `connect` rows. `kind` stays (only `"confirm"` now) so `find_open_link_ticket` still filters by it. [one more tiny migration] |
| G8 | Migration 0036 gives `AppLoginCode.result` a default `""` just before removing it, so going backwards works (finding 4). Proven by migrating back to 0035 and forward again. [none] |
| G9 | **Accepted UX cost (from the W3 design):** the connect password is checked AFTER the Google trip, so a mistyped password means doing the Google trip again (before, it failed instantly). |
| G10 | An old app build calling `google/link-ticket/` gets F5d's JSON 404 and shows "Not found."; no special handling (no released builds exist). |
| G11 | *(found while testing F6b)* Two exchanges for the SAME new Google account at the same moment: 5 of 120 replies got 409 "enter the password" (for an account with no password) and 8 got "try again". Fix = F5x's "look again": if the account found by email already holds THIS Google id → signed in; after the database refuses a duplicate, look for the identity again → signed in. Probe after: 120/120 signed in. [none] |
| G12 | Codes saved before F6a (no Google id on them) or with an empty email are refused by the exchange (an empty email would otherwise match accounts with no email). [none: codes live 60 s] |

#### Concerns for the user (not fixed by F6, no code changed for them)

1. **Custom-scheme interception (residual, same before and after F6).** PKCE ties a code to whoever *started* the trip, not to
   whoever is in the browser. If an attacker starts a trip, sends the start link to a victim, AND can read the
   `vividlyhooked://…?code=` address on the victim's phone (e.g. a malicious app that claims the same scheme), they hold code +
   verifier and can sign in as the victim's Google account (or connect it to their own account). F6 doesn't make this worse; the
   real fix is a claimed **https** redirect (Android App Links) instead of a custom scheme, which belongs with deployment (W13).
2. **Rate limits can be wiped (F6y below).** Found while testing F6c's connect limit.
3. **Small, pre-existing:** `create_device_token` does `(request.data.get('device_name') or '')[:100]`, so a hand-made sign-in
   with a number as `device_name` answers 500 (every sign-in path). The app always sends text. One-word fix (`str(...)`) whenever
   convenient.

### F6y (2026-12-01, found while testing F6c) — rate-limit counts are wiped once the cache holds 300 rows — ✅ APPROVED ("yes do both") + DONE 2026-12-01
*(Done: `settings.py` `CACHES["default"]["OPTIONS"] = {"MAX_ENTRIES": 1_000_000}`; `cleanup.py` step 6 deletes expired rows from the
cache table (plain SQL, table name from settings). Tests: a per-user count survives 5,000 other-IP rows (before: gone after 150);
the sweep removed 3 planted + 55 real expired rows and kept a live one; T-GOOG-15 i now passes WITHOUT emptying the cache (first
429 exactly at the 21st connect); `t_google` 16/16; `t_api` only T-RACE-7 + T-RL-2; `check` clean.)*

**What:** every DRF rate limit (code checks, signup, password reset, Google, `account_sensitive`, `user`, `file_download`) keeps its
counts in Django's **database cache** (`CACHES` in settings, table `django_cache`). That cache has a default `MAX_ENTRIES = 300`. Once
it holds more, every new write deletes the **alphabetically first third** of all rows. Each IP or user that touches a limited
endpoint makes a row, so ~100–300 requests from different IPs delete everyone's counts, and `throttle_account_sensitive_*` /
`throttle_auth_code_check_*` / `throttle_auth_login_*` sort near the front.

**Proof (audit DB):** a per-user count set to "20 tries" → 150 rows written for other IPs → the count is gone (`None`). T-GOOG-15's
first run never reached the connect limit for the same reason.

**Not affected:** axes lockouts (5 wrong passwords → 15 min) keep their own tables; F2's per-challenge try budgets live on the rows.

**Proposed fix (small):** `CACHES["default"]["OPTIONS"] = {"MAX_ENTRIES": 1_000_000}` (culling then almost never runs), plus one line
in `cleanup.py`'s daily job deleting expired cache rows (so the table stays small without culling). Test: a per-user count survives
5,000 other-IP rows; T-GOOG-15 i passes without emptying the cache first. (T-RL-2, parallel requests slipping past a limit, is a
different known problem and stays open.) At deployment a real cache (Redis) would replace this (W13).

### CACHE-RACE (2026-12-01, reported by the user after F6) — the phone's cache saves trip over each other — ✅ APPROVED + DONE 2026-12-01
*(Done: `LocalDatabaseService.GetConnectionAsync` opens with `SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create` + a comment.
Windows build 0 errors (into a scratch folder: the app was open). Flow doc: `cache-flow-complete.md` §1. User to test: sign out →
sign in with a running market, a few times → Home loads with all categories, no error. NOTE: the copy of the app that was open
during the fix is the OLD build: close it and run the new one.)*

**What the user saw:** first Google sign-in after signing out, account with products + a running market → Home: "Failed to load:
savePoint is not valid, and should be the result of a call to SaveTransactionPoint." Opening Add Product and going back fixed it.

**Evidence (app log, 20:19:46):** the error is thrown inside `ProductService.SaveProductsToCacheAsync` (`RunInTransactionAsync` →
`db.InsertAll`) while `CategoryService` and `SubCategoryService` were filling an EMPTY cache at the same moment (a sign-out
empties it, so everything is saved at once). 20 s later the cache held 21 subcategories but **0 categories**: that save was lost too.

**Root cause:** `LocalDatabaseService` opens `new SQLiteAsyncConnection(path)`. sqlite-net's default flags include `FullMutex`, and with
that flag sqlite-net switches OFF its own per-operation lock (`SkipLock = true`). It still queues `RunInTransactionAsync` calls
behind each other, but a plain write (`InsertAllAsync`, `DeleteAllAsync`, `InsertAsync`, `UpdateAsync`…) can run in the MIDDLE of
another task's transaction. A transaction belongs to the whole connection, so one task's commit / rollback / savepoint release ends
or undoes the other task's work. **Not caused by F6** (there since the cache was built); a fresh cache + a running market just
makes many saves happen at once.

**Proof (throwaway console, same package `sqlite-net-pcl 1.11.285`, the app's exact pattern, 200 rounds):**
- opened like today: `SkipLock=True` → 247 errors (54 × the user's exact message) and **56 rounds with wrong row counts**;
- opened with `SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create`: `SkipLock=False` → **0 errors, 0 wrong rounds**.

**Why it matters beyond the message:** the cache can silently hold the wrong rows, and an outbox write (`OutboxService` uses plain
`InsertAsync` / `UpdateAsync`) that lands inside another task's transaction would be undone if that transaction rolls back: a queued
offline change could vanish.

**Proposed fix (one line in `LocalDatabaseService.GetConnectionAsync`):**
`new SQLiteAsyncConnection(databasePath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create)` + a comment saying why. sqlite-net's
lock is then on, so every cache operation waits its turn. SQLite stays in its normal thread-safe mode; dates are still stored as
ticks (same file format, existing cache files open as before). Checked: no transaction body calls the async connection or blocks
on a task, so the lock can't deadlock. Cost: cache reads wait for a running write (milliseconds).
**Test:** the console repro above (0/200); app build; user: sign out → sign in with a running market, several times → Home loads,
categories present, no error.

#### Mini-steps (same tasks as above, more detail)

- **F6a-1** models + `0036_google_decide_after_proof` (pre-check: users with 2+ identities of one provider → stop with list;
  remove `OAuthAttempt.link_user`; `AppLoginCode.result` default `""` then removed; `AppLoginCode.user` removed; unique (user,
  provider)). Test: audit DB forward → back to 0035 → forward; a planted 2nd identity → stops with the list; devcopy → dev.
- **F6a-2** `google_start` (no link ticket) + `google_callback` (save the Google identity on the code, redirect).
  Test: T-GOOG-11 PASS, T-GOOG-12 PASS, T-GOOG-1, 3, 4, 5 still PASS.
- **F6b** `decide_google_account` + `can_replace_squatter`, called from the exchange (G4, G5, G6).
  Test: T-GOOG-6, 6c, 6d, 7 PASS; T-GOOG-9 → 200 + token; squatter with a product → 409; staff → 409; races → no 500.
- **F6c-1** server: exchange reads the token, `intent == "connect"` branch (G2, G3); `google_link_ticket` + URL + exempt name
  deleted; migration 0037 (G7). Test: connect right / wrong password / no token / already connected / linked elsewhere / throttle;
  T-GOOG-8 rewritten (attacker's start URL + ticket → nothing linked, victim gets their own account); `check` no W001;
  old `google/link-ticket/` → JSON 404.
- **F6c-2** app: `GoogleExchangeRequest` (+ `Intent`, `Password`, left out when null), `RunGoogleBrowserAsync()` (no parameter),
  `ConnectGoogleAsync` (no ticket call). Test: Windows build 0 errors; JSON check (sign-in body has no `intent` / `password`).
- **F6c-3 (user):** app click-through with real Google (Settings → Connect right / wrong password; Continue with Google; the
  "account exists" password page).

#### Results (2026-12-01)
`t_google.py` **16/16 PASS** (before F6: 12 results, 4 FAIL). `t_auth.py` 31 results, only the 8 known FAILs; `t_api.py` 21 results,
only T-RACE-7 (F10a) + T-RL-2. Migrations 0036 + 0037 on audit → devcopy → dev. `check` clean. App build 0 errors, wire check 3/3.
One bug of mine caught by the re-run and fixed: `find_open_link_ticket` still asked for `select_related('user')` after 0037
removed the field (the "account exists → password" path answered 500 until fixed; `check` can't see this kind of mistake).

---

## Stage 7: Per-account limits and alerts (W6)

### Task F7a: Resend keeps the try budget

**Files:** Modify `inventory/api_views.py` `login_resend` (stop resetting `attempts`).

- [ ] **Step 1:** Remove `row.attempts = 0`.
- [ ] **Step 2: Mini test.** T-2FA-8 → ≤ 5 wrong guesses per sign-in.
- [ ] **Step 3: Mini test (Review Focus 5).** A challenge issued before the change still verifies with its code.

### Task F7b: Daily caps, pause and warning emails

**Files:**
- Create: `inventory/user_limits.py`
- Modify: `inventory/api_views.py` (`start_login_code` logs `code_sent` and checks the email cap; every wrong-code branch logs `code_failed` (already) and checks the caps; `api_login` refuses while paused; `password_reset` success logs `code_sign_in_resumed`)
- Flow doc: `auth/03-auth-flow-explained.md` (new "limits per account" table)

**Interfaces — Produces** (all counted from `AuthEvent`, which already keeps 90 days; no new table):
- `MAX_CODE_EMAILS_PER_DAY = 10`, `MAX_WRONG_CODES_PER_DAY = 10`, `WARN_AFTER_WRONG_CODES = 3` (D4)
- `code_emails_today(user) -> int`, `wrong_codes_today(user) -> int`
- `is_code_sign_in_paused(user) -> bool` (a `code_sign_in_paused` event in the last 24 h with no `code_sign_in_resumed` after it)
- `after_wrong_code(request, user) -> None` (sends the warning at 3, pauses + emails + `needs_attention` at 10)

- [ ] **Step 1:** Write `user_limits.py`.
- [ ] **Step 2:** Wire it in. Paused sign-in reply: 429 `{"status": "paused", "error": "Sign-in is paused for your safety. Check your email, or reset your password."}`. Forgot-password stays available (obeys the email cap, decoy reply when capped).
- [ ] **Step 3: Mini test.** T-2FA-9 → ≤ 10 code emails; 10 wrong codes → paused + 1 warning email + 1 pause email + needs_attention row; password reset → sign-in works again.

### Task F7c: New-device notice for Google sign-ins

**Files:** Modify `inventory/api_views.py` `google_exchange` sign-in path (after `create_device_token`: `send_account_notice_email(user, "New sign-in to your account", "…on <device name>…")`).

- [ ] **Step 1 + Mini test:** Google sign-in → one notice email naming the device.

### F7 REVISED (2026-12-01, after reading the code) — APPROVED by the user 2026-12-01 (all decisions U1–U13 as written)

Model for the whole stage: **Opus, medium**, in one chat (F7b is most of it). No app change expected (finding 8).

#### Findings from reading the code

1. `login_resend` sets `row.attempts = 0` (the A-3 proof: 20 guesses on one sign-in) **and** saves the whole row with
   `row.save()`. That save writes back the `attempts` number it read at the start, so a wrong guess counted by `use_attempt` (F2)
   in the same instant would be undone even after the reset line is gone. → resend saves only the fields it changes.
2. Nothing counts code emails today, and `EmailCode` can't be used for it: `start_login_code` deletes older unused codes of the
   same kind. → new `AuthEvent` rows written when a code is emailed (no new table, as W6 said).
3. **W6's safety argument ("only someone with the password can cause the pause") is true for SIGN-IN codes only.**
   `password_forgot` hands the real challenge to whoever typed the email, so a stranger who knows only your email can make
   wrong *reset* codes. If those counted, a stranger could pause your sign-in (2 forgot-password requests × 5 wrong guesses).
   The same goes for the email cap: if reset emails shared the cap of 10 with sign-in codes, 10 forgot-password requests from a
   stranger would use up your sign-in emails and you couldn't sign in for 24 hours.
4. Today forgot-password is limited per account only by "one email a minute" (+ 5/hour per IP). From many IPs that's up to
   1,440 reset challenges a day = 7,200 guesses at a reset code (about a 0.7 % chance a day of guessing one, which means
   taking over the account). A daily reset-email cap closes this too.
5. A plain "last 24 hours" count has a trap: after a password reset lifts the pause, the 10 old wrong codes are still inside
   the 24 hours, so the owner's FIRST typo would pause it again, and their 10 used-up sign-in emails would still block the
   sign-in code they now need. → counts restart at a password reset.
6. Parallel requests: "count, then write" in two steps lets 20 requests at the same instant all see "9" and all go through
   (the same shape of problem F2 fixed for code tries). "Accepted, not fixed" (B-6) promised exact database counts here.
   → lock the user's row while counting (the same idea as `stock.py` locking the product row).
7. The app needs no change: Login shows the server's `error` for any refusal (`ReadAuthResponse`), VerifyCode goes back to
   sign-in on `status: "start_again"`, Resend shows `error` and stays on the code screen otherwise, and Login already has
   "Forgot password?".
8. **The re-test scripts would trip the new caps.** `t_auth.py` runs about 10 code tests on the same user A (T-2FA-6 alone
   makes 15 wrong guesses) and `lib.full_login` sends a code email each time. After F7b, user A would be paused partway
   through and later tests would fail for the wrong reason. → a tooling helper that clears a test user's counted rows.
9. F7c: a "new device" can't be told apart reliably: the device name is whatever the phone says ("Pixel 7" for thousands of
   people) and nothing else identifies a phone. Password sign-ins already email a code EVERY time. `decide_google_account`
   answers `"signed_in"` for both an existing account and one it just created.
10. Privacy Policy §3.2 lists the security-log events in brackets. "Codes sent", "wrong codes" (logged since A10c already) and
    "sign-in paused" aren't in that list. The documents are still drafts.

#### Decisions (my default in **bold**; what it costs if wrong in brackets)

| # | Decision |
|---|---|
| U1 | Resend keeps the try count: **max 5 wrong guesses per sign-in, however many resends**. Resend saves only `code_hash`, `send_count`, `last_sent_at`, `expires_at` (finding 1). A challenge with 5 wrong guesses can't be revived by a resend (it already answers `start_again`). [none] |
| U2 | **Two email budgets instead of one** (finding 3): **account codes** (sign-in + resend + set password + delete account) **10 per 24 h** (D4's number); **password-reset codes 5 per 24 h**, counted on their own. A stranger can then only use up the reset budget, never your sign-in. [D4 said one shared cap of 10. With it, anyone who knows your email can block your sign-in for a day] |
| U3 | **Only wrong SIGN-IN codes count** towards the warning (3) and the pause (10). Reset codes: a stranger can make them (finding 3), and U2 already bounds them (5 emails × 5 tries = 25 guesses a day, was up to 7,200). Set-password / delete codes: they need a signed-in token, U2 + the 60 s wait already bound them, and the warning sentence is about signing in. [W6 said "all purposes". Counting reset codes would let a stranger pause your sign-in] |
| U4 | **Counts restart at a successful password reset** (finding 5): each count looks back to the LATER of "24 hours ago" and the last `code_sign_in_resumed` row. Every successful reset writes that row (paused or not). The reset-email budget does NOT restart (it's the one a stranger can use). [without it, one typo after the reset pauses the owner again] |
| U5 | **A password CHANGE (signed in + current password typed) also lifts the pause** (D4 only said reset). The owner on a signed-in phone can end the pause without needing an email. Someone with a stolen token + the password gains nothing they didn't have: they're already in. [if you say no, only forgot-password → reset lifts it] |
| U6 | **What the pause blocks:** `login/` (answered only after the RIGHT password, so strangers learn nothing), `login/verify/` and `login/resend/` (an open code stops working). **Not blocked:** Google sign-in, Google link-confirm, forgot-password, anything done while signed in. Google is its own proof and doesn't use the emailed code; blocking it would let a password-knower lock the owner out of Google too. [if Google were blocked, the owner's only way back is the reset] |
| U7 | **Replies.** Paused at `login/`: 429 `{"status": "paused", "error": "Sign-in is paused for your safety. Check your email, or reset your password."}` (the plan's text). Paused at verify / resend, and the guess that CAUSES the pause: 429 `{"status": "start_again", "error": <same sentence>}`, so the app leaves the code screen. Sign-in budget used up at `login/`: 429 `{"status": "too_many_codes", "error": "Too many sign-in codes were sent in the last 24 hours. Please try again later, or reset your password."}`; at resend: the same but **without** `start_again` (the last code still works, so the code screen stays). Set-password / delete start: 429 "Too many codes were sent in the last 24 hours. Please try again later.". Forgot-password over its budget: the usual decoy, no email. F5d's renderer adds `code` from `status`. [wording only] |
| U8 | **Exact counts: lock the user's row** (`select_for_update` on the `auth_user` row inside `transaction.atomic`) while counting and writing the counted row, for both email budgets and the wrong-code check. Only one request per user at a time gets through those few lines, so 20 parallel sign-ins send exactly 10 emails and only one request sends the warning / pause email. The emails go out AFTER the lock is released (background, the A10f helper), never while holding it. [without it a burst could send a few extra emails, like B-6 does for the per-IP limits] |
| U9 | **Warning email at the 3rd wrong sign-in code**, once per window (a `wrong_code_warning_sent` row records it). **Pause at the 10th**: a `code_sign_in_paused` row with `needs_attention` + an email saying how to lift it (reset, or wait 24 h). Neither email counts towards the budgets. [D4 numbers] |
| U10 | Counted rows: `code_sent` (metadata `purpose`) and `reset_code_sent`, written just BEFORE the email is sent, so a failed email still counts (rare; it stops anyone using errors to get extra emails). Wrong sign-in codes are the `code_failed` rows `login_verify` already writes (`metadata.purpose == "login"`). [none] |
| U11 | **F7c: an email on EVERY Google sign-in** (finding 9), naming the device + platform from the `DeviceSession` row just created (no second read of the request). Not for a brand-new account: `decide_google_account` answers `"created"` for one, and `google_exchange` treats `"created"` and `"signed_in"` the same apart from the email. Not for link-confirm (it already emails "Google was connected"). Sent in the background so the sign-in isn't slowed. [one email per Google sign-in. If that's too many, a later "same device name in the last 30 days → skip" is easy] |
| U12 | **Privacy Policy §3.2 (EN + FR)**: the bracket list gains "codes sent, wrong codes, sign-in paused" (finding 10). Drafts, so no version change. [one phrase. Say no if you'd rather keep all policy edits for the L-steps] |
| U13 | The activation-email cap (W6 table, row 3: 3 a day per address) is **left to F9**. F9 replaces the activation link with a code, which then goes through U2's account-code budget. Today's 1 a minute per account stays until then. [none] |

Unchanged: per-IP limits (first layer), the axes lockout (5 wrong passwords → 15 min), the per-sign-in limits (5 tries,
5 emails, 60 s between emails), every success reply.

#### Steps (each ends with a mini test; audit DB / audit server first; the dev server reloads by itself)

**F7a — resend keeps the try count**
- [x] **Step 1:** `login_resend`: delete `row.attempts = 0`; `row.save(update_fields=["code_hash", "send_count",
  "last_sent_at", "expires_at"])`; the comment becomes "new code, fresh 10 minutes, tries KEPT (audit A-3)".
- [x] **Step 2: Mini test.** T-2FA-8 → at most 5 wrong guesses compared on one sign-in. 5 wrong guesses then a resend →
  `start_again`. 4 wrong guesses + 1 resend sent at the same instant → `attempts` in the database = guesses compared (finding 1).
- [x] **Step 3: Mini test (Review Focus 5).** A challenge made BEFORE the reload still verifies with its code; one with
  2 wrong guesses + a resend made after the reload has 3 tries left.
- *(✅ F7a DONE 2026-12-01: `check` clean; scratchpad `t_f7a.py` 5/5 on a new-code audit server (port 8002): T-2FA-8 shape → 5
  compared (was 20+), resend replies [200, 400]; dead challenge → `start_again`; 15 rounds of 4 wrong + 1 resend at once → 0 lost
  guesses; a challenge made by the OLD code (still running on 8001, same audit DB) verified on the new code; 2 wrong (old code)
  + resend (new code) → `attempts_left` 2 after the next wrong, then the resent code signs in. `t_f7a_save_proof.py`: plain
  `save()` → attempts 0 (guess lost), `update_fields` → 1 (kept).)*

**F7b — daily budgets, warning, pause**
- [x] **Step 1:** new `inventory/user_limits.py` (plain functions, numbered steps, comments say why):
  - constants `SIGN_IN_CODE_EMAILS_PER_DAY = 10`, `RESET_CODE_EMAILS_PER_DAY = 5`, `WARN_AFTER_WRONG_CODES = 3`,
    `PAUSE_AFTER_WRONG_CODES = 10`, `PAUSED_MESSAGE`, `TOO_MANY_CODES_MESSAGE`
  - `window_start(user)`: the later of 24 h ago and the last `code_sign_in_resumed` (U4)
  - `wrong_sign_in_codes(user)`: `code_failed` rows with purpose `login` since `window_start`
  - `is_code_sign_in_paused(user)`: a `code_sign_in_paused` row since `window_start`
  - `reserve_code_email(request, user, purpose) -> bool`: lock (U8) → count (`reset_code_sent` over 24 h for
    `password_reset`, else `code_sent` since `window_start`) → under the budget: write the row (U10), True; else False
  - `after_wrong_sign_in_code(request, user) -> bool`: lock → count → 3+ and no warning yet: write `wrong_code_warning_sent`;
    10+ and not paused: write `code_sign_in_paused` (needs_attention) → lock released → send whichever email was decided
    (background) → True if sign-in is paused now
  - `resume_code_sign_in(request, user, how)`: writes `code_sign_in_resumed` (metadata `how`, `was_paused`)
  Nothing calls it yet. **Mini test** (scratch script, audit DB): each function on a fresh user; the window restarts at a
  resume; 20 threads calling `reserve_code_email` at once → exactly 10 True.
- [x] **Step 2:** wire it into the views (U6, U7):
  - `api_login`: after the activated + has-email checks: paused → 429 paused; `reserve_code_email(…, "login")` False → 429
    too_many_codes; then `start_login_code` as now.
  - `login_verify`: after finding the row: paused → 429 start_again. Wrong code: after the existing `code_failed` log,
    `after_wrong_sign_in_code` → True → 429 start_again + paused sentence; otherwise the usual "isn't right" reply.
  - `login_resend`: after finding the row: paused → 429 start_again; after the `send_count` check: reserve False → 429
    too_many_codes (no `start_again`).
  - `password_set_start`, `account_delete_start`: after the 1-minute check: reserve False → 429.
  - `password_forgot`: after the 1-minute check: `reserve_code_email(…, "password_reset")` False → decoy.
  - `password_reset` success → `resume_code_sign_in(…, "password_reset")`; `password_change` success → `(…, "password_change")` (U5).
  **Mini test:** `check` clean; sign-in, resend, forgot / reset, set-password start all still work once each.
- [x] **Step 3 (test tooling, audit DB only):** `lib.clear_code_limits(username)` deletes that user's counted rows
  (`code_sent`, `reset_code_sent`, `code_failed`, warning, paused, resumed); called inside `lib.full_login` and before each
  T-2FA test in `t_auth.py` / `t_race_strong.py` (finding 8). T-2FA-9's PASS rule becomes "at most 10 emails".
- [x] **Step 4: Mini tests** (audit server):
  - T-2FA-9: 15 sign-ins from 15 IPs → 10 code emails, the 11th–15th answer too_many_codes. 20 parallel sign-ins → exactly 10.
  - 3 wrong codes → 1 warning email; 4th–9th → no second warning.
  - 10 wrong codes over 2 sign-ins → the 10th answers start_again + the paused sentence; 1 pause email; 1 needs_attention row;
    `login/` with the right password → 429 paused; with a WRONG password → the usual 401 (no hint); Google sign-in still works.
  - Forgot-password while paused → code arrives → reset → `login/` → code_required again; then one typo → not paused (U4).
  - Password change while signed in → the pause is lifted (U5).
  - Stranger test (U2, U3): 6 forgot-password requests → 5 emails, then decoys; 25 wrong reset codes → sign-in NOT paused
    and its email still sent.
  - Set-password / delete start: the 11th code in 24 h → 429.
  - Whole `t_auth.py`, `t_google.py`, `t_api.py`, `t_race_strong.py`: T-2FA-8 + T-2FA-9 FAIL → PASS, every other verdict as before.
- [x] **Step 5 (notes):** flow doc `auth/03-auth-flow-explained.md` new §17 "Limits per account" (table + what happens at
  3 / 10 / reset) and a line in §11 about resend; Privacy Policy phrase (U12).
- *(✅ F7b DONE 2026-12-01. `check` clean. Scratchpad `t_f7b1_functions.py` 18/18 (functions called directly: budgets 10 / 5
  and separate, warning once, pause at 10 with needs_attention, 2 emails, restart at a reset (not the reset budget), wrong reset
  codes never count, 24 h window, 20 parallel reserves → 10, parallel wrong codes → 1 warning then 1 pause).
  `t_f7b1_lock_proof.py`: lock OFF → 20, 11, 10, 11, 11 emails allowed per round; lock ON → 10 every round.
  `t_f7b_views.py` 21/21 through HTTP (audit server 8002) + Google in-process: every Step 4 bullet above, plus an open code /
  resend while paused → start_again, resend over budget keeps the code screen and the last code works.
  Whole suites: `t_auth` T-2FA-8 + T-2FA-9 FAIL → PASS, remaining FAILs = the known 6 (T-AUTH-4, 5, 6, 7, 11, 15; T-AUTH-15's 500
  is the same as before F7, F8b); `t_google` 16/16; `t_race_strong` PASS; `t_api` only T-RACE-7 + T-RL-2.
  Privacy Policy EN + FR §3.2 updated (U12).)*

**F7c — notice email for Google sign-ins**
- [x] **Step 1:** `decide_google_account` answers `"created"` for a new account (docstring updated); `google_exchange` Step 5
  accepts both; for `"signed_in"`, after `create_device_token`, read that token's `DeviceSession` and send in the background
  "New sign-in to your <app> account": "Someone signed in to your account with Google on <device> (<platform>). You can sign
  that device out in Settings → Devices."
- [x] **Step 2: Mini test.** Google sign-in (t_google's fake flow) to an existing account → 1 email naming the device; a new
  account → none; link-confirm → only the "Google was connected" email; `t_google.py` 16/16.
- *(✅ F7c DONE 2026-12-01: new helper `send_google_sign_in_notice(user, token_row)`; the email points to the app's real screen
  names ("Account & security → Signed-in devices"), and F7b's pause email now says "under Account & security" instead of
  "in Settings". `check` clean; scratchpad `t_f7c.py` 5/5 (new account → 0 notices; same Google account again → 1 naming
  "Pixel 7 (Android)"; no device name → "a device without a name"; link-confirm → only "Google was connected"); `t_google.py`
  16/16. Accepted: two taps at the same moment on a BRAND-NEW Google account → the second answers "signed_in" (F6 G11's "look
  again") and sends one notice.)*

**Then YOUR app test** (short): 3 wrong codes → the warning email arrives; Forgot password → reset → sign in works; Google
sign-in → the notice email arrives. (Optional: 10 wrong codes → Login shows the paused sentence.)

---

## Stage 8: Identity hygiene (W7)

### Task F8a: Username rules + unique ignoring capitals

**Files:**
- Create: `inventory/account_rules.py` (`check_username(username: str) -> str | None`, `username_from_email(email: str) -> str` replacing `make_username_from_email`)
- Create: migration `0037_…` (RunSQL unique index on `lower(username)` of `auth_user`, with reverse; pre-check for duplicates)
- Modify: `inventory/api_views.py` (`api_signup` uses `check_username` and turns the database's uniqueness refusal into "That username is already taken."; Google account creation uses `username_from_email`)
- Modify app: `Components/Pages/Signup.razor` (rules shown + checked before sending)

- [ ] **Step 1:** `account_rules.py` (D5).
- [ ] **Step 2:** Signup + Google use it.
- [ ] **Step 3:** Migration with pre-check (Review Focus 2). Mini test on `inventory_devcopy` → applies.
- [ ] **Step 4: Mini test.** T-AUTH-4 → HTML username 400, 300 chars 400 (not 500); T-AUTH-6 → `Bob`/`bob` → 1 account, no 500.

### Task F8b: One source of truth for email

**Files:**
- Create: `inventory/management/commands/list_email_clashes.py` (report only)
- Create: migration `0038_backfill_usersecurity` (stops with a list if two users share an email)
- Modify: `inventory/api_views.py` (`find_user_by_email(email: str) -> User | None` using `UserSecurity.email_key` only; used by signup, `password_forgot`, `google` decide; delete the `User.email__iexact` fallbacks and `find_account_by_email`)
- Modify: `inventory/admin.py` (nothing new; just check `email_key` shows)

- [ ] **Step 1:** Command; run on dev → the 2 users sharing an email are listed; the user fixes them by hand in admin.
- [ ] **Step 2:** Backfill migration (Review Focus 2): on `inventory_devcopy` before the fix → stops with the list; after → applies.
- [ ] **Step 3:** One helper everywhere.
- [ ] **Step 4: Mini test.** T-AUTH-15 → no 500; dev "users without UserSecurity" = 0; T-AUTH-8 still PASS.

### Task F8c: Sign in with username or email

**Files:** Modify `inventory/api_views.py` `api_login` (typed value contains `@` → `find_user_by_email` → use that username; not found → keep the typed value so the normal failed check + dummy hash run); modify app `Components/Pages/Login.razor` (label "Username or email"), `Components/Pages/AccountSettings.razor` (shows "Sign in with <username> or your email").

- [ ] **Step 1 + Mini test:** T-AUTH-7 → `code_required`; unknown email → the same "Invalid credentials"; timing for email vs username within noise (T-AUTH-3 style).

### Task F8d: Signup never reveals an existing email

**Depends on:** F9a (the new signup reply shape).
**Files:** Modify `inventory/api_views.py` `api_signup` (email already registered → same 201 `code_required` reply with a decoy challenge, no account, and at most one "someone tried to sign up with your email" notice per day to the owner).

- [ ] **Step 1 + Mini test:** T-AUTH-5 → same body and status as a new email; owner receives the notice once; the decoy challenge never verifies.

### Task F8e: Housekeeping + dev data

**Files:** Modify `inventory/cleanup.py` (unactivated accounts older than 7 days, never signed in, no products/markets → deleted; count reported like the other rows).

- [ ] **Step 1 + Mini test:** audit DB: an unactivated account with `date_joined` set 8 days back → removed by `cleanup_auth_rows`; one 6 days old → kept; an old one *with* a product → kept.
- [ ] **Step 2 (user, by hand):** the 5 categories with no owner, the user with no email.

### F8 REVISED (2026-12-02, after reading the code and the dev database) — APPROVED 2026-12-02 (all defaults)

Model: **Opus, medium**, one chat. F8d moves to Stage 9 (V11), so Stage 8 = **F8a → F8b → F8c → F8e**.

> **Update at approval (2026-12-02):** the user deleted every dev user except id 1 `Jayden` ("test users from the old db … in
> production they're all new accounts that follow the rules we set up now"). Re-checked: 1 user, has a security row, no clashes;
> the 5 owner-less categories are still there (0 products use them). So:
> - **V6:** nothing left to fix for emails; only the categories part stays (F8e Step 3).
> - **V7 + F8b Steps 1–2 dropped:** no `list_email_clashes` command and no backfill migration. They would do nothing on dev, and
>   there is no production data yet. `get_user_security` (V8) still makes any missing row safely. F8b = Steps 3 + 4 only.
> - **V12's ⚠️ is moot** (accounts 10 and 11 are gone).
> - **V13:** only **0038** in this stage; F9b's migration becomes 0039, F10a's 0040.
> - `inventory_devcopy` gets the same deletion (every user except id 1), so it mirrors dev before 0038 is tried on it.

#### Findings from reading the code and the dev database (read-only report, nothing changed)

1. **Dev data:** 14 users. **Every username already passes the D5 rule** and none clash when capitals are ignored, so the new
   index will go on cleanly. **3 users (not 2) share your Gmail address:** id 1 `Jayden` (has a security row), id 2 `ADMIN` and
   id 7 `QUICKTEST123` (no row). **9 users (ids 2–10) have no `UserSecurity` row.** id 3 `JayTest` has no email. 5 categories have
   no owner (ids 27, 28, 29, 30, 33). Every existing row's `email_key` matches its user's email.
2. Django's password check (`ModelBackend`) matches the username **exactly, capitals included**: today `jayden` can't sign in
   to `Jayden`.
3. `get_user_security` is the T-AUTH-15 crash. It makes a missing row on the fly and copies the email into `email_key`, which is
   unique, so an email another account already has → 500. It also hits **every account made in Django admin or with
   `createsuperuser`**, not only old ones (those create a User with no row). Rows it makes are `activated=False`, so the 9
   old accounts **already can't sign in to the app today** (403 not_activated).
4. Email lookups happen in 3 different ways: `find_account_by_email` (row first, then `User.email`, 4 callers), `api_signup`
   (checks both tables), and `resend_activation` (only `User.email`).
5. Only ONE email has HTML: the activation email puts the username in it as raw HTML (A-4's working link). F9b deletes that
   email. Every other email is plain text.
6. `make_username_from_email` cuts at 20 characters (hence `level.spendingtracke`) and keeps whatever the email had (`+`, `'`…).
7. `api_signup` checks "username taken" and then creates the account in a separate step. That gap is the `Bob`/`bob` race (T-AUTH-6). The email is
   unique in the database, but the refusal isn't caught → 500s (A-15).
8. The app's Login box stops at 30 characters (F5e `UsernameMax`), so an email can't be typed there.
9. F8d's decoy has to copy F9a's NEW signup reply exactly (`code_required` + challenge). If we build it now, it gets built twice.
10. `can_replace_squatter` (F6b) already says exactly "never activated, never used, holds nothing". F8e's cleanup needs the same rule.
11. The set-password notice email already promises "sign in with your username or email" (`password_set`). That becomes true in F8c.

#### Decisions (my default in **bold**; what it costs if wrong in brackets)

| # | Decision |
|---|---|
| V1 | **Username rule: 3–30 characters, only `a–z A–Z 0–9 . _ -`, must start with a letter or number.** It can never contain `@`, so F8c can tell an email from a username. Existing usernames keep working (all 14 pass anyway). [accented letters (é) are refused. They look like other letters and lowercase differently in Python and Postgres] |
| V2 | **Unique ignoring capitals, enforced by the database:** a unique index on `lower(username)` (RunSQL in migration **0038**, pre-check first). Signup turns the database's refusal into the normal 400, never a 500. [Django admin "add user" with a clashing name → admin error page (admin only)] |
| V3 | **Signing in ignores capitals in the username** (`jayden` signs in to `Jayden`). After V2 no two accounts can differ only in capitals, so this can't pick the wrong account. [if no: case-sensitive as today] |
| V4 | **Google auto-username:** take the part before `@`, lowercase it, keep only allowed characters, drop any leading `.` `_` `-`, then cut to 25. Fewer than 3 characters left → `user`. If taken (ignoring capitals), add `2`, `3`, …. Existing Google usernames are not renamed. [cosmetic] |
| V5 | **The activation email escapes the username** (`django.utils.html.escape`) until F9b deletes that email. Plain-text emails need nothing. [none] |
| V6 | **Dev data fixed by Claude** (dev DB is test data, memory rule): id 2 `ADMIN` and id 7 `QUICKTEST123` get **plus-addresses of your Gmail** (`yourname+admin@…`, `yourname+quicktest123@…`), so mail still reaches your inbox and the clash is gone. id 3 `JayTest` gets one too (`+jaytest`), so every test account can receive codes. The 5 owner-less categories are deleted if no product uses them, otherwise listed for you. Done on devcopy, then dev, then reported. [if you'd rather blank emails or delete those accounts, say so] |
| V7 | **Backfill values for the 9 old accounts:** `email_key` = lowercased trimmed email (empty → none), **`activated=False`**, no terms, 18+ false. These are the same values `get_user_security` already gives them today, so nobody becomes trusted who wasn't. After F9 their next sign-in emails a verify code. Migration **0039**; going backwards does nothing (the rows are harmless). [if True: old accounts would skip proving their inbox] |
| V8 | **`get_user_security` never crashes:** if the email already belongs to another account, the row is made **without** an email and a `needs_attention` `email_clash` event is logged. This covers accounts made in admin / `createsuperuser`, and it also catches the same clash when it happens in parallel. [none] |
| V9 | **One finder: `find_user_by_email` (`email_key` only)** replaces `find_account_by_email` and every `User.email__iexact` (signup, `resend_activation`, Google ×3, `password_forgot`). `User.email` stays (emails are sent to it) but is never searched. [none] |
| V10 | **Sign in with email: lockouts and the security log use the account's REAL username**, not what was typed. W7 said "typed". The change means typing the email in place of the username can't buy a second set of 5 password tries per IP. Email not found / username not found → the typed value goes on as today (same dummy hash, same "Invalid credentials", same timing). [if W7's way: 10 tries per IP instead of 5] |
| V11 | **F8d moves to Stage 9, right after F9a** (finding 9). Until then signup still says "That email can't be used" (A-5 stays open one more stage). [if you want it now: build the decoy twice and redo it in F9a] |
| V12 | **Cleanup:** a never-activated account that's 7+ days old, has never signed in, isn't staff and holds nothing is deleted daily, using the SAME function as the Google squatter rule. `can_replace_squatter` moves to `account_rules.py` as `is_unused_unactivated_account`, and `delete_user_account` moves with it. Each run reports a count like the other rows. ⚠️ **On dev, the first run after F8b deletes id 10 `testaddwithnewroutes` and id 11 `testviv`** (both empty test accounts). The Privacy Policy §7 table (EN + FR) gains a row. Drafts, so no version change. [none] |
| V13 | Migration numbers shift by one: **0038** username index, **0039** backfill (the plan said 0037/0038, but 0037 is F6c's). F9b's becomes 0040, F10a's 0041. [none] |

Unchanged: the JSON key stays `"username"` in `login/` (it may now hold an email); every reply shape and status; per-IP limits;
axes numbers; F7b budgets.

#### Steps (each ends with a mini test; audit DB / audit server first; migrations audit → devcopy → dev)

**F8a: username rules + unique ignoring capitals**
- [x] **Step 1:** `limits.py`: `USERNAME_MIN = 3`, `USERNAME_MAX = 30`. New `inventory/account_rules.py`:
  - `check_username(value) -> (username | None, error | None)` (the readers' shape, trims). Sentences, checked in this order:
    `Username is required.` / `Username must be text.` / `Username must be at least 3 characters.` /
    `Username must be 30 characters or fewer.` /
    `Username can only use letters, numbers, dots, underscores and dashes, and must start with a letter or number.`
  - `username_from_email(email) -> str` (V4).

  **Mini test** (scratch script, audit DB): every sentence; `level.spendingtracker.help@…` → `level.spendingtracker.hel` (26 → 25);
  `o'brien+shop@…` → `obrienshop`; `a@…` → `user`; `__x.y@…` → `x.y`; a taken base → `base2`; 200 random emails → every result
  passes `check_username`.
- [x] **Step 2:** `api_signup`: `check_username` first. Create inside `try … except IntegrityError` → look again: username taken
  (ignoring capitals) → `That username is already taken.`, else the current email sentence. `decide_google_account` uses
  `username_from_email`; `make_username_from_email` deleted. Activation email: `escape(user.username)` in the HTML part (V5).

  **Mini test:** `check` clean. Good signup → 201. `<a href="https://evil.example">x</a>` → 400. 300 characters → 400.
  A new Google account gets a V4 username (t_google fake flow).
- [x] **Step 3:** migration `0038_username_unique_ignoring_case`: `RunPython(check_username_clashes, noop)` (0033's pattern: it lists
  usernames that only differ in capitals, with ids, and stops), then
  `RunSQL("CREATE UNIQUE INDEX inventory_username_lower_unique ON auth_user (lower(username));",
  reverse "DROP INDEX IF EXISTS inventory_username_lower_unique;")`.

  **Mini test (Review Focus 2):** audit DB: plant `Bob` + `bob` with the ORM → migrate stops naming both, and no index is created;
  delete one → applies; back to 0037 → index gone; forward again. Then devcopy → applies, dev → applies (index visible in `pg_indexes`).
- [x] **Step 4: Mini test.** T-AUTH-4 PASS. T-AUTH-6 PASS (parallel `Bob`/`bob` → 1 account, 0 × 500; 5 parallel signups with one email →
  1 account, 0 × 500).
- [x] **Step 5 (app):** `FieldLimits.UsernameMin = 3` + `CheckUsername(string? value)` with the SAME sentences. Signup checks it
  before sending and shows the hint "3–30 characters: letters, numbers, dots, underscores and dashes. Start with a letter or
  number." `limits-table.md` username row updated. **Mini test:** build 0 errors. The checker test (scratchpad `limitcheck`) gets
  every sentence plus the Step 1 cases, and the app must agree with the server on all of them.
- *(✅ F8a DONE 2026-12-02. Step 1: scratchpad `t_f8a1_rules.py` 33/33 (every sentence, V4 examples, a taken base → `…2`, 200 random
  emails all valid). Step 2: `t_f8a2_signup.py` 21/21 through HTTP (audit server **8002**, new code): good / trimmed signups, capitals
  twin → taken, 8 bad usernames → 400 with no account made, a new Google account → `obrienshop.<tag>`, an OLD HTML username's
  activation email arrives escaped (`&lt;a href=…`). Step 3: the pre-check found **3 real `Case…`/`case…` pairs left on the audit DB by
  earlier T-AUTH-6 runs** and stopped (nothing applied); the newer account of each pair deleted (fake users), a planted `F8aBob` /
  `f8abob` stopped it again, then it applied; the index refuses `f8abob` next to `F8aBob`; backwards to 0037 → index gone, twin
  allowed; forward again → refused. Applied audit → devcopy → dev; `makemigrations --check` clean. Step 4: T-AUTH-4 PASS, T-AUTH-6
  PASS, 10 rounds of a 4-way capitals race (Bob / bob / BOB / bOB) → 1 account and 0 × 500 every round. Step 5: app
  `CheckUsername` = server `check_username` on 332/332 inputs (scratchpad `usernamecheck`); Windows build 0 errors.)*

**F8b: one source of truth for email**
- [ ] **Step 1:** new command `list_email_clashes` (report only: groups of users sharing an email ignoring capitals/spaces, users
  without a security row, users without an email). **Mini test:** run on dev → lists ids 1, 2, 7 / ids 2–10 / id 3.
- [ ] **Step 2:** migration `0039_backfill_user_security`: one `RunPython(forward, noop)`. Forward = (a) the same clash check as
  the command over ALL users. Any group of 2+ → stop with the list (ids, usernames, hidden emails `j•••@…`), nothing
  applied. (b) Otherwise create the missing rows with V7's values. **Mini test (Review Focus 2):** devcopy BEFORE the V6 fix → stops naming
  1, 2, 7. Claude applies V6 on devcopy + dev → command shows no clashes → migrate devcopy → applies → dev → applies.
  "Users without UserSecurity" = 0 on dev.
- [x] **Step 3:** `account_rules.find_user_by_email(email) -> User | None` (trims, lowercases, `email_key` only, empty → None).
  Used by `api_signup`, `resend_activation`, `decide_google_account` (both lookups), `google_link_confirm`, `password_forgot`.
  `find_account_by_email` deleted. `get_user_security` made safe (V8). **Mini test:** no `email__iexact` left in
  `api_views.py`; `check` clean; forgot-password with `"  BOB@Example.COM "` finds `bob@example.com`'s account; a User made in
  the shell with a taken email → `login/` answers 403 not_activated (not 500) + one `email_clash` event.
- [x] **Step 4: Mini test.** T-AUTH-15 PASS; T-AUTH-8 still PASS; `t_google` 16/16.
- *(✅ F8b code DONE 2026-12-02 (Steps 1–2 dropped at approval). No `find_account_by_email` / `email__iexact` left anywhere in
  `inventory/`; `check` clean; `password_forgot` also stopped crashing on a non-text email (list / number / object → the decoy).
  Scratchpad `t_f8b_email.py` 15/15 (finder: capitals + spaces, unknown, non-text, `User.email` alone NOT found; forgot-password with
  capitals + spaces sends the reset email; non-text → decoy; signup with an existing email in other capitals still refused; a user
  made like Django admin with a taken email → `login/` 403 not_activated (was 500), its row has no email, ONE `email_clash`
  needs_attention event, the real owner is still the one found by email). T-AUTH-15 PASS, T-AUTH-8 PASS (136 vs 94 ms, same shape).
  **`t_google` 15/16: T-GOOG-9b's "no security row" case now answers 200 instead of 409.** Cause: that test deletes the old
  account's security row; the old finder fell back to `User.email`, the new one (V9) doesn't, so Google makes a NEW account and the
  old one is left untouched (nobody gets into anyone else's account; the two share `User.email`). Only Django admin "add user" /
  `createsuperuser` can make such an account now, and V8 flags it at its first sign-in. **Waiting for the user's choice** (see
  project-status): accept and update the test's expectation (Claude's pick), or make every new user get a row automatically.)*

**F8c: sign in with username or email**
- [x] **Step 1 (server):** `account_rules.username_for_sign_in(typed) -> str`: text with `@` → `find_user_by_email` → its
  username; otherwise the username ignoring capitals (V3) → its real spelling; not found → the typed value unchanged.
  `api_login`: a non-text `username` counts as `""`; the resolved name goes into `check_password` (V10).

  **Mini test:** T-AUTH-7 PASS (email + right password → code_required). `JAYDEN`-style capitals → code_required. Unknown email → 401
  `Invalid credentials`. 5 wrong passwords by email → locked out, and the username is then locked too (one counter). Timing,
  T-AUTH-3 style, 20 rounds each: unknown email / known email + wrong password / username + wrong password all pass
  T-AUTH-3's rule.
- [x] **Step 2 (app):** Login label + placeholder "Username or email", `maxlength` = `EmailMax`, check
  `CheckText(_username, "Username or email", 0, EmailMax)`. AccountSettings, for accounts with a password: "You can sign in with
  **<username>** or your email." **Mini test:** build 0 errors.
- *(✅ F8c DONE 2026-12-02. Also (found while testing): a non-text PASSWORD (list / number) crashed `login/` with a 500 → now counts as
  empty = the normal 401. Scratchpad `t_f8c_signin.py` 22/22 on 8002: T-AUTH-7 PASS (email + right password → code_required); email in
  capitals + spaces, username in capitals → code_required; unknown email / unknown username / email + wrong password → the same 401
  `Invalid credentials`; 5 non-text bodies → 401; 5 wrong passwords by EMAIL from one IP → locked, then the USERNAME (right password,
  same IP, any capitals) → 429 locked_out (V10: one counter); the security log names the real username. Timing medians (20 rounds,
  new IP each): unknown email 224 ms, known email + wrong pw 255, username + wrong pw 206, unknown username 209: every pair passes
  T-AUTH-3's rule. App: the Windows build compiled with 0 code errors; only the final copy of the .exe failed because the app was
  open on the user's PC (re-build after closing it). T-GOOG-9b updated to the user's choice "a" → `t_google` 16/16.)*

**F8e: housekeeping**
- [x] **Step 1:** pure moves into `account_rules.py`: `can_replace_squatter` → `is_unused_unactivated_account(user)`,
  `delete_user_account(user)`, with the callers updated. `cleanup.py` step 7: `UNACTIVATED_ACCOUNT_DAYS = 7`. Candidates are users
  with `security.activated=False`, `date_joined` older than 7 days and `last_login` empty; each one that passes
  `is_unused_unactivated_account` is deleted with `delete_user_account`; the count goes in as "Unactivated accounts older than 7 days".

  **Mini test** (audit DB, `cleanup_auth_rows`): 8 days old → removed. 6 days → kept. 8 days with a product → kept. 8 days activated
  → kept. 8 days staff → kept. 8 days with no security row → kept. `t_google` 16/16 (its squatter tests use the moved function).
- [x] **Step 2:** Privacy Policy §7 table, EN + FR: "An account whose email was never confirmed | Deleted 7 days after it was
  created (it can't hold any data)."
- [x] **Step 3 (dev data):** V6's categories part (check, then delete or list).
- *(✅ F8e DONE 2026-12-02. Step 1: the two functions cut out of `api_views.py` byte-exact (CRLF kept) and added to
  `account_rules.py` (the first renamed, body unchanged); callers updated (`decide_google_account` ×2, `account_delete`);
  `cleanup.py` step 7 + `UNACTIVATED_ACCOUNT_DAYS = 7`; the command's docstring lists it. `check` clean, pyflakes: no new names.
  Scratchpad `t_f8e_cleanup.py` 12/12: 8 days unactivated + empty → removed; kept: 6 days, a product, a market, a Google link,
  activated, staff, has signed in, no security row; the count is reported as "Unactivated accounts older than 7 days"; a second run
  removes 0; `account/delete/` still works through the moved helper. `cleanup_auth_rows` prints the new line. `t_google` 16/16 (its
  squatter tests use the renamed rule). Step 2: Privacy Policy EN + FR §7 rows added (drafts, no version change). Step 3: the 5
  owner-less categories (27 Samrio, 28 Pokemon, 29 Halloween, 30 Christmas, 33 Keychain) were used by 0 products → deleted on
  devcopy, then dev.)*

#### F8f (user's request 2026-12-02): new Google accounts choose their own username — APPROVED 2026-12-02, ✅ code DONE

Order in the stage becomes **F8a ✅ → F8b ✅ → F8c → F8f → F8e**. (The user's other request, signing in with username OR email on
the main Login, is exactly F8c, already planned.)

**Why.** Today a brand-new Google account gets an automatic username made from its email (V4). The person never chose it, so they
don't know it (they can't use it to sign in if they add a password later), and the name at the top left of the app looks random.
Password signups already type their own.

**Findings**
1. A new Google account already has to pass ONE screen before it can use the app: "One last step" (`/accept-terms`, G-g). Every
   inventory / market view is closed to it until then (`HasAcceptedTerms`), so the account isn't usable until this screen is done.
2. "First time" is already known on both sides: server `security.terms_version == ""`, app `AppState.TermsNeverAccepted`. Only new
   Google accounts are in that state (password signups agree to the terms at signup).
3. A rename is safe on the phone: the cache file is named by user **id** (`local_cache_{id}.db3`), not the username. The top-left
   name comes from `/me/`, and MainLayout redraws on `ProfileChanged` (`AppState.RefreshProfileAsync()`).
4. Old app versions never send a username, so they must keep working: they keep the suggestion.

**Decisions (my default in bold)**

| # | Decision |
|---|---|
| C1 | **The "One last step" page gets a Username box**, prefilled with the suggestion (the automatic V4 name), plus the same hint as Signup. Keep it or change it. The re-accept page ("We've updated our terms") never shows it. [a separate page would need a new route, a guard and a database column] |
| C2 | **`terms/accept/` takes an optional `username`, only on the FIRST acceptance** (`terms_version == ""`). Sent at a later re-accept → 400 `Your username can only be chosen when your account is created.` Left out → the suggestion stays (old apps). |
| C3 | **All or nothing:** the username is checked (`check_username`, then "taken by someone else, ignoring capitals") BEFORE anything is saved. Username + terms are saved in one transaction. Two people grabbing the same name at once → `That username is already taken.`, never a 500. Changing only the capitals of your own suggestion is allowed. |
| C4 | **After success the app refreshes the profile**, so the top-left name and the Account page show the chosen name straight away. |
| C5 | A `username_chosen` security-log event (from → to) when it differs from the suggestion. |
| C6 | **Not in this task: changing the username LATER** (Account & security). Easy to add later; it needs its own rules (how often, the old name freed). Say if you want it written down as a known issue. |
| C7 | Password signups: unchanged (they already type one). |

No migration. Files: `api_views.py` (`terms_accept`); app `Models/Account/AcceptTermsRequest.cs` (`Username`, left out of the JSON
when null), `IAccountService` + `AccountService.AcceptTermsAsync(string? username)`, `Components/Pages/AcceptTerms.razor`.

**Steps**
- [x] **Step 1 (server):** `terms_accept` per C2, C3, C5. **Mini test** (audit server, fake Google flow): a new Google account → choose
  `my.shop` → 200, `/me/` says `my.shop`, terms accepted. A bad name → 400, and NOTHING saved (terms still not accepted, name
  unchanged). A name taken in other capitals → 400. Own suggestion in other capitals → 200. No `username` → 200 with the suggestion
  kept. `username` on a re-accept → 400. Two new accounts choosing the same name at once → one 200, one 400, 0 × 500.
- [x] **Step 2 (app):** the box on AcceptTerms (only when `TermsNeverAccepted`), `FieldLimits.CheckUsername` before sending, the
  request field, the profile refresh after success. **Mini test:** Windows build 0 errors.
- *(✅ Steps 1–2 DONE 2026-12-02. Scratchpad `t_f8f_choose.py` 16/16 (new Google accounts via t_google's fake flow, terms/accept + me/
  over HTTP on 8002): choose a name → 200 + `/me/` shows it + terms accepted + `username_chosen` event {from, to}; 6 bad names → 400
  and NOTHING saved (still "never accepted", name unchanged); someone else's name in other capitals → 400 taken; own suggestion in
  other capitals → 200; no username → suggestion kept; username on a re-accept → 400 and name unchanged; re-accept without one still
  200; a password account sending one → 400; 10 rounds of two new accounts grabbing the same name at once → one 200, one 400, the loser
  saved nothing, 0 × 500. App compiled with 0 code errors (the .exe copy was blocked again: the app was open). Note: if a background
  profile refresh is already running when the name is chosen, the top-left name catches up at the next page change (AppState skips a
  second refresh while one runs).)*
- [ ] **Step 3 (your test, needs a Google account not yet used with the app):** Continue with Google → "One last step" shows a
  Username box with a suggestion → change it → Home, top-left shows your name → sign out, Continue with Google again → same name.

**Stage 8 finish:** audit DB rebuilt, whole suites: `t_auth` (T-AUTH-4, 6, 7, 15 FAIL → PASS; T-AUTH-5 and T-AUTH-11 still FAIL,
Stage 9), `t_google` 16/16, `t_api` only T-RACE-7 + T-RL-2, `t_race_strong` PASS. Notes: flow doc `auth/03-auth-flow-explained.md`
new §18 "Usernames and email" (rules, sign-in by email, one finder, cleanup), `limits-table.md`, decisions-log, project-status.
- *(✅ STAGE 8 FINISHED 2026-12-02. Old audit server on 8001 stopped (user's OK) + Claude's 8002; `inventory_audit` dropped and rebuilt
  from every migration (up to 0038) + `createcachetable`; a fresh audit server ran the suites and was stopped afterwards (old
  `results.jsonl` copied to the scratchpad, then cleared). Results: **`t_auth` 29 PASS / 2 FAIL (T-AUTH-5 = F8d, T-AUTH-11 = F9b, both
  Stage 9)**: T-AUTH-4, 6, 7, 15 now PASS. `t_race_strong` PASS. `t_api`: only T-RACE-7 (F10a) + T-RL-2 FAIL (known), T-IN-1 / 3 / 6
  and every T-RACE / T-AZ / T-FILE PASS. **`t_google` 16/16.** T-AUTH-7 failed on the first full run with 429 `too_many_codes`: the
  test, not the code (T-2FA-9 uses up alice's 10 daily codes just before it; every other alice test already reset her counts since
  F7b). `t_auth.py` now calls `lib.clear_code_limits` before it and expects `code_required` → PASS on the re-run. Notes: flow doc §18
  written (+ §15's username row), `05-suggested-tests.md` gains **B18 (UN-1 … UN-28)** and **F8 (UA-1 … UA-8)** (user: "write out
  tests that could be written later") and marks SU-8/9/10/12/13 fixed; F8d + the signup non-text fix written into Stage 9 (F9a);
  retest README updated. Dev media: 3 files no row pointed at (2 old pattern PDFs on product 52, 1 photo of the deleted JayTest)
  deleted (user's OK).)*

**Then YOUR app test** (short): sign up with `bad name!` → the rule message before anything is sent. Sign in with your EMAIL →
code. Sign in with your username in lowercase → code. The Account page shows "You can sign in with Jayden or your email".

---

## Stage 9: Verify email with a code (W8)

> **Added 2026-12-02 (end of Stage 8):**
> - **F8d moved here** (decision V11): do it right AFTER F9a, because its decoy must copy F9a's new signup reply exactly. Task text
>   is still under Stage 8 ("Task F8d"). Until then signup says "That email can't be used" for an existing email (T-AUTH-5 FAIL).
> - **F9a must also fix (user, 2026-12-02):** `api_signup` crashes with a 500 when `email` or `password` / `password_confirm` is
>   sent as a list or number (`(… or '').strip()` and the password rules expect text). Proven on the audit server. Same kind of bug
>   F8c fixed in `api_login`. The app always sends text, so only someone going around the app can hit it. While F9a rewrites signup:
>   a non-text email → the normal "That doesn't look like an email address."; a non-text password → treated as empty (the normal
>   password-rule sentence). Mini test: both bodies → 400, no 500.
> - Stage 8 also changed what F9 builds on: usernames have rules (`account_rules.check_username`), emails are found ONLY through
>   `account_rules.find_user_by_email`, sign-in accepts username or email (`username_for_sign_in`), and "One last step" can set the
>   username of a new Google account (F8f). Migration numbers: F9b's is **0039**.

### Task F9a: Signup sends a code; the code page finishes it

**Files:**
- Modify: `inventory/api_views.py`: `api_signup` (creates the account unactivated, `start_login_code(user, purpose="verify_email")`, replies `{"status": "code_required", "challenge_token", "email_hint", "resend_in", "verify_email": true}`, 201); `find_open_login_code(raw_challenge, purposes: list[str])` (the existing callers in `password_set`, `password_reset`,
  `account_delete` pass a one-item list, e.g. `["password_reset"]`); `login_verify` + `login_resend` accept purposes `["login", "verify_email"]`; a right `verify_email` code marks the account activated then signs in (D6); `api_login` on an unactivated account with the right password → new `verify_email` code + the same `code_required` reply (instead of 403)
- Modify: `send_login_code_email` (wording for `verify_email`)
- Flow doc: `auth/03-auth-flow-explained.md` (signup section rewritten)

- [ ] **Step 1:** Server.
- [ ] **Step 2: Mini test.** Signup → code email → `login/verify/` → token + activated. Sign-in on an unactivated account → new verify code. The W1/W6 rules apply (≤ 5 tries, caps).

### Task F9b: Remove the activation link

**Files:**
- Delete: `ActivationLink` model (migration `0039_…`), `send_activation_email`, `resend_activation` view + URL (`api_url.py:20`), exempt name in `checks.py`, references in `cleanup.py`
- Modify: `activate_account` → a tiny page "This link is no longer used. Open the app and sign in to get a code." (kept for a few months for old emails)

- [ ] **Step 1:** Remove.
- [ ] **Step 2:** Old link page.
- [ ] **Step 3: Mini test.** T-AUTH-11 → HEAD/GET on an old link changes nothing.
- [ ] **Step 4: Mini test (Review Focus 5).** An account created before the change (unactivated, old link) → signing in gives a code → activated.

### Task F9c: App uses the code page for signup

**Files:** Modify `Services/Account/AuthService.cs` (`SignupAsync` keeps the challenge like `LoginAsync`; remove `ResendActivationAsync`; `LoginAsync` handles `verify_email`), `Components/Pages/Signup.razor:141` (→ `/verify-code`), `Components/Pages/Login.razor:125` (not_activated branch removed), `Components/Pages/VerifyCode.razor` ("Verify your email" wording when `verify_email`), `Components/Routes.razor:24` (remove `/check-email`); delete `Components/Pages/CheckEmail.razor`, `ResendActivationRequest`

- [ ] **Step 1 + Mini test:** Windows + Android: sign up → code page → right code → Home. Wrong code ×5 → back to Login. Leave and come back → sign in → code.

### F9 REVISED (2026-12-02, after reading the code) — APPROVED 2026-12-02 (all defaults)

Model: **Opus, medium**, one chat. Order stays **F9a → F8d → F9b → F9c**. Same way of working as Stage 8: Claude applies the code
and sends every snippet (what, where, why); each step ends with a mini test on the audit DB / audit server first; migrations go
audit → devcopy → dev.

#### What we're building, in plain words

Today: signup makes an account that can't be used yet and emails a **link**. Tapping the link (in a browser) activates the account,
then the user goes back to the app and signs in, which emails a **code**. Two emails, two different kinds of proof, a browser trip.

After Stage 9: signup emails a **code** straight away and the app opens the code page it already has. The right code proves the
inbox, activates the account **and signs in**, all in one go. The link, its table, its email and its "resend" button are removed.
An account that never got its code (closed the app, lost the email) just signs in later: the right password sends a new code.

#### Findings from reading the code (read-only, nothing changed)

1. `start_login_code` / `login_verify` / `login_resend` already do everything a verify code needs (hashing, 5 tries, 10 minutes,
   one email a minute, at most 5 emails, F7b budgets). Only two things are missing: they only look for `purpose="login"`, and
   resend always words the email as a "sign-in code" (it never passes the purpose).
2. `password_reset` **already** marks an unactivated account as activated (the reset code proved the inbox). Verify-by-code is
   the same idea, so nothing new in the rules.
3. Signup sends its email **synchronously** today (the reply waits for the mail server). F8d's decoy sends nothing, so a slow real
   reply vs. a fast decoy reply would give the secret away. Signup must send in the background (A10f), like forgot-password.
4. Signup checks "email already has an account" **before** the password and Terms checks. With a decoy, that order leaks: existing
   email + weak password → decoy 201, new email + weak password → "password too short" 400. The email check must come **last**.
5. **The decoy problem (affects F8d and forgot-password today).** A decoy challenge that matches nothing answers the first code
   with "This code has expired. Please sign in again." A real new account answers "That code isn't right. 4 tries left." So one
   extra request (type `000000`) tells a stranger whether the email has an account, which undoes F8d. `password_forgot` has the
   same hole since A9c.
6. The app already handles a `code_required` reply from `login/` by opening `/verify-code`. So once the server sends a verify code
   on sign-in, the app's **Login** page works without any app change. Only Signup, the Check Email page and the wording need F9c.
7. The audit scripts' `lib.make_user` signs up and then **opens the activation link from the email**. F9a breaks it, so it must
   read the code instead (otherwise every suite stops at its first user). `T-AUTH-12` expects the old 403.
8. Wrong sign-in codes feed F7b (warning email at 3, pause at 10). Those emails say "someone typed your password correctly". For a
   verify code that wording is wrong, and the only person who can guess is whoever created the account.
9. Leftovers of the link: `ActivateThrottle` + the `auth_activate` rate in settings, `api_resend_activation` in `checks.py`, the
   expired-links row in `cleanup.py`, the import in `api_views.py`, comments in `models.py` / `send_in_background` / `simple_page`,
   and the Privacy Policy (EN + FR §3.2 "activation links … 24 hours", and §4 "Emails: … activation").
10. Migration numbers: 0038 is the latest. The note at the top of Stage 9 says 0039 for F9b, V13 says 0040. With X11 below,
    **0039 = decoy table (F8d), 0040 = remove ActivationLink (F9b), F10a's = 0041.**

#### Decisions (my default in **bold**; what it costs if wrong in brackets)

| # | Decision |
|---|---|
| X1 | **Signup reply:** 201 `{"status": "code_required", "challenge_token", "email_hint", "resend_in": 60, "verify_email": true}`. The code email goes in the **background** (finding 3). [a mail-server failure isn't shown at signup; it wasn't before either: the user taps Resend] |
| X2 | **Signup checks in this order:** username rules → username taken → email present / looks like an email → password rules → Terms → 18+ → **"email already has an account" LAST** (finding 4). "That username is already taken." stays: a username has to be unique and the person needs to know. [none] |
| X3 | **Non-text fix:** email not text → "That doesn't look like an email address."; missing / empty → "Email is required."; `password` / `password_confirm` not text → treated as `""` (the normal password-rule sentence). Never a 500. [none] |
| X4 | **Sign-in on an unactivated account with the right password** → the same steps as a normal sign-in (has an email, not paused, budget), then a `verify_email` code and the 200 `code_required` reply with `"verify_email": true`. Replaces the 403 `not_activated`. It only happens AFTER the right password, so it reveals nothing. [none] |
| X5 | **`find_open_login_code(raw_challenge, purposes)` takes a list.** `login_verify` + `login_resend` pass `["login", "verify_email"]`; set-password / reset / delete pass their one purpose (`["password_reset"]` …). [none] |
| X6 | **Right `verify_email` code** → used up (F2 `use_once`) → `activated = True`, `activated_at`, log `account_activated` with `{"how": "email_code"}` → signed in (normal token reply). Already activated meanwhile (e.g. a reset)? Just sign in. [none] |
| X7 | **Wrong `verify_email` codes:** the 5 tries per challenge and the `code_failed` log row as today, but **not** the F7b warning / pause (finding 8). Guessing is still capped: 10 code emails a day × 5 tries = 50 guesses a day (about 1 in 20,000). [if you want them counted: one word in `user_limits.wrong_sign_in_codes`] |
| X8 | **Budget:** verify codes share the 10-a-day account-code budget (same as sign-in). Signup counts its first email too. `login_resend` passes the row's purpose to the budget and to the email (finding 1). [none] |
| X9 | **Verify email wording:** subject "Your {APP_NAME} code to verify your email: 123456"; "Welcome to {APP_NAME}! Your code to verify your email is: …"; "It expires in 10 minutes. Didn't sign up? You can ignore this email: the account can't be used without this code." [wording only] |
| X10 | **F8d: an email that already has an account** (activated or not) → **the same 201 reply** (decoy challenge, `email_hint` of the typed email, no account made) + at most **one** notice a day to the owner. Also when the database refuses a parallel duplicate (the IntegrityError on `email_key`). [none] |
| X11 | **A decoy that acts like a real code (finding 5).** New small table `DecoyChallenge` (challenge hash, tries, emails sent, last sent, expires; **no user**). With a decoy challenge, `login/verify/` answers "That code isn't right." with 4, 3, 2, 1 tries left, then "Too many wrong codes. Please sign in again."; `login/resend/` gives the same 60-second waits / 5-email limit / `resend_in` as a real one, but sends nothing; after 10 minutes it "expires" like a real one. The right code doesn't exist, so it can never verify. Cleanup deletes old rows. Migration **0039**. [one small table + one `if` in verify and resend. If no: decoys match nothing like forgot-password today, and the leak goes to `known-issues.md`] |
| X12 | **Forgot-password uses the same decoy** (`password_forgot` makes a `DecoyChallenge`; `password_reset` answers "That code isn't right." for it, after the new-password check as today). Same hole, same fix, two small edits. [if no: written to `known-issues.md`] |
| X13 | **Same time for both replies:** the decoy path also hashes the typed password once (`make_password`, the slow part of creating an account), and both the real code and the notice are sent in the background. [none] |
| X14 | **The owner's notice:** subject "Someone tried to sign up with your email"; body: someone tried to create a new {APP_NAME} account with this address; you already have one, so nothing was made; if it was you, sign in with your username (**shown**) or this email; forgot your password → "Forgot password?" on the sign-in screen; if it wasn't you, ignore this. At most one per account per 24 hours, counted from an AuthEvent row (`signup_attempt_notice_sent`, the F7b way). [if you'd rather not show the username in the email, say so] |
| X15 | **F9b: the old link page.** `activate/<secret>/` stays for a few months, answers GET and HEAD with a tiny page "This link is no longer used. Open the app and sign in: we'll email you a code." It **never touches the database**, so nothing can change (T-AUTH-11). Removed with it: `ActivationLink` (migration **0040**), `send_activation_email`, `resend_activation` + its URL, `ActivateThrottle` + the `auth_activate` rate, the `checks.py` name, the cleanup row, the leftover comments. A `known-issues.md` line: remove the old link page around 2027-03. [none] |
| X16 | **Privacy Policy EN + FR:** "activation links" removed from the one-time codes line and the emails line. Drafts, so no version change (like V12). [none] |
| X17 | **F9c app:** `SignupAsync` keeps the challenge exactly like `LoginAsync` (one small shared private method, so both read the same); `AuthStatusResponse.VerifyEmail`; the code page says **"Verify your email"** / "We emailed a 6-digit code to X. Enter it to finish creating your account." when `verify_email`, else as today. Removed: `CheckEmail.razor`, `/check-email`, `ResendActivationAsync`, `ResendActivationRequest`, `PendingActivationUsername` / `EmailHint`, the 403 branch in `LoginAsync` and in `Login.razor`. [none] |
| X18 | **Audit scripts:** `lib.make_user` → signup → code from the email → `login/verify/`. `T-AUTH-12` expects right password → 200 `code_required` + `verify_email`. `T-AUTH-11` → GET / HEAD on an old link changes nothing. New checks listed in the steps (`T-VER-1…`). [none] |
| X19 | **Between F9a and F9c the dev app's Signup goes to the old Check Email page** (no link will come). Signing in from the Login page already works (finding 6). No production users yet, so nothing else to protect. Test the app after F9c. [none] |

Unchanged: every other reply shape; per-IP limits; axes; F7b numbers; the Google flows (Google already proves the email); the
5 tries / 10 minutes / 60 seconds / 5 emails per code.

#### Steps (each ends with a mini test)

**F9a: signup sends a code** (server only)
- [x] **Step 1:** `find_open_login_code(raw_challenge, purposes)` (X5) + the 5 callers. **Mini test:** sign-in, set password,
  reset, delete still work (`t_auth` T-2FA-* + reset tests PASS); a reset challenge sent to `login/verify/` → "expired".
- [x] **Step 2:** `send_login_code_email` gets the `verify_email` wording (X9); `login_resend` passes `row.purpose` (X8).
- [x] **Step 3:** `api_signup` rewritten: non-text fix (X3), order (X2), create the account, budget, `start_login_code(user,
  "verify_email", in_background=True)`, the X1 reply. (For now an existing email still gets "That email can't be used": F8d.)
  **Mini test:** email as a list / number and password as a list / number → 400 with the X3 sentences, no 500; good signup → 201
  `code_required`, one email "verify your email", account NOT activated yet.
- [x] **Step 4:** `login_verify` activates on a right `verify_email` code (X6), no F7b counting for it (X7); `api_login` sends a
  verify code to an unactivated account (X4). **Mini test (T-VER-1…5):** signup → code → `login/verify/` → token + activated +
  `account_activated` row; wrong code ×5 → start again, no warning email; unactivated sign-in → new verify code, the older one dead;
  resend → "verify your email" wording; budget used up → `too_many_codes`.
- [x] **Step 5:** audit scripts: `lib.make_user` + `T-AUTH-12` (X18). Run `t_auth`: everything PASS except T-AUTH-5 + T-AUTH-11.
  Notes: flow doc §10 rewritten, `project-status.md`, `decisions-log.md`.
  **Done 2026-12-02:** `t_verify.py` T-VER-0, 1, 1b, 2, 3, 4, 5, 9 all PASS; `t_auth` only T-AUTH-5 FAIL (T-AUTH-11 PASS is hollow
  until F9b); `t_google` 16/16; `t_race_strong` PASS.

**F8d: signup never reveals an existing email**
- [x] **Step 1:** `DecoyChallenge` model + migration **0039** (audit → devcopy → dev) + cleanup row. **Mini test:** migrate,
  `cleanup_auth_rows` deletes a decoy older than a day.
- [x] **Step 2:** helpers `start_decoy_challenge()` / `find_open_decoy(raw)`; the decoy branch in `login_verify`, `login_resend`,
  `password_reset`; `password_forgot` uses it (X11, X12). **Mini test (T-VER-6…8):** forgot-password for an unknown email → code
  `000000` ×5 → the same 4…1 tries left and the same last message as a real reset challenge; resend at once → the same 429 wait.
- [x] **Step 3:** `api_signup`: existing email (also in other capitals / spaces, and the parallel IntegrityError) → decoy + the
  same reply (X10, X13) + notice once a day (X14). **Mini test:** T-AUTH-5 PASS (same status + same keys as a new email); the
  owner gets one notice, a second try the same day sends none; the decoy never verifies; the two replies take about the same time
  (10 of each, averages printed).
  **Done 2026-12-02:** `t_verify.py` T-VER-6, 7, 8, 10, 11, 12 + T-AUTH-5 PASS (real vs decoy replies identical; 254 vs 245 ms);
  `t_auth` all PASS; `t_google` 16/16; `t_race_strong` PASS. 0039 applied audit → devcopy → dev.

**F9b: remove the activation link**
- [x] **Step 1:** remove everything in X15, migration **0040** (audit → devcopy → dev). `manage.py check` clean.
- [x] **Step 2:** the old link page + Privacy Policy EN + FR (X16).
- [x] **Step 3: Mini test.** T-AUTH-11 rewritten → HEAD and GET on an old link: the "no longer used" page, account not activated.
- [x] **Step 4: Mini test (Review Focus 5).** An unactivated account made before the change → signing in gives a verify code →
  right code → activated and signed in.
  **Done 2026-12-02:** 0040 applied audit → devcopy → dev; T-AUTH-11 rewritten → PASS; T-VER-13 (real old link, one-off) PASS;
  `t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` only T-RACE-7 + T-RL-2. Also removed
  `PUBLIC_API_BASE` (only the link used it). KI-F9b: remove the old link page around 2027-03.

**F9c: the app uses the code page for signup** (X17)
- [x] **Step 1:** `AuthStatusResponse.VerifyEmail`; `AuthService`: the shared "keep the pending code" method, `SignupAsync` keeps
  the challenge, `IsVerifyingEmail` for the page, the activation leftovers removed (+ `IAuthService`).
- [x] **Step 2:** `Signup.razor` → `/verify-code`; `Login.razor` not_activated branch removed; `VerifyCode.razor` wording;
  `Routes.razor` without `/check-email`; delete `CheckEmail.razor` + `ResendActivationRequest.cs`. App compiles, 0 errors.
- [ ] **Step 3 (user, Windows + Android):** sign up → "Verify your email" → right code → Home. Wrong code ×5 → back to sign in.
  Sign up, close the app, sign in → code page → right code → Home. Sign up again with the same email → the same code page, no
  code arrives, the owner inbox gets the notice.
  **Code done 2026-12-02:** Windows build 0 errors. Step 3 waits for the user's tests.

**Stage 9 finish:** audit DB rebuilt, whole suites (`t_auth` all PASS incl. T-AUTH-5 + 11; `t_google` 16/16; `t_api` only the
known T-RACE-7 + T-RL-2; `t_race_strong`), retest README updated, flow doc §10 + §11 + §17, `known-issues.md` (old link page),
`project-status.md`, `decisions-log.md`.
**✅ Done 2026-12-02:** audit DB dropped + rebuilt from 40 migrations. `t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16,
`t_race_strong` PASS, `t_api` 16 PASS / 3 INFO / only T-RACE-7 + T-RL-2 FAIL. A-5 and A-8 closed. Flow doc: §10 rewritten (signup,
decoys, app side), §14 forgot-password decoy; §11 and §17 needed no change (sign-in codes and budgets work as before; a verify code
shares the sign-in budget, written in §10). The user's F9c app tests (Step 3) are still open.

---

## Stage 10: Smaller hardening (W10)

### Task F10a: Idempotency keys bound to one request

**Files:** Modify `inventory/models.py` (`ProcessedRequest.method`), migration `0040_…`, `inventory/idempotency.py` (key must be ≤ 64 characters and look like a UUID → else 400; same key with a different method or path → 422 `"This request id was already used for something else."`).

- [ ] **Step 1 + Mini test:** T-RACE-7 → 422; T-RACE-6 still PASS; app outbox replays unchanged (it sends UUIDs).
  **Added 2026-12-01 (found in F5b Step 5):** T-RACE-6 is FLAKY today, about 1 round in 7: 6 parallel requests with the same key,
  one of them answers 400 `"X" already exists as a category.` instead of replaying the winner's 201 (the category IS made only
  once). Cause: `idempotent` looks the key up BEFORE doing the work and only stores it AFTER, so a request that looked just before
  the winner committed reaches the duplicate check just after it. Fix in F10a: claim the key first (insert the key row before the
  work, a second request with the same key waits for / replays the first). Probe script idea: 6 threads, same key, 100 rounds,
  expect 0 non-2xx (scratchpad `t_race6_probe.py` from that chat; re-create from this description). Does NOT happen with the app's
  sync engine (it sends one request at a time), only with truly parallel retries. **UPDATE 2026-12-01: FIXED in F5x** (`idempotency.py` now re-checks the key after a non-2xx answer;
0 bad rounds in 300 vs 19–29 % before). F10a keeps only the T-RACE-7 part (same key on a DIFFERENT endpoint → 422) and the key-format check.

### ~~Task F10b: CSV endpoints~~ — skipped (D9: CSV gets its own rework)

When the CSV rework is planned, carry over: **B-7** (export: 45 s / 9,000+ queries at 20k products, load categories and
subcategory together with the products) and **B-11** (import: size cap, non-UTF-8 → 400 not 500, no raw database errors in replies,
one transaction, idempotent). Until then both endpoints stay live as they are; the app doesn't call them.

### Task F10c: Upload throttle

**Files:** Modify `settings.py` (`'file_upload': '60/hour'`), `inventory/api_views.py` (`UploadThrottle(UserRateThrottle)` scope `file_upload` on `upload_product_image`, `add_pattern`, `add_pattern_files`).

- [ ] **Step 1 + Mini test:** 61st upload in an hour → 429 with wait time; the app's photo upload shows the friendly message.

### Task F10d: Token only for the API host; no absolute image addresses

**Files:** Modify `Http/AuthHeaderHandler.cs` (add the header only when `request.RequestUri.Host` equals the API host from `ApiConfig.BaseUrl`), `Services/offline/ImageCacheService.cs:220-227` (`ToFullUrl` refuses absolute addresses: logs and returns null; caller treats as "no image").

- [ ] **Step 1 + Mini test:** normal app use unchanged (photos load); a fake absolute address in the cache → no request sent, a log line says why.

### Task F10e: Pin the NLog network target

**Files:** Modify `Blazor_Maui_Inventory_webapp.csproj` (`NLog.Targets.Network` to the version actually resolved, or Debug-only if only Logazmic uses it).

- [ ] **Step 1 + Mini test:** `dotnet list package` → no NU1603 warning; Debug build still logs to Logazmic; Release build has no network log target.

### F10 REVISED (2026-12-02, after reading the code) — APPROVED 2026-12-02 (all defaults) — ✅ DONE 2026-12-02 (Y7 changed while building, see decisions-log)

The order stays **F10a → F10c → F10d → F10e**. We work the same way as Stage 9: Claude applies the code and sends every snippet
(what, where, why), and each step ends with a mini test. Server tests run on the audit DB / audit server (8001) first. There is no
migration in this stage if Y1 is accepted.

#### What we're building, in plain words

Four small locks, each closing one low-risk hole the audit found:
- **F10a:** a request id (`Idempotency-Key`) can only ever replay the reply **for the same endpoint**. Today, if a key that made a
  category is sent again to "make a subcategory", the server replays "category made" and the subcategory is silently never made.
- **F10c:** a per-user cap on photo and pattern uploads, because each one costs real CPU (the K2 compression).
- **F10d:** the login token is only ever sent to **our** server. Today, if a photo address in the cache were a full `https://other-site/...`
  address, the app would download it and send the token along with it.
- **F10e:** the NLog network package version is written down as the one we actually use, and it's left out of the released app.

#### Findings from reading the code (read-only, nothing changed)

1. `idempotency.py` looks the key up in **three** places (the first check, the parallel-race branch, and F5x's "look again after a
   no"). All three replay `previous` without checking which endpoint it was for. So all three need the same check: one small
   helper used three times.
2. `ProcessedRequest` already stores `path` ("handy when debugging"). Nothing compares it yet.
3. **Every `@idempotent` view accepts exactly ONE method** (`@api_view(['POST'])`, `['PUT']` or `['DELETE']`), and DRF answers
   a wrong method with 405 *before* `@idempotent` runs. Paths are also action-named (`.../image/` vs `.../image/remove/`). So
   **the path alone already tells two endpoints apart**, and the plan's new `method` column + migration would never change an answer (Y1).
4. The app's keys are `Guid.NewGuid().ToString()` (`OutboxService.cs:25`), so they always look like
   `3f2b…-…` (36 characters). The audit scripts send `str(uuid.uuid4())`, the same shape.
5. If the app ever got a 422, `SyncEngine` would treat it like any other 4xx: the change becomes a Sync Issue with the server's
   sentence. That's the right outcome (it would mean an app bug reused a key), so **no app change for F10a**.
6. Uploads (`upload_product_image`, `add_pattern`, `add_pattern_files`) are **only** sent by the outbox (`SyncEngine.cs:638`, `:647`).
   No page uploads directly, so a 429 is never shown on a page. `SyncEngine` already handles 429: it keeps the change, writes
   "Too many requests right now. Will retry." and **stops this round** (the next tick tries again). Nothing is lost.
7. ⚠️ Because of 6, an upload that hits the limit **holds up the whole queue behind it** (sales, edits...) until the limit lets it
   through. DRF's limit is a sliding hour. After the 60th upload, one more gets through each time the oldest one turns an hour old,
   so with 60/hour the rest of the queue moves about once a minute. Realistic case: you add 80 products with photos offline at
   home, then go online. That's why Y3 proposes a higher number than the plan's "e.g. 60/hour".
8. `@throttle_classes([...])` **replaces** the default list (`UserRateThrottle`, 1000/hour). `FileDownloadThrottle` does that on
   purpose (downloads get their own budget). Uploads should count towards **both** limits, so the list is `[UserRateThrottle, UploadThrottle]`.
9. Throttles run before the view, so before `@idempotent`. A retried upload whose first reply was lost still counts once. That's fine.
10. Photo **and** pattern-file downloads both go through `ImageCacheService.DownloadImageAsync` → `ToFullUrl` (pattern files via
    `ProductService.OpenPatternFileAsync` → `GetLocalFileAsync`). It's the only raw download in the app, so one fix covers both.
    The server only ever hands out relative addresses (`/api/files/product-image/12/….webp`, serializers K1).
11. `AuthHeaderHandler` adds the token to **every** request. The 401 branch then reacts "only if we actually SENT a token". Once the
    token is skipped for other hosts, that check has to look at "did we send it", not "do we have one".
12. `NLog.Targets.Network` asks for **5.3.5**, which doesn't exist, so NuGet picks **6.0.0** instead (`obj/project.assets.json`).
    That's the NU1603 warning. The only code that uses it is inside `#if DEBUG` (`LogService.cs`: Logazmic). The Release build
    already has no network target, but the package still ships inside the released app. The comment at the top of `LogService.cs`
    also says 5.3.5.
13. Migration numbers: the latest is **0040**. If Y1 is accepted, Stage 10 has no migration and F11 takes **0041** (as the plan already says).

#### Decisions (my default in **bold**; what it costs if wrong in brackets)

| # | Decision |
|---|---|
| Y1 | **No `method` column, no migration: compare the saved `path` only** (finding 3). [if a future view ever accepts two methods on one path AND gets `@idempotent`, a key reused across those two could replay. A comment in `idempotency.py` says so; adding the column later is one small migration] |
| Y2 | **Key rules:** at most 64 characters **and** Python's `uuid.UUID(key)` can read it; otherwise 400 `{"error": "This request id isn't valid.", "code": "invalid_request_id"}`, and nothing is done. No key at all still works as before (the view just runs). [an old app version sending non-UUID keys would get 400s: there is none, the app always used Guids] |
| Y3 | **Upload limit = 200 an hour per user** (not 60), 429 with the usual "Please wait N minutes" + `resend_in` (finding 7). Each photo is roughly 0.5 s of CPU, so 200/hour is still small, and the 1 GB quota (K2) already caps storage. [if you'd rather keep 60: one number in settings. The cost is the queue stall in finding 7] |
| Y4 | **Same key, different endpoint → 422** `{"error": "This request id was already used for something else.", "code": "request_id_reused"}`, in all three places from finding 1. Same key + same endpoint → replay exactly as today. [none] |
| Y5 | **F10d host check compares scheme + host + port** (`GetLeftPart(UriPartial.Authority)`) against `ApiConfig.BaseUrl`, not only the host as the plan said. It's the same one line, and stricter (e.g. `http://127.0.0.1:9999` isn't our server). Token skipped → a Warn log line naming the address. [none] |
| Y6 | **`ToFullUrl` only accepts addresses that start with a single `/`** (`/api/files/...`), not just "refuses `http(s)://`". So `//evil.com/x`, `ftp:`, `javascript:` etc. are refused too. Refused → a Warn log line, nothing downloaded, and the caller treats it as "no image" / "Couldn't download this pattern". [none] |
| Y7 | ⚠️ *Changed while building (2026-12-02): pinned, but NOT Debug-only, see decisions-log.* **F10e: pin `NLog.Targets.Network` to 6.0.0** (the version running today, so nothing changes) **and load it only in Debug builds** (`Condition="'$(Configuration)' == 'Debug'"`). The released app no longer ships it. The `LogService.cs` comment is fixed too. [if a Release build ever needs Logazmic: remove the condition] |

#### Steps

**F10a: request id bound to one endpoint** (server). Files: `inventory/idempotency.py` only. Flow doc: `cache-flow-complete.md`
(the idempotency part).
- [ ] Step 1: `is_valid_request_id(key)` (≤ 64 characters + `uuid.UUID`). The wrapper checks it first → 400 (Y2).
- [ ] Step 2: `answer_from_saved(previous, request)`: if `previous.path != request.path` → 422 (Y4), else replay. All three lookups
  use it (finding 1). `create(...)` is unchanged (it already saves `path`).
- [x] Mini test (audit server): `t_api.py` → **T-RACE-7 PASS** (422 + the subcategory sentence never shows "Idem Cat"), T-RACE-6 PASS,
  the rest unchanged. Extra probe (scratchpad): key `abc` → 400; a 65-character key → 400; no key → normal 201; the same UUID twice on
  the same endpoint → the same 201 replayed; the same UUID on a different endpoint → 422 and nothing made; 6 parallel requests with the
  same key → 1 made, all 2xx. App: no change (finding 5). Your app check: add a category and sell something online → normal.

**F10c: upload limit** (server). Files: `settings.py` (`'file_upload': '200/hour'`), `api_views.py` (`UploadThrottle(UserRateThrottle)`,
scope `file_upload`, next to `FileDownloadThrottle`; `@throttle_classes([UserRateThrottle, UploadThrottle])` on the three upload views,
finding 8).
- [x] Mini test (audit server, rate temporarily set to `3/hour` through the environment or a test setting, then put back): the 4th
  upload → 429 "Too many attempts. Please wait … minutes" + `resend_in`; a normal API call still works; a download still works. Then
  the app part: none needed (finding 6). The outbox already keeps a 429'd upload and retries it.

**F10d: token only for our server** (app). Files: `Http/AuthHeaderHandler.cs` (`IsOurServer(request)`, `sentToken` instead of
`token` for the 401 branch, finding 11), `Services/offline/ImageCacheService.cs` (`ToFullUrl` → `string?`, Y6; `DownloadImageAsync`
returns false + logs when it's null). Flow doc: `cache-flow-complete.md` (image cache part).
- [x] Mini test: Windows build 0 errors. App: photos on Home / Edit Product load, a pattern file opens (normal use unchanged). Throwaway
  check (scratchpad console, like `limitcheck`): `ToFullUrl` rules for `/api/files/x.webp` ✓, `https://evil.com/x` ✗, `//evil.com/x` ✗,
  `ftp://x` ✗, `x.webp` ✗; the host check for our base URL ✓, `http://127.0.0.1:9999/` ✗, `https://example.com/` ✗.

**F10e: NLog package** (app). Files: `Blazor_Maui_Inventory_webapp.csproj` (Y7), `Services/Logging/LogService.cs` (comment only).
- [x] Mini test: `dotnet list package` + a Debug build → no NU1603; a Release build (Windows) → 0 errors (proves nothing outside
  `#if DEBUG` needed the package); you: a Debug run still shows lines in Logazmic.

**Stage 10 finish:** run every suite on the audit DB once (`t_auth`, `t_verify`, `t_google`, `t_race_strong`, `t_api`). Expected:
the same as the Stage 9 finish except **T-RACE-7 now PASS** (only T-RL-2 left in `t_api`). Then update `project-status.md`,
`decisions-log.md`, the flow docs, and mark A-19 / B-12 / B-17 / T-RACE-7 in the findings log. F11 + F12 follow in the same chat
(the guide says F10–F12 can share one).

**✅ Stage 10 finish (2026-12-02):** audit DB dropped and rebuilt from all 40 migrations (+ `createcachetable`). `t_auth` 31/31,
`t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` 17 PASS + 3 INFO, only T-RL-2 FAIL (accepted, B-6). Closed: B-5
(T-RACE-7), B-12 (rate-limit half), A-19, B-17. Not run: `t_volume.py` (performance only, nothing in Stage 10 touches lists / sync).

---

## Stage 11: Terms acceptance history (W11)

### Task F11: Append-only acceptance table

**Files:**
- Modify: `inventory/models.py` (`TermsAcceptance`: user FK CASCADE, `version`, `accepted_at`, `ip_address`, `confirmed_18_plus`, `how` = `signup` / `google_first_time` / `re_accept`)
- Create: migration `0041_…` (+ backfill one row per existing acceptance in `UserSecurity`)
- Modify: `inventory/api_views.py` (`api_signup`, `terms_accept` add a row; `account_export` includes the history), `inventory/admin.py` (read-only like AuthEvent)
- Flow doc: `legal/01-legal-security-audit-plan.md` data map (one line)

- [x] **Step 1 + Mini test:** (done as F11 REVISED below) accept twice → 2 rows; export lists both; delete account → 0 rows; `HasAcceptedTerms` query count unchanged (still reads `UserSecurity`).

### F11 REVISED (2026-12-02, after reading the code) — APPROVED 2026-12-02 (all defaults Z1–Z7) — ✅ DONE 2026-12-02

We work the same way as Stages 9–10: Claude applies the code and sends every snippet (what, where, why), and each step ends
with a mini test. Server tests run on the audit DB first; the migration goes audit → devcopy → dev. **No app change in this stage.**

#### What we're building, in plain words

Today the server keeps only the **latest** "I agree" for each account (4 columns on `UserSecurity`). When we change the Terms
and someone accepts the new version, the old acceptance is overwritten, so we can no longer show what they agreed to before.
F11 adds a small **history table**: every time someone agrees, one new row is added and never changed. The 4 columns on
`UserSecurity` stay as they are: they're still the quick "has this person accepted the current version?" check that runs on
every inventory / market request, so that check doesn't get any slower.

#### Findings from reading the code (read-only, nothing changed)

1. Only **two places** record an acceptance: `api_signup` (inside the `transaction.atomic()` that creates the user + security
   row) and `terms_accept` (inside the `transaction.atomic()` that also saves an F8f username). Both call `timezone.now()` and
   `get_client_ip(request)` once for the record. Nothing else writes the 4 terms columns.
2. `decide_google_account` creates a new Google account with `terms_version=""` on purpose (G-g): **no consent yet**, so no
   history row there. Their first row comes from `terms_accept` on "One last step".
3. An empty `terms_version` doesn't always mean "Google": an account made in Django admin / `createsuperuser` also starts
   with an empty one (its row is made by `get_user_security`). So the server can't tell "Google first time" from "admin-made
   first time" without another lookup (Z2).
4. `terms_accept` today **overwrites** the time + IP even when the person already accepted the current version (a double tap,
   or a retry after a lost reply). With a history table, each of those would also add a duplicate row (Z1).
5. The signup with an **existing** email (F8d decoy reply) makes no account, so it must make no history row either. It returns
   before the `atomic()` block, so this is automatic.
6. ⚠️ **Admin trap:** `AuthEventAdmin` says `has_delete_permission → False`. That's fine for AuthEvent because its user link is
   `SET_NULL`. For a `CASCADE` table it's not: when you delete a user in Django admin, Django checks the delete permission of
   every related row that will be deleted, and **refuses to delete the user** if any is "no delete". So copying AuthEvent's admin
   exactly would block deleting users in admin (Z5). `delete_user_account` (the app's "Delete my account" + cleanup step 7) uses
   `user.delete()` in code, which never checks admin permissions, so that path works either way.
7. `account_export` builds `account.json` with 4 terms keys (`terms_version_accepted`, `terms_accepted_at`,
   `terms_accepted_from_ip`, `confirmed_18_plus`). The app only saves the zip; it never reads inside it.
8. Dev DB today: 2 accounts (Jayden id 1, DELETEthisAccountWhenever id 37), both with version `2026-11-28`, a time, an IP and
   18+ = true. So the backfill makes 2 rows on dev. `settings.TERMS_VERSION = "2026-11-28"`.
9. The Privacy Policy (EN §3.1, FR same place) says we keep "which version of these terms you accepted, when, the IP …, and that
   you confirmed you're 18 or older", kept "until you delete your account". A history fits that, but the sentence reads like
   "only one" (Z7).
10. Migration numbers: latest is **0040**, so this is **0041**.

#### Decisions (my default in **bold**; what it costs if wrong in brackets)

| # | Decision |
|---|---|
| Z1 | **Accepting a version you've ALREADY accepted changes nothing:** reply `{"status": "accepted"}` as today, but no new row and the original time + IP are NOT overwritten (finding 4). Checked right after reading the security row, before the F8f username step, so a double tap on "One last step" gets "accepted" instead of "username can only be chosen…". Two taps at the exact same millisecond could still both add a row: harmless (same version, same person, same moment), so no row lock. [if you'd rather log every tap: drop the early return, 3 lines] |
| Z2 | **`how` values: `signup`, `first_time`, `re_accept`, `before_history`.** `first_time` instead of the plan's `google_first_time` because the server can't be sure it's Google (finding 3). `before_history` marks the backfilled rows: we honestly don't know whether those were signups or re-accepts. [renaming a value later is a tiny data migration] |
| Z3 | **Fields:** `user` (FK, CASCADE, `related_name="terms_acceptances"`), `version` (≤ 20, same as `UserSecurity`), `accepted_at` (set by our code, NOT `auto_now_add`, so it's the exact same moment as `UserSecurity.terms_accepted_at` and the backfill can copy old times), `ip_address` (nullable, same type as today), `confirmed_18_plus`, `how` (≤ 20). No user-agent / device: the plan didn't ask for it and "collect only what's needed". [adding a column later is a small migration] |
| Z4 | **Backfill in 0041:** one row per `UserSecurity` whose `terms_version` isn't empty, copying version / time / IP / 18+, `how="before_history"`. A row with a version but **no time** can't be copied honestly → the migration **stops with a list of those users and applies nothing** (Global Constraints). Reverse: the table is dropped (the 4 columns on `UserSecurity` were never touched, so nothing is lost). Dev has 0 such rows (finding 8). |
| Z5 | **Admin read-only, but delete left to Django's normal permission** (finding 6): no "add", no "change" (every field shown read-only), the bulk "Delete selected" action removed, and a comment explaining why delete isn't switched off: deleting a USER in admin must be able to take their history with it. Nobody should delete a single history row by hand; the comment says so. [if you'd rather lock delete fully: deleting users in admin stops working, only "Delete my account" / cleanup could remove them] |
| Z6 | **Export:** `account.json` keeps its 4 terms keys exactly as today (nothing that reads them changes) and gains `"terms_history"`: a list, oldest first, each `{version, accepted_at, from_ip, confirmed_18_plus, how}`. [none] |
| Z7 | **Privacy Policy EN + FR §3.1:** one wording tweak, "**each** version of these terms you accepted, when, …". Drafts not launched yet, so **no version bump** (same as F9b's policy edit). [if you count it as a change people must re-accept: bump `TERMS_VERSION`, and every account sees the Accept Terms page once] |

#### Steps

**F11 Step 1: the table, the backfill, the admin** (server). Files: `inventory/models.py` (`TermsAcceptance`, under
`UserSecurity`), migration `0041_terms_acceptance.py` (`CreateModel` + `RunPython` backfill with the stop-check, Z4),
`inventory/admin.py` (Z5).
- [x] Mini test: `check` + `makemigrations --check` clean. On the audit DB: plant a security row with a version and no time →
  `migrate` stops naming that user, the table doesn't exist afterwards; remove the planted row → `migrate` → one
  `before_history` row per accepted account with the same version / time / IP / 18+; `migrate inventory 0040` → table gone;
  `migrate` again → back. Admin (scratch run): the history list opens, a row shows read-only, no Add button, no bulk delete; deleting
  a test USER in admin works and takes their rows with it. Then **devcopy → dev**: dev ends with exactly 2 rows (ids 1 and 37).

**F11 Step 2: every acceptance adds a row** (server). Files: `inventory/api_views.py`: `api_signup` (one `TermsAcceptance.objects.create`
inside the existing `atomic()`, `how="signup"`, same `now` + IP as the security row), `terms_accept` (Z1 early return; the row
inside the existing `atomic()`, `how="first_time"` when `terms_version` was empty, else `"re_accept"`).
- [x] Mini test (audit server, scratch script): (a) signup → 1 row `signup`, time + IP identical to `UserSecurity`; (b) a
  refused signup (weak password, unticked box) and the F8d existing-email signup → 0 rows; (c) a new Google-style account
  (empty version) → 0 rows → `terms/accept/` with a username → 1 row `first_time`; (d) a refused accept (box unticked, wrong
  version, taken username) → no row, nothing changed; (e) the same accept again → still 1 row, `terms_accepted_at` unchanged
  (Z1); (f) `TERMS_VERSION` bumped on a scratch server → protected GET → 403 `terms_required` → accept → 2 rows, the 2nd
  `re_accept` with the new version; (g) the number of database queries for a protected GET (e.g. `products/`) is the same
  before and after F11 (proves `HasAcceptedTerms` still reads only `UserSecurity`); (h) delete account → 0 rows for that user.

**F11 Step 3: export + docs** (server + notes). Files: `inventory/api_views.py` (`account_export`, Z6),
`legal_documents/privacy-policy.en.md` + `.fr.md` (Z7), `claude-notes/legal/01-legal-security-audit-plan.md` (data map row +
§4 item 4), `claude-notes/legal/internal/01-privacy-management.md` (consent records row), flow doc
`auth/03-auth-flow-explained.md` (new §19 "Terms acceptance history").
- [x] Mini test: export for the account from Step 2 (f) → `account.json` has the 4 old keys unchanged + `terms_history` with 2
  entries, oldest first; an account with no acceptance yet → `terms_history: []`; the legal pages still render (`/legal/privacy/`
  EN + FR show the new sentence).

**Stage 11 finish:** audit DB rebuilt from all 41 migrations; `t_auth`, `t_verify`, `t_google`, `t_race_strong`, `t_api`.
Expected: identical to the Stage 10 finish (only T-RL-2 FAIL). Then `project-status.md`, `decisions-log.md`, the findings log
(Q11 / W11 marked done). **Your app check (2 minutes):** sign in → Settings → Download my data → `account.json` shows
`terms_history`. Everything else in the app is unchanged.

**✅ Results (2026-12-02):**
- **Step 1:** `check` + `makemigrations --check` clean. Audit DB: the planted row stopped 0041 with the list (it ALSO listed audit
  user 48 `gonly`: `t_google.py` T-GOOG-7 sets `terms_version` by ORM without a time; test data, time filled in), table absent
  afterwards; then 44 accounts → 44 identical `before_history` rows, 0 mismatches; reverse → table gone; forward → back. Admin
  9/9 (list 200, no Add, no bulk delete, add page 403, row read-only, edit POST 403 + unchanged, deleting a user in admin works and
  takes their rows). Z5 proved: with delete switched off (in memory), admin shows "permission to delete" and the user stays.
  **devcopy** 1 row (account 37 is newer than the copy), **dev** 2 rows (ids 1 + 37). ⚠️ Found: with the new code and NO table,
  deleting any user fails → migrate before running the code (flow doc §19.6).
- **Step 2:** scratch `t_f11_step2.py` **19/19** (a–h; g: `products/` = 15 queries, 0 on the history table).
- **Step 3:** scratch `t_f11_step3.py` **8/8** (export: old keys = latest, `terms_history` 2 entries oldest first, 5 keys each,
  never-agreed → `[]`; EN + FR policy show the new sentence).
- **Stage 11 finish:** audit DB dropped + rebuilt from all 41 migrations + `createcachetable`. `t_auth` 31/31, `t_verify` 15/15,
  `t_google` 16/16, `t_race_strong` PASS, `t_api` 17 PASS + 3 INFO, only T-RL-2 FAIL (accepted) = identical to Stage 10. One
  traceback = the known `RequestDataTooBig` log line. 44 history rows, all `signup`; the 1 accepted account without a row is
  `gonly` (the ORM shortcut above).

#### Concerns for the user

1. **Z5 (admin delete)** is the one real trap: copying the AuthEvent admin as the plan says would quietly stop you deleting users
   in Django admin. My default keeps delete working; tell me if you'd rather lock it.
2. **Z1** changes today's behaviour slightly: re-accepting the same version no longer moves the "accepted at" time forward. I think
   that's more correct (the first time is the real proof), but it's a choice.
3. **Z7:** whether a Privacy Policy wording tweak needs a version bump is a legal-judgement call. Pre-launch drafts → I say no.
   If you agree, Step 3 also adds "does a wording change to the consent-record sentence need re-acceptance?" to the lawyer
   questions in `legal/drafts/README.md` §4.

---

## Stage 12: Rules written down + final re-test (W12)

### Task F12: Docs and the full re-test

**Files:** Modify `auth/03-auth-flow-explained.md` ("who counts as proven" table, password policy, per-account limits, session policy: 30 days sliding, no absolute limit), `cache-flow-complete.md`, `market-mode/*` as touched above, `audit/03-findings-log.md` (each finding marked fixed + re-test result).

- [ ] **Step 1:** Write the docs.
- [ ] **Step 2: Final mini test.** Rebuild `inventory_audit`, run every audit script. Expected: every FAIL in `03` is now PASS, every earlier PASS still PASS (T-AZ matrix, T-OPS-2 log scan included).
- [ ] **Step 3:** Phase 4 session again for the Google + app parts.

### F12 REVISED (2026-12-02, after reading the docs + code) — user: "go ahead with stage 12" — ✅ Steps 1–3 DONE 2026-12-02; Step 4 = yours

**No app or server code changes in this stage.** Everything is written inside `claude-notes/`; the one new script
(`t_logscan.py`) is test tooling in `audit/retest/` (D11). Because nothing in the product changes and every decision below is about
notes, Claude goes straight through Steps 1–3 and **stops** if the re-test finds anything that needs a code fix (that gets its own
plan). Step 4 is yours.

#### Findings from reading (read-only)

1. `03-findings-log.md` marks only 4 findings fixed (B-5, B-12, A-19, B-17). Every other row still reads as open, and §4 "Re-running
   the audit" still says the scripts live in the scratchpad (they moved to `audit/retest/` in F0).
2. ⚠️ **A-11 is still open on dev:** `Jayden` (id 1) is superuser + staff AND holds an app sign-in token. F1 Step 5 (a separate
   staff-only admin account, untick superuser/staff on the everyday one) was never done. Only you can do it (it's your admin password).
3. Dev hygiene (B-16) is now clean: 2 users, both with a security row and an email, 0 owner-less categories, old DRF token table gone (A-12).
4. `auth/03-auth-flow-explained.md` has every flow (§1–§19) but no single "rules" place: no "who counts as proven" table, the
   password policy is only mentioned in passing (§15), session policy is spread over §3–§6. W12 asks for exactly this.
5. `cache-flow-complete.md` is missing: the 429 and 403 `terms_required` branches of the sync loop (in the code since A10a/A10g, not
   in the §5 diagram), the 422 `request_id_reused` reply (F10a: becomes a 4xx Sync Issue), and in §9 the server-side fixes that
   make sync safe: stock done by the database (F3a), database rules (F3c), the phone's sale time (F3d), the race replay (F5x), one
   JSON error shape (F5d). `market-mode/*` already describe F3a–F3d.
6. T-OPS-2 ("grep the logs for passwords, codes, tokens…") has **no script**: it was done by hand in the audit. The Windows app log
   exists on this PC (`%LOCALAPPDATA%\User Name\com.companyname.blazor_maui_inventory_webapp\Data\logs\app.log`).
7. Phase 4 (T-CLI-1…8, T-GOOG-2/3/10, the A-1 demo) needs you at the keyboard with 2 throwaway Google test accounts (Q17).

#### Decisions (my default in **bold**)

| # | Decision |
|---|---|
| Q1 | **Findings log:** each row gets its outcome in the Evidence cell in the existing style (`→ ✅ fixed Fx 2026-…, T-xxx PASS`), plus a new §1b "After the fix plan" scoreboard with the final re-test numbers. Not fixed on purpose: B-6 (accepted), B-7 + B-11 (CSV rework, D9), A-17 (your password-policy choice), A-13 (dropped), A-10 (deployment, W13). A-11 → **"waiting on you"** (finding 2). |
| Q2 | **Auth flow doc gets a new §20 "The rules in one place"**: who counts as proven (per path), password policy, lockouts, per-IP and per-account limits, session policy (30 days sliding, 10 devices, no absolute limit), each with the file where the number lives. It links to §10–§19 instead of repeating them. |
| Q3 | **`cache-flow-complete.md`**: add the 429 / 403 / 422 branches to the §5 diagram and a §9 list of the Stage 3 / 5 server fixes (finding 5). |
| Q4 | **T-OPS-2 becomes a script, `retest/t_logscan.py`**: after the run it reads the audit server log + every emailed code / token the run produced and greps for: every password the scripts use, every 6-digit code found in `emails/`, knox-token-shaped strings, `challenge_token` / `ticket` values. Also scans the Windows app log (read-only) for the same shapes + "password". PASS = 0 hits. |
| Q5 | **Final re-test runs every script**, including `t_volume.py` (performance, INFO only, last run 2026-11-30) and a T-OPS-3 debug-page spot check (a forced 500 on a server started with `AUDIT_DEBUG=True` shows `********`, never the typed password). Expected: every audit FAIL is now PASS except T-RL-2 (accepted), every PASS still PASS. |
| Q6 | **Phase 4 becomes a checklist you can run any time: new `audit/08-phase4-checklist.md`** (each test: steps, what you should see, a box for your result). Stage 12 counts as complete when Steps 1–3 are done; Phase 4 results come later and anything that fails gets its own small plan. |

#### Steps

- [x] **Step 1: findings log** (Q1): every row's outcome, §1b scoreboard (filled after Step 3), §4 updated to `audit/retest/`.
- [x] **Step 2: rules + flow docs** (Q2, Q3): auth flow §20, cache flow §5 + §9.
- [x] **Step 3: final re-test** (Q4, Q5): new `t_logscan.py`; audit DB dropped + rebuilt from all 41 migrations; `t_auth`, `t_verify`,
  `t_google`, `t_race_strong`, `t_api`, `t_volume`, `t_logscan`, T-OPS-3 spot check. Results into §1b + the retest README.
- [ ] **Step 4 (you): Phase 4** with `08-phase4-checklist.md` (Q6), whenever convenient. Plus A-11 in admin (finding 2).

**✅ Results (2026-12-02):**
- **Step 1:** 30 rows of `03-findings-log.md` got their outcome (26 fixed, 4 not fixed on purpose: B-6, B-7, B-11, A-17; A-11
  waiting on you); §1b scoreboard; §4 points at `retest/`.
- **Step 2:** `auth/03-auth-flow-explained.md` §20 "The rules in one place" (proofs per path, codes, password policy, every limit,
  sessions, notices; each number with its file; disconnect + reset claims checked in the code). `cache-flow-complete.md`: 429 / 403
  `terms_required` / 422 in the §5 diagram, §9 lists F3a, F3a-2, F3c, F3d, F5a–c, F5d, F5x.
- **Step 3:** audit DB rebuilt from 41 migrations. 83 PASS + 3 INFO; FAIL only T-RL-2 (accepted) and T-VOL-1 (CSV export, B-7).
  `products/` 1.7 s at 20,000 products (was 4.3 s). New `t_logscan.py`: server log 2,276 lines + the Windows app log, 0 secrets;
  self-check 5 / 5 planted secrets found. New `t_ops3.py`: PASS. **Its first version FAILED, but because of the test, not the
  app:** Django's debug page prints source lines around each frame, and the test's own crash function sat next to the line holding
  the password. Every frame of the app showed `****`. Fixed by making the password at run time. (`results.jsonl` copy in the
  scratchpad has those 2 early FAIL lines.)
- Not run: nothing.

---

## Accepted, not fixed

- **B-6** (DRF throttle bursts let ~15 through a 10/min limit): kept as the coarse first layer. The limits that matter (codes,
  emails) become exact database counts in F7b.
- **Products list size** (4.3 s / 5.7 MB at 20,000 products): fine for today; "changed since" sync is a future feature.

## Left for deployment (W13, not in this plan)

Old web app URLs not mounted in production; admin not routed; `HTTPS_ONLY`, proxy hops, body-size cap at the proxy, email/DB timeouts,
Google consent to Production, release build on real devices, APK scan, mitmproxy check, backups + timed restore, alerts, Q15 items.
