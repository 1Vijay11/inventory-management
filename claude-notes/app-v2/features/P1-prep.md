# P1-prep Implementation Plan: seed data, cache versions, "please update", two small bugs

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Review fixes 2026-12-12:** version padding (B-9), NUL (B-10). Step 6b note: signed out, the app sends nothing until you tap Sign in / Google / Sign up, so the panel appears THEN, not as soon as the Login page opens.

**Status:** ✅ built 2026-12-11 on branch `v2/p1-prep` (Tasks 1–4 + regression check done; snippets: `snippets/P1-prep-snippets.md`). **Waiting for the user's app test** (Task 5), then merge.

**Goal:** Get the ground ready for v2: a realistic dev account in one command, a phone cache that can safely change shape, a
"please update" switch the first published version will already have, and two known bugs gone.

**Architecture:** One new Django management command (`seed_demo`) builds a demo account straight through the models. The phone's
per-user SQLite file gets a version number (`PRAGMA user_version`); an older file is rebuilt from the server. A small server
middleware compares the app's `X-App-Version` header with `MIN_APP_VERSION` and answers 426; the app shows a full-screen panel and
keeps the outbox.

**Tech Stack:** Django 5.2 + DRF, PostgreSQL, .NET MAUI Blazor Hybrid, sqlite-net-pcl.

**Spec:** `claude-notes/app-v2/06-master-plan.md` (Phase 1, AD-5, AD-13), `01-wishlist.md` (ACC-5, ACC-6), `05-bug-and-test-log.md`
(B-1, B-2, B-3), `02-gaps-and-questions.md` (Q28).

## Global Constraints

- Working rules apply: plain `if` / `foreach`, one job per method, comments say **why**; Claude sends every snippet it wrote
  (what / where / why); small steps, each with a mini test.
- Never touch the old Django web app (`inventory/views.py`, `inventory/urls.py`, `forms.py`, `templates/inventory/`).
- Tests come later (P2): each task has a **mini test**; the scripts are kept in `claude-notes/app-v2/minitests/p1-prep/`.
- Every bug found → `05-bug-and-test-log.md` the same day.
- Checks after every server change: `python manage.py check` clean, `python manage.py makemigrations --check` = no changes.
- Checks after every app change: Windows Debug build **0 errors**.
- Regression check at the end (Task 5): rebuild the audit DB, run the audit scripts → same verdicts as the Stage 12 finish
  (83 PASS + 3 INFO, only T-RL-2 + T-VOL-1 FAIL).
- Local data may be wiped (Q28). The seed command must never run against a non-local database.
- One commit per task on `v2/p1-prep`, message ending with the Co-Authored-By line.

## Review Focus

1. **Seed command pointed at a remote database** (e.g. a production URL in `.env` by mistake) → it must refuse before touching
   anything. Pinned by Task 1 Step 4 (host guard case).
2. **App closed in the middle of a cache rebuild** (tables dropped, version not saved yet) → the next start rebuilds again and works.
   Pinned by Task 2 (version number written LAST + Step 4 case b).
3. **Version compared as text** ("10.0" looks smaller than "9.0" as text) → must compare as numbers. Pinned by Task 3 Step 2 case.
4. **"Please update" while signed out** (on Login / Verify Code) → the panel must still appear. Pinned by Task 3 Step 6 case b.
5. **Cache rebuilt while unsent changes exist** → before release that's allowed, but it must be loud: the log names how many
   unsent changes were dropped. Pinned by Task 2 Step 4 case c.

---

### Task 1: `seed_demo` command (ACC-6)

**Files:**
- Create: `Inventory_management_django_backend/inventory/management/commands/seed_demo.py`
- Create: `claude-notes/app-v2/minitests/README.md` (how mini tests are kept and run)
- Create: `claude-notes/app-v2/minitests/p1-prep/seed_check.md` (the expected summary + app checks)

**Interfaces:**
- Produces: `python manage.py seed_demo --password <pw> [--username DemoShop] [--email demo@example.com] [--replace] [--running-market]`
  - prints a summary: `Seeded DemoShop: 6 categories, 8 subcategories, 150 products, 14 markets (1 past midnight), <n> sales, <n> sale lines, <n> expenses.`
- Consumes: `account_rules.check_username`, `account_rules.delete_user_account`, `settings.TERMS_VERSION`, `password_rules`
  (via `validate_password`), `api_views.recalculate_sale_totals` (so totals match the API exactly).

- [ ] **Step 1: Safety guards.** The command stops with a clear message, before any write, when:
  - `settings.DATABASES["default"]["HOST"]` is not one of `"localhost"`, `"127.0.0.1"`, `""` → `Refusing: seed_demo only runs on a local database (host is <host>).`
  - the username exists and `--replace` wasn't given → `DemoShop already exists. Run again with --replace to rebuild it.`
  - the password fails the normal password rules (`validate_password`) → print the rule sentences.
  With `--replace`, the old account is deleted with `account_rules.delete_user_account` (same as a real deletion: files + CASCADE).
