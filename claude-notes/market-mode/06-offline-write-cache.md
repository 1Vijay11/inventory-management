# Market Mode — Offline Writes (M9): every class, why it exists, what it does

*Built 2026-11-21. Compiles; the outbox rules were run against a real SQLite file (42/42 checks pass).
Not yet clicked through in the app by Claude — see "How to test" at the bottom.*

This step makes market mode work **exactly like the product cache**: same `-1` ids, same outbox ("entry box"),
same sync engine, same statuses, same "a stuck thing blocks what depends on it" rule. Nothing about the
product design changed except two things you asked for (404 handling, products blocking sales), explained in §5.

For the whole-app picture (products + categories + markets in one flow), read `../cache-flow-complete.md`.

---

## 1. The idea in one paragraph

Before M9, a market write called Django straight away and failed when offline. Now every market write does what
`ProductService.CreateProductAsync` does: **check the rules → write a row into the outbox → change the cache → redraw**.
The user sees the change instantly, online or not. Every 10 seconds the sync engine sends the oldest waiting row.
When the server creates something, the phone-only id (`-1`) is swapped for the real one everywhere — in the cache
AND inside every queued row that mentions it. If the server says no, the row becomes **Failed** and shows on the
Sync Issues page; every row that depends on it becomes **Blocked** until the user retries or discards.

---

## 2. New and changed files — what and WHY

### Models (what is stored)

**`Models/Offline/OutboxOperation.cs`** *(changed)* — 9 new values (14–22): `StartMarket`, `EndMarket`,
`UpdateMarketNotes`, `CreateExpense`, `DeleteExpense`, `CreateSale`, `UpdateSale`, `DeleteSale`, `RemoveSaleItem`.
*Why:* each kind of change needs its own value so the engine knows which URL to call and what to do with the answer.
The numbers are saved in SQLite, so they must never be renumbered.

**`Models/Offline/OutboxEntityKind.cs`** *(changed)* — `Market`, `Sale`, `Expense`.
*Why:* ids repeat between kinds (product 5, sale 5, market -1, sale -1). An id only means something with its kind.
Every "find rows about X" asks for kind + id.

**`Models/Offline/OutboxOperationInfo.cs`** *(changed)*
- `KindOf` knows the new operations.
- `IsCreate` includes `StartMarket`, `CreateExpense`, `CreateSale` (the operations that turn a `-1` into a real id).
- **New `IsDelete`** — *why:* a 404 on a delete means "already gone" = done. A 404 on anything else means
  "deleted somewhere else" = needs the user. The engine needs to tell them apart (see §5).

**`Models/Offline/OutboxEntry.cs`** *(changed)* — new column `IsGoneOnServer`.
*Why:* marks a row whose thing got a 404. Such a row stays Failed, blocks everything about the same thing, and on
Discard the thing is removed from the phone. sqlite-net adds the new column to the existing table automatically.

**`Models/Offline/MarketPayloads.cs`** *(new)*
- `SalePayload` = the `CreateSaleRequest` + `LocalItemIds` (the `-1, -2…` each line was given).
  *Why:* when the server answers with real line ids we must know which phone line became which real line, so queued
  edits ("line -1 → quantity 3") can be pointed at the real line. Lines are matched by product id (a sale never has
  the same product twice).
- `SaleItemPayload` = which line `RemoveSaleItem` removes. *Why:* the row's `EntityId` is the sale; the line id
  has to live somewhere else so it can be rewritten separately.

### The outbox (where changes wait)

**`Services/offline/OutboxService.cs` / `IOutboxService.cs`** *(changed)*

