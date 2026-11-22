# Project Status

*Last updated: 2026-11-21*

## Done (before market mode)
- Login / signup / token auth (`AuthService`, `SecureTokenStore`).
- Inventory list (`Home.razor`), add product, edit product — full **read cache + write cache**:
  SQLite per user (`LocalDatabaseService`), outbox (`OutboxService`), sync engine (`SyncEngine`),
  negative ids for phone-only categories/subcategories/patterns, id swap after sync,
  `SyncIssues.razor` for failed changes, idempotency keys on the Django side (`idempotency.py`).
- Product grouping into subcategory rows is done in C# (`ProductListBuilder`), not Django.

## Parked on purpose (don't build unless asked)
Better auth, CSV import/export, design changes, everything in `IdeasExplanied/RandomThoughts.md`.

## Now: Market Mode
Plan: `market-mode/01-market-plan.md`

| Step | What | Status |
|---|---|---|
| M0 | Write the plan + docs | ✅ approved 2026-11-21 |
| M1 | Backend: 5 GET endpoints | ✅ built 2026-11-21 |
| M2 | C# models + cache tables | ✅ built 2026-11-21 |
| M3 | Services read side (cache first) | ✅ built 2026-11-21 — compiles; **user to run-test** (steps below) |
| M4 | Stats in C# + check against Django's `services.py` numbers | ✅ built 2026-11-21 — 332/332 checks match Python |
| M5 | Read-only pages (dashboard, detail, charts) | ✅ built 2026-11-21 — compiles; **user to run-test** |
| M6 | Backend: write endpoints | ✅ built + tested 2026-11-21 (done early, user asked for the whole backend) |
| M7 | Online writes in C# (start/end, sales, expenses, cart) | ✅ built 2026-11-21 — compiles, wire format checked; **user to run-test** |
| M8 | Remove old stats/cart endpoints + dead code | ✅ done 2026-11-21 |
| M9 | Write cache (offline) | ✅ built 2026-11-21 — compiles, outbox rules tested 34/34; **user to run-test** |

## Backend market API — finished 2026-11-21 (M1 + M6 + M8)
Full reference with Postman bodies: `market-mode/02-backend-endpoints.md`.
- `api_views.py` — old market section deleted, new "MARKET MODE" section: 5 `xxx_to_json` helpers, `read_money`,
  `read_whole_number`, `recalculate_sale_totals`, and 14 hand-written views (5 GETs + 9 writes, all `@idempotent`).
  Also cleaned: unused imports, duplicate `edit_category` / `edit_subcategory`.
- `api_url.py` — new market URL block; duplicate category lines removed.
- `serializers.py` — unused market serializers + `ProductListSerializer` removed.
- **Tested 2026-11-21:** a script ran every endpoint (happy path + every error check + idempotent replay) against the
  real DB inside a transaction that was rolled back afterwards: 40/40 passed, DB unchanged. Django web pages still 200.
  Script kept at the scratchpad (not in the repo); re-create from this description if needed.

## C# so far (M2)
- `Models/Markets/MarketModels.cs` — the 5 server models.
- `Models/Markets/MarketCacheEntries.cs` — the 5 cache tables + `CartLineCacheEntry` (phone-only cart).
- `Services/offline/LocalDatabaseService.cs` — creates / clears the 6 new tables.
- `GlobalUsings.cs` — added `Models.Markets`.
- Windows build: succeeds, 0 errors.

## M3 — what was built (2026-11-21)
- `Services/Markets/IMarketService.cs` + `MarketService.cs` — markets, stock snapshots, expenses (read only).
  Also tells AppState which market is running.
- `Services/Sales/ISaleService.cs` + `SaleService.cs` — sales, sale items (read only).
- `Services/offline/CacheCompare.cs` — shared "is the server list the same as the cache?" check that treats
  23.0 and 23 as the same (SQLite stores decimals as floating point numbers).
- `AppStateService` / `IAppStateService` — new `ActiveMarketChanged` event; `SetActiveMarket` only fires when it really changed.
- `MainLayout.razor` — loads markets once at startup (fills the cache, lights up the "live market" pill), redraws on `ActiveMarketChanged`.
- `MauiProgram.cs` — registered both services. `GlobalUsings.cs` — two namespaces.
- Windows build: succeeds, 0 errors. **Not run-tested by Claude** (needs the app window + Django running).

### How the user can test M3
1. Run Django + the app, signed in. You have a running market ("tsetadd 2"), so the red "live" pill should appear in
   the nav bar a moment after startup.
2. The log should show `Loaded 0 market(s) from the local cache` on the very first run, then
   `Saved 15 market(s) to the local cache`. On the next run: `Loaded 15 market(s)` and `found no changes`.
3. Stop Django, restart the app: the pill still shows (it comes from the cache now).
   (Snapshots/sales/expenses only load when a market page asks for them — that comes in M5.)
4. Heads-up: `LogService.LogPath` points at an old folder (`...\Blazor_Maui_Inventory_Webapp\...`) — check that's where you expect the log.

## M4 — what was built (2026-11-21)
- `Models/Markets/MarketStatsModels.cs`, `Services/Markets/MarketStatsBuilder.cs`, `Services/Markets/DashboardStatsBuilder.cs`.
- Verified against Python on real data: 332 checks, 0 differences. Details + deliberate differences in
  `market-mode/04-stats-in-csharp.md`.
