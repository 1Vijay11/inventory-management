# The Complete Cache Flow (whole app)

*Written 2026-11-21, after market mode M9. Covers products, categories, subcategories, photos, patterns, markets,
sales and expenses. Per-feature detail: `market-mode/05-cache-flow-explained.md` (market reads + stats),
`market-mode/06-offline-write-cache.md` (every M9 class), and the older
`.../Claude outputs/offline-caching-plan.md` (why the product outbox was designed this way).*

---

## 0. The one rule everything follows

> **Pages only ever talk to the phone.** They read from SQLite and write to SQLite.
> A background sync engine is the only thing that sends changes to Django, and background refreshes are the only
> thing that pull Django's data back in.

That's why the app works the same online and offline: from a page's point of view, the server doesn't exist.

```
          ┌────────────── PAGES (Home, AddProduct, EditProduct, Market*, Sale*, SyncIssues) ──────────────┐
          │  only call the services' interfaces: IProductService, ICategoryService, ISubCategoryService,  │
          │  IMarketService, ISaleService                                                                 │
          └───────────────┬───────────────────────────────────────────────────────▲─────────────────────┘
                          │ read / write                                           │ "Refreshed" events → redraw
          ┌───────────────▼───────────────────────────────────────────────────────┴─────────────────────┐
          │  SERVICES                                                                                    │
          │   reads:  SQLite → return now  +  background refresh (GET) when the outbox is empty           │
          │   writes: check rules → OUTBOX row FIRST → change SQLite → fire event                         │
          └───────┬───────────────────────────────┬───────────────────────────────────▲─────────────────┘
                  │                               │                                   │ swap -1 → real id,
          ┌───────▼────────┐             ┌────────▼─────────┐                ┌────────┴─────────┐ reconcile
          │ SQLite (cache) │             │  OUTBOX table    │──oldest first─▶│   SYNC ENGINE    │──HTTP──▶ Django
          │ one file/user  │             │  (same file)     │◀──status──────│ (+MarketSyncSteps)│◀─answer─
          └────────────────┘             └──────────────────┘                └──────────────────┘
```

---

## 1. Where data lives on the phone

**One SQLite file per user** (`local_cache_u{userId}.db3`, `LocalDatabaseService`). `UserSession` remembers the last
signed-in user (in Preferences) so the right file opens instantly, even offline. Signing out keeps the file if
changes are still waiting (they send the next time that user signs in).

| Table | Holds | Filled by |
|---|---|---|
| `ProductCacheV2` | every product (flat), with categories / patterns as JSON text | ProductService |
| `CategoryCache`, `SubCategoryCache` | categories, subcategories | Category/SubCategoryService |
| `MarketCache`, `SaleCache`, `SaleItemCache`, `StockSnapshotCache`, `MarketExpenseCache` | one per Django market model | MarketService, SaleService |
| `CartLine` | the cart being rung up (phone only, never sent on its own) | SaleService |
| `OutboxEntry` | every change waiting to be sent | OutboxService |

Plus files on disk: product photos (`ImageCacheService`, including photos waiting to upload) and pattern files
waiting to upload (`PendingFileService`). Rules for all tables: the primary key is the **server's id**, no
auto-numbering, so phone-made things can use negative ids. Dates are saved as UTC (re-marked UTC when read).

---

## 2. Reading (every list, same shape)

`GetXAsync()` in every service:
1. Read the table → turn rows into models → **return immediately** (no network, so offline is instant).
2. Fire-and-forget `RefreshXInBackgroundAsync`:
   - **skip if anything is in the outbox** (the server's copy doesn't have those changes yet; replacing the list
     would wipe phone-only things and undo unsent changes) — products, categories, subcategories, markets, sales.
   - skip if nobody is signed in (market/sale services).
   - GET → compare with what was shown (`CacheCompare.IsSame` for market data, JSON text compare elsewhere).
   - Different → replace the table in **one transaction** → fire the event (`ProductsRefreshed`,
     `CategoriesRefreshed`, `MarketDataRefreshed`, `SalesRefreshed`, …) → pages redraw.

