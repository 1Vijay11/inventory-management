# DATA-1 Implementation Plan: SKU becomes optional text

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Status:** written 2026-12-11, **waiting for the user's OK**. Branch: `v2/data-1-sku` (off `main` after P1-prep is merged). Risky:
stays on its branch until the user's app test passes.

**Goal:** A product's SKU is optional text (`sku00001`, `HAT-3`, `0009`, `77` or nothing), unique per account when filled in, with
a next-SKU suggestion that understands text SKUs and sorting that puts 2 before 10. Nothing identifies a product by SKU any more.

**Architecture:** The database column becomes text (migration 0042) with a "unique when not empty" rule; the two history columns
(sale lines, stock snapshots) become text too, so old sales keep the SKU they were sold under. The suggestion and the sort order
live in two small helpers with the **same rules on both sides**: `sku_rules.py` (server) and `SkuRules.cs` (app), proven equal
by a cross-check like the old app = server checks. The phone cache rebuilds itself (cache version 2, from P1-prep).

**Tech Stack:** Django 5.2 + DRF, PostgreSQL, .NET MAUI Blazor Hybrid, sqlite-net-pcl, `System.Numerics.BigInteger`.

**Spec:** `01-wishlist.md` DATA-1 / DATA-1a, `02-gaps-and-questions.md` Q4 answer, `05-bug-and-test-log.md` T-1…T-3,
`06-master-plan.md` AD-5.

## Global Constraints

- **SKU rules (decided, Q4):** optional; trimmed; at most **50** characters; any characters except NUL; **unique per account when
  filled in, as exactly the same text** (`SK1` and `sk1` are different); any number of products may have no SKU (`""`, never null).
- **Suggestion rules (DATA-1a):** all-number SKUs → highest + 1 like before; text SKUs → keep the text around the last number and
  its zero padding (`sku00001` → `sku00002`, `0009` → `0010`, `A-99` → `A-100`); numbers compared **as numbers**; skip a taken
  suggestion; mixed styles follow the **newest** product's style; no products / no numbers anywhere → `"1"`.
- **Sort rule:** "natural" order: digit runs compared as numbers, letters ignoring capitals, empty SKUs last.
- Server and app give **identical** suggestions (cross-check in Task 3).
- Old sales and snapshots keep the SKU they were sold under (no rewriting history).
- Turning SKUs off is **not** in DATA-1: it's a field switch in DATA-2.
- Working rules: plain code, comments say why, snippets sent; never touch the old web app (`services.py` stats functions stay as they are).
- Mini tests kept in `claude-notes/app-v2/minitests/data-1/`. Bugs → bug log the same day.
- `manage.py check` clean, `makemigrations --check` clean, Windows Debug build 0 errors, Android compiles.
- The migration is written properly although dev data can be wiped: the **real account** on production goes through it later.

## Review Focus