- Build note: the normal build failed only because the app was open (exe locked). Compiled clean into a separate folder.

## M5 — what was built (2026-11-21)
- `Components/Pages/Market/MarketDashboard.razor` (`/market`) and `MarketDetail.razor` (`/market/{id}`) — HTML copied
  from the Django templates, all numbers from the stats builders, redraw on `MarketDataRefreshed` / `SalesRefreshed`.
- `Components/Market/` — 3 shared pieces used by both pages: `SoldRowsList.razor` (ranked list with expandable
  subcategory groups), `CustomerMixPanel.razor`, `CategoryColourPanels.razor`.
- `Services/Markets/MarketFormat.cs` — money / dates / labels / bar widths, so both pages format the same way.
- `IProductService.GetCachedProductsAsync()` — flat product list from the cache (the stats need subcategory + categories).
- Charts: `wwwroot/js/charts.js` (one function per chart, look copied from the templates) + Chart.js 4.4.1 saved in
  `wwwroot/js/vendor/chart.umd.min.js` so charts work offline. Both added to `index.html`.
- Everything the old page did with JavaScript or page reloads is now C#: tabs, expand/collapse, Sale History
  sort + search (live as you type), Inventory Sold search.
- **Read-only:** notes and expenses are shown but not editable; no End Market button yet (M7).
- Links that point at M7 pages (`/market/start`, `/sale/new`, `/sale/{id}/edit`) show "nothing at this address" until M7.

### How the user can test M5
1. Nav → Market: dashboard with 14 ended markets, total revenue $32,764.99, hourly chart, best-seller tabs.
2. Tap a past market (e.g. market 6 → $861, 8 sales). Hours read 8 PM → 11 PM. Try What's Selling tabs, expanding a
   subcategory, Sale History sort dropdowns + search ("cash", "9", "#12"), Inventory Sold search.
3. Stop Django, reopen the app → both pages still load from the cache, charts still draw.

## M7 — what was built (2026-11-21)
- `Models/Markets/MarketRequests.cs` — request bodies, the two reply shapes, `CartLineModel`.
- `Services/Markets/MarketApi.cs` — offline message + turning a Django "no" into a sentence.
- `MarketService` — `StartMarketAsync`, `EndMarketAsync`, `SaveNotesAsync`, `AddExpenseAsync`, `DeleteExpenseAsync`.
- `SaleService` — cart (`GetCartAsync`, `AddToCartAsync`, `RemoveOneFromCartAsync`, `ClearCartAsync`) +
  `CreateSaleAsync`, `UpdateSaleAsync`, `DeleteSaleAsync`, `RemoveSaleItemAsync`. Now also gets `IProductService`.
- `IProductService.AdjustCachedStockAsync(...)` — a sale's stock change copied into the product cache + inventory redraw.
- `MarketFormat` — `ReadMoney(...)` and `CustomerTypes`.
- `Components/Market/MessageBar.razor` — shared success/error banners (same behaviour as Home.razor's).
- Pages: `MarketStart.razor` (`/market/start`), `SaleNew.razor` (`/sale/new`), `SaleEdit.razor` (`/sale/{id}/edit`);
  `MarketDetail.razor` got editable notes, add/remove expenses, End Market + confirm popup; dashboard shows handed-over messages.
- **Wire check 2026-11-21:** the C# request classes were serialized with the app's JSON settings, sent to the real
  endpoints inside a rolled-back transaction (all 200/201), and the replies parsed back by the C# models correctly.

### How the user can test M7
1. Dashboard → (end "tsetadd 2" first if you don't want it running) → Start Market → lands on the new market with a green message.
2. Log New Sale: search ("whale"), Add a few, × removes one, close + reopen the app → cart still there.
   Pick payment / customer, type a discount + tip (summary updates as you type) → Complete Sale → back on the market
   page with "Sale #N completed — $X". The inventory page shows the lower stock straight away.
3. On the market page: Edit a sale (change a quantity, remove a line, delete it), save notes, add + remove an expense.
4. End Market Session → confirm popup → dashboard with "'X' has ended.", nav "live" pill disappears.
5. Stop Django → try Complete Sale → "You need to be online to do this for now. Your cart is still saved."

## M9 — what was built (2026-11-21)
Full class-by-class explanation: `market-mode/06-offline-write-cache.md`. Whole-app flow: `cache-flow-complete.md`.
- Market / sale / expense writes are phone-first + outbox, exactly like products (`-1` ids, statuses, blocking, id swaps).
- New: `MarketSyncSteps.cs`, `Models/Offline/MarketPayloads.cs`. Changed: outbox models/service, `SyncEngine`,
  `MarketService`, `SaleService`, `ProductService`, `SyncIssues.razor`, market pages. Deleted: `MarketApi.cs`.
- **404 behaviour changed app-wide:** delete → done; anything else → Failed + `IsGoneOnServer`, blocks everything
  about that thing (and sales of a gone product) until Retry/Discard. Discarding a product used in unsent sales warns
  and deletes that market activity.
- **Nav fix:** `AppState.ActiveMarketId`; "Go to Market"/"Current Market" and the launch redirect go to `/market/{id}`.
- Test steps: `06-offline-write-cache.md` §9.

## Next step
Market mode plan is complete (M1–M9). User run-tests M3–M9. Then: whatever the user picks next
(open items: SQLite package security advisory, Bootstrap/fonts from CDN offline, product photos on the sale page).
