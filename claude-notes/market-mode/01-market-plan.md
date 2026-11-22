# Market Mode — The Plan

*Written 2026-11-21. Plan approved 2026-11-21. M1 + M2 built. Detailed M3 plan in §6.*

## 1. What we're building, and in what order

Market mode = start a market, ring up sales, track expenses, then look at stats for one market
(detail page) or across all past markets (dashboard). The design already exists (Django templates
+ market CSS already ported into `wwwroot/app.css`). The logic exists in Python (`services.py`).

The user's order of work:

1. **Read cache first.** Build the C# models and services that fetch every market model from Django,
   save them to SQLite, and show pages from SQLite. (Same as products' "Phase A".)
2. **Online writes.** Start/end market, sales, expenses all work while online — they call Django
   directly, then update the cache with what Django sent back.
3. **Later: write cache (offline writes).** Swap the direct calls for the outbox ("entry box"),
   negative ids (`-1`) for new things, the sync engine — copied from the product version.
   **Not part of this plan's build**, but everything below is shaped so it can slot in without
   rewriting the pages. See §5.

## 2. The big ideas (read these before the steps)

### Idea A — Django only hands out model data
Today the market API returns huge "everything" replies (`markets/<id>/` sends ~30 stats fields,
`markets/dashboard/` sends another ~20). We replace that with **one GET per model**:

| Model | New GET | What it returns |
|---|---|---|
| Market | `GET /api/markets/` | every market for the user (active and ended) |
| Sale | `GET /api/sales/` | every sale, flat, with `market_id` |
| SaleItem | `GET /api/sale-items/` | every sale line, flat, with `sale_id` and `product_id` |
| StockSnapshot | `GET /api/stock-snapshots/` | every snapshot, with `market_id` and `product_id` |
| MarketExpense | `GET /api/market-expenses/` | every expense, with `market_id` |

That's 5 models → 5 GETs, each giving only that model's own fields. The C# side joins them
together itself (e.g. "all sales where `MarketId == 7`"). Full details: `02-backend-endpoints.md`.

**Cart is the exception** — see Idea C.

### Idea B — All stats are worked out in C#
Every number on the detail page and dashboard (revenue, profit, hourly chart, best sellers, colour
stats, % sold ...) gets worked out in C# from the cached lists. This works exactly like
`ProductListBuilder` already does for the product list:

- `MarketStatsBuilder` (static class) → takes the lists, returns a `MarketDetailStats` object.
- `DashboardStatsBuilder` (static class) → same idea across all ended markets.

Each Python section in `compute_market_stats` / `compute_dashboard_stats` becomes **one small,
named C# method**, so the user can put the Python and C# side by side. Mapping: `04-stats-in-csharp.md`.

Bonus: the stats work offline for free, because they only read the cache.

### Idea C — The cart lives on the phone, not on the server
Today the cart is a server table (`Cart`, `CartItem`): every "+" tap is a network call.
Recommendation: **the cart only exists on the phone** (a small SQLite table). When the user hits
"Complete sale", the app sends **one** request with the whole sale and its lines.

Why:
- A cart is a draft. Nothing else needs it, and the server doesn't need to know about it until it's a sale.
- One request per sale instead of one per tap = far fewer calls, and much easier to make offline later
  (one outbox entry = one sale).
- Product search for the cart already works from the product cache, so no `cart/search/` endpoint needed.

The `Cart`/`CartItem` Django models can stay (the old web pages use them); the API just stops using them.
**This is an open decision for the user** — see `decisions-log.md`.

### Idea D — Same cache pattern as categories
Each read method is "cache first, server in the background", copied from `CategoryService`:
1. read SQLite → return straight away (page shows instantly, even offline)
2. in the background: GET from Django → compare with what we showed → if different, save to
   SQLite and fire an event → the page redraws.

## 3. The steps

Each step is small enough to review on its own. **Before coding a step, re-read its section here,
write any missing detail into the docs, and get the user's OK.**

### Step M1 — Backend: the 5 GET endpoints
- Add 5 small serializers to `serializers.py` (flat, with the foreign key ids).
- Add 5 GET views + URLs. Nothing else changes yet, and the old endpoints still work.
- Test: open each URL with a token (browser / Postman) and check the JSON.

### Step M2 — C# models and cache tables
- `Models/Markets/` — the 5 server models (`MarketModel`, `SaleModel`, ...) and 5 cache tables
  (`MarketCacheEntry`, ...). Plus `CartLineCacheEntry` for the local cart.
- Register the new tables in `LocalDatabaseService.GetConnectionAsync()` and `ClearAllCachesAsync()`.
- Full list: `03-models-and-cache.md`.

### Step M3 — Read side of the services
- `Services/Markets/IMarketService` + `MarketService` — markets, stock snapshots, expenses.
- `Services/Sales/ISaleService` + `SaleService` — sales, sale items (and later the cart).
- Each `GetXAsync()` uses the cache-first pattern (Idea D). One `...Refreshed` event per service.
- `MarketService` tells `AppStateService.SetActiveMarket(...)` which market is active, so the
  nav bar's "live" pill (already built in `MainLayout.razor`) starts working.
- Register both in `MauiProgram.cs`.

### Step M4 — Stats in C#
- `MarketStatsBuilder` and `DashboardStatsBuilder` + the small stats result models.
- **Check against Django:** while the old `markets/<id>/` and `markets/dashboard/` endpoints still
  exist, compare their numbers with the C# numbers for a few real markets. Only when they match do
  we delete the old endpoints (Step M8).

### Step M5 — Read-only pages
- `MarketDashboard.razor` (`/market`) and `MarketDetail.razor` (`/market/{id}`), built from the
  existing Django templates' HTML/CSS.
- Charts: add Chart.js to `index.html` and one tiny JS file (`wwwroot/js/charts.js`) with a single
  `drawChart(canvasId, config)` function that Blazor calls.
- At this point you can look at every past market offline. 

### Step M6 — Backend: the write endpoints
- New `POST /api/sales/create/` (the whole sale in one request, Idea C).
- Make the existing market writes (start, end, notes, expenses, sale update/delete/remove item) send back
  **the same model shapes the GETs use**, so C# can drop the reply straight into the cache.
- Add `@idempotent` to every market write now (cheap, and the offline phase needs it).
- Wrap sale create/update/delete in `transaction.atomic()` so stock and sale can't get out of step.

### Step M7 — Online writes in C#
- `MarketStart.razor`, `SaleNew.razor` (cart + search from product cache), `SaleEdit.razor`, and the
  notes/expense/end-market actions on the detail page.
- Each service write: call Django → on success, save the reply into the cache and fire the event →
  on failure, return a friendly error ("You need to be online to do this for now").
- After a sale is created/edited/deleted, fix the **product** cache stock too (the server changed it).
  Small new `IProductService.AdjustCachedStockAsync(productId, amount)` that uses the existing private
  `UpdateCachedProductAsync`.

### Step M8 — Clean up the old API
Remove from `api_url.py` / `api_views.py`: `markets/dashboard/`, `markets/<id>/` (stats),
`cart/`, `cart/search/`, `cart/add/`, `cart/remove/`, `sales/complete/`. The HTML web views and
`services.py` stay untouched unless the user decides otherwise.

### Step M9 (later, separate plan) — Write cache
Planned in its own doc when we get there. Notes for that are in §5.

## 4. Things to watch out for (known gaps)

- **Stock snapshot + stock "+" during a market.** Django's `change_stock` bumps the snapshot's
  `stock_at_start` when you add stock while a market is active. The snapshot cache won't see that
  until its next background refresh. Fine for the read/online phases (refresh when the market pages
  open); must be handled properly in M9.
- **Hours and time zone.** Django stores UTC and the old code grouped by *local* hour (`America/Edmonton`).
  C# will use `.ToLocalTime()` on the phone, so the phone's time zone decides the hour buckets.
  Same result as long as the phone is in the same time zone.
- **% sold uses SKU to match.** Python matches snapshots to sales by SKU. If a SKU changes mid-market that
  breaks. C# will match by `product_id` first and fall back to SKU only when the product was deleted.
  (Small improvement — logged in decisions.)
- **"All sales ever" grows.** Fine for a small business for a long time. If it ever gets big, add a
  `?since=` filter to the GETs. Not now.
- **Deleted products.** `SaleItem.product` becomes `null` if a product is deleted. Grouping by subcategory
  and category stats can't see those lines (same as Django today). Name/SKU/price snapshots still show.

## 5. Leaving room for the write cache (M9)

These choices are made now so offline writes can be added later **without touching the pages**:

1. **Pages never call `HttpClient`.** Pages only call `IMarketService` / `ISaleService`. In M9 only the
   service insides change (direct call → outbox entry), exactly like products went.
2. **Write methods already return `(bool Success, X? Result, string? Error)`**, the same shape products use,
   so an outbox version returns the same thing.
3. **Cache tables use the server id as the primary key, no AutoIncrement** (like `ProductCacheEntry`).
   That means a new market/sale/expense can later be saved with `-1`, `-2` ... and swapped for the real id.
4. **Children store their parent's id** (`SaleCacheEntry.MarketId`, `SaleItemCacheEntry.SaleId`,
   `MarketExpenseCacheEntry.MarketId`). The id-swap after sync is then "update rows where MarketId = -1".
