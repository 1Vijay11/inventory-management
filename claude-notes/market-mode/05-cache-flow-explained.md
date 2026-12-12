# Market Mode — How the Cache Flow Works (plain English)

*(Update: §4 online writes are built too — M7. Only §5, offline writes, is still planned.)*

*Written 2026-11-21. Built so far: the whole Django market API (`api_views.py`, "MARKET MODE"), the C# models +
SQLite tables (`Models/Markets/`), and the read side of `MarketService` / `SaleService` (§2 steps 1–3 and 5).
The read-only pages (§2 step 4–5) are built too (M5). Writes (§4) are still **planned**.*

**Where §2 steps 4–5 live (M5):** `MarketDetail.razor` / `MarketDashboard.razor` → `LoadAsync()` asks the 5 market
lists + `ProductService.GetCachedProductsAsync()`, runs the builder, sets `_chartsNeedDrawing`. After the page renders,
`OnAfterRenderAsync` calls `charts.js` with the numbers. `OnDataRefreshed()` (subscribed to both services' events)
runs `LoadAsync()` again and redraws.

**Where §2 lives in the code now:**
- Steps 1–3: `MarketService.GetMarketsAsync()` → `LoadMarketsFromCacheAsync()` + `RefreshMarketsInBackgroundAsync()`
  (same shape for snapshots, expenses, sales, sale items). The compare is `CacheCompare.IsSame(...)`.
- The refresh is skipped if no user is known yet (it wouldn't know whose cache file to write).
- Extra: whenever markets load, `UpdateActiveMarket()` tells `AppStateService` which market is running →
  `ActiveMarketChanged` event → `MainLayout` redraws the "live market" pill. `MainLayout` loads markets once at startup.

*This describes the flow. When code is written,
this doc gets updated so it always matches the real code. Write your own notes and questions anywhere in here.*

---

## The one-sentence version
Pages **only ever read from the phone's SQLite cache**. The services quietly keep that cache in step
with Django in the background, and (for now) writes go straight to Django and then copy Django's
answer into the cache.

---

## 1. Where the data lives

```
 Django (Postgres)                         Phone (SQLite file, one per user)
 ─────────────────                         ──────────────────────────────────
 Market         ── GET markets/ ────────►  MarketCache
 Sale           ── GET sales/ ──────────►  SaleCache
 SaleItem       ── GET sale-items/ ─────►  SaleItemCache
 StockSnapshot  ── GET stock-snapshots/ ►  StockSnapshotCache
 MarketExpense  ── GET market-expenses/ ►  MarketExpenseCache
 (Cart — not used by the app)              CartLine   ← phone only, never sent on its own
 Product (already cached)                  ProductCacheV2  ← market stats read this too
```

Each cache table is a copy of one Django table. Nothing is pre-added-up. The adding up happens in C#
every time a page needs it (§3).

---

## 2. Reading — what happens when you open the Market Detail page

Example: you tap a past market, `/market/7`.

1. **Page starts** (`MarketDetail.razor`, `OnInitializedAsync`). It asks the services for the lists:
   `MarketService.GetMarketsAsync()`, `GetStockSnapshotsAsync()`, `GetExpensesAsync()`,
   `SaleService.GetSalesAsync()`, `GetSaleItemsAsync()`, and the existing `ProductService.GetProductsAsync()`.
2. **Each Get method reads SQLite and returns straight away.** No network, so this works in airplane mode
   and the page never sits waiting on a slow connection.
   - Very first time (cache empty), the method has to wait for the server once, like `ProductService` does.
3. **Before returning, each Get method starts a background refresh** (fire-and-forget, `_ = Refresh...()`):
   - If the outbox has changes waiting to be sent, skip (the server is out of date compared to the phone).
   - GET the list from Django.
   - Turn the new list and the shown list into JSON text and compare. Same? Stop, nothing to do.
   - Different? Save the new list to SQLite (delete all + insert all, inside one transaction) and fire
     the service's event (`MarketDataRefreshed` / `SalesRefreshed`).
4. **The page builds its stats:** `MarketStatsBuilder.Build(market 7, sales, items, snapshots, expenses, products)`
   → one `MarketDetailStats` object → the page shows it.
5. **If an event fires later**, the page re-runs step 4 with the fresh lists and redraws
   (`InvokeAsync(StateHasChanged)`), exactly like `Home.razor` does with `ProductsRefreshed`.

The dashboard (`/market`) is the same, just with `DashboardStatsBuilder` and only ended markets.

**Why it's built like this:** the screen is always instant and works offline; the server only has to
hand out raw rows; and the maths is in C#, where you can read and change it.

---

## 3. Working out the stats  (BUILT — M4)

`MarketStatsBuilder.Build(market, sales, saleItems, snapshots, expenses, products)` → `MarketDetailStats`.
`DashboardStatsBuilder.Build(markets, sales, saleItems, snapshots, expenses, products)` → `DashboardStats`.
Both first throw away the rows they don't need (other markets / running markets), then call one method per section.
Checked against the old Python on real data: identical numbers.

`MarketStatsBuilder` is a static class: lists in → numbers out. It never touches the network or the
database, so it's easy to test and easy to read. Each Python section is one method
(full table in `04-stats-in-csharp.md`). Example, total revenue:

```csharp
// Add up every sale's total for this market.
decimal totalRevenue = 0;
foreach (var sale in marketSales)
{
    totalRevenue += sale.Total;
}
```

---

## 4. Writing while online (Steps M6–M7) — BUILT

**Where it lives:** cart = `SaleService.AddToCartAsync / RemoveOneFromCartAsync / GetCartAsync` (table `CartLine`).
Complete Sale = `SaleNew.razor` → `SaleService.CreateSaleAsync(...)`. Stock fix = `ProductService.AdjustCachedStockAsync`.
Other writes: `MarketService.StartMarketAsync / EndMarketAsync / SaveNotesAsync / AddExpenseAsync / DeleteExpenseAsync`,
`SaleService.UpdateSaleAsync / DeleteSaleAsync / RemoveSaleItemAsync`. After any success the page that started it
navigates (with a `PendingPageMessage`) or shows a `MessageBar` message; the service's event redraws open pages.

Example: completing a sale.

1. **Building the cart is phone-only.** Tapping a product on `SaleNew.razor` calls
   `SaleService.AddToCartAsync(product)` → adds 1 to that product's row in `CartLine` (SQLite).
   No network. Works offline. Survives the app closing.
2. **Tap "Complete sale"** → `SaleService.CreateSaleAsync(request)`:
   - builds one `CreateSaleRequest` (market id, payment, customer type, discount, tip, list of product id + quantity)
   - `POST sales/create/` with `PostJsonAsync` (the existing helper that dodges Django's chunked-body bug)
3. **Django** checks everything, takes the price from its own product row, creates the Sale and SaleItems,
   takes stock off the products, and replies with the new sale + items.
   *(F3a, 2026-11-30: "takes stock off" is now ONE database update per product, `stock = greatest(stock − quantity, 0)`,
   in `inventory/stock.py`. Before, Django read the stock, subtracted in Python and saved the whole product row, so two phones
   selling at once could both write "19" and one sale's stock change was lost. If the stock was lower than the quantity, it stops
   at 0 and the reply lists that product in `stock_clamped_product_ids`.)*
   *(F3b, 2026-11-30: since M9 this step happens later, in the background sync, so the page can't wait for that list. Instead,
   when the sale is SAVED on the phone, `SaleService.BuildStockNoticeAsync` compares each quantity with the phone's cached stock
   (before taking it off). Too low → the green message on the market page adds "Stock for X was lower than the amount sold —
   check your count." When the sale later syncs, `MarketSyncSteps.LogStockClamped` writes the server's list to the app log.
   Sale edits work the same way.)*
4. **Back on the phone, if it worked:**
   - insert the sale and its items into `SaleCache` / `SaleItemCache`
   - take the sold quantities off each product in `ProductCacheV2` (`ProductService.AdjustCachedStockAsync`)
     so the inventory page is right without waiting for a refresh
   - empty the cart (`CartLine`)
   - fire `SalesRefreshed` → any open page redraws
   - return `(true, sale, null)` → the page goes to the market detail page
5. **If it failed:**
   - Django said no (400) → return its error message, the cart is untouched, the user can fix it.
   - No connection → return "You need to be online to complete a sale for now." The cart is still saved,
     so nothing is lost. (This message goes away in M9.)

Every other write (start/end market, notes, add/delete expense, edit/delete sale) is the same shape:
**call Django → on success copy its reply into the cache → fire the event → on failure return the error.**

---

## 5. Later: writing while offline (M9 — not built in this plan)

What changes in M9, so you can see how the pieces above were chosen to make it easy:

| Now (online writes) | Later (write cache) |
|---|---|
| `CreateSaleAsync` POSTs to Django right away | `CreateSaleAsync` saves the sale to SQLite with id `-1` and adds one outbox entry (`CreateSale`) |
| Fails when offline | Always succeeds instantly; the sync engine sends it when it can |
| Start market needs the server | Start market saves a market with id `-1`; sales on it store `MarketId = -1` |
| — | Sync engine: send `StartMarket` first; when Django replies with the real id (e.g. 8), swap every `-1` market id in the cache and in the waiting outbox entries for 8 — the same `ReplaceEntityIdAsync` idea categories already use |
| — | A sale whose market is still `-1` waits, just like a product waits for a phone-only category |

The pages don't change at all in M9, because they only ever talk to the services.

---

## 6. Questions to think about (write your answers here)
- 
