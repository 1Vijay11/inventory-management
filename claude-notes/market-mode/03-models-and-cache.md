# Market Mode — C# Models, Cache Tables and Services

*Planned 2026-11-21. §1 server models and §2 cache tables **built** 2026-11-21.* Paths are inside `Blazor_Maui_Inventory_webapp/`.

**File layout (user prefers fewer files):** all 5 server models are in `Models/Markets/MarketModels.cs`, and all
6 cache tables are in `Models/Markets/MarketCacheEntries.cs`. Request/reply models (M6–M7) will go in one
`Models/Markets/MarketRequests.cs`. Stats result models (M4) go in one `Models/Markets/MarketStatsModels.cs`.
Follows the same split the app already uses: a **model** (what the server sends / pages use) and a
**cache entry** (the SQLite row). Example to copy: `CategoryModel` + `CategoryCacheEntry`.

## 1. Server models — `Models/Markets/`

Plain classes, property names in PascalCase (the shared `JsonOptions` turns `market_id` into `MarketId`).

| Class | Properties |
|---|---|
| `MarketModel` | `Id, Name, Notes?, StartedAt (DateTime), EndedAt (DateTime?), IsActive` |
| `SaleModel` | `Id, MarketId, CreatedAt, PaymentMethod, CustomerType, Subtotal, DiscountAmount, TipAmount, Total` |
| `SaleItemModel` | `Id, SaleId, ProductId (int?), ProductNameSnapshot, ProductSkuSnapshot, UnitPriceSnapshot, Quantity, LineTotal` |
| `StockSnapshotModel` | `Id, MarketId, ProductId (int?), ProductNameSnapshot, ProductSkuSnapshot, StockAtStart` |
| `MarketExpenseModel` | `Id, MarketId, Description, Amount, CreatedAt` |

Money = `decimal`. Payment method / customer type stay as `string` (`"cash"`, `"young_adult"`), same values
Django uses — simplest, no converting. A small helper turns them into display text ("Young Adult").

### Request / reply models (Step M6–M7)
- `StartMarketRequest { Name, Notes }`, `StartMarketResponse { Market, StockSnapshots }`
- `SaveNotesRequest { Notes }`
- `CreateExpenseRequest { Description, Amount }`
- `CreateSaleRequest { MarketId, PaymentMethod, CustomerType, DiscountAmount, TipAmount, Items }` + `SaleLineRequest { ProductId, Quantity }`
- `UpdateSaleRequest { PaymentMethod, CustomerType, DiscountAmount, TipAmount, Quantities }` (matches today's endpoint)
- `SaleWithItemsResponse { Sale, Items }`

## 2. Cache tables — also `Models/Markets/`

One table per model, same fields as the model. Rules (copied from `ProductCacheEntry`):
- `[PrimaryKey]` = the server's id, **no AutoIncrement** → later we can store `-1`, `-2` for things made offline.
- Parent ids are kept (`MarketId`, `SaleId`) so we can find children and swap ids later.
- `[Indexed]` on `MarketId` / `SaleId` so "all sales for market 7" is quick.

| Table class | Table name |
|---|---|
| `MarketCacheEntry` | `MarketCache` |
| `SaleCacheEntry` | `SaleCache` |
| `SaleItemCacheEntry` | `SaleItemCache` |
| `StockSnapshotCacheEntry` | `StockSnapshotCache` |
| `MarketExpenseCacheEntry` | `MarketExpenseCache` |
| `CartLineCacheEntry` | `CartLine` — the phone-only cart: `ProductId (PK), Sku, Name, UnitPrice, Quantity` |

Why the cart is in SQLite and not just a list in memory: if the app closes in the middle of ringing
someone up at a busy market, the cart is still there when it opens again.

Wiring: add `CreateTableAsync<...>()` for each in `LocalDatabaseService.GetConnectionAsync()`, and a
`DeleteAllAsync<...>()` for each in `ClearAllCachesAsync()`.

## 3. Stats result models — `Models/Markets/Stats/`

What the builders return and the pages display. Names follow the Python dict keys.

- `MarketDetailStats` — the totals (`TotalRevenue, TotalTips, TotalDiscounts, TotalTransactions, CashTotal,
  CardTotal, AvgSale, TotalExpenses, TotalProfit, TotalItemsSold`) + the lists below.
- `DashboardStats` — `PastMarkets, MarketCount, AvgMarketRevenue, AvgMarketProfit, AvgMarketTransactions,
  AvgSaleValue, TotalRevenueAll, TotalProfitAll` + lists.
- Row classes used by both: `HourRow` (label, revenue, items, sales), `SoldRow` (type product/subcategory,
  name, sku, qty, revenue, unit/min price, `Children`), `CustomerTypeRow`, `CategorySalesRow`, `ColourRow`,
  `PercentSoldRow`, `PastMarketRow`.

`SoldRow` with `Children` is the same shape idea as `ProductListItem` (subcategory group row with children).

## 4. Services

| Service | File | Reads (cache first) | Writes (Step M7, online only for now) |
|---|---|---|---|
| `IMarketService` / `MarketService` | `Services/Markets/` | `GetMarketsAsync`, `GetStockSnapshotsAsync`, `GetExpensesAsync` | `StartMarketAsync`, `EndMarketAsync`, `SaveNotesAsync`, `AddExpenseAsync`, `DeleteExpenseAsync` |
| `ISaleService` / `SaleService` | `Services/Sales/` | `GetSalesAsync`, `GetSaleItemsAsync`, `GetCartAsync` | `CreateSaleAsync`, `UpdateSaleAsync`, `DeleteSaleAsync`, `RemoveSaleItemAsync`, `AddToCartAsync`, `RemoveFromCartAsync`, `ClearCartAsync` |
| `MarketStatsBuilder` (static) | `Services/Markets/` | — | — (pure maths on lists) |
| `DashboardStatsBuilder` (static) | `Services/Markets/` | — | — |

Events: `MarketService.MarketDataRefreshed`, `SaleService.SalesRefreshed`. Pages subscribe, re-run the
builder, redraw — same as `Home.razor` with `ProductsRefreshed`.

Cart methods are phone-only (no server call ever), so they already work offline.

Register in `MauiProgram.cs` next to the other `AddSingleton` lines.

## 5. Pages — `Components/Pages/Market/`

| Page | Route | Built from Django template |
|---|---|---|
| `MarketDashboard.razor` | `/market` | `market_dashboard.html` |
| `MarketStart.razor` | `/market/start` | `market_start.html` |
| `MarketDetail.razor` | `/market/{MarketId:int}` | `market_detail.html` (+ notes, expenses, end market) |
| `SaleNew.razor` | `/sale/new` | `sale_new.html` |
| `SaleEdit.razor` | `/sale/{SaleId:int}/edit` | `sale_edit.html` |

The nav bar already links to `/market` and `/sale/new`. If a page gets very big, repeated pieces
(KPI card, grouped "sold" table) can move into `Components/Market/` — only if it makes it easier to read.

Charts: `wwwroot/js/charts.js` with one function `drawChart(canvasId, config)`, plus a Chart.js
`<script>` tag in `index.html`. Pages call it with `JS.InvokeVoidAsync("drawChart", ...)` in `OnAfterRenderAsync`.