1. **Leading zeros survive everywhere** (`0009` typed → saved → listed → cached → shown as `0009`, never `9`). Task 4 Step 6 case a.
2. **Several products without a SKU**, and editing one of them while keeping it empty → never "already taken". Task 2 Step 3 + Task 4 Step 6 case b.
3. **Deleted products in old sales** with empty SKUs → stats must not merge two different deleted products into one row. Task 4 Step 2 (`ProductKey` uses the name too) + Step 6 case e.
4. **Letters in searches**: typing `hat-3` finds `HAT-3` on Home, New Sale and Market Detail. Task 4 Step 6 case c.
5. **A 50-digit SKU** → the suggestion must not overflow or crash (Python `int`, C# `BigInteger`). Task 3 Step 2 case list.

---

### Task 1: Server data change (migration 0042)

**Files:**
- Modify: `Inventory_management_django_backend/inventory/models.py` (`Product`, `SaleItem`, `StockSnapshot`)
- Create: `Inventory_management_django_backend/inventory/migrations/0042_sku_text.py` (generated, then reviewed)
- Modify: `Inventory_management_django_backend/inventory/limits.py`

**Interfaces:**
- Produces: `Product.sku = CharField(max_length=50, blank=True, default="")`; `SaleItem.product_sku_snapshot` and
  `StockSnapshot.product_sku_snapshot` = `CharField(max_length=50, blank=True, default="")`; constraint
  `UniqueConstraint(fields=["user", "sku"], condition=~Q(sku=""), name="product_sku_unique_when_set")`; `limits.SKU_MAX_LENGTH = 50`
  (`SKU_MIN` / `SKU_MAX` removed).

- [ ] **Step 1:** In `Product.Meta`: delete the check constraint `sku_must_be_gte_0` (it compares with 0, meaningless for text) and
  `unique_together = ('user', 'sku')`; add the conditional `UniqueConstraint` above. Change the three fields.
- [ ] **Step 2:** `makemigrations` → read the file: order must be (1) remove the check constraint, (2) remove `unique_together`,
  (3) alter the 3 fields, (4) add the new constraint. On PostgreSQL Django converts with `USING "sku"::varchar(50)`, so `12` becomes
  `"12"`. Add a comment at the top: *no going back once text SKUs exist (the reverse can't turn `sku00001` into a number): take a
  backup first*.
- [ ] **Step 3: Mini test** on `inventory_devcopy` (then dev): before → note 5 products' SKUs + 3 sale lines' snapshots; migrate →
  same values as text; in a Django shell: two products with `sku=""` for one user → allowed; two with `"A1"` → `IntegrityError`;
  `"A1"` for two different users → allowed. `makemigrations --check` clean.
- [ ] **Step 4: Commit** `feat(sku): SKU columns become optional text (migration 0042)`.

### Task 2: Server rules + views

**Files:**
- Create: `Inventory_management_django_backend/inventory/sku_rules.py`
- Modify: `Inventory_management_django_backend/inventory/readers.py` (new `read_sku`)
- Modify: `Inventory_management_django_backend/inventory/api_views.py`: `sku_taken_response`, `create_product`, `update_product`,
  `suggested_sku`, `account_export` (products ordered by id)
- Create: `claude-notes/app-v2/minitests/data-1/t_sku_api.py`

**Interfaces:**
- Produces: `sku_rules.suggest_next_sku(skus_newest_first: list[str]) -> str` (the account's SKUs, newest product first);
  `readers.read_sku(value) -> tuple[str | None, str | None]` (value, problem). (No server-side SKU sorting is needed: the app
  sorts, and the export orders by id.)
- Produces: `GET /api/products/suggested-sku/` → `{"suggested_sku": "sku00002"}` (**text now**).
- Produces: taken reply `400 {"error": "SKU <sku> is already taken. Next available: <suggestion>"}` (same words as today).

- [ ] **Step 1: `suggest_next_sku`**: the algorithm (both sides follow these exact steps):
  1. Clean the list: trim each, drop empties (order kept: newest first). Empty list → `"1"`.
  2. **Pattern SKU** = the first SKU in the list that contains a digit (so normally the newest product's SKU).
     No SKU contains a digit → `"1"` (it can't be taken: no SKU has a digit).
  3. Split the pattern into **prefix** (everything before the LAST run of digits), **digits** (that run), **suffix** (after it):
     `sku00001` → (`sku`, `00001`, ``); `A-99-L` → (`A-`, `99`, `-L`); `77` → (``, `77`, ``).
  4. Over **all** SKUs with exactly the same prefix and suffix and only digits in between, take the biggest middle **as a number**.
  5. Next = biggest + 1, padded with zeros to the pattern's digit count (`0009` + 1 → `0010`; `99` + 1 → `100`, it just grows).
  6. `prefix + next + suffix`; if that exact text is taken, keep adding 1 (at most 1,000 tries, then give up and return `""`).
- [ ] **Step 2: `read_sku(value)`**: `None` / left out → `""`; a whole number (not true/false) → its text (`12` → `"12"`, so
  Postman and older clients keep working); then `read_text(value, "SKU", 0, limits.SKU_MAX_LENGTH)` (same sentences as every
  other text field: `SKU must be text.`, `SKU contains a character that can't be saved.`, `SKU must be 50 characters or fewer.`).
- [ ] **Step 3: views.** `create_product` and `update_product` use `read_sku`; the "taken" check (and the `IntegrityError` branch)
  only runs when the SKU is **not empty**; `update_product` skips it when the SKU didn't change. `sku_taken_response(user, sku)`
  builds the suggestion from all the user's SKUs ordered by product id, highest (newest) first. `suggested_sku` returns the text. Nothing
  else changes (sale views copy `product.sku` into the snapshot as before, now as text).
- [ ] **Step 4: Mini test** `t_sku_api.py` (local server on the audit DB): create `sku00001` → 201 · again → 400
  `SKU sku00001 is already taken. Next available: sku00002` · `""` twice → 201 + 201 · 50 characters → 201 · 51 → 400 (sentence) ·
  `"  A1  "` → saved `A1` · `12` (a number) → saved `"12"` · `0009` → saved `0009` · NUL → 400 · edit to another product's SKU → 400 ·
  edit keeping its own SKU → 200 · edit to `""` → 200 · a sale of a `HAT-3` product → its sale line snapshot says `HAT-3` ·
  `suggested-sku` gives the expected text for 6 seeded situations (T-1 cases). Whole `t_api.py` → same verdicts as before.
- [ ] **Step 5: Commit** `feat(sku): text SKU rules, suggestion and API`.

### Task 3: App rules (`SkuRules`) + the app = server cross-check

**Files:**
- Create: `Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/Services/Products/SkuRules.cs`
- Modify: `Services/offline/FieldLimits.cs` (`SkuMaxLength = 50`; `SkuMin` / `SkuMax` removed)
- Create: `claude-notes/app-v2/minitests/data-1/skucheck/` (a tiny console project that links `SkuRules.cs`, like the old `limitcheck`)
- Create: `claude-notes/app-v2/minitests/data-1/sku_cases.py` (prints the server's answers for the same cases as JSON)

**Interfaces:**
- Produces: `public static class SkuRules` with
  - `public static string SuggestNext(List<string> skusNewestFirst)`: the Task 2 Step 1 algorithm, `BigInteger` for the numbers;
  - `public static int Compare(string? a, string? b)`: natural order: empty last; walk both texts in chunks (a run of digits or
    a run of other characters); two digit chunks compare as numbers (shorter-without-leading-zeros = smaller, then character by
    character); a digit chunk comes before a non-digit chunk; two non-digit chunks compare ignoring capitals; first difference
    wins; all equal → the shorter text first;
  - `public static bool Matches(string? sku, string lowerTerm)`: SKU contains the term, ignoring capitals;
  - `public static string ForMessage(string? sku)`: `" (SKU X)"`, or `""` when there is no SKU.

- [ ] **Step 1:** write `SkuRules` + the `FieldLimits` change (compiles on its own; nothing calls it yet).
- [ ] **Step 2: Mini test** `skucheck` (lists are newest first): `[]` → `1` · `[3, 2, 1]` → `4` · `[2, 10]` → `11` (numbers, not
  text) · `[9]` → `10` · `[0009]` → `0010` · `[sku00001]` → `sku00002` · `[sku9]` → `sku10` · `[A-99]` → `A-100` ·
  `[HAT-3, SK-0012]` → `HAT-4` · `[HAT, CAP]` → `1` · `[HAT, 2, 1]` → `3` (newest has no number, so the next one with a number sets
  the style) · `[sku2, SKU7, sku1]` → `sku3` (`SKU` is a different prefix, exact text) · `[A1, A3]` with `A4` already taken
  somewhere else in the list → `A5` · a 50-digit number → that number + 1 · `[" 5 ", ""]` → `6`.
  Compare: `[sku10, sku2, SKU3, "", 0009, 9, a]` sorts to `9, 0009, a, sku2, SKU3, sku10, ""` (`9` and `0009` are equal as numbers →
  the shorter text first). `Matches("HAT-3", "hat-3")` → true; `Matches("", "a")` → false.
- [ ] **Step 3: Cross-check:** `sku_cases.py` + `skucheck` run the same 40 cases → **40/40 identical** suggestions.
- [ ] **Step 4: Commit** `feat(sku): SkuRules for the app + app = server cross-check`.

### Task 4: App: SKU is text everywhere

**Files (each gets only the change listed):**
- Models (`int Sku` → `string Sku = ""`, `int ProductSkuSnapshot` → `string ProductSkuSnapshot = ""`):
  `Models/Products/ProductCacheEntry.cs`, `ProductDetailResponse.cs`, `ProductListItem.cs`, `CreateProductRequest.cs`,
  `SuggestedSkuResponse.cs` (`string SuggestedSku`), `Models/Markets/MarketCacheEntries.cs` (3 places), `MarketModels.cs` (2),
  `MarketRequests.cs` (cart line), `MarketStatsModels.cs` (row `Sku`)
- `Services/offline/CacheSchema.cs`: `CurrentVersion = 2` (the cache rebuilds: SQLite would turn `0009` into `9` in the old whole-number columns)
- `Services/Products/ProductService.cs`: `GetSuggestedSkuAsync` → `Task<string?>`; `CleanProductRequest` trims the SKU; `CheckProductRequest` uses `CheckText(request.Sku, "SKU", 0, FieldLimits.SkuMaxLength)`; log lines use `SkuRules.ForMessage`
- `Services/Products/IProductService.cs`: the new signature
- `Services/Products/ProductListBuilder.cs`: a subcategory row's SKU = its lowest child SKU by `SkuRules.Compare` (a plain loop)
- `Services/Markets/MarketStatsBuilder.cs` + `DashboardStatsBuilder.cs`: `ProductKey(int? productId, string sku, string name)`
- `Components/Pages/Home.razor`, `AddProduct.razor`, `EditProduct.razor`, `SyncIssues.razor`, `Market/SaleNew.razor`, `Market/SaleEdit.razor`, `Market/MarketDetail.razor`

**Interfaces:**
- Consumes: `SkuRules.*`, `FieldLimits.SkuMaxLength` (Task 3); `GET products/suggested-sku/` text (Task 2).
- Produces: `Task<string?> IProductService.GetSuggestedSkuAsync()`; `MarketStatsBuilder.ProductKey(int? productId, string sku, string name)`
  returns `"id:<id>"`, or for a deleted product `"gone:<sku>|<name>"`.

- [ ] **Step 1: Models + cache version.** Change the types above; `CacheSchema.CurrentVersion = 2`.
- [ ] **Step 2: Services.** `GetSuggestedSkuAsync`: all cached SKUs in newest-first order → `SkuRules.SuggestNext`. Newest first =
  phone-made products first (negative ids, most negative first: `-3` was made after `-1`), then synced products by id, highest first.
  Server fallback only when the cache is empty. `ProductListBuilder` and `ProductKey` as listed (update its 5 call sites to pass the snapshot name).
- [ ] **Step 3: Home.** Sorting by SKU uses `SkuRules.Compare` (a separate `if` branch, since the other columns use the simple
  `OrderBy`), then reversed for High–Low; search uses `SkuRules.Matches` (contains, ignoring capitals, like the market searches
  already do; was "exactly equal number"); the SKU badge only shows when there is one.
- [ ] **Step 4: Add / Edit Product.** SKU box = text, `maxlength="50"`, no number keyboard; placeholder `e.g. <suggestion>` plus a
  small "Use <suggestion>" button that fills it; empty = no SKU (no error); taken check = `HashSet<string>` with exact compare,
  skipping empties, message `SKU X is already taken. Next available: <suggestion>.`; success messages use `SkuRules.ForMessage`.
  (Only what DATA-1 needs: the pages get their real redesign in 3.4.)
- [ ] **Step 5: Market pages + Sync Issues.** New Sale search / product line / cart line and Sale Edit show "SKU X" only when there
  is one; Market Detail badge the same; Sync Issues text via `SkuRules.ForMessage`. Build: Windows 0 errors, Android compiles.
- [ ] **Step 6: Mini test (app, Windows + Android)** against the seeded account:
  - a) add a product with SKU `0009` → Home shows `0009`; restart the app (from cache) → still `0009`.
  - b) add two products with no SKU → both saved; edit one, keep the SKU empty → saved.
  - c) search `hat-3` on Home, New Sale, Market Detail → finds `HAT-3`.
  - d) Home sort by SKU: `2` before `10`, `sku2` before `sku10`, empty SKUs at the bottom (Low–High).
  - e) delete a product that's in old sales → the market's "What's selling" still lists it once, with its name.
  - f) offline: add a product with SKU `X-1` → appears at once; back online → synced, no Sync Issue.
  - g) market totals on the dashboard are the **same** as before the change (note them in Task 5 before starting Task 4).
- [ ] **Step 7: Commit** `feat(sku): app treats SKU as optional text`.

### Task 5: Seed, docs, finish

- [ ] **Before Task 4** (so the numbers can be compared): note the dashboard totals of the seeded account in `minitests/data-1/before.md`.
- [ ] `seed_demo`: SKUs become a mix: 60 plain numbers, 60 like `SKU-0001`, 30 empty (so every case shows up in the app).
- [ ] `claude-notes/audit/limits-table.md`: SKU row → "optional text, 0–50, unique when filled in" (`SkuMaxLength`).
- [ ] Flow doc `claude-notes/app-v2/flows/DATA-1-sku-explained.md`: where a SKU is checked, suggested, sorted and searched; why
  snapshots keep the old text; the cache version bump.
- [ ] `05-bug-and-test-log.md`: T-1…T-3 marked "mini-tested, real tests owed".
- [ ] Privacy Policy: **no change** (the SKU was already collected).
- [ ] Rebuild the audit DB, run the audit scripts → same verdicts as before (update any script that sends a numeric SKU only if
  the server now answers differently on purpose).
- [ ] **The user's app test** (Task 4 Step 6 list on their own devices) → merge `v2/data-1-sku` into `main`.