| New / changed method | What it does | Why |
|---|---|---|
| `ReplaceEntityIdAsync` *(changed)* | now also calls `RewriteMarketPayload` | a market id lives inside sale + expense payloads, a product id inside sale lines. When `-1` becomes real, those must change too. |
| `RewriteMarketPayload` *(new, private)* | edits `MarketId` in `CreateExpense` / `CreateSale` payloads and `ProductId` in sale lines | same job `RewriteProductPayload` already did for category ids inside product payloads |
| `ReplaceSaleItemIdsAsync` *(new)* | rewrites line ids inside queued `UpdateSale` (the quantity keys) and `RemoveSaleItem` rows | lines get real ids at the same moment as their sale; edits made offline used the `-1` line ids |
| `HasStuckDependencyAsync` *(changed)* | new market rules (§4) | decides what must wait |
| `HasGoneRowAsync` *(new)* | "did another row about this same thing get a 404?" | one 404 should stop all rows about that thing, not produce five separate failures |
| `UnblockAllAsync` *(new)* | Blocked → Pending at the start of every pass | the engine re-checks them; anything still waiting is blocked again. Needed because some new blockers (e.g. a failed product) are fixed by a Retry, not by an id swap |
| `CountBlockedAsync` *(new)* | how many are waiting | shown on Sync Issues |
| `HasQueuedSaleChangesAsync` *(new)* | any sale row still queued? | ProductService must not copy the server's stock while offline sales haven't reached it (§6) |
| `FindUnsentSaleIdsForMarketAsync` / `…UsingProductAsync` *(new)* | sales whose `CreateSale` row is still queued | for the warnings and the discard |
| `RemoveProductFromQueuedSaleAsync` *(new)* | takes one product out of an unsent sale's queued rows (its line in the CreateSale, its keys in queued edits, its "remove line" rows), caps the discount | discarding a gone product keeps the rest of the sale |
| `RetryAsync` *(changed)* | also clears `IsGoneOnServer` | so rows waiting behind it get a fair re-check (a second 404 sets it again) |

### The sync engine (what sends them)

**`Services/offline/MarketSyncSteps.cs`** *(new)* — the market half of the sync engine.
*Why a separate class:* `SyncEngine.cs` was already ~500 lines; adding 9 operations would push it towards 1000.
`SyncEngine` keeps the general work (pick the oldest row, block checks, InFlight, send, handle failures) and
asks this class the two market questions:
- `BuildRequest(entry)` — URL + method + body for each market operation. URLs always use `entry.EntityId`
  (the id that gets rewritten), never an id copied inside the payload.
- `HandleSuccessAsync(entry, response)` — what to change on the phone after a "yes". For a create, always in this order:
  1. cache: `-1` → real id (`MarketService.ReplaceLocalMarketAsync` / `ReplaceLocalExpenseAsync` / `SaleService.ReplaceLocalSaleAsync`)
  2. outbox: `-1` → real id in every queued row (`ReplaceEntityIdAsync`, plus `ReplaceSaleItemIdsAsync` for sales)
  3. remove this row
  Every step is safe to run twice: if the app dies in the middle, the row is resent with the same idempotency key,
  Django replays its saved answer, and the steps simply run again.
- `MatchSaleLines` — builds "phone line id → real line id" from the payload and the server's answer.
- `KeepForLaterAsync` — the server said yes but the answer couldn't be read: put the row back, try next round.

**`Services/offline/SyncEngine.cs`** *(changed)*
- gets `MarketSyncSteps` and hands market rows to it (in `BuildRequest` and `HandleSuccessAsync`)
- calls `UnblockAllAsync()` at the start of every pass
- new block check first: `HasGoneRowAsync` (another row about this thing got a 404)
- **404 handling changed** (§5): delete → done; anything else → Failed + `IsGoneOnServer` + a clear message (`GoneMessage`)
- `BuildJsonRequest` / `BuildDeleteRequest` are now `public static` so `MarketSyncSteps` uses the same ones (same
  JSON settings, same idempotency header)

### The services (what the pages call — the interfaces stayed the same for the pages)