- [ ] **Step 2: The account** (inside one `transaction.atomic()`): `User.objects.create_user(username, email, password)`;
  `UserSecurity` with `activated=True`, `activated_at=now`, `email_key=email.lower()`, `terms_version=settings.TERMS_VERSION`,
  `terms_accepted_at=now`, `confirmed_18_plus=True`; one `TermsAcceptance` row (`how="signup"`, same time). Sign-in then works
  like any account (password → emailed code printed in the runserver terminal).
- [ ] **Step 3: The data**, from `random.Random(2026)` so every run gives the same numbers:
  - Categories (6): Plushies, Hats, Bags, Keychains, Home Decor, Baby.
  - Subcategories (8), each with 3–5 products (30 products total), e.g. "Bunny" → Small / Medium / Large Bunny.
  - 120 standalone products → **150 products**. SKUs `1`…`150` for now (DATA-1 Task 5 changes this to a mix).
  - Price 5.00–80.00 in 0.50 steps; stock 0–25 with ~10 % at 0; ~5 % discontinued; 1–2 categories each; ~1 in 3 has a short description.
  - **14 ended markets**, one per 2–4 weeks going back 10 months, mostly Saturdays 10:00–16:00 local time; **market 7 runs 18:00 → 01:00**
    (crosses midnight: reproduces B-1 / FIX-12).
  - Each market: stock snapshots for ~40 products (`stock_at_start` = sold there + 0–8 left over), 15–60 sales spread over its
    hours (`sold_at` inside the market's hours), 1–4 lines per sale, quantity 1–3, cash 40 % / card 60 %, random customer type,
    a discount on ~10 % of sales, a tip on ~15 %, totals via `recalculate_sale_totals`; 1–3 expenses (Table fee, Parking, Supplies).
  - `--running-market`: one active market started 2 hours ago with 5 sales.
  - No photos or pattern files (keeps it fast; K-stage code is tested elsewhere).
- [ ] **Step 4: Mini test** (record results in `seed_check.md`):
  - a) run it → the summary line; run it again without `--replace` → refused; with `--replace` → the **same** summary numbers.
  - b) point `DATABASE_URL` at a fake remote host in a terminal-only env var → refused, nothing written.
  - c) app: sign in as DemoShop → Home lists 150 products; Market dashboard lists 14 markets; open market 7 → its hours run
    6 PM … 1 AM (if the chart puts 12 AM / 1 AM first, that confirms B-1: note it in the bug log, don't fix here).
- [ ] **Step 5: Commit** `feat(seed): seed_demo command for a realistic local dev account`.

### Task 2: Phone cache versions (AD-5)

**Files:**
- Create: `Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/Services/offline/CacheSchema.cs`
- Modify: `Services/offline/LocalDatabaseService.cs` (`GetConnectionAsync`, before the `CreateTableAsync` calls)
- Modify: `claude-notes/cache-flow-complete.md` (new §1b "Cache versions")

**Interfaces:**
- Produces: `public static class CacheSchema` with `public const int CurrentVersion = 1;` and
  `public static readonly string[] CacheTableNames` (every table `GetConnectionAsync` creates: `ProductCacheV2`, category,
  subcategory, outbox, the 5 market tables, cart). DATA-1 raises `CurrentVersion` to 2.
- Produces: `private async Task UpgradeIfNeededAsync(SQLiteAsyncConnection connection, string key)` in `LocalDatabaseService`.

- [ ] **Step 1:** `UpgradeIfNeededAsync` reads `PRAGMA user_version` (`ExecuteScalarAsync<int>`). Equal to `CurrentVersion` → return.
- [ ] **Step 2:** Older: count unsent outbox rows if the outbox table exists (wrap in try: the table may not exist), log
  `Warn("Cache for {key} is version {old}, app needs {new}: rebuilding from the server. {n} unsent change(s) dropped (pre-release rule).")`,
  then `DROP TABLE IF EXISTS` each name in `CacheTableNames`.
- [ ] **Step 3:** **Last**, write the new number (`PRAGMA user_version = <CurrentVersion>`; the number goes into the SQL text, PRAGMA
  can't take a parameter: it's our own constant, never user input). Why last: if the app dies mid-rebuild, the old number makes the
  next start rebuild again. A file NEWER than the app (user went back to an old build) → leave it alone, log a warning.
- [ ] **Step 4: Mini test:**
  - a) start the app with today's cache (version 0) → log shows the rebuild line once; Home loads (from the server); restart → no rebuild line.
  - b) reason-check in review: the version is only written after the drops (Review Focus 2).
  - c) with 1 queued change (offline edit), restart on a build with `CurrentVersion = 2` (temporary local change, not committed)
    → the warning says `1 unsent change(s) dropped`.
- [ ] **Step 5:** `cache-flow-complete.md` §1b: what the number is, when it changes, the pre-release vs after-release rule (after the
  first release an upgrade must keep the outbox). **Commit** `feat(cache): versioned phone cache (PRAGMA user_version)`.

### Task 3: "Please update" check (ACC-5, AD-13)

