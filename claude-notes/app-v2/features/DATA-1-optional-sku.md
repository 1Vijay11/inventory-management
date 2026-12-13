# DATA-1 Implementation Plan: SKU becomes optional text

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Status:** written 2026-12-11; **revised the same day after the user's review** (backend rule: no extra endpoints, the server only
changes its model, serializer and view checks); approved with that change. Branch: `v2/data-1-sku`. Risky: stays on its branch until
the user's app test passes.

**Goal:** A product's SKU is optional text (`sku00001`, `HAT-3`, `0009`, `77` or nothing), unique per account when filled in, with
a next-SKU suggestion that understands text SKUs and sorting that puts 2 before 10. Nothing identifies a product by SKU any more.

**Architecture:** **Server = data only.** The database column becomes text (migration 0043) with a "unique when not empty" rule;
the two history columns (sale lines, stock snapshots) become text too, so old sales keep the SKU they were sold under. The serializer
already sends `sku`; the views only change their checks. The `suggested-sku` endpoint is **deleted**: the app has every product in
its cache, so it works out the suggestion and the sort order itself in one small helper, `SkuRules.cs`. The phone cache rebuilds
itself (cache version 2, from P1-prep).

**Tech Stack:** Django 5.2 + DRF, PostgreSQL, .NET MAUI Blazor Hybrid, sqlite-net-pcl, `System.Numerics.BigInteger`.

**Spec:** `01-wishlist.md` DATA-1 / DATA-1a, `02-gaps-and-questions.md` Q4 answer, `05-bug-and-test-log.md` T-1…T-3,
`06-master-plan.md` AD-5, `working-rules.md` §4 (backend rule).

## Global Constraints

- **Backend rule (working rules §4, user 2026-12-11):** on the server only the **model**, the **serializer** and the **view checks**
  change. No new endpoints, no server-side suggestion or sorting. Endpoints that only fed a calculation get deleted.
- **SKU rules (decided, Q4):** optional; trimmed; at most **50** characters; any characters except NUL; **unique per account when
  filled in, as exactly the same text** (`SK1` and `sk1` are different); any number of products may have no SKU (`""`, never null).
- **Suggestion rules (DATA-1a, app only):** all-number SKUs → highest + 1 like before; text SKUs → keep the text around the last
  number and its zero padding (`sku00001` → `sku00002`, `0009` → `0010`, `A-99` → `A-100`); numbers compared **as numbers**; skip a
  taken suggestion; mixed styles follow the **newest** product's style; no products / no numbers anywhere → `"1"`.
- **Sort rule (app only):** "natural" order: digit runs compared as numbers, letters ignoring capitals, empty SKUs last.
- Old sales and snapshots keep the SKU they were sold under (no rewriting history).
- Turning SKUs off is **not** in DATA-1: it's a field switch in DATA-2.
- Working rules: plain code, comments say why, snippets sent; never touch the old web app (`services.py` stays as it is).
- Mini tests kept in `claude-notes/app-v2/minitests/data-1/`. Bugs → bug log the same day.
- `manage.py check` clean, `makemigrations --check` clean, Windows Debug build 0 errors, Android compiles.
- The migration is written properly although dev data can be wiped: the **real account** on production goes through it later.

## Review Focus

1. **Leading zeros survive everywhere** (`0009` typed → saved → listed → cached → shown as `0009`, never `9`). Task 4 Step 6 case a.
2. **Several products without a SKU**, and editing one of them while keeping it empty → never "already taken". Task 2 Step 1 + Task 4 Step 6 case b.
3. **Deleted products in old sales** with empty SKUs → stats must not merge two different deleted products into one row. Task 4 Step 2 (`ProductKey` uses the name too) + Step 6 case e.
4. **Letters in searches**: typing `hat-3` finds `HAT-3` on Home, New Sale and Market Detail. Task 4 Step 6 case c.
5. **A 50-digit SKU** → the suggestion must not overflow or crash (`BigInteger`). Task 3 Step 2 case list.

---

> **Added 2026-12-12 (review, B-23):** this feature must also make SyncEngine count an unreadable 2xx reply like a 5xx (Failed after 5) and turn a payload that can't be built into a Failed row ("This change couldn't be read"). Otherwise an old queued payload with a number SKU stalls the whole queue. Migration number is now **0043** (0042 = decoy purpose).

