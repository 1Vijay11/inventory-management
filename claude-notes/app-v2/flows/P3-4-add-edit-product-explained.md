# P3-4 · Add / Edit Product, explained

*Plan: `features/P3-4-add-edit-product-plan.md`. Branch `v2/p3-4-add-edit-product`. This doc grows one section per step.*

## What the pages do today (before 3.4): every item must still work after

Written from the code on 2026-12-16 (Step 1a), so the rebuilt pages (Steps 3 + 5) can tick off every one.

### Add Product (`/add-product`)

**Loading**
1. Loads, all at once from the cache: categories, subcategories, the suggested next SKU, the product list (only to know which
   SKUs are taken), and the product fields.
2. Listens for category / subcategory refreshes. When the sync engine swaps a phone-only id for the real one, the same ones
   stay ticked / chosen (matched by name, ignoring capitals). A chosen subcategory that disappeared becomes "No subcategory".
   Stops listening when the page closes.

**The product form**
3. Name: required, the length limits from `FieldLimits`.
4. SKU (only when SKU is on): optional; "Use KEY-05" fills in the suggestion when the box is empty; "SKU KEY-05 is already
   taken. Next available: ..." when another product has exactly that text.
5. Price: required, money limits. Quantity: required (empty counts as 0 on Save), whole number limits.
6. Discontinued switch. Categories: tick any number. Subcategory: one, or "No subcategory".
7. Description and pattern notes: length limits; their problem shows in the message at the top (they have no line of their own).
8. More fields (DATA-2): one box per switched-on field, problems in the server's own sentences.
9. Errors show only after the first Save press, then update as you type. **Enter** in name / SKU / price / quantity saves.

**Photo and patterns (each only when its field is on)**
10. Photo: click the box to pick one. Over 15 MB = refused. Shrunk on the device first (at most 1600 px JPEG, upright), then
    the same photo checks as the server and the storage limit, before it's kept. Preview in the box.
11. Patterns: File / Link / Notes. File + name, or link name + URL (http(s), length limits), queued in a list (✕ removes one).
    Notes = the pattern notes text box. A refused file shows its message here, never as a Sync Issue.

**Save**
12. Creates the product (works offline: outbox + phone-only id). Then sends the photo and the queued patterns against its id
    (they wait for the product if it's still phone-only).
13. Back to Home with "Added "Bunny" (SKU BUN-01)." (no SKU part when SKUs are off), or a warning listing what didn't save
    ("Open the product to try again."). A failure keeps you on the page with the message.

**Categories / Subcategories tabs**
14. Add one (name limits; the button waits while it saves). Each existing one: a name box, Save (✓) and Delete (✕); Enter in the
    box saves. Its problem shows under that row. Delete happens at once today (no question).
15. The CSV Import tab is an empty shell (never wired).

### Edit Product (`/edit-product/{id}`)

16. Loads the product, categories, subcategories, suggested SKU, product list and fields from the cache. Unknown product =
    "Couldn't load that product."
17. Fills every box, **including values of switched-off fields**, so Save sends them back unchanged (nothing wiped).
18. Remembers the stock it loaded: Save sends the stock **only if you changed it** (F3a-2), so sales on another phone aren't undone.
    Own field values: only the ones you changed are sent (D6).
19. The photo loads after the page shows (image cache). When a queued photo / pattern finishes uploading in the background, the
    photo and pattern list refresh by themselves; the boxes you're typing in are left alone.
20. **Photo: picking one uploads it straight away** (same shrink + checks as Add), not on Save. Remove asks first, then removes
    at once.
21. Saved pattern files / links: open one (download with the sign-in token, then open), remove one (asks first, at once).
    Adding a file / link sends it at once.
22. Same checks as Add (SKU taken leaves out the product's own SKU), Enter saves.
23. Save: back to Home with "Saved changes to "Bunny" (SKU BUN-01)."; a failure stays with the message.
24. Delete product: asks first (the browser's box), then deletes and goes back to Home.

*Note:* on Edit, picking and removing a photo happen at once (item 20), and 3.4 keeps that (the mockup's toast now says just
"Photo removed.").

## Step 1 · the form's layout + the DATA-5 rules (2026-12-16) ✅

Nothing visible changed. Three small plain-C# classes in `Services/Products/` (no MAUI, so a console check can test them):

- **`ProductFormChoices`**: what the page hands in: Add or Edit, categories on, subcategories on, and the account's fields
  (already in Settings order).
- **`ProductFormSection`**: one section: its key (`details`, `more`, `photo`, `patterns`), its heading, and its boxes in order.
- **`ProductFormLayout.Sections(choices)`**: builds the four sections, drops the empty ones, and puts them in order:
  - Add: Product details → More fields → Photo & description → Pattern files (optional)
  - Edit: Photo & description → Add pattern → Product details → More fields

  Inside: details = name, sku (when on), price, stock, discontinued, categories (when on), subcategory (when on). More fields =
  every switched-on field that doesn't have its own place (not SKU / description / photo / patterns), Created at only on Edit.
  "Is a built-in on?" uses **the same rule as `FieldService.IsOn`**: its switch, or (fields never downloaded on this device)
  SKU / description / photo / patterns, so the form agrees with the rest of the app.

**`SubcategoryPrices`** (DATA-5), all from the cache so it works offline:
- `OthersInSubcategory(id, subId, cached)`: the other products in that subcategory (phone-only ids count).
- `ShouldAsk(oldPrice, newPrice, oldSub, newSub, othersCount)`: only when the price changed, the product stays in the same
  subcategory, and it isn't alone there.
- `NeedChanging(others, newPrice)`: leaves out the ones already at that price (the sheet lists the rest).
- `PriceOnlyRequest(product, newPrice)`: the normal update, copied from the cache with only the price new; stock, own values
  and created-at left out (null), the same rules as Edit's own Save. "Change all" sends one of these per product through
  `UpdateProductAsync`, so the outbox and offline work as for any edit.
  *Known limit:* the cached name / description / categories are sent back, so a change made on another device a moment ago
  that this phone hasn't heard about yet is overwritten (the same as editing them one by one).

**Check:** `minitests/p3-4/productformcheck` (links the app's files, no copies). It failed first (the classes didn't exist),
now **42/42**. Windows + Android build 0 errors (built into scratch folders: the Debug app and Visual Studio hold the normal ones).
