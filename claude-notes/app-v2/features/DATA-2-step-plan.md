# DATA-2 Implementation Plan: product fields (default, suggested, custom)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Status:** written 2026-12-12 from the code on `main` (after DATA-4). **Waiting for the user's OK.** Branch: `v2/data-2-fields`.

**Goal:** Each account chooses which product fields it uses. SKU, description, photo and patterns can be switched off. Five
built-in suggested fields are added (low stock level, cost, colour, size, created at), and people can make their own custom fields
(text, number, money, yes/no, date, pick from a list). Add / Edit Product only show the fields that are on. Sales start remembering
the product's cost, so profit can be shown later (3.6).

**Architecture (AD-4):** Server = one new table `FieldDefinition` (the field list), 5 new real columns on `Product`, one JSON column
`custom_values` on `Product`, and `unit_cost_snapshot` on `SaleItem`. Endpoints: one GET for the field list plus its writes. No
product endpoint is added; the existing create / update carry the new values. Phone = one new cache table, a field service that copies
`AccountSettingsService` (cache first, changes online only), and the product cache / request / pages carry the new values.

**Tech Stack:** Django 5.2 + DRF, PostgreSQL (JSONField), .NET MAUI Blazor Hybrid, sqlite-net-pcl, System.Text.Json.

**Spec:** `features/DATA-2-product-fields.md` (design, 2026-12-11), `06-master-plan.md` AD-2 / AD-4, `02-gaps-and-questions.md`
Q3 / Q25 / Q26 / C-new-1, `working-rules.md` §4 + §6d, bug log T-6.

## Decisions for you to check

**Part A: the design's open questions (Q-F1 to Q-F9), my picks unchanged from the design.**

| # | Question | My pick |
|---|---|---|
| Q-F1 | Can a custom field be **required**? | **No** for now (import and offline get much harder). |
| Q-F2 | Can built-in labels be renamed ("Colour" → "Yarn colour")? | **Yes**, the label only. The special powers stay. |
| Q-F3 | Colour / size per child product of a subcategory? | **Yes**: each product (child) has its own values. That's how it works anyway. |
| Q-F4 | Removing a pick-list option that products use | **Allowed.** Those products keep the old text, shown greyed with "not in the list any more". |
| Q-F5 | Custom fields in market stats | **Later** (5.7), only for pick-list and yes/no fields. |
| Q-F6 | SKU switched off: does search still match SKUs? | **No.** Hidden means hidden everywhere. |
| Q-F7 | Limits | 30 custom fields, short text 500, long text 5,000, pick list up to 50 options of 1–50 characters, label 1–40. |
| Q-F8 | "Show as a Home column by default" tick per field? | **No.** Columns belong to the layout profile (HOME-3, page 3.3). |
| Q-F9 | Created at editable for old products? | **No.** Filled in automatically; "unknown" for products made before DATA-2. |

**Part B: new decisions from reading the code.**

