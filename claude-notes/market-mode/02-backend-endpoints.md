# Market Mode — Backend Endpoints (API reference)

*Built and tested 2026-11-21.* Code: `Inventory_management_django_backend/inventory/api_views.py`, section
"MARKET MODE". URLs: `api_url.py`, section "Market Mode".

## Rules every market endpoint follows
- Only **model data** goes out: no totals, grouping or stats (C# does those).
- Each model has **one** `xxx_to_json(row)` helper. GETs and writes both use it, so a write's reply has the
  exact same shape as the GET and can go straight into the app's cache.
- Lists are ordered by `id`.
- Every write has `@idempotent`: send an `Idempotency-Key` header and a retry with the same key replays the first
  answer instead of doing it twice. (Optional — leave the header off in Postman and it just runs normally.)
- Writes check **everything first**, then save inside `transaction.atomic()` (all-or-nothing).
- Money comes back as JSON numbers (`25.5`). Money can be **sent** as a number or text (`25.5` or `"25.50"`).
- Errors: our checks reply `400 {"error": "message"}`. Not found / not yours: `404 {"detail": "..."}`.

## Postman setup
- Base URL: `http://<your-server>/api/`
- Header on every request: `Authorization: Token <your token>` (get it from `POST login/`).
- For POST/PUT: Body → raw → JSON.

## Summary

| Method | URL | Body | Reply |
|---|---|---|---|
| GET | `markets/` | — | list of markets |
| POST | `markets/create/` | name, notes? | 201 `{"market", "stock_snapshots"}` |
| PUT | `markets/<id>/update/` | name? notes? | market |
| POST | `markets/<id>/end/` | — | market |
| GET | `stock-snapshots/` | — | list of snapshots |
| GET | `market-expenses/` | — | list of expenses |
| POST | `market-expenses/create/` | market_id, description, amount | 201 expense |
| DELETE | `market-expenses/<id>/delete/` | — | 204 |
| GET | `sales/` | — | list of sales |
| POST | `sales/create/` | whole sale | 201 `{"sale", "items"}` |
| PUT | `sales/<id>/update/` | any of payment / customer / discount / tip / quantities | `{"sale", "items"}` |
| DELETE | `sales/<id>/delete/` | — | 204 |
| GET | `sale-items/` | — | list of sale items |
| DELETE | `sale-items/<id>/delete/` | — | `{"sale", "items"}` |

---

## Markets

### `GET markets/`
```json
[ {"id": 7, "name": "Saturday Market", "notes": "Downtown", "started_at": "2026-11-15T16:02:11.123Z",
   "ended_at": "2026-11-15T23:10:00.000Z", "is_active": false} ]
```

### `POST markets/create/` — start a market
```json
{"name": "Saturday Market", "notes": "Downtown pavilion"}
```
`notes` is optional. Fails (400) if a market is already running, or the name is empty / over 255 characters.
**F3d:** optional `"started_at": "2026-12-01T10:00:00Z"`, when the phone started it (offline starts sync later). Kept if it's
between 7 days ago and 5 minutes from now; otherwise (or missing) the server's time.
(F3c, 2026-11-30: "one running market" is also a database rule, `one_running_market_per_user`, so two starts at the same moment
give one 201 and one of the same 400s, never two running markets or a 500. The database also refuses negative sale money, sale
lines below quantity 1 and negative expenses, behind the views' own checks.)
Also makes one stock snapshot per non-discontinued product. Reply (201):
```json
{"market": {"id": 8, "name": "Saturday Market", "notes": "Downtown pavilion", "started_at": "...", "ended_at": null, "is_active": true},
 "stock_snapshots": [ {"id": 1058, "market_id": 8, "product_id": 41, "product_name_snapshot": "Pink Whale", "product_sku_snapshot": 41, "stock_at_start": 10} ]}
```

### `PUT markets/<id>/update/` — change name and/or notes
```json
{"notes": "Rainy, slow morning"}
```
Send `name`, `notes`, or both. Anything not sent stays the same. Works on running and ended markets.

### `POST markets/<id>/end/` — end the running market
No body. 400 if it already ended. Reply: the market with `ended_at` set and `is_active: false`.

---

## Stock snapshots

### `GET stock-snapshots/`
```json
[ {"id": 900, "market_id": 7, "product_id": 41, "product_name_snapshot": "Pink Whale", "product_sku_snapshot": 41, "stock_at_start": 10} ]
```
Read only. Made by `markets/create/`. (Note: the product `change-stock/` endpoint still adds 1 to the running
market's snapshot when stock is added during a market — that's existing product code, unchanged.)

---

## Market expenses

### `GET market-expenses/`
```json
[ {"id": 15, "market_id": 7, "description": "Booth fee", "amount": 25.0, "created_at": "..."} ]
```

### `POST market-expenses/create/`
```json
{"market_id": 7, "description": "Booth fee", "amount": 25.00}
```
Works on running and ended markets. Amount must be 0 or more. Reply (201): the expense.

### `DELETE market-expenses/<id>/delete/`
No body. Reply: 204, empty.

---

## Sales

### `GET sales/`
```json
[ {"id": 120, "market_id": 7, "created_at": "...", "payment_method": "cash", "customer_type": "adult",
   "subtotal": 30.0, "discount_amount": 0.0, "tip_amount": 2.0, "total": 32.0} ]
```

### `POST sales/create/` — the whole sale at once (cart lives on the phone)
```json
{
  "market_id": 7,
  "payment_method": "cash",
  "customer_type": "adult",
  "discount_amount": 0,
  "tip_amount": 2.00,
  "items": [
    {"product_id": 41, "quantity": 2},
    {"product_id": 12, "quantity": 1}
  ]
}
```
- `payment_method`: `"cash"` or `"card"`. `customer_type`: `"child"`, `"teen"`, `"young_adult"`, `"adult"`.
- `discount_amount` / `tip_amount` optional (default 0), must be 0 or more. Discount can't be bigger than the subtotal.
- The market must be **running**. Every product must be yours and not discontinued. Quantity ≥ 1.
- Same product listed twice → quantities are added into one line.
- **F3d:** optional `"sold_at": "2026-12-01T15:04:05Z"`, when the phone completed the sale. Missing / not a date → now.
  Earlier than market start − 5 min, or later than now + 5 min (or ended_at + 24 h) → moved to that edge and logged. Never
  refused. Every sale reply (and `GET sales/`) now has `"sold_at"` next to `"created_at"` (= when the server saved it).
- **Prices come from the server's products**, not the phone, and get copied into the snapshot fields.
- Stock goes down by each quantity (never below 0). **F3a (2026-11-30):** the database does the subtraction
  (`inventory/stock.py`, `remove_stock`), so two phones selling at the same moment never lose a stock change, and a sale
  never overwrites a product edit made at the same moment. Selling more than the stock is still allowed (decision D1):
  stock stops at 0 and the product's id goes into `stock_clamped_product_ids`.

Reply (201) — plus, since F3a, `"stock_clamped_product_ids": [41]` (products whose stock was lower than the quantity sold;
an empty list `[]` normally):
```json
{"sale": {"id": 121, "market_id": 7, "created_at": "...", "payment_method": "cash", "customer_type": "adult",
          "subtotal": 45.0, "discount_amount": 0.0, "tip_amount": 2.0, "total": 47.0},
 "items": [ {"id": 301, "sale_id": 121, "product_id": 41, "product_name_snapshot": "Pink Whale", "product_sku_snapshot": 41,
             "unit_price_snapshot": 15.0, "quantity": 2, "line_total": 30.0},
            {"id": 302, "sale_id": 121, "product_id": 12, "product_name_snapshot": "Blue Cow", "product_sku_snapshot": 12,
             "unit_price_snapshot": 15.0, "quantity": 1, "line_total": 15.0} ]}
```

### `PUT sales/<id>/update/` — send only what changed
```json
{
  "payment_method": "card",
  "customer_type": "teen",
  "discount_amount": 5.00,
  "tip_amount": 0,
  "quantities": {"301": 3, "302": 1}
}
```
- `quantities` = sale **item** id → new quantity (ids are text keys because that's how JSON objects work). Each ≥ 1;
  to drop a line use `sale-items/<id>/delete/`.
- A quantity change moves stock by the difference (2 → 3 takes 1 more off stock; 3 → 1 puts 2 back).
- Subtotal and total are worked out again. Works on ended markets too (fixing mistakes after the day).
- Reply: `{"sale", "items", "stock_clamped_product_ids"}` like create (F3a: a quantity raised past the stock stops at 0 and is listed).

### `DELETE sales/<id>/delete/`
No body. Puts every line's quantity back into stock, deletes the sale and its lines. Reply: 204, empty.
(F3a: the stock is put back by the database, `add_stock`, same for `sale-items/<id>/delete/` and `change-stock/`. The
`change-stock/` reply is unchanged; its `+1` on the running market's snapshot is also done by the database now.)

---

## Sale items

### `GET sale-items/`
```json
[ {"id": 301, "sale_id": 121, "product_id": 41, "product_name_snapshot": "Pink Whale", "product_sku_snapshot": 41,
   "unit_price_snapshot": 15.0, "quantity": 2, "line_total": 30.0} ]
```
`product_id` is `null` if the product was deleted later (the snapshots still show what was sold).

### `DELETE sale-items/<id>/delete/`
No body. Puts the quantity back into stock and works out the sale's totals again. 400 if it's the sale's last
line (delete the sale instead), or if removing it would make the discount bigger than the subtotal.
Reply: `{"sale", "items"}`.

---

## Removed on 2026-11-21
`markets/dashboard/`, `markets/<id>/` (stats), `markets/start/` (→ `markets/create/`), `markets/<id>/notes/`
(→ `markets/<id>/update/`), `markets/<id>/expenses/...` (→ `market-expenses/...`), `cart/`, `cart/search/`,
`cart/add/<id>/`, `cart/remove/<id>/`, `sales/complete/` (→ `sales/create/`), `sales/<id>/` DELETE
(→ `sales/<id>/delete/`), `sales/<id>/items/<id>/` (→ `sale-items/<id>/delete/`).
Also removed: the unused market serializers + `ProductListSerializer`, a duplicate copy of `edit_category` /
`edit_subcategory`, duplicate category URL lines, and unused imports.
The Django **web** app (`views.py`, `urls.py`, `services.py`, templates) was not touched and still works.