5. **One sale = one request** (Idea C), so one sale = one outbox entry later. The dependency is simple:
   a sale or expense on a phone-only market (`MarketId < 0`) waits for that market's create — the exact
   same "wait for the category create" rule `SyncEngine` already has.
6. In M9 we add `Market`, `Sale`, `Expense` to `OutboxEntityKind` and new values to `OutboxOperation`
   (`StartMarket`, `EndMarket`, `CreateSale`, ...). The sync engine pattern is unchanged.

## 6. Detailed plan — Step M3 (services, read side) — BUILT 2026-11-21

Differences from the plan below, decided while building (also in `decisions-log.md`):
- **No outbox check** in the market/sale refresh yet: nothing market-related is in the outbox until M9, and
  skipping would only make market data go stale while unrelated product changes wait.
- **Skip saving when no user is known** (`_session.UserId is null`), same guard as `SyncEngine`.
- **`CacheCompare.IsSame`** instead of a per-service JSON compare (decimal 23.0 vs 23 problem).
- **`MainLayout` loads markets at startup** permanently (not just as a test): the nav pill needs it on every page.
  `AppState` got an `ActiveMarketChanged` event so the nav redraws.

**Files**
- `Services/Markets/IMarketService.cs` + `MarketService.cs`
- `Services/Sales/ISaleService.cs` + `SaleService.cs`
- `MauiProgram.cs`: two `AddSingleton` lines. `GlobalUsings.cs`: the two new namespaces.