**Files:**
- Create: `Inventory_management_django_backend/inventory/app_version.py`
- Modify: `Inventory_management_django_backend/inventory-management-webapp/settings.py` (`MIN_APP_VERSION`, `MIDDLEWARE`)
- Modify: `Http/AuthHeaderHandler.cs`, `Auth/SessionEvents.cs`, `Services/offline/SyncEngine.cs`, `Components/Routes.razor`
- Create: `Components/Layout/UpdateRequiredPanel.razor` (+ `.razor.css`)
- Create: `claude-notes/app-v2/minitests/p1-prep/t_app_version.py`

**Interfaces:**
- Produces (server): `parse_version(text) -> tuple[int, ...] | None` ("1.2.3" → (1, 2, 3); anything else → None) and
  `class AppVersionMiddleware`; setting `MIN_APP_VERSION = os.getenv("MIN_APP_VERSION", "")`.
- Produces (server reply): `426 {"error": "Please update the app to keep going.", "code": "app_update_required"}`.
- Produces (app): header `X-App-Version: <AppInfo.Current.VersionString>` on every request to our server;
  `SessionEvents.UpdateRequired` (event), `SessionEvents.UpdateIsRequired` (bool), `SessionEvents.RaiseUpdateRequired()`.

- [ ] **Step 1 (server):** middleware rules, in this order: path doesn't start with `/api/` → pass; `MIN_APP_VERSION` empty → pass;
  no header → pass (Postman, scripts; every published app sends one); header can't be parsed → pass + `logger.warning`
  (never lock people out because of a typo); header older than the minimum → the 426 above; else pass. Placed in `MIDDLEWARE`
  right after `CommonMiddleware` (axes stays last).
- [ ] **Step 2: Mini test (server)** `t_app_version.py` against a local server with `MIN_APP_VERSION=2.0`: no header → 200 ·
  `1.9` → 426 + the exact JSON · `2.0` → 200 · `2.0.1` → 200 · **`10.0` → 200** (number compare) · `banana` → 200 + a warning in the
  log · `/privacy/` with `1.0` → not 426. With `MIN_APP_VERSION` empty: `0.1` → 200.
- [ ] **Step 3 (app):** `AuthHeaderHandler` adds the header inside the existing "is it our server?" branch (never to other
  sites). On a 426 whose body has `code == "app_update_required"` → `RaiseUpdateRequired()`.
- [ ] **Step 4 (app):** `SyncEngine`: a 426 keeps the row Pending and ends this sync run (same shape as the 403 `terms_required`
  branch), so nothing is lost or marked failed.
- [ ] **Step 5 (app):** `UpdateRequiredPanel` = full-screen message: "A newer version of the app is needed to keep going.
  Your unsent changes are safe on this device." No store button yet (added with publishing). Shown from `Routes.razor` so it covers
  signed-in AND signed-out pages.
- [ ] **Step 6: Mini test (app):** a) `.env` `MIN_APP_VERSION=99.0`, restart Django, open the app signed in → the panel; outbox count
  unchanged after a sync attempt. b) sign out first, then open → the panel on Login too. c) empty it again → normal.
- [ ] **Step 7:** flow note in `auth/03-auth-flow-explained.md` (new §21 "Please update"). **Commit** `feat: app version check + update panel`.

### Task 4: Bugs B-2 and B-3

**Files:**
- Modify: `Inventory_management_django_backend/inventory/api_views.py` (`create_device_token`, ~lines 335 + 344)
- Modify: `Services/Categories/CategoryService.cs` (~line 102), `Services/SubCategories/SubCategoryService.cs` (~line 93)
- Create: `claude-notes/app-v2/minitests/p1-prep/t_device_name.py`

- [ ] **Step 1 (B-2):** turn `device_name` and `platform` into text before cutting them: `str(value or "")[:100]` (and the platform's own
  limit). Mini test `t_device_name.py`: sign in with `device_name` = `12345`, `["a"]`, `null`, 300 characters → never 500, the device
  list shows the text version.
- [ ] **Step 2 (B-3):** replace the two separate calls with one `RunInTransactionAsync` (delete all + insert all inside), the same
  pattern `ProductService.SaveProductsToCacheAsync` uses. Mini test: Add Product page still lists categories / subcategories after a
  refresh; build 0 errors.
- [ ] **Step 3:** bug log: B-2 and B-3 → "fixed 2026-12-xx", tests still owed. **Commit** `fix: device name types (B-2), category cache in one transaction (B-3)`.

### Task 5: Finish P1-prep

- [ ] Rebuild the audit DB and run the audit scripts (`claude-notes/audit/retest/README.md`) → same verdicts as Stage 12.
- [ ] Notes: `project-status.md`, `decisions-log.md`, `05-bug-and-test-log.md`, master plan status.
- [ ] **The user's app test:** sign in as DemoShop on Windows + Android; Home + market pages look full; the update panel test (Task 3
  Step 6); a normal add / edit / sale still works.
- [ ] Merge `v2/p1-prep` into `main` after the user's OK.
