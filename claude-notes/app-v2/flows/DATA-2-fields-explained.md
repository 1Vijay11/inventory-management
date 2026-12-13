# DATA-2: how product fields work (built-in, suggested and your own)

Built 2026-12-13 on branch `v2/data-2-fields`. Design: `features/DATA-2-product-fields.md`. Step plan:
`features/DATA-2-step-plan.md` (decisions D1–D17, picks Q-F1..Q-F9).

## The idea in one picture: a menu and a box of notes

- **The menu** = the account's list of fields (`FieldDefinition`, one row per field). It says *which* boxes the product form has,
  their names, their kind, their order and whether they're switched on. It never holds a product's values.
- **The box of notes** = each product's `custom_values`, a small JSON object keyed by the field's id:
  `{"17": "Chunky", "18": "4.5", "19": "true", "20": "2026-12-12"}`. Every value is **text** (D2); the menu says how to read it.

Built-in fields are on the menu too (so they can be switched off, renamed and moved), but their values live in real `Product`
columns, not in the box of notes.

| Field | Kind | Value lives in | Switched on for |
|---|---|---|---|
| SKU, Description, Photo | text / long text / photo | `Product.sku`, `.description`, `.image` | every account |
| Patterns | patterns | `PatternFile` rows + `Product.patternDescription` | existing accounts (0045 backfill); off for new ones |
| Low stock level, Cost, Colour, Size, Created at | whole number / money / text / text / date | `Product.low_stock_level`, `.cost`, `.colour`, `.size`, `.created_at` | nobody (switch on in Settings) |
| Your own fields (max 30) | text, long text, whole number, decimal, money, yes/no, date, pick list | `Product.custom_values["<field id>"]` | when you make them |

Switching a field **off** only hides its box. The values stay, and come back when it's switched on again.

## Server (Django)

- **Migration 0045:** `FieldDefinition` + the new Product columns + `SaleItem.unit_cost_snapshot`. A `RunPython` step gives every
  existing account the 9 built-ins with SKU / description / photo / patterns **on** (so nothing disappears). New accounts get them
  from `FieldDefinition.ensure_builtins(user)` the first time `GET fields/` runs.
- **Endpoints** (`api_views.py`, bottom; one GET, backend rule):

  | URL | Method | Does |
  |---|---|---|
  | `fields/` | GET | the list in form order (`position`, then `id`) |
  | `fields/create/` | POST `{label, kind, choices}` | a custom field; max 30 (user-row lock); goes last |
  | `fields/<id>/update/` | PUT (partial) `{label, enabled, choices, position}` | `kind` is ignored: it can never change |
  | `fields/<id>/delete/` | DELETE | custom only; removes the value from every product; answers `values_removed` |

  Names are unique per account **ignoring capitals**, built-ins included ("A field called Cost already exists.").
- **`field_values.py`:** `clean_custom_value(field, value)` (one `if` per kind, gives back clean text) and
  `merge_custom_values(stored, sent, fields_by_id)`.
- **Products:** create / update read `low_stock_level`, `cost`, `colour`, `size` (only if sent) and `custom_values` (merged).
  `created_at` is the phone's time on create only (kept if within 7 days back / 5 minutes ahead, else "now", D8).
- **Sales:** each sale line copies the product's cost into `unit_cost_snapshot` when the server saves the sale (Q26), so a later cost
  change doesn't rewrite old profit.
- **Export:** `fields.csv`, the new product columns, one column per custom field (headed by its name), `unit_cost` on sale lines.

## The merge (D6): why an edit sends only what changed

The app sends `custom_values` with **only the values the person changed**, e.g. `{"18": "5"}`. `""` means "remove this value".
The server:
1. checks **every** sent value first (one bad value → 400, nothing saved);
2. skips ids that aren't this account's custom fields (D7, below);
3. copies what's stored, applies the changes, saves.

So two devices changing **different** fields of the same product offline both win, instead of the last one wiping the other.

## The stale rule (D7): never block the outbox

An edit can wait offline for days. Meanwhile the field might be deleted, or a pick-list option removed, on another device.
- A value for a **deleted field** (unknown id) is **ignored and logged** (ids only), never a 400. Ids are never reused, so an old key
  can't land in a new field.