### Task 1: Server model change (migration 0043)

**Files:**
- Modify: `Inventory_management_django_backend/inventory/models.py` (`Product`, `SaleItem`, `StockSnapshot`)
- Create: `Inventory_management_django_backend/inventory/migrations/0043_sku_text.py` (generated, then reviewed)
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
- [ ] **Step 4: Commit** `feat(sku): SKU columns become optional text (migration 0043)`.

### Task 2: Server view checks (and delete `suggested-sku`)

**Files:**
- Modify: `Inventory_management_django_backend/inventory/api_views.py`: `create_product`, `update_product`, `sku_taken_response`;
  delete `suggested_sku`
- Modify: `Inventory_management_django_backend/inventory/api_url.py`: delete the `products/suggested-sku/` line
- No change: `serializers.py` (`sku` is already in `ProductDetailSerializer`; it now sends text)
- Create: `claude-notes/app-v2/minitests/data-1/t_sku_api.py`

**Interfaces:**
- Produces: the taken reply `400 {"error": "SKU <sku> is already taken."}` (the "Next available" part moves to the app, which has the
  data to work it out).
- Removes: `GET /api/products/suggested-sku/`.

- [ ] **Step 1: the checks.** `create_product` and `update_product` read the SKU with the existing reader:
  `readers.read_text(data.get('sku'), "SKU", 0, limits.SKU_MAX_LENGTH)` (left out → `""`; same sentences as every text field:
  `SKU must be text.`, `SKU contains a character that can't be saved.`, `SKU must be 50 characters or fewer.`). The "taken" check (and
  the `IntegrityError` branch) only runs when the SKU is **not empty**; `update_product` skips it when the SKU didn't change.
  `sku_taken_response` keeps its name (3 callers) but answers the shorter sentence above. Sale views are unchanged: they already copy
  `product.sku` into the snapshot, now as text.
- [ ] **Step 2:** delete the `suggested_sku` view and its URL line (the app stops calling it in Task 4, both land on the same branch).
- [ ] **Step 3: Mini test** `t_sku_api.py` (local server on the audit DB): create `sku00001` → 201 · again → 400
  `SKU sku00001 is already taken.` · `""` twice → 201 + 201 · 50 characters → 201 · 51 → 400 (sentence) · `"  A1  "` → saved `A1` ·
  `0009` → saved `0009` · `12` sent as a number → 400 `SKU must be text.` · NUL → 400 · edit to another product's SKU → 400 · edit
  keeping its own SKU → 200 · edit to `""` → 200 · a sale of a `HAT-3` product → its sale line snapshot says `HAT-3` ·
  `GET products/suggested-sku/` → 404. Whole `t_api.py` → same verdicts as before (fix a script only where it sent a numeric SKU).
- [ ] **Step 4: Commit** `feat(sku): text SKU checks in the API, suggested-sku endpoint removed`.

### Task 3: App rules (`SkuRules`)

**Files:**
- Create: `Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/Services/Products/SkuRules.cs`
- Modify: `Services/offline/FieldLimits.cs` (`SkuMaxLength = 50`; `SkuMin` / `SkuMax` removed)
- Create: `claude-notes/app-v2/minitests/data-1/skucheck/` (a tiny console project that links `SkuRules.cs`, like the old `limitcheck`)

**Interfaces:**
- Produces: `public static class SkuRules` with
  - `public static string SuggestNext(List<string> skusNewestFirst)`: the algorithm below, `BigInteger` for the numbers;
  - `public static int Compare(string? a, string? b)`: natural order: empty last; walk both texts in chunks (a run of digits or
    a run of other characters); two digit chunks compare as numbers (shorter-without-leading-zeros = smaller, then character by
    character); a digit chunk comes before a non-digit chunk; two non-digit chunks compare ignoring capitals; first difference
    wins; all equal → the shorter text first;
  - `public static bool Matches(string? sku, string lowerTerm)`: SKU contains the term, ignoring capitals;
  - `public static string ForMessage(string? sku)`: `" (SKU X)"`, or `""` when there is no SKU.