| # | Question | My pick | Why |
|---|---|---|---|
| D1 | Migration number | **0045** (0044 = DATA-4) | next free number |
| D2 | **How custom values travel and are stored** | **Every custom value is text**: `{"17": "Chunky", "18": "4.5", "19": "true", "20": "2026-12-12"}`. The field's kind says how to read the text. The server checks that the text fits the kind and stores the cleaned text. | On the phone this is a plain `Dictionary<string, string>`. Mixed types would need `JsonElement`, which is harder to read and rewrite. Money stays exact ("4.50", never 4.4999). |
| D3 | Kinds and their limits | `text` (0–500) · `long_text` (0–5,000) · `whole_number` (−1,000,000 to 1,000,000) · `decimal` (same range, at most 3 decimal places) · `money` (0.00–999,999.99) · `yes_no` ("true" / "false") · `date` (YYYY-MM-DD, years 1900–2100) · `choice` (one of the field's options when saved from the app) | The same three-places rule as today: `limits.py`, `FieldLimits.cs`, `limits-table.md`. |
| D4 | Removing one custom value | Send `null` or `""` for that field: the key is removed from `custom_values`. | An empty box means "no value", like SKU. |
| D5 | **Built-in field rows** | Made on the **first `GET fields/`** for an account (the DATA-4 `get_or_create_one` idea). The migration makes them now for every existing account with SKU, description, photo and **patterns on**. A brand-new account gets SKU, description and photo on, everything else off. | Nothing disappears for the real account. No signup code changes. |
| D6 | **An edit only sends the custom values that changed** | The server **merges** them into the stored ones. | Same reason as the stock in F3a-2: an edit queued on one phone must not wipe a value another device changed in the meantime. The built-in fields keep today's behaviour (the edit sends them all). |
| D7 | **Stale values** (the "never block the outbox" rule, lesson of audit B-2) | A value for a field id that doesn't exist (deleted meanwhile) → **ignored and logged**, never a 400. A pick-list value that isn't in the list any more → **kept** (Q-F4). A value of the wrong shape for its kind (e.g. "abc" for a number) → 400. | The kind of a field never changes, so a wrong shape can only come from a hand-made request or a bug, never from an old queued edit. |
| D8 | Created at for a product made **offline** | The phone sends its own time as `created_at`. The server reads it with the existing `read_device_time` (up to 7 days back or 5 min ahead, else "now"). Not changeable after that. | Copies F3d (`sold_at`). Otherwise an offline product would get the time it synced. |
| D9 | Cost | Money 0.00–9,999.99 (the same column size as price). `unit_cost_snapshot` = the product's cost when the sale is **saved on the server**. It's empty for older sales, and empty when the product has no cost. | Q26. Profit is only worked out (in 3.6) for lines that have a cost. |
| D10 | **What uses the new fields in DATA-2** | The product form and the SKU hiding (Task 7). Nothing else yet: the low-stock marker and filter (HOME-7) come in 3.3, profit (MKT-5) in 3.6, new Home columns (HOME-5) in 3.3. | DATA-2 is the data side only, like DATA-4. |
| D11 | Plain form layout | The built-in boxes stay where they are today and are shown or hidden by their switch. A new **"More fields"** section below lists the new built-ins and the custom fields in `position` order, using one `FieldEditor.razor` per box. Full ordering of every field comes with the 3.4 redesign. | Rewriting both 1,000-line pages now would be thrown away in 3.4. |
| D12 | Where fields are managed | A **"Product fields"** section on the temporary `/settings` page (DATA-4 Task 7): turn on/off, rename, move up/down, add custom, edit the pick list, delete custom. Online only (AD-2 message). The real page is 3.2. | Same approach as DATA-4. |
| D13 | Delete a custom field: "this removes X values" | The **phone counts** them from its product cache. No endpoint. | Working rules §4: "could the app work this out from its cache?" |
| D14 | Labels | Unique per account **across built-in and custom** fields, capitals ignored ("colour" can't be made while "Colour" exists). | Two boxes with the same name on one form would be confusing. |
| D15 | Phone cache version | **No bump.** sqlite-net adds missing columns when the table is created. Old rows get empty values, which is what the server holds for existing products anyway, and the next product refresh fills the rest. Checked on a copy of the real cache in Task 5. | A bump throws away unsent changes (AD-5) for nothing. |
| D16 | URLs | Copy the products style: `fields/`, `fields/create/`, `fields/<id>/update/` (PUT, partial), `fields/<id>/delete/`. | Same as the rest of the API (DATA-4 D8). |
| D17 | Terms | Bump `TERMS_VERSION` + `TERMS_CHANGES`, because the Privacy Policy gains custom product data. | Working rules §6d. |

## Global Constraints

- Backend rule: model + migration, serializer, view checks. One GET for the field list. Nothing calculated on the server, nothing
  added to `/me/`, no product endpoint added.
- Every write: signed in + `HasAcceptedTerms`, body through `readers`, `@idempotent`, `save(update_fields=...)`.
- Field-list changes: **online only** (AD-2). Message, exactly: *"Connect to the internet to change this. It changes it on all your
  devices."* Product values: phone first + outbox, as today.
- A field turned **off** keeps its values. Only deleting a **custom** field removes values.
- Plain code, comments say why, copy existing patterns (`AccountSettingsService`, `layout_profile_create`, `SkuRules`).
- Never touch the old web app. Mini tests in `claude-notes/app-v2/minitests/data-2/`. Bugs → bug log the same day.
- Done means: `manage.py check` + `makemigrations --check` clean, Windows Debug 0 errors, Android compiles, earlier mini tests
  (`t_sku_api` 16/16, DATA-4 `t_api` 31/31) still pass.

## Review Focus

1. **A queued edit carries a value for a field deleted on another device** → the server ignores it, the outbox keeps moving (T-6).
   Task 4 Step 1 + app test case f.
2. **Turning a field off and on again** brings every value back, on the server and in the phone cache. Task 3 + app test case b.
3. **Two devices edit different custom fields of the same product offline** → both values survive (the D6 merge). Task 4 Step 1.
4. **A 31st custom field** (also two at the same moment) is refused. Task 3 Step 1.
5. **The real account after migration 0045**: SKU, description, photo and patterns are all still on; no product changed. Task 1 Step 1.

---

### Task 1: Server models (migration 0045)

**Files:** Modify `inventory/models.py`, `inventory/limits.py`, `inventory/admin.py`. Create `migrations/0045_product_fields.py`
(generated, then the backfill step added by hand and read). Test: `minitests/data-2/t_models.py`.

**Produces:**
- `FieldDefinition(user FK, key Char(30, blank) — "" for custom, label Char(40), kind Char(20), choices JSON(list, default []),
  enabled bool, position int, is_builtin bool, created_at, updated_at)` + `UniqueConstraint(Lower("label"), "user")` +
  `UniqueConstraint("user", "key", condition=~Q(key=""))` (one row per built-in per account).
- `FieldDefinition.ensure_builtins(user)`: makes any missing built-in rows with the new-account defaults (D5). Safe to call twice and
  from two requests at once (the `get_or_create_one` savepoint idea).
- `Product` gets: `low_stock_level` PositiveInteger(null) · `cost` Decimal(6, 2, null) · `colour` Char(50, blank, "") ·
  `size` Char(50, blank, "") · `created_at` DateTime(null) · `custom_values` JSON(dict, default {}).
  Check constraint: `cost >= 0` (when filled in).
- `SaleItem` gets `unit_cost_snapshot` Decimal(6, 2, null).
- Migration backfill: for every existing user, the 9 built-in rows with SKU, description, photo, patterns **on** (D5). Existing
  products keep `created_at` empty.
- limits: `FIELD_LABEL_MIN/MAX = 1/40`, `CUSTOM_FIELDS_MAX = 30`, `FIELD_TEXT_MAX = 500`, `FIELD_LONG_TEXT_MAX = 5000`,
  `FIELD_NUMBER_MIN/MAX = -1_000_000/1_000_000`, `FIELD_DECIMAL_PLACES = 3`, `FIELD_MONEY_MAX = Decimal("999999.99")`,
  `FIELD_DATE_MIN_YEAR/MAX_YEAR = 1900/2100`, `CHOICES_MAX = 50`, `CHOICE_MIN/MAX = 1/50`, `COLOUR_SIZE_MAX = 50`,
  `COST_MAX = Decimal("9999.99")`, `FIELD_KINDS = [...]`, `BUILTIN_FIELDS = [...]` (key, label, kind, on for new accounts).

- [ ] Step 1: write `t_models.py`: `ensure_builtins` twice → 9 rows, not 18; labels "Yarn" and "yarn" → IntegrityError; a
      product saves with all new columns empty; `cost = -1` → IntegrityError; deleting the user deletes its fields. Plus the
      migration on a copy of the dev DB: every existing user has 9 rows with SKU / description / photo / patterns on, and the
      products table is byte-for-byte the same apart from the new empty columns. Run → fails (models missing).
- [ ] Step 2: add the models, `makemigrations`, add the backfill step, read the migration, `migrate`. Admin: read-only, like DATA-4.
- [ ] Step 3: run → all PASS. `check` + `makemigrations --check` clean. Commit `feat(fields): server models (0045)`.

### Task 2: Server value rules (one reader per kind)

**Files:** Create `inventory/field_values.py`. Modify `inventory/readers.py` (3 new readers). Test: `minitests/data-2/t_field_values.py`.

**Produces:**
- `readers.read_decimal(value, label, minimum, maximum, places)`, `readers.read_date(value, label)`, `readers.read_choice_list(value)`
  (the pick list: a list, ≤ 50 items, each 1–50 characters, trimmed, no repeats ignoring capitals).
- `field_values.clean_custom_value(field, value) -> (text | None, problem | None)`: `None` / `""` → `None` (remove, D4); otherwise
  one plain `if` per kind that calls the matching reader and turns the result back into text (D2). Sentences name the field:
  `"Hook size must be a number from -1,000,000 to 1,000,000."`
- `field_values.merge_custom_values(product, sent, user_fields) -> (dict | None, problem | None, ignored_ids)`: checks every sent
  value first, then merges (D6). Unknown ids go into `ignored_ids` (D7), never a problem.

- [ ] Step 1: write `t_field_values.py`: every kind at its limit and limit + 1, wrong shapes (`"abc"` for a number, `"2026-13-01"`,
      `"yes"` for yes/no), money `"4.5"` → `"4.50"`, decimal with 4 places → refused, choice not in the list → kept (D7), `""` →
      removed, an unknown field id → ignored and listed, a merge keeps values that weren't sent. Run → fails.
- [ ] Step 2: write the readers and `field_values.py`.
- [ ] Step 3: run → all PASS. Commit `feat(fields): value rules for each field kind`.

### Task 3: Server field-list endpoints

**Files:** Modify `api_views.py`, `api_url.py`. Test: `minitests/data-2/t_fields_api.py` (in-process `APIClient`, cleans up after itself).

**Produces (all under `/api/`):**
| URL | Method | Reply |
|---|---|---|
| `fields/` | GET | `ensure_builtins` first, then every field ordered by `position`, `id`: `{id, key, label, kind, choices, enabled, position, is_builtin, updated_at}` |
| `fields/create/` | POST `{label, kind, choices?}` | the new custom field, 201, `enabled` true, put last |
| `fields/<id>/update/` | PUT `{label?, enabled?, choices?, position?}` | the field. Built-ins: label, enabled and position only (`choices` → 400) |
| `fields/<id>/delete/` | DELETE | `{success: true, values_removed: N}`. Built-ins → 400 *"Built-in fields can be turned off, not deleted."* |

- `field_to_json(field)` helper (the market pattern). Create, rename and delete lock the user row (copy `layout_profile_create`).
- Delete removes `str(id)` from every one of the account's products' `custom_values` in the same transaction.

- [ ] Step 1: write `t_fields_api.py`: GET on a new account → 9 built-ins with the new-account defaults; create each kind; label 41
      characters → 400; "colour" while "Colour" exists → 400 *"A field called colour already exists."*; 30 custom fields ok,
      31st → 400, and 2 creates at once at 29 → only one gets in; `kind: "photo"` → 400; choice field with 51 options → 400;
      turn "Description" off → product descriptions untouched, on again → same values; rename a built-in → ok; delete a custom field
      used by 3 products → `values_removed: 3`, the values gone, other keys kept; delete a built-in → 400; someone else's id →
      404; no terms → 403. Run → fails.
- [ ] Step 2: write the views and URLs.
- [ ] Step 3: run → all PASS. Commit `feat(fields): field list endpoints`.

### Task 4: Server products and sales carry the new values

**Files:** Modify `serializers.py` (`ProductDetailSerializer`), `api_views.py` (`create_product`, `update_product`, `sale_create`,
`sale_item_to_json`, `account_export`), `management/commands/seed_demo.py`. Test: `minitests/data-2/t_product_values_api.py`.

**Produces:**
- The product JSON gains `low_stock_level`, `cost`, `colour`, `size`, `created_at`, `custom_values`.
- `create_product` / `update_product`: read the 4 editable built-ins like the other fields (create also reads `created_at`, D8), then
  `merge_custom_values`. Ignored ids are logged at warning level with the product id and field id (never the value).
  Update saves `custom_values` only when something changed.
- `sale_create`: `unit_cost_snapshot = product.cost`. `sale_item_to_json` sends it (null when empty).
- `account_export`: a `fields.csv` file, and the products CSV gains the new columns plus one column per custom field (by label).
- `seed_demo`: DemoShop gets cost and low stock on some products and 2 custom fields ("Yarn weight" pick list, "Hook size"
  decimal), so the app test has data.

- [ ] Step 1: write the test: create with every new value → stored and returned; update sending only field 17 → field 18 untouched
      (D6); two updates to different custom fields of one product → both kept (Review Focus 3); a value for a deleted field id → 200,
      ignored, logged (Review Focus 1); `"abc"` for a number field → 400 and **nothing** saved (not even the name sent with it);
      `created_at` 10 days back → "now"; a sale of a product with cost 3.20 → line `unit_cost_snapshot` 3.20, later cost change →
      the old line unchanged; a product without cost → null; the export zip has `fields.csv` and the new columns. Run → fails.
- [ ] Step 2: implement.
- [ ] Step 3: run → PASS; `t_sku_api` 16/16; DATA-4 `t_api` 31/31; audit `t_api.py` unchanged. Commit
      `feat(fields): products and sales carry the new values`.

### Task 5: Phone models, cache and services

**Files:** Create `Models/Products/FieldDefinitionModel.cs`, `Models/Products/FieldDefinitionCacheEntry.cs`,
`Models/Products/FieldRequests.cs`, `Services/Products/FieldValueRules.cs` (the phone copy of Task 2's rules, like `SkuRules`),
`Services/Products/IFieldService.cs` + `FieldService.cs`. Modify `ProductCacheEntry`, `ProductDetailResponse`,
`CreateProductRequest`, `ProductService` (`ToCacheEntry`, `ToDetailResponse`, `BuildProductFromRequestAsync`, `CheckProductRequest`),
`FieldLimits.cs`, `Models/Markets/MarketModels.cs` `SaleItemModel` + `MarketCacheEntries.cs` `SaleItemCacheEntry`
(`UnitCostSnapshot`, nullable; a sale made on the phone leaves it empty until the server's copy arrives), `LocalDatabaseService` (create the new table), `MauiProgram.cs`.
Test: `minitests/data-2/fieldcheck/` (console project linking `FieldValueRules.cs` + `FieldLimits.cs`).

**Produces:**
- `IFieldService`: `GetFieldsAsync()` (cache first, background refresh, `Changed` event), `IsOn(string key)`,
  `CreateAsync / UpdateAsync / MoveAsync / DeleteAsync` → `(bool Success, string? Error)`, offline → the AD-2 message.
  `CountValuesAsync(int fieldId)` for the delete confirm (D13).
- `ProductCacheEntry` + `ProductDetailResponse` gain `LowStockLevel`, `Cost`, `Colour`, `Size`, `CreatedAt`, and
  `CustomValuesJson` / `CustomValues` (`Dictionary<string, string>`, D2).
- `CreateProductRequest` gains the 4 editable built-ins, `CreatedAt` (create only, left out when null), and `CustomValues` (only the
  changed ones, D6; left out when empty).
- `FieldValueRules.Check(kind, text, label)` returns the same sentences as the server.

- [ ] Step 1: `fieldcheck`: the same cases as `t_field_values.py`, with the same sentences. Run → fails (class missing).
- [ ] Step 2: write `FieldValueRules` + the `FieldLimits` rows; `fieldcheck` → PASS.
- [ ] Step 3: models, cache entry, `FieldService` (copying `AccountSettingsService`), product + sale-item changes. A product edit
      made offline merges its changed custom values into the cached row at once, so the page shows them before sync.
- [ ] Step 4 (D15): copy the real Windows cache file, open it with the new build → new columns present, old rows readable, the
      outbox rows still there. Windows build 0 errors, Android compiles. Commit `feat(fields): phone cache, models and field service`.

### Task 6: Product fields section on the temporary settings page

**Files:** Modify `Components/Pages/SettingsTemp.razor`.

Plain list of fields: on/off switch, label box + Save, ↑ / ↓ (sends the new `position` of the two fields that swapped), and for
custom fields: edit pick-list options, Delete (confirm: *"Delete Hook size? This removes it from 12 products."*). An "Add field" form
(label + kind + options for pick lists). Every action is online only.

- [ ] Step 1: build; on Windows: add one field of each kind, rename "Colour", turn SKU off and on, move a field, delete a custom
      field. Reopen the page → kept. Offline → the AD-2 message. Commit `feat(fields): manage fields on the temporary settings page`.

### Task 7: Plain dynamic Add / Edit Product + SKU off

**Files:** Create `Components/Products/FieldEditor.razor` (one box per kind: text, long text, number, decimal, money, yes/no,
date, pick list; a pick-list value no longer in the list shows greyed with "not in the list any more", Q-F4). Modify
`AddProduct.razor`, `EditProduct.razor`, `Home.razor`, `Market/SaleNew.razor`, `Market/SaleEdit.razor`, `Market/MarketDetail.razor`,
`SyncIssues.razor` (the SKU texts), and the SKU search in `SkuRules` / `TemporaryFilterService` users.

**Produces:**
- Add / Edit Product: the SKU, description, photo and patterns blocks are wrapped in `@if (_fields.IsOn("..."))` (D11). A "More
  fields" section lists the enabled new built-ins and custom fields in `position` order through `FieldEditor`. Save checks each value
  with `FieldValueRules` before anything is queued (as F5e). A hidden built-in keeps its loaded value in the request, so nothing is
  wiped. Edit sends only the custom values that changed (D6).
- SKU off: the SKU box, the Home SKU column, the "SKU" text on market pages and Sync Issues, and SKU matching in searches are all
  skipped (Q-F6).

- [ ] Step 1: add `FieldEditor` and the Add Product changes; build; add a product with every kind filled in → it shows on Edit.
- [ ] Step 2: Edit Product; build; change one custom value offline → sync → the server has it, the others unchanged.
- [ ] Step 3: SKU off everywhere (`grep -n "Sku" Components` checked line by line); build Windows + Android. Commit
      `feat(fields): plain dynamic product form, SKU can be switched off`.

### Task 8: Finish

- [ ] Flow doc `flows/DATA-2-fields-explained.md` (the field list, where values live, the merge, the stale rule, offline, why text);
      `limits-table.md` rows; design doc §5 marked done; bug log (T-6).
- [ ] Privacy Policy EN + FR: custom fields and their values, cost, colour / size, created at (product data you type, kept like the
      rest of your inventory, in the export, deleted with the account). `TERMS_VERSION` + `TERMS_CHANGES` (D17).
- [ ] One reviewer on the branch diff (review-cost rule); fix Important findings with a test that failed first.
- [ ] **Your app test** (sent in the chat): (a) the real account after the migration: SKU, description, photo, patterns all still
      there; (b) turn Description off → gone from the form, on again → the text is back; (c) make one custom field of each kind and
      fill them in on a product; (d) turn SKU off → no SKU on Home, Add / Edit, sale pages, search; (e) a sale of a product with a
      cost → the export's sale line has the cost; (f) phone offline edits a custom value while Windows deletes that field → the
      phone syncs with no Sync Issue; (g) Windows and phone each change a different custom field of one product offline → both
      kept; (h) delete a custom field → the confirm counts the right number of products.
- [ ] Merge to main after it passes. Push only with your OK (migrations 0043 + 0044 + 0045 go to Neon together, after a backup).