- A pick-list value **no longer in the list** is **kept**. The form shows it greyed: *"Aran" is not in the list any more.*

Why: a 400 would turn into a Sync Issue that blocks everything queued after it (audit B-2).

## Why every value is text (D2)

- The phone keeps them in a plain `Dictionary<string, string>`: one shape for every kind.
- Money stays exact: `"4.50"`, never `4.4999`.
- One form per kind on both sides: decimals as the shortest text (`"4.50"` → `"4.5"`), money with 2 decimals, dates `2026-12-31`,
  yes/no `"true"` / `"false"`. The phone (`FieldValueRules`) and the server (`field_values.py`) give the **same answers and sentences**
  (`fieldcheck` 59/59 = `t_field_values.py` 68/68 cases).

## Phone (MAUI)

- **`FieldService`** (copies `LayoutProfileService`): `GetFieldsAsync()` reads the `FieldDefinitionCache` table and refreshes in the
  background; `IsOn("sku")` answers from the last list read (before the first download: SKU / description / photo / patterns on).
  Create / update / move / delete are **online only** (AD-2 message: *"Connect to the internet to change this. It changes it on all
  your devices."*). `CountValuesAsync(id)` counts from the product cache for the delete question (D13, no endpoint).
- **Product cache:** new nullable columns (`LowStockLevel`, `Cost`, `Colour`, `Size`, `CreatedAt`, `CustomValuesJson`). No cache
  version bump (D15): sqlite-net adds the columns, old rows read empty (`cachecheck` 14/14 on a copy of the real cache).
- **Saving a product** (`ProductService`): `CleanCustomValuesAsync` checks each changed value with `FieldValueRules` before anything is
  queued, drops values for fields it doesn't know, and an edit's changed values are merged into the cached row at once
  (`ProductCustomValues.Merge`, the same rule as the server), so the page shows them before the sync.
- **The form** (`ProductFormFields` + `Components/Products/FieldEditor.razor`): the four old blocks follow their switch; a "More fields"
  section shows the other switched-on fields in order, one `FieldEditor` box each. Edit loads **every** value (also of switched-off
  fields), so a hidden box is sent back unchanged. `formcheck` 21/21.
- **Settings:** the "Product fields" section on the temporary `/settings` page (on/off, rename, ↑/↓, options one per line, add, delete
  with *"Delete Hook size? This removes it from 12 products."*).
- **SKU off (Q-F6):** hidden on Add / Edit, the Home column + search (a saved "sort by SKU" sorts by name), market detail, new / edit
  sale, Sync Issues titles and the success messages. The SKUs themselves are kept.

## Limits (same numbers in `limits.py` and `FieldLimits.cs`)

Field name 1–40; 30 custom fields; text 500; long text 5,000; whole number and decimal −1,000,000 to 1,000,000 (decimal: at most 3
places, never rounded); money 0.00–999,999.99; date 1900–2100; pick list 1–50 options, each 1–50 characters, no duplicates ignoring
capitals; colour / size 50; cost 0.00–9,999.99; low stock 0–100,000. Full table: `audit/limits-table.md`.

## Known gaps (accepted)

- **Orphan key race:** a product update landing at the very moment a field is deleted can leave that field's key in
  `custom_values`. Harmless: nothing shows a key whose field doesn't exist, and ids are never reused.
- **Low stock / cost / colour / size are "last save wins"** (review, corrected): unlike your own fields, Save always sends all four,
  like the name, price and description. So if phone A sets Colour while offline and phone B (which still had the old colour) saves
  any change to the same product, whichever syncs LAST decides the colour. An edit queued by the app before this version does the
  same with empty values. Changing this means sending every product field only when changed (a bigger change, see the decisions log).
- **A half-finished move:** ↑/↓ sends two small updates. If the second fails, both fields have the same position and sort by id, so
  the move can look undone (with an error shown). The next move fixes it.
- **Not yet done (review minors, deferred):** two syncs of the same product in the same few milliseconds can lose one custom value
  (no row lock on the merge); a custom field named like a product column (e.g. "price") gives the export two columns with that name.
- **Switches are read when a page opens:** a field switched on another device shows on the product form after reopening it.
- **A sale made on the phone** has no cost on its line until the server's copy comes back.
