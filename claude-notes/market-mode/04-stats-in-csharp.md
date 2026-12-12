# Market Mode — Stats: Python → C#

*Planned and **built** 2026-11-21.* Source: `Inventory_management_django_backend/inventory/services.py`
(`compute_market_stats`, `apply_records_search_and_sort`, `compute_dashboard_stats`).

## What was built
- `Models/Markets/MarketStatsModels.cs` — `MarketDetailStats`, `DashboardStats` and the row classes.
- `Services/Markets/MarketStatsBuilder.cs` — detail page. The methods marked `public` are shared with the dashboard.
- `Services/Markets/DashboardStatsBuilder.cs` — dashboard. Calls the shared methods instead of copying them.

## Checked against Python (2026-11-21)
A throwaway console app (in the scratchpad, not the repo) ran the real C# builders on the real data exported from
Django, and compared with Python's own `compute_market_stats` (all 15 markets) and `compute_dashboard_stats`:
**332 checks, 0 differences** (totals, customer mix, categories, colours, hourly values, grouped top products +
their order, combined items sold, % sold, dashboard averages, past markets, average hourly).

## Differences from the Python on purpose
- **Not ported (no page shows them):** `items_sold`, `top_product_names` / `top_product_qtys`,
  `top_products_by_total_made`, `revenue_hours` / `revenue_values`, `total_tips_all`.
- **Detail page hours are in clock order.** Python's came out newest-hour-first (`11 PM, 10 PM, 9 PM ...`) because
  it walked the sales newest first. The dashboard already used clock order.
- **"Same product" = same product id** (`MarketStatsBuilder.ProductKey`), falling back to the SKU only when the
  product was deleted. Python grouped by name + SKU (+ price on the detail page), so a renamed or re-priced product
  would split into two rows there. In C# it stays one row, showing the first name seen and the lowest price.
  (Made no difference on the current data.)
- **Records panel search/sort** (`apply_records_search_and_sort`) is page filtering → goes in `MarketDetail.razor` in M5.

Every row below becomes one small, named method in the builder, written with plain loops.
"Inputs" are the cached lists from the services (and the product/category cache where needed).

## A. `MarketStatsBuilder.Build(market, sales, saleItems, snapshots, expenses, products)`

First step inside `Build`: keep only the rows for this market (`sale.MarketId == market.Id`, items whose
`SaleId` is one of those sales, etc.). Every method after that works on those filtered lists.

| Python section | C# method | How |
|---|---|---|
| Overall totals (revenue, tips, discounts, count, cash, card, avg, expenses, profit) | `AddTotals` | loop sales once adding to each total; `avg = revenue / count` (0 if no sales); `profit = revenue − expenses` |
| `total_items_sold` | `AddTotals` | sum of `Quantity` over the market's items |
| `items_sold` (by name + sku + price) | `BuildItemsSold` | group key = name\|sku\|price, add qty + line total, sort by qty desc |
| `customer_breakdown` | `BuildCustomerBreakdown` | group sales by `CustomerType`: count + sum total, sort by count desc |
| `category_stats` | `BuildCategoryStats` | for each item with a `ProductId`, find the product in the product cache, add qty/revenue to each of its categories; drop zero; sort by qty desc |
| `hourly_stats` + `revenue_hours/values` | `BuildHourly` | hour label from `SaleTime.ToLocalTime()` (F3d: `SoldAt ?? CreatedAt`, when the sale really happened, not when it synced) → `"9 AM"`, add revenue / sales / items; sort in clock order (Python's dashboard has a `_hour_sort_key`; the detail page just used first-seen order — C# will sort both by clock, which reads better) |
| `colour_stats` | `BuildColourStats` | fixed list pink/purple/green/blue/yellow; item name contains colour (ignore case) → add qty/revenue; sort by qty desc |
| `top_products_grouped_by_qty/revenue` | `BuildGroupedTopProducts(sortBy)` | per product (sku+name+price) totals; product with no subcategory → its own row, otherwise add into its subcategory's group row with `Children`; sort rows and children; take top 10 |
| `top_products_by_percentage_sold` | `BuildPercentSold` | qty sold per product ÷ that product's snapshot `StockAtStart` × 100; skip if no snapshot or start = 0; top 10 (match by `ProductId`, fall back to SKU) |
| `top_products` / chart names+qtys | `BuildTopByQty` | top 10 product names by qty |
| `top_products_by_total_made` | `BuildTopByRevenue` | top 10 product names by revenue |
| `combined_items_sold` | `BuildCombinedItemsSold` | same grouping as grouped-top-products but **all** rows, with unit/min price, sorted by qty |

Subcategory for a sale line = look up `ProductId` in the product cache → `SubCategoryId` / `SubCategoryName`.
That's what Django did too (`product__subCategory`), so it's the product's *current* subcategory.

### Records panel — `apply_records_search_and_sort`
Not a builder job: this is page filtering, done in `MarketDetail.razor` the same way `Home.razor` filters products.
- Sale History search: matches hour (`"10"`), hour:minute (`"10:05"`), payment method text, or `#id`.
- Inventory search: every word must appear in name, sku or subcategory name; a subcategory group keeps
  only matching children unless the group name itself matches.
- Sale sort: by created_at / payment / subtotal / discount / tip / total, asc or desc.
  (F3d, 2026-11-30: "created_at" sorting, the time column, the hour search, the hourly charts and the SaleEdit header all use
  `SaleModel.SaleTime` = `SoldAt ?? CreatedAt`. A sale cached before the update has no SoldAt until the next refresh, so it
  falls back to CreatedAt; on the server those two are equal for old sales anyway, from migration 0034.)

## B. `DashboardStatsBuilder.Build(markets, sales, saleItems, snapshots, expenses, products)`

First step: only **ended** markets (`IsActive == false`) and the rows that belong to them.

| Python section | C# method | How |
|---|---|---|
| `past_markets` (+ revenue, sale count each) | `BuildPastMarkets` | per ended market: sum its sales' totals and count them; sort by `EndedAt` desc |
| Global totals + averages | `AddTotals` | revenue, tips, transactions, expenses, profit; averages per market and per sale (0 if dividing by 0) |
| `best_sellers_grouped_by_qty/revenue` | reuse `MarketStatsBuilder`'s grouping method | same grouping, just over every ended market's items |
| `best_sellers_by_percentage_sold` | `BuildAveragePercentSold` | for each (market, product) snapshot with start > 0: % sold at that market; then average per product across markets; also avg stock and avg qty; top 10 |
| `customer_breakdown` | reuse | same as detail |
| `category_stats` | reuse | same as detail |
| `colour_stats` | reuse | same as detail |
| `avg_hourly_revenue/items` | `BuildAverageHourly` | per hour: total across markets ÷ number of markets that had a sale in that hour |

Sharing: the "reuse" rows mean the method lives once (in `MarketStatsBuilder`, made `public static`) and the
dashboard calls it with the bigger list. No copy-paste of the same maths twice (Python had it twice).

## C. Rounding
Python rounded with `round(x, 2)` / `round(x, 1)`. C# uses `Math.Round(x, 2)`. Both round an exact half to the
nearest even digit by default ("banker's rounding"), so plain `Math.Round` gives the same numbers as the old page.
Use `decimal` (not `double`) for money so 0.1 + 0.2 really is 0.3.