**`Services/Markets/MarketService.cs` / `IMarketService.cs`** *(changed)*
- Writes are now phone-first: `StartMarketAsync`, `EndMarketAsync`, `SaveNotesAsync`, `AddExpenseAsync`, `DeleteExpenseAsync`.
  - `StartMarketAsync` also builds a **local stock snapshot** (`BuildLocalSnapshotsAsync`) so "% sold" works offline.
    When the start reaches the server, the server's own snapshot replaces ours.
  - `DeleteExpenseAsync`: removes the expense's queued rows first; only a real (positive) id queues a server delete
    (same as `CategoryService.DeleteCategoryAsync`).
- New, called by the sync engine:
  - `ReplaceLocalMarketAsync` — market `-1` → real id; sales + expenses follow (`UPDATE … SET MarketId`); our
    snapshot is replaced by the server's; the nav pill follows if it was the running market. If more changes for
    the market are still queued (e.g. End), the phone's newer values are kept and only the id changes.
  - `ReplaceLocalExpenseAsync`, `ReconcileMarketAsync` (save the server's copy only when nothing else is queued for it —
    same rule as `ProductService.ReconcileProductAsync`).
- New, called by Sync Issues: `DiscardLocalMarketAsync`, `DiscardLocalExpenseAsync`.
- `FindReplacementId` — *why:* a page open on `/market/-1` when it syncs can jump to the real id.
- `CanRefreshAsync` — the background refresh now **skips while anything is in the outbox**, like products/categories.
  *Why:* the refresh replaces the whole list with the server's copy, which doesn't have the queued changes yet,
  so it would wipe phone-only markets and undo unsent changes.
- Constructor now also gets `IOutboxService` and `IProductService` (for the local snapshot).
- `MarketApi.cs` was **deleted** — nothing calls the server directly any more.

**`Services/Sales/SaleService.cs` / `ISaleService.cs`** *(changed)*
- Writes are phone-first: `CreateSaleAsync` (cart → sale with `-1` ids for the sale and each line, cart emptied in
  the same transaction, stock down in the product cache), `UpdateSaleAsync`, `DeleteSaleAsync`, `RemoveSaleItemAsync`.
  Each one checks the same rules the server checks first.
- New, called by the sync engine: `ReplaceLocalSaleAsync` (sale + lines → real ids; keeps phone values if more edits
  are queued), `ReconcileSaleAsync`.
- New, called by Sync Issues: `DiscardLocalSaleAsync` (forget it, its rows, put its stock back),
  `CountUnsentSalesUsingProductAsync` (sales changed / deleted / money removed) / `DiscardUnsentSalesUsingProductAsync`
  (takes just that product out of each unsent sale; deletes a sale only if nothing else is left; also removes it from the cart),
  `CountUnsentSalesForMarketAsync` / `DiscardUnsentSalesForMarketAsync`.
- `FindReplacementId`, `CanRefreshAsync` — same reasons as MarketService.