Things built from the lists on the phone (never by Django): the inventory's subcategory grouping
(`ProductListBuilder`), and every market stat (`MarketStatsBuilder`, `DashboardStatsBuilder`).

---

## 3. Writing (every change, same shape)

Every write method in every service:
1. **Check the server's rules** (name length, SKU taken, discount ≤ subtotal, one running market, …) so the user hears
   "no" straight away.
2. **Queue first:** `OutboxService.EnqueueAsync(operation, entityId, payload)` writes an `OutboxEntry`
   (Pending, a fresh idempotency-key GUID, the payload as JSON). Once this row exists, the change can't be lost —
   not even by a crash.
3. **Then change the cache** so the screen shows it (new rows get the next **negative id**: `-1`, `-2`, …).
4. Fire the service's event.

New things get phone-only ids: products, categories, subcategories, patterns, markets, sales, sale lines, expenses,
stock snapshots. Deleting something that only exists on the phone just removes its queued rows (no server call).

---

## 4. The outbox row

| Field | Meaning |
|---|---|
| `Id` | auto-number — bigger = tapped later. **Order is by Id, never by clock.** |
| `Operation` | what to do (23 kinds: stock, product, category, subcategory, photo, pattern, market, expense, sale) |
| `EntityId` | which thing (maybe negative). Gets rewritten when a `-1` becomes real. URLs are built from it. |
| `PayloadJson` | the data to send (ids inside it get rewritten too) |
| `Status` | Pending / InFlight / Failed / Blocked |
| `IdempotencyKey` | made once, sent on every retry: Django's `@idempotent` replays the first answer instead of doing it twice |
| `AttemptCount`, `LastError`, `CreatedAt` | for logs / the Sync Issues page |
| `IsGoneOnServer` | the server said 404: the thing was deleted elsewhere |

---

## 5. The sync engine loop (`SyncEngine` + `MarketSyncSteps`)

Started by `MainLayout`; wakes every **10 seconds** (and right after a Retry/Discard). One pass at a time.

```
DrainAsync
 ├─ nobody signed in? → stop
 ├─ first pass for this user: InFlight → Pending   (the app died mid-send last time)
 ├─ Blocked → Pending                               (re-check everything that was waiting)
 └─ loop: take the OLDEST Pending row
      ├─ must it wait?  (rules in §6)        → Blocked, next row
      ├─ its photo / pattern file missing?   → Failed, next row
      ├─ InFlight, send it (URL from EntityId, body from payload, Idempotency-Key header)
      ├─ 2xx  → HandleSuccess (§7)                 → next row
      ├─ 401  → Pending, stop the pass (not signed in)
      ├─ 404  → delete? done.  otherwise Failed + IsGoneOnServer   → next row
      ├─ 5xx  → Pending, stop the pass (server trouble, retry later)
      ├─ 4xx  → Failed (server's message saved)    → next row
      └─ no connection → Pending, stop the pass
```

Market, sale and expense rows are built and finished by `MarketSyncSteps`; everything else by `SyncEngine` itself.

---

## 6. Who waits for whom (Blocked)

| Rule | Who waits |
|---|---|
| another row about the same thing got a 404 | every row about that thing |
| it's about a phone-only thing whose create is Failed/Blocked | every non-create row (edits, stock taps, photos, sale edits, End, notes…) |
| it points at a phone-only category/subcategory whose create is stuck | CreateProduct / UpdateProduct |
| its phone-only market's start is stuck | CreateSale, CreateExpense |
| **any product it sells has a Failed/Blocked row** | CreateSale |
| an earlier sale of the same market is unsent | EndMarket |
| an earlier EndMarket is unsent | StartMarket |

Blocked counts as stuck, so problems chain (product → sale → sale edit → End) and un-chain together.

---

## 7. When the server says yes — the id swap

