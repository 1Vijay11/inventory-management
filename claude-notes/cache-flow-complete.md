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
waiting to upload (`PendingFileService`). **F10d (2026-12-02):** photos and pattern files are downloaded only from
addresses that start with ONE `/` (the server's `/api/files/...`). Anything else (`https://other-site/...`, `//...`) is
refused with a Warn log line and treated as "no image" / "Couldn't download this pattern". Rules for all tables: the primary key is the **server's id**, no
auto-numbering, so phone-made things can use negative ids. Dates are saved as UTC (re-marked UTC when read).

**One connection, one operation at a time (fix 2026-12-01).** Every service shares ONE `SQLiteAsyncConnection` per user.
It is opened with `SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create` on purpose. sqlite-net's default adds `FullMutex`, and
with that flag sqlite-net switches off its own lock: a plain save (e.g. categories' `InsertAllAsync`) could then run in the
middle of another service's `RunInTransactionAsync` (e.g. products). A transaction belongs to the whole connection, so one
service's commit or rollback finished or undid the other's work. On a first sign-in (empty cache, everything saved at once, a
running market adding more) that showed as "Failed to load: savePoint is not valid…" on Home, and the category save was lost.
A throwaway test with the app's exact pattern: old way 247 errors and 56 of 200 rounds with wrong rows; new way 0 and 0. Now
every cache read and write waits its turn (milliseconds). Rule for new code: **inside a `RunInTransactionAsync(db => …)` body
only use `db`**, never the async connection or `.Result` / `.Wait()` (that would wait for the lock it already holds).
*(Fixed 2026-12-11, bug B-3 (P1-prep): Category/SubCategoryService used to replace their table with `DeleteAllAsync` +
`InsertAllAsync` outside a transaction, so a crash between the two left the table empty. They now use one `RunInTransactionAsync`
like products.)*

## 1b. Cache versions (app v2, P1-prep, 2026-12-11)

**The problem it solves:** `CreateTableAsync` can add a new column to an old table, but it can't change a column's type. When v2
makes SKU text (DATA-1), the old SKU column holds whole numbers, and SQLite would quietly turn a saved `"0009"` into the number `9`.

**How it works:** every cache file carries a number inside it (SQLite's `PRAGMA user_version`, 0 for files made before this).
`CacheSchema.CurrentVersion` (in `Services/offline/CacheSchema.cs`) is the number this app version needs. When
`LocalDatabaseService.GetConnectionAsync` opens a user's file it first calls `UpgradeIfNeededAsync`:

1. Same number → nothing happens (every normal start).
2. File **older** → log a warning that says how many unsent changes are about to go, drop every table listed in
   `CacheSchema.CacheTableNames`, then (last) write the new number. The normal `CreateTableAsync` calls right after make the tables
   again, empty, and the usual cache-first reads refill them from the server.
3. File **newer** (someone went back to an older build) → left alone, warning in the log.

The number is written **last** on purpose: if the app is closed in the middle of the drops, the file still has the old number and
the next start simply rebuilds again.

**When to raise `CurrentVersion`:** only when a change can't be done by `CreateTableAsync` alone (a column changes type, a table's key
changes). Adding a new column or a new table does NOT need it. A new table's name also goes into `CacheTableNames`.

⚠ **The release rule:** until the first public release, a rebuild may drop unsent changes (the user allowed wiping local data, Q28).
**From the first release on, an upgrade must keep the outbox** (convert its rows if their shape changed): people's unsent sales must
never disappear because they updated the app.

Tested 2026-12-11 on Windows: an old file (0) rebuilt once and refilled from the server (82 Home rows), the next start didn't
rebuild; a temporary version-2 build with one row in the outbox logged "1 unsent change(s) dropped"; going back to the version-1
build logged "newer than this app's 1. Left as it is." (Mini test notes: `app-v2/minitests/p1-prep/cache_versions.md`.)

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
   "no" straight away. **F5e (2026-12-01): the size of every field is checked here too** (`FieldLimits`: product name 3–255,
   category 3–100, notes ≤ 5,000, price ≤ 9,999.99, quantity ≤ 10,000, ≤ 200 lines per sale… full list in
   `audit/limits-table.md`). Why here and not only on the page: in the F4 test a 6.7-million-character category got past the
   page AND the service, into the cache and the outbox (42 MB, app frozen). A check in the service covers every page, even one
   that forgets. A value that fails it never becomes an outbox row, so it can never become a Sync Issue. The log lines at the
   top of each write method print the typed text through `FieldLimits.ShortForLog` (first 50 characters + the real length).
   Every text is **trimmed first** (spaces before/after are never saved, only spaces in the middle); `ProductService.CleanProductRequest`
   also rounds the price to cents, like the server does when it saves.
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
| `ServerErrorCount` | F4: server errors (5xx) **in a row** for this row; any other reply sets it to 0; at 5 → Failed |
| `NextAttemptAt` | F4: after a 5xx the row waits until this time (UTC); null = no wait |

---

## 5. The sync engine loop (`SyncEngine` + `MarketSyncSteps`)

Started by `MainLayout`; wakes every **10 seconds** (and right after a Retry/Discard). One pass at a time.

```
DrainAsync
 ├─ nobody signed in? → stop
 ├─ first pass for this user: InFlight → Pending   (the app died mid-send last time)
 ├─ "server is down" pause still running? → stop   (F4, §5b)
 ├─ Blocked → Pending                               (re-check everything that was waiting)
 └─ loop: take the OLDEST Pending row that isn't waiting after a server error
      ├─ must it wait?  (rules in §6)        → Blocked, next row
      ├─ its photo / pattern file missing?   → Failed, next row
      ├─ InFlight, send it (URL from EntityId, body from payload, Idempotency-Key header)
      ├─ 2xx  → HandleSuccess (§7)                 → next row
      ├─ 401  → Pending, stop the pass (not signed in)
      ├─ 429  → Pending, "Too many requests right now. Will retry.", stop the pass (A10a; uploads: F10c)
      ├─ 403 terms_required → Pending, "Waiting for the new terms to be accepted.", stop the pass (A10g)
      ├─ 404  → delete? done.  otherwise Failed + IsGoneOnServer   → next row
      ├─ 5xx  → count it: wait 30 s / 2 min / 5 min / 15 min, 5th in a row → Failed   → next row (§5b)
      │         3 different rows in a row got a 5xx → "server down": take those back, pause the queue, stop
      ├─ 4xx  → Failed (server's message saved)    → next row   (incl. 422 request_id_reused, F10a)
      └─ no connection → Pending, stop the pass
```

Market, sale and expense rows are built and finished by `MarketSyncSteps`; everything else by `SyncEngine` itself.

---

## 5b. Server errors (5xx) — F4, 2026-12-01

**The problem it fixed (B-2).** A 5xx used to put the row back and stop the pass. A change the server could *never* save (e.g. a
101-character category name made Django crash) was then retried forever, and every change queued after it never went.

**Now, one row with a 5xx:**
1. `ServerErrorCount` + 1. It's "in a row": any other reply (yes, 4xx, 401, 429…) sets it back to 0.
2. Under 5: the row stays Pending with `NextAttemptAt` = now + 30 s / 2 min / 5 min / 15 min (1st / 2nd / 3rd / 4th error).
   While it waits, `GetNextPendingAsync` skips it and the pass **carries on** with the other rows.
3. The 5th: **Failed**, "The server couldn't save this change (error N)." → Sync Issues (Retry gives it 5 fresh tries).

**A waiting row counts as "stuck"** (like Failed / Blocked) for the rules in §6, and a later row about the *same* thing waits
behind it. Why: before F4 nothing could overtake a 5xx row (the pass stopped). Now the pass carries on, so without this:
a product would be sent with its phone-only category's `-5` id, a sale of an unsent market would get a 404 and be marked "gone",
and an older rename would be sent after a newer one and win.

**Many rows with a 5xx = the server is down, not the changes.** If **3 different rows in a row** get a 5xx in one pass
(nothing else answered in between; rows that were only blocked don't count either way):
- each of the 3 has that error **taken back** (`OutboxService.UndoServerErrorAsync`: count − 1, Pending, no wait, so they're first
  again later). It re-reads the row from the database, so a change the user made meanwhile isn't overwritten.
- the **whole queue pauses**: 30 s, then 2 min, 5 min, then every 15 min while it keeps happening. The first normal answer resets this.
- so an outage never turns changes into Sync Issues.

**Honest limits:** with only 1–2 rows queued, "server down" and "bad change" look the same, so those still turn Failed after 5
errors (~22 min) → tap Retry. The pause lives in memory: an app restart ends it; a Retry tapped during a pause waits for it.
All numbers: `SyncEngine.ServerErrorWaits`, `MaxServerErrorsPerEntry` (5), `MaxDifferentEntriesFailingInARow` (3).

---

## 6. Who waits for whom (Blocked)

| Rule | Who waits |
|---|---|
| another row about the same thing got a 404 | every row about that thing |
| an earlier row about the same thing is waiting after a server error (F4) | any later row about that thing (keeps the order) |
| it's about a phone-only thing whose create is stuck | every non-create row (edits, stock taps, photos, sale edits, End, notes…) |
| it points at a phone-only category/subcategory whose create is stuck | CreateProduct / UpdateProduct |
| its phone-only market's start is stuck | CreateSale, CreateExpense |
| **any product it sells has a stuck row** | CreateSale |
| an earlier sale of the same market is unsent | EndMarket |
| an earlier EndMarket is unsent | StartMarket |

"Stuck" = Failed, Blocked, or waiting after a server error (F4, §5b). Blocked counts as stuck, so problems chain
(product → sale → sale edit → End) and un-chain together.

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
  - **F10a (2026-12-02):** the key must look like a UUID (≤ 64 characters), else 400 `invalid_request_id` and nothing is done.
    The app's `Guid.NewGuid()` keys always pass. A saved answer is only replayed for the **same endpoint** (its saved `path`);
    the same key sent to a different endpoint → 422 `request_id_reused`, nothing done. In the app that would become a Sync
    Issue with the server's sentence (it can only happen if an app bug reuses a key).
- **F10c (2026-12-02): uploads have their own limit**, 200 an hour per user (photo upload, pattern add, pattern files; a pattern
  *link* goes through the same endpoint, so it counts too), on top of the normal 1000/hour. Over it → 429 with `resend_in`. The
  sync loop already treats 429 as "keep the change, write *Too many requests right now. Will retry.*, stop this round"; nothing is
  lost, but every change queued **behind** that upload waits with it. That's why the number is 200, not 60.
- Every write replies with the same JSON shape as the GETs, so the reply can be saved straight into the cache.
- Market writes check everything first, then save inside `transaction.atomic()` (a sale and its stock change
  together or not at all).
- **Every field is checked before anything is saved (F5a–c):** `readers.py` + `limits.py`, the same numbers as the app's
  `FieldLimits` (`audit/limits-table.md`). A bad value is a 400 with a sentence (→ a Sync Issue), never a 500 (which would make
  the row wait and retry, §5b). For a partial edit, every sent field is checked first, so one bad field changes nothing.
- **One error shape (F5d):** every `/api/` error is JSON `{"error": "...", "code": "..."}`; a 500 also carries an `error_id` that
  matches the server log line. The sync loop saves `error` as the Sync Issue's message.
- **Stock is changed by the database, not copied (F3a):** each sale / stock tap locks the product row and runs one
  `stock − n, never below 0` UPDATE (`inventory/stock.py`). Two phones selling at once can't lose a sale's stock change. Selling
  more than the stock is allowed (stock stops at 0); the phone warns first (F3b: "Stock for X was lower than the amount sold").
- **A product edit only sends the stock when you typed a new number (F3a-2)**, so an edit made offline can't put back an old
  stock count after sales have been made.
- **Database rules back up the checks (F3c):** one running market per user, money ≥ 0, sale-line quantity ≥ 1. Two phones
  starting a market at the same moment → one market, the other gets the normal 400.
- **The phone's time is kept (F3d):** a sale sends `sold_at` and a market its start time; the server accepts them inside the
  market's window (clamps, never refuses). A market recorded offline and synced at home shows the real sale hours.
- **Races answer like the normal check (F5x):** two requests creating the same SKU / name at once → the loser gets the same 400 as
  the normal "already taken" check; a same-key request that lost a race gets the winner's saved answer (replay), not a 500.

---

## 10. File map

| Area | Files |
|---|---|
| Storage | `Services/offline/LocalDatabaseService.cs`, `UserSession.cs`, `ImageCacheService.cs`, `PendingFileService.cs` |
| Outbox | `Models/Offline/OutboxEntry.cs`, `OutboxOperation.cs`, `OutboxStatus.cs`, `OutboxEntityKind.cs`, `OutboxOperationInfo.cs`, payload classes; `Services/offline/OutboxService.cs` |
| Sync | `Services/offline/SyncEngine.cs`, `MarketSyncSteps.cs` |
| Field limits | `Services/offline/FieldLimits.cs` (sizes + checkers, used by every write method), `NameRules.cs` (category names) |
| Cache surgery | `Services/offline/CacheMaintenanceService.cs` (category/subcategory changes inside product rows), `CacheCompare.cs` |
| Inventory | `Services/Products/ProductService.cs`, `ProductListBuilder.cs`, `Services/Categories/*`, `Services/SubCategories/*` |
| Market | `Services/Markets/MarketService.cs`, `MarketStatsBuilder.cs`, `DashboardStatsBuilder.cs`, `MarketFormat.cs`, `Services/Sales/SaleService.cs` |
| Pages | `Components/Pages/*.razor`, `Components/Pages/Market/*.razor`, `Components/Market/*.razor`, `SyncIssues.razor` |
| Django | `inventory/api_views.py`, `api_url.py`, `idempotency.py` |