- [ ] **Step 1: `SuggestNext`**, in these exact steps:
  1. Clean the list: trim each, drop empties (order kept: newest first). Empty list → `"1"`.
  2. **Pattern SKU** = the first SKU in the list that contains a digit (so normally the newest product's SKU).
     No SKU contains a digit → `"1"` (it can't be taken: no SKU has a digit).
  3. Split the pattern into **prefix** (everything before the LAST run of digits), **digits** (that run), **suffix** (after it):
     `sku00001` → (`sku`, `00001`, ``); `A-99-L` → (`A-`, `99`, `-L`); `77` → (``, `77`, ``).
  4. Over **all** SKUs with exactly the same prefix and suffix and only digits in between, take the biggest middle **as a number**.
  5. Next = biggest + 1, padded with zeros to the pattern's digit count (`0009` + 1 → `0010`; `99` + 1 → `100`, it just grows).
  6. `prefix + next + suffix`; if that exact text is taken, keep adding 1 (at most 1,000 tries, then give up and return `""`).
  Plus `Compare`, `Matches`, `ForMessage` and the `FieldLimits` change. Compiles on its own; nothing calls it yet.
- [ ] **Step 2: Mini test** `skucheck` (lists are newest first): `[]` → `1` · `[3, 2, 1]` → `4` · `[2, 10]` → `11` (numbers, not
  text) · `[9]` → `10` · `[0009]` → `0010` · `[sku00001]` → `sku00002` · `[sku9]` → `sku10` · `[A-99]` → `A-100` ·
  `[HAT-3, SK-0012]` → `HAT-4` · `[HAT, CAP]` → `1` · `[HAT, 2, 1]` → `3` (newest has no number, so the next one with a number sets
  the style) · `[sku2, SKU7, sku1]` → `sku3` (`SKU` is a different prefix, exact text) · `[A1, A3, A4]` → `A5` · a 50-digit number →
  that number + 1 · `[" 5 ", ""]` → `6`.
  Compare: `[sku10, sku2, SKU3, "", 0009, 9, a]` sorts to `9, 0009, a, sku2, SKU3, sku10, ""` (`9` and `0009` are equal as numbers →
  the shorter text first). `Matches("HAT-3", "hat-3")` → true; `Matches("", "a")` → false.
- [ ] **Step 3: Commit** `feat(sku): SkuRules (suggestion, natural sort, search) for the app`.

### Task 4: App: SKU is text everywhere

**Files (each gets only the change listed):**
- Models (`int Sku` → `string Sku = ""`, `int ProductSkuSnapshot` → `string ProductSkuSnapshot = ""`):
  `Models/Products/ProductCacheEntry.cs`, `ProductDetailResponse.cs`, `ProductListItem.cs`, `CreateProductRequest.cs`,
  `Models/Markets/MarketCacheEntries.cs` (3 places), `MarketModels.cs` (2), `MarketRequests.cs` (cart line), `MarketStatsModels.cs` (row `Sku`)
- Delete: `Models/Products/SuggestedSkuResponse.cs`
- `Services/offline/CacheSchema.cs`: `CurrentVersion = 2` (the cache rebuilds: SQLite would turn `0009` into `9` in the old whole-number columns)
- `Services/Products/ProductService.cs`: `GetSuggestedSkuAsync` → `Task<string>` worked out from the cache only
  (`GetSuggestedSkuFromServerAsync` deleted); `CleanProductRequest` trims the SKU; `CheckProductRequest` uses
  `CheckText(request.Sku, "SKU", 0, FieldLimits.SkuMaxLength)`; log lines use `SkuRules.ForMessage`
- `Services/Products/IProductService.cs`: the new signature
- `Services/Products/ProductListBuilder.cs`: a subcategory row's SKU = its lowest child SKU by `SkuRules.Compare` (a plain loop)
- `Services/Markets/MarketStatsBuilder.cs` + `DashboardStatsBuilder.cs`: `ProductKey(int? productId, string sku, string name)`
- `Components/Pages/Home.razor`, `AddProduct.razor`, `EditProduct.razor`, `SyncIssues.razor`, `Market/SaleNew.razor`, `Market/SaleEdit.razor`, `Market/MarketDetail.razor`

**Interfaces:**
- Consumes: `SkuRules.*`, `FieldLimits.SkuMaxLength` (Task 3).
- Produces: `Task<string> IProductService.GetSuggestedSkuAsync()`; `MarketStatsBuilder.ProductKey(int? productId, string sku, string name)`
  returns `"id:<id>"`, or for a deleted product `"gone:<sku>|<name>"`.

- [ ] **Step 1: Models + cache version.** Change the types above; delete `SuggestedSkuResponse.cs`; `CacheSchema.CurrentVersion = 2`.
- [ ] **Step 2: Services.** `GetSuggestedSkuAsync`: all cached SKUs in newest-first order → `SkuRules.SuggestNext`. Newest first =
  phone-made products first (negative ids, most negative first: `-3` was made after `-1`), then synced products by id, highest
  first. An empty cache simply means no products yet → `"1"`. `ProductListBuilder` and `ProductKey` as listed (update its 5 call
  sites to pass the snapshot name).
- [ ] **Step 3: Home.** Sorting by SKU uses `SkuRules.Compare` (a separate `if` branch, since the other columns use the simple
  `OrderBy`), then reversed for High–Low; search uses `SkuRules.Matches` (contains, ignoring capitals, like the market searches
  already do; was "exactly equal number"); the SKU badge only shows when there is one.
- [ ] **Step 4: Add / Edit Product.** SKU box = text, `maxlength="50"`, no number keyboard; placeholder `e.g. <suggestion>` plus a
  small "Use <suggestion>" button that fills it; empty = no SKU (no error); taken check = `HashSet<string>` with exact compare,
  skipping empties, message `SKU X is already taken. Next available: <suggestion>.` (the app adds the suggestion from its cache);
  success messages use `SkuRules.ForMessage`. (Only what DATA-1 needs: the pages get their real redesign in 3.4.)
- [ ] **Step 5: Market pages + Sync Issues.** New Sale search / product line / cart line and Sale Edit show "SKU X" only when there
  is one; Market Detail badge the same; Sync Issues text via `SkuRules.ForMessage`. Build: Windows 0 errors, Android compiles.
- [ ] **Step 6: Mini test (app, Windows + Android)** against the seeded account:
  - a) add a product with SKU `0009` → Home shows `0009`; restart the app (from cache) → still `0009`.
  - b) add two products with no SKU → both saved; edit one, keep the SKU empty → saved.
  - c) search `hat-3` on Home, New Sale, Market Detail → finds `HAT-3`.
  - d) Home sort by SKU: `2` before `10`, `sku2` before `sku10`, empty SKUs at the bottom (Low–High).
  - e) delete a product that's in old sales → the market's "What's selling" still lists it once, with its name.
  - f) offline: add a product with SKU `X-1` → appears at once; back online → synced, no Sync Issue.
  - g) market totals on the dashboard are the **same** as before the change (noted in Task 5 before starting Task 4).
  - h) Add Product with an empty cache (brand-new account, offline) → suggestion `1`, no error.
- [ ] **Step 7: Commit** `feat(sku): app treats SKU as optional text`.

### Task 5: Seed, docs, finish

- [ ] **Before Task 4** (so the numbers can be compared): note the dashboard totals of the seeded account in `minitests/data-1/before.md`.
- [ ] `seed_demo`: SKUs become a mix: 60 plain numbers, 60 like `SKU-0001`, 30 empty (so every case shows up in the app).
- [ ] `claude-notes/audit/limits-table.md`: SKU row → "optional text, 0–50, unique when filled in" (`SkuMaxLength`).
- [ ] Flow doc `claude-notes/app-v2/flows/DATA-1-sku-explained.md`: where a SKU is checked (app + server), where it's suggested,
  sorted and searched (app only), why snapshots keep the old text, the cache version bump.
- [ ] `05-bug-and-test-log.md`: T-1…T-3 marked "mini-tested, real tests owed".
- [ ] Privacy Policy: **no change** (the SKU was already collected).
- [ ] Rebuild the audit DB, run the audit scripts → same verdicts as before.
- [ ] **The user's app test** (Task 4 Step 6 list on their own devices) → merge `v2/data-1-sku` into `main`.