**`Services/Products/ProductService.cs`** *(changed)*
- `ReplaceLocalProductAsync`: when product `-5` becomes real, sale lines, stock snapshots and cart lines that use
  `-5` switch too (plain SQL in the same transaction — ProductService can't call SaleService, that would be circular).
- `ReconcileStockAsync` / `ReconcileProductAsync`: don't copy the server's stock while sale changes are queued (§6).
- `DeleteProductAsync`: refuses while an unsent sale sells the product (that sale could never be saved).

**`Services/App/AppStateService.cs`** *(changed, nav bug fix)* — `SetActiveMarket(int? marketId, name)` and
`ActiveMarketId`. *Why:* the nav "Go to Market" / "Current Market" links went to the dashboard because only the name
was known. They now go to `/market/{id}`; `/` on launch goes straight to the running market (like the old site).

### Pages

- **`SyncIssues.razor`** — describes the new rows, shows "N other changes are waiting", and the Discard rules in §7.
- **`MarketDetail.razor` / `SaleEdit.razor`** — jump to the real id when a phone-only market/sale syncs while open;
  "Not sent yet" tag on phone-only markets and sales.
- **`SaleNew.razor` / `SaleEdit.razor`** — success messages no longer show ids (a phone-only id would be negative).

---

## 3. The statuses (unchanged meaning)

| Status | Meaning | What happens next |
|---|---|---|
| `Pending` | waiting its turn | sent oldest-first when online |
| `InFlight` | being sent right now | success → removed; app crash → reset to Pending on next start |
| `Failed` | server said no (400), or 404 on a non-delete (`IsGoneOnServer`) | shown on Sync Issues; user Retries or Discards |
| `Blocked` | waiting on something Failed/Blocked | re-checked every pass; goes as soon as the problem is gone |
| *(removed)* | the server accepted it | — |

Network down → back to Pending, stop this round, try again in 10 s. 401 → Pending (not signed in).
500 and above (F4, 2026-12-01) → Pending with a growing wait, the round carries on; 5th in a row → Failed; 3 different rows in a
row → "server down" pause. Full story: `cache-flow-complete.md` §5b.

---

## 4. Who waits for whom (the blocking rules)

Checked in `SyncEngine.SendEntryAsync` before every send, in this order:

| # | Rule | Applies to | Why |
|---|---|---|---|
| 1 | Another row about the same thing got a 404 | any row | the thing is gone; more rows would only get more 404s |
| 1b | An earlier row about the same thing is waiting after a server error (F4) | any row | keeps the order of changes to one thing |
| 2 | Row about a phone-only (`-1`) thing whose create is stuck | any non-create | the server has never heard of `-1` *(existing product rule)* |
| 3 | Product points at a phone-only category/subcategory whose create is stuck | CreateProduct / UpdateProduct | *(existing)* |
| 4 | **Sale's market is phone-only and its start is stuck** | CreateSale | nowhere to put the sale |
| 5 | **Any product the sale sells has a stuck row** (create rejected, 404 gone, any rejected change, or waiting after a server error) | CreateSale | products block market adds — you asked for this |
| 6 | **Expense's market is phone-only and its start is stuck** | CreateExpense | |
| 7 | **An earlier sale of the same market is still unsent** | EndMarket | the server refuses sales on an ended market, so ending first would make them impossible |
| 8 | **An earlier EndMarket is still unsent** | StartMarket | the server allows only one running market |

"Stuck" (rules 2–6) = Failed, Blocked, or (F4) waiting after a server error.
Rules 7–8 only matter when the earlier row is stuck: normally it's simply sent first (oldest first).
Because rule 2 counts *Blocked* creates as stuck, a chain works: product rejected → sale blocked → its edits blocked
→ the market's End blocked. Fix (Retry) or Discard the first one and the whole chain clears within one pass.

---

## 5. 404 — the change you asked for

**Before:** a 404 on any product row was silently dropped (the change just vanished).
**Now:**
- 404 on a **delete** (`IsDelete`) → it's already gone → counted as done.
- 404 on **anything else** → `Failed` + `IsGoneOnServer = true` + message ("This product no longer exists on the server").
  Then rule 1 blocks every other row about that thing, and rule 5 blocks every unsent sale that sells it.
  **Everything stays blocked until the user decides** on the Sync Issues page:
  - **Retry** — clears the flag and tries again (useful if it was restored on the website).
  - **Discard** — the product is removed from the phone. If unsent sales sell it, a warning says how many sales
    change, how many are deleted and how much money comes off. On OK, **just that product is taken out of each unsent
    sale** (its lines, and any queued edits / "remove line" rows for those lines; the discount is capped at the new
    subtotal; its stock comes back). The rest of each sale stays and can still be edited — useful when the wrong
    product was tapped. Only a sale where it was the **only** product is deleted completely. It also leaves the cart.
    *(Changed 2026-11-21 at the user's request — it used to delete the whole sales.)*

---

## 6. Stock — how the numbers stay right

- A sale (or edit / delete / removed line) changes the **product cache's stock immediately** (`AdjustCachedStockAsync`).
- The server makes the same change when the row arrives. We don't touch stock again after a success.
- `ReconcileStockAsync` / `ReconcileProductAsync` (after a product row syncs) used to copy the server's stock number.
  While sale rows are queued, the server's number is missing those sales, so copying it would make stock jump back
  up. They now keep the phone's number while `HasQueuedSaleChangesAsync()` is true.
- Once the outbox is empty, the normal background refresh brings the server's numbers in (the source of truth).
- Discarding an unsent sale puts its stock back.

---

## 7. Discard on Sync Issues — the question is "does the thing exist on the server?"

| Row | Exists on server? | Discard does |
|---|---|---|
| CreateProduct, or product row with 404 | no | warn if unsent sales sell it → take the product out of those sales (sales with nothing else left are deleted; stock back) → remove the product + all its rows |
| StartMarket, or market row with 404 | no | warn (N sales, $X, M expenses) → delete its unsent sales → delete the market, its expenses, its snapshot |
| CreateSale, or sale row with 404 | no | confirm → delete the sale + its queued edits, stock back |
| CreateExpense | no | delete the expense |
| Category / subcategory create, photo, pattern | — | *(unchanged)* |
| Anything else (edits, notes, End, deletes, stock taps) | yes | drop just that change; the next refresh (once the outbox is empty) shows the server's version |

After any discard the engine runs once straight away, so whatever was waiting on it goes.

---

## 8. Known limits (honest list)

- F4: a product change waiting after a server error (even a stock tap) holds back sales of that product until it's sent,
  Failed or discarded. Safe direction, same rule as for a Failed row.
- A product **edit** that fails (e.g. SKU taken) also blocks sales of that product until fixed — stricter than
  strictly needed, but it's the simple "a product with a problem blocks its sales" rule you asked for.
- A price changed on the website while offline: the phone's sale shows the phone's price until it syncs; the server
  uses its own price and its answer corrects the sale.
- If the product was deleted on the website and the phone has **no other rows** for it, the sale gets a 400
  ("Product X doesn't exist") instead of a 404 → shows as a failed sale → Discard it.
- Stock "+" taps during a running market: the server adds them to the market's snapshot; the phone's snapshot
  catches up at the next refresh (once the outbox is empty).
- Editing a phone-only sale that syncs while the edit page is open: the page jumps to the real id and the form
  reloads (unsaved typing on that page is lost).
- **Security (low practical risk):** the app's `sqlite-net-pcl` 1.9.172 pulls in `SQLitePCLRaw.lib.e_sqlite3` 2.1.2,
  which has a high-severity advisory (GHSA-2m69-gcr7-jv3q, a memory bug in the bundled SQLite engine). Triggering it
  needs attacker-controlled SQL or a crafted database file. This app only runs its own parameterised SQL on a file in
  private app storage, with nothing exposed to the internet, so someone would already need the unlocked phone or
  malware on it. Upgrade when convenient (a package version bump) — not urgent.

---

## 9. How it was checked / how to test

- **Checked by Claude:** the app compiles (0 errors). A throwaway test ran the real `OutboxService` on a temporary
  SQLite file through 42 checks: market/product/sale/line id swaps inside payloads, every blocking rule above,
  404 "gone" blocking + Retry clearing it, discard leaving no rows behind. All passed.
- **For you, in the app:**
  1. Stop Django. Start a market, add an expense, ring up 2 sales (one with a product you just created offline),
     edit one sale, end the market. Everything should work and show "Not sent yet".
  2. Start Django. Within ~10 s everything syncs: ids become real, "Not sent yet" disappears, the page you're on
     follows the new id, the nav pill points at the real market.
  3. 404 test: queue a stock tap for a product offline, delete that product on the Django website, ring up two sales
     offline — one with ONLY that product, one with that product + another — go online → Sync Issues shows the product
     as gone, both sales wait. Discard → warning ("1 sale keeps its other products, 1 sale will be deleted") → OK →
     the first sale is gone, the second stays without that product (totals updated) and is sent; stock back.
  4. Rejected-create test: create a product offline with a SKU that already exists, sell it offline, go online →
     product Failed, sale waiting ("1 other change waiting"). Retry after fixing, or Discard (warning).
