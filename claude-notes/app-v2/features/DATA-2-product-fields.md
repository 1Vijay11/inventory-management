# DATA-2 · Product fields: default, suggested and custom (design)

*Written 2026-12-11. **Design level + open questions.** The user said this needs a lot more planning (it's the riskiest feature,
C-new-1), so the open questions below get answered and the step-by-step plan gets written **before any code**, after DATA-4 is
merged.* Branch when it starts: `v2/data-2-fields`. Covers wishlist **DATA-2** (all parts), and the data side of HOME-5, HOME-7,
MKT-5, IO-2's "leftover column → custom field".

## 1. The idea in one picture

```
Account's field list (FieldDefinition rows)                Each product
───────────────────────────────────────────                ─────────────────────────────────────────
core (always on, not in the list): name, price, stock, discontinued, categories / subcategory (DATA-3 switches)
built-in, default ON:  SKU · Description · Photo           → real columns (exist today)
built-in, suggested:   Patterns · Low stock level · Cost   → real columns (patterns exist; the rest are new)
                       · Colour · Size · Created at
custom (made by the person): "Yarn weight" (pick list),    → one JSON column: custom_values = {"17": "Chunky", "18": 4.5}
  "Hook size" (number), "Gift wrapped" (yes/no)…
```

Why this split (AD-4): built-in fields get real typed columns because the app gives them **special powers** (low stock → the stock
marker, filter and alerts; cost → profit; created at → sorting). Custom fields can be anything, so they live in one JSON column
described by the field list: no database change when someone adds a field, and the phone stores them like it stores categories today.

## 2. Server

**`FieldDefinition`** (per account):
| Column | Meaning |
|---|---|
| `key` | built-ins: `sku`, `description`, `photo`, `patterns`, `low_stock_level`, `cost`, `colour`, `size`, `created_at`; custom: empty (the row id is the key) |
| `label` | what the person sees; custom: 1–40 characters, unique per account ignoring capitals |
| `kind` | `text` (≤ 500), `long_text` (≤ 5,000), `whole_number`, `decimal`, `money` (like price), `yes_no`, `date`, `choice` |
| `choices` | for `choice`: up to 50 options, each 1–50 characters |
| `enabled` | shown in Add / Edit Product and offered as a column |
| `position` | order on the product form |
| `is_builtin` | built-ins can't be deleted or change kind, only turned on/off and moved |

**`Product` gets:** `low_stock_level` (whole number, empty = use the account default from DATA-4) · `cost` (money, empty) · `colour`
(text ≤ 50) · `size` (text ≤ 50) · `created_at` (filled automatically for new products; **empty for existing ones** = "unknown") ·
`custom_values` (JSON object: field id → value).

**`SaleItem` gets** `unit_cost_snapshot` (money, empty): the product's cost at the moment of the sale, so old profit never changes when
the cost is edited later (Q26). Added here so sales start recording cost the day the field exists; the profit stats come in 3.6.

**Rules:**
- A field turned **off** keeps its values (hidden, not deleted), so turning it back on brings them back.
- Deleting a **custom** field removes its values from every product (online only, with a "this removes X values" confirm).
- A custom field's kind can't change (delete + create instead): no value conversions.
- At most **30** custom fields per account.
- A product edit queued offline that carries a value for a field deleted meanwhile → the server **ignores** that value and logs it
  (never a 400: one stale value must not block the whole outbox, the lesson of audit B-2).
- Product create / update: built-in fields as normal keys; `custom_values` **merges** per field (`null` removes one value).

**Endpoints** (backend rule: one GET per model + its writes, nothing calculated): `GET fields/` · `POST fields/` (custom) ·
`PATCH fields/<id>/` (label, enabled, choices, **position**: reordering = the app sends the new position of each field that moved) ·
`DELETE fields/<id>/` (custom only). Field changes need internet (AD-2). Products: model + serializer + the create / update checks carry
the new columns and `custom_values`; no new product endpoints.

**Migration:** existing accounts get the built-in rows with `enabled` = what they use today (SKU, description, photo, patterns **on**,
so nothing disappears for the real account); new accounts get the defaults (SKU, description, photo on; the rest off).

## 3. Phone

- `FieldDefinitionCacheEntry` table; `ProductCacheEntry` gets the new columns + `CustomValuesJson` (cache version bump).
- `CreateProductRequest` carries the new fields + `CustomValues`.
- `FieldLimits` / `limits.py` / `limits-table.md` get the new limits (same three-places rule as today).
- Add / Edit Product: render the enabled fields in `position` order through one small component per kind (`FieldEditor`); a plain
  version in DATA-2, the designed one in 3.4.
- SKU switched off → SKU box, column and "SKU" texts hidden everywhere (search: see Q-F6).

## 4. Open questions (answer before the step plan)

| # | Question | Claude's pick |
|---|---|---|
| Q-F1 | Can a custom field be **required**? | No for now (import and offline get much harder); maybe later |
| Q-F2 | Can built-in labels be renamed (e.g. "Colour" → "Yarn colour")? | Yes, label only; the special powers stay |
| Q-F3 | Colour / size **per variant**: should children of a subcategory each have their own colour / size? | Yes, that's how it works anyway: every product (child) has its own values |
| Q-F4 | Removing a pick-list option that products use | Allowed; those products keep the old text, shown greyed with "not in the list any more" |
| Q-F5 | Custom fields in **market stats** (e.g. revenue by yarn weight)? | Later (5.7), only for `choice` and `yes_no` fields |
| Q-F6 | SKU switched off: does search still match SKUs? | No: hidden means hidden everywhere |
| Q-F7 | Limits: 30 custom fields, text 500, pick list 50 options | As listed |
| Q-F8 | A "Show as a Home column by default" tick per field? | No: columns are the layout profile's job (HOME-3) |
| Q-F9 | Should Created at be editable (for products made before the app)? | No: automatic only, "unknown" for old products |

## 5. Steps (outline; detailed in `DATA-2-step-plan.md`). **Built 2026-12-13** (branch `v2/data-2-fields`); how it works: `flows/DATA-2-fields-explained.md`

1. Server: models + migration (field list, product columns, sale cost snapshot, backfill built-ins per account).
2. Server: field endpoints + readers (one reader per kind) + mini tests (every kind at its limits, the 30-field cap, delete removes values).
3. Server: product API carries built-in + custom values; stale-field rule; sale views fill `unit_cost_snapshot`; mini tests.
4. Phone: cache + models + services (field list cache-first; products carry values; outbox payloads).
5. Phone: plain dynamic Add / Edit Product; SKU-off hiding.
6. Finish: flow doc, `limits-table.md`, **Privacy Policy EN + FR** (custom product data), bug log, audit scripts, user's app test, merge.