**`IMarketService` (read part only for now)**
```csharp
Task<List<MarketModel>> GetMarketsAsync();
Task<List<StockSnapshotModel>> GetStockSnapshotsAsync();
Task<List<MarketExpenseModel>> GetExpensesAsync();
event Action? MarketDataRefreshed;   // "something changed, ask me again"
```
**`ISaleService` (read part only for now)**
```csharp
Task<List<SaleModel>> GetSalesAsync();
Task<List<SaleItemModel>> GetSaleItemsAsync();
event Action? SalesRefreshed;
```
The cart methods come in M7.

**Each Get method = a copy of `CategoryService.GetCategoriesAsync()`**, written out in full each time
(no clever shared generic method, so each one reads top to bottom on its own):
1. `LoadXFromCacheAsync()` → read the table → turn each row into a model → return the list.
2. `_ = RefreshXInBackgroundAsync(cached)`:
   - outbox has pending changes → skip (same rule as products/categories)
   - `GET` the endpoint → on failure log and stop
   - compare new vs shown as JSON text (`IsSameAsCache`) → same → stop
   - save: delete all + insert all **inside `RunInTransactionAsync`** (like `SaveProductsToCacheAsync`)
   - fire the event
3. Two small static methods per model: `ToModel(entry)` and `ToCacheEntry(model)`.
   `ToModel` marks dates as UTC again (`DateTime.SpecifyKind(..., DateTimeKind.Utc)`), see the note in `MarketCacheEntries.cs`.

**Event choice:** the events carry no data (`Action`, not `Action<List<...>>`). A market page needs 5 lists at once,
so when any one changes, the simplest correct thing is "re-ask for all of them and rebuild the stats".
Reading SQLite is fast, so this costs nothing noticeable.

**Active market:** whenever `MarketService` has a list of markets (from cache or from a refresh), it finds the one
with `IsActive == true` and calls `AppStateService.SetActiveMarket(found, name)`. That makes the nav bar's existing
"live market" pill work.

**Size estimate:** `MarketService` ≈ 220 lines (3 lists), `SaleService` ≈ 150 lines (2 lists) for now. Writes in M7
will add roughly the same again, which is still a reasonable size. If one gets too long we split then.

**How to test M3 (before any page exists):** call the services once from `MainLayout` startup temporarily
(or a tiny debug button), check the log shows "Loaded N markets from the local cache" on the second run with
the server off. Remove the temporary call afterwards.
