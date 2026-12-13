# DATA-1: how SKUs work now (optional text)

Built 2026-12-12 on branch `v2/data-1-sku`. Plan: `features/DATA-1-optional-sku.md`.

## What changed for the user
- A SKU can be any text up to 50 characters (`sku00001`, `HAT-3`, `0009`, `77`), or **nothing**: the box can stay empty.
- The same SKU can't be used twice in one account (exactly the same text: `SK1` and `sk1` are different). Any number of products can
  have no SKU.
- Add / Edit Product shows `e.g. <suggestion>` in the box and a small **Use <suggestion>** button.
- Search finds part of a SKU, ignoring capitals (`hat-3` finds `HAT-3`). Sorting by SKU puts `2` before `10` and empty ones last.

## Where each rule lives

| Rule | Server (Django) | App (C#) |
|---|---|---|
| Text, 0–50 characters, trimmed, no NUL | `readers.read_text(sku, "SKU", 0, limits.SKU_MAX_LENGTH)` in `create_product` / `update_product` | `FieldLimits.CheckText(sku, "SKU", 0, FieldLimits.SkuMaxLength)` in `ProductService.CheckProductRequest`, plus the pages |
| Unique when filled in | the database rule `product_sku_unique_when_set` (migration 0043), plus the view check (`sku != ""`) | the pages' `_existingSkus` set (exact text, empty SKUs left out) |
| Next SKU suggestion | **nothing** (the old `suggested-sku` endpoint is deleted: backend rule) | `SkuRules.SuggestNext`, fed by `ProductService.GetSuggestedSkuAsync` (cache only) |
| Sorting | nothing | `SkuRules.Compare` (Home, subcategory rows in `ProductListBuilder`) |
| Searching | nothing | `SkuRules.Matches` (Home); New Sale and Market Detail lowercase the SKU like the name |
| Messages | `SKU X is already taken.` | adds `Next available: <suggestion>`; `SkuRules.ForMessage` writes " (SKU X)" or nothing |

## How the suggestion works (`SkuRules.SuggestNext`)
1. All SKUs, the **newest product first**: products made on the phone first (`-3` before `-1`), then synced ones by id, highest first.
2. The first SKU with a number in it is the "pattern", so the newest product's style wins.
3. The pattern is split around its last run of digits: `sku00001` → `sku` + `00001` + ``.
4. Every SKU with the same text before and after (exact), and only digits between, is looked at. The biggest number wins, and it is
   compared as a **number** (`BigInteger`, so 50 digits are fine).
5. Biggest + 1, padded to the same number of digits: `0009` → `0010`, `99` → `100`.
6. If that text is taken, count up (at most 1,000 tries). No SKUs, or none with a number → `"1"`.

## Why old sales keep their SKU
`SaleItem.product_sku_snapshot` and `StockSnapshot.product_sku_snapshot` became text too, but are never rewritten: a sale shows the SKU
the product had when it was sold. Stats group sale lines by product **id**. For a deleted product (id gone) they group by
`SKU + name` (`MarketStatsBuilder.ProductKey`), so two deleted products without a SKU don't merge into one row.
Trade-off (review): a product renamed between its sales and then deleted shows as two rows in old stats. Rare, accepted.

## The phone cache
`CacheSchema.CurrentVersion` went from 1 to 2. Each phone rebuilds its cache from the server once on the first start of this version.
Why: the old cache columns were whole numbers, and SQLite would quietly turn `"0009"` into `9`. As always before the first release,
unsent changes are dropped by that rebuild (AD-5). **Let the real phone finish syncing before installing.**

## B-23, fixed on the way (SyncEngine)
Before, two things stopped the sync queue for good, while the screen said "Couldn't reach the server":
- **Unreadable answer.** The server said yes, but the app couldn't read its answer (for example an old app meeting a text SKU). The row
  now waits a little longer each time (like a server error), the other rows carry on, and after 5 tries it goes to Sync Issues
  (`OutboxEntry.UnreadableReplyCount`). Retry there resets the count.
- **Unreadable saved change.** A change saved in an old shape can't be read back. It now goes straight to Sync Issues ("Discard it
  here"), and the rest of the queue carries on.

## Server migration 0043 (production: take a backup first)
Order: drop the `sku >= 0` check, drop `unique_together (user, sku)`, change the 3 columns to text (`12` → `"12"`), add
`product_sku_unique_when_set`. **No going back** once text SKUs exist, so the way back is restoring the backup.

## Review fixes (same day)
- Every place that reads a queued change uses `OutboxService.ReadPayloadOrNull`, so an unreadable row can't crash the dependency
  checks or id swaps (those also stalled the queue).
- `SkuRules.Compare`: if one text runs out first it comes first ("09" before "9a"), which keeps the order consistent for sorting.
- A suggestion longer than 50 characters is not offered. Home's SKU sort puts equal SKUs in name order.

## Not touched
The old Django web pages (`forms.py`, `views.py`) still assume number SKUs. They are being discontinued (working rules §6b).