For a **create** (always this order, every step safe to repeat after a crash):
1. **Cache:** the `-1` row becomes the real row, and everything that points at it follows:

| Created | Cache follow-ups |
|---|---|
| product | the product row; sale lines, stock snapshots, cart lines using `-5` |
| category / subcategory | the table row; the names/ids inside every product row (`CacheMaintenanceService`) |
| pattern | the pattern inside the product row; the waiting file is deleted |
| photo | the product's image path; the waiting photo file is tidied up |
| market | the market row (phone values kept if more changes queued); sales + expenses `MarketId`; our snapshot → the server's |
| sale | the sale + its lines (phone values kept if more edits queued) |
| expense | the expense row |

2. **Outbox:** `ReplaceEntityIdAsync(kind, -1, real)` rewrites every queued row ABOUT it (EntityId) and every row
   that MENTIONS it in its JSON (category ids in products, market ids in sales/expenses, product ids in sale lines);
   Blocked rows touched go back to Pending. Sales also run `ReplaceSaleItemIdsAsync` for line ids.
3. **Remove** the create row.

For an **edit**: remove the row, then save the server's copy **only if nothing else is queued for that thing**
(otherwise the server's copy is already out of date). Stock: never copied from the server while sale rows are queued.
For a **delete**: remove the row (the cache already lost the thing when the user deleted it).

Pages showing a `-1` thing (`/market/-1`, `/sale/-3/edit`) ask `FindReplacementId` and move to the real id.

---

## 8. When the server says no — Sync Issues

`MainLayout` shows "⚠ N change(s) need attention" (count of Failed). The **Sync Issues** page lists them:
- **Retry** → Pending again (and clears the 404 flag); the engine runs straight away.
- **Discard** — "does the thing exist on the server?"
  - **No** (create rejected, or 404): remove it from the phone **with everything that depends on it** — a product
    is taken out of every unsent sale that sells it (warning first; the rest of each sale stays, a sale with nothing
    else left is deleted), a market deletes its unsent sales
    + expenses + snapshot (warning), a sale puts its stock back, a category is taken out of queued products,
    a photo/pattern goes back to the old one.
  - **Yes** (an edit/delete/stock tap was rejected): just drop that change; the next refresh (once the outbox is
    empty) shows the server's version.

---

## 9. The server side that makes this safe

- Every write endpoint has `@idempotent` (`idempotency.py`): same `Idempotency-Key` → the saved answer, no second
  sale / product / market. This is what makes "resend after a crash" harmless.
- Every write replies with the same JSON shape as the GETs, so the reply can be saved straight into the cache.
- Market writes check everything first, then save inside `transaction.atomic()` (a sale and its stock change
  together or not at all).

---

## 10. File map

| Area | Files |
|---|---|
| Storage | `Services/offline/LocalDatabaseService.cs`, `UserSession.cs`, `ImageCacheService.cs`, `PendingFileService.cs` |
| Outbox | `Models/Offline/OutboxEntry.cs`, `OutboxOperation.cs`, `OutboxStatus.cs`, `OutboxEntityKind.cs`, `OutboxOperationInfo.cs`, payload classes; `Services/offline/OutboxService.cs` |
| Sync | `Services/offline/SyncEngine.cs`, `MarketSyncSteps.cs` |
| Cache surgery | `Services/offline/CacheMaintenanceService.cs` (category/subcategory changes inside product rows), `CacheCompare.cs` |
| Inventory | `Services/Products/ProductService.cs`, `ProductListBuilder.cs`, `Services/Categories/*`, `Services/SubCategories/*` |
| Market | `Services/Markets/MarketService.cs`, `MarketStatsBuilder.cs`, `DashboardStatsBuilder.cs`, `MarketFormat.cs`, `Services/Sales/SaleService.cs` |
| Pages | `Components/Pages/*.razor`, `Components/Pages/Market/*.razor`, `Components/Market/*.razor`, `SyncIssues.razor` |
| Django | `inventory/api_views.py`, `api_url.py`, `idempotency.py` |
