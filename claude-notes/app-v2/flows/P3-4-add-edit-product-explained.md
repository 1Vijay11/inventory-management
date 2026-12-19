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

## Step 2 · the shared form pieces (2026-12-16) ✅

Still nothing changes on the real pages except one thing: their More fields boxes are now the Phase 2 boxes (the old pages
already used `FieldEditor`). Everything else is on `/design` ("Product form"), with made-up data; Steps 3 + 5 put it into
Add / Edit Product.

**Who does what.** The page owns the data and the saving; the pieces only draw and check what's typed:

```
 page (Add / Edit, Steps 3 + 5)
   ├─ ProductFormLayout.Sections(...)   which sections / boxes, in what order          (Step 1)
   ├─ ProductFormValues                 what's typed, as text, changed in place by the form
   ├─ ProductFormChecks.Problems(...)   box key -> sentence, after the first Save press
   └─ <ProductForm Sections Values Problems Fields Categories SubCategories SuggestedSku OnChange OnEnter>
         ├─ TextField / Select / Switch  Name, SKU (+ "Use KEY-05"), Price ($), Quantity, Discontinued, Subcategory
         ├─ <CategoryPicker>             the tick pills (the shared Chip)
         ├─ <FieldEditor> per More field TextField / Select / calendar box / read-only, by the field's kind
         ├─ Photo slot    -> the page puts <PhotoPicker OnPhotoReady OnRemove> here
         └─ Patterns slot -> the page puts <PatternEditor OnAdd> with its <PatternRow>s here
```

- **`ProductFormValues`** (plain class): name, SKU, price text, quantity text, discontinued, description, pattern notes,
  category ids, subcategory id ("" = none), and the More fields values. Price and quantity are kept as typed (text), because
  the boxes are text boxes now and "abc" has to be kept to say what's wrong with it.
- **`ProductFormChecks`** (plain class): the five checks both pages had their own copy of, in one place. Only the boxes that are
  on the form are checked. Same sentences as before; `ReadPrice` / `ReadStock` turn the text into numbers for Save (empty
  quantity = 0, as before). One difference: description / pattern notes problems now show **under their box**, not in the red
  message at the top. `FieldLimits.FormatMoney` / `FormatWholeNumber` became public so "abc" in Price gets the same sentence as
  a price out of range ("Price must be from 0.00 to 9,999.99.").
- **`ProductForm`**: draws the sections. Every change calls `OnChange`, so the page draws again and the problems follow your
  typing. Widths are CSS only: each box is "pair" (Price, Quantity: half everywhere), "half" (half on Windows, whole on
  phones) or "full". Labels in the card become small coral capitals (`::deep` on the pieces' own labels, so they look normal
  everywhere else).
- **`CategoryPicker`**: one `Chip` per category; ticking makes a new list and hands it back.
- **`FieldEditor`**: no browser control left: Yes / No and pick lists are `Select` ("Not set" first, so empty stays different
  from "no"); a date is the new `TextFieldType.Date` (Q-S1: the system's own calendar, always "2026-12-31").
- **`PhotoPicker`**: the box is the button. The real file input lies invisibly over the whole box, so a click, a tap or
  Tab + Enter opens the picker with no JavaScript. It reads, shrinks and checks the photo (the code both pages had, word for
  word) and hands the ready photo to the page; Add keeps it until Save, Edit sends it at once. Mouse: "Change photo" + X on
  hover / keyboard focus. Finger (`hover: none`): camera badge, X always there.
- **`PatternEditor`**: File / Link / Notes (`Segmented`, which can now show an icon per option), the same checks and sentences
  as before, then `OnAdd(pattern)`. `OnAdd` is a plain `Func` that answers null (it worked, the boxes empty) or a sentence
  (shown, the boxes keep what you typed), because Edit's upload can fail and an EventCallback can't answer.
- **`PatternRow`**: one pattern. The name opens it when it can (saved file, web link), says "(uploads when you're back
  online)" for a waiting file, and is plain text for a non-web link, as on Edit Product today.

**Checks:** `productformcheck` 64/64 (22 new rows, failed first: no classes); `t_productform_live.mjs design` 58/58 (order,
switched-off boxes, widths at 390 / 1280, pills, Use SKU, Enter, errors follow typing, patterns, photo pick / hover / remove,
Edit's read-only boxes, dark date box); uicheck design 390 + 1280, light + dark + reduce motion; `t_settings_live design` 42/42
and `device` 26/26 (Segmented changed); cssrules (now also checks `Components/Products`); iconcheck (6 new Lucide icons:
image, camera, file, external-link, file-text, upload); old `/add-product` loads, no errors; Windows + Android 0 errors.

## Step 3 · Add Product's Product tab on the shared pieces (2026-12-16) ✅

`AddProduct.razor` now only does its own jobs; the form itself is `ProductForm` from Step 2. The Categories / Subcategories
tabs are still the old ones (Step 4). Edit Product is untouched (Step 5).

```
 AddProduct.razor
   OnInitializedAsync   loads categories, subcategories, suggested SKU, product list (taken SKUs), fields,
                        account settings (categories / subcategories on) -> ProductFormLayout.Sections(...)
   _values              ONE ProductFormValues: everything typed / picked (replaces ~20 loose fields)
   Problems             null until the first Save press, then ProductFormChecks.Problems(...) on every redraw
   <Tabs>               Product | Categories | Subcategories (only the ones switched on; one left = no strip)
   <ProductForm ...>
       <PhotoPicker>    hands back the shrunk + checked photo -> _photo (kept until Save)
       <PatternEditor>  hands back a checked pattern -> _queuedPatterns; <PatternRow> ✕ takes one out
   <Button add-save>    SaveAsync (Enter in a box too)
 SaveAsync
   1. checks (problems show under their boxes) -> 2. request + FillRequest -> 3. CreateProductAsync (cache + outbox)
   -> 4. photo, then patterns, against the new id (phone-only id is fine: they wait) -> 5. Home with "Added ..." (toast)
   A problem in 2 or 3 = a toast, you stay with what you typed.
```

**The 13 Add items from "What the pages do today", ticked:**
1 ✓ same loads (+ account settings) · 2 ✓ same id-swap listeners, now on `_values.CategoryIds` / `SubCategoryId` ·
3 ✓ name limits (`ProductFormChecks`) · 4 ✓ SKU optional, "Use KEY-05", "already taken. Next available" · 5 ✓ price /
quantity (empty = 0) · 6 ✓ Discontinued switch, category pills, Subcategory `Select` · 7 ✓ description / pattern notes limits
(now under their own box) · 8 ✓ More fields, the server's sentences · 9 ✓ errors only after Save, follow typing; Enter saves ·
10 ✓ photo: box = button, shrink + checks (`PhotoPicker`) · 11 ✓ File / Link / Notes, queued, ✕ removes · 12 ✓ create, then
photo + patterns · 13 ✓ "Added "Bunny" (SKU BUN-01)." on Home, or the warning; a failure stays (now a toast).
14 (Categories / Subcategories tabs) is Step 4. 15 (CSV tab) is gone (Q-P1).

**Look:** one 720 px column on Windows (title, strip, card and Save line up); phones full width. The title uses the theme's
text colour. Save: under the card on the left (Windows); on phones a bar stuck to the bottom of the screen (`position:
sticky`), so a long form never hides it.

**Checks:** `t_productform_live add` 35/35 (every kind saved and read back from the server, photo + 2 patterns, a 3rd
removed, taken SKU, Use, Enter, errors, Home toast, phone Save at the bottom, no sideways scroll), `tabs` 8/8, `add-offline`
2/2 with the server stopped + `add-back` 5/5 once it was back, `design` 58/58; uicheck light + dark at 390 / 1280.

## Step 4 · the Categories / Subcategories tabs (2026-12-16) ✅

The two tabs are the same shape, so **one component draws both**: `Components/Products/NameListEditor.razor`
(`IsSubcategory` picks the words). The rules it needs (rows, counts, the delete sheet's words) are plain C# in
`Services/Products/NameListRows.cs`, so the console check can test them. The page keeps the checks and service calls it
always had.

```
 AddProduct.razor
   _categoryRows / _subCategoryRows   from RebuildNameRowsAsync():
        GetCachedProductsAsync()  (the phone's cache: works offline)
        NameListRows.ForCategories / ForSubcategories  -> rows A to Z (capitals ignored), each with its product count
        StateHasChanged()  (B-59: see below)
      called: after loading, when a tab is opened, after every add / rename / delete, on CategoriesRefreshed /
      SubCategoriesRefreshed (the id swap)
   <NameListEditor IsSubcategory Rows OnAdd OnRename OnDelete>
        "New category" box + Add (Enter too)  -> OnAdd(text)        page: name limits -> CreateCategoryAsync -> toast
                                                                    "Added "Plushies"." -> null (the box empties)
        each row: name box, "12 products" under it, ✓ only when the name changed (Enter too)
                                              -> OnRename(id, text) page: limits -> EditCategoryAsync -> null, or the
                                                                    sentence (shown under THAT row)
        trash -> the sheet (Modal): title "Delete Plushies?", NameListRows.DeleteWarning(...), Cancel / Delete
                                              -> OnDelete(id)       page: DeleteCategoryAsync -> toast "Deleted ...";
                                                                    a failure is a toast, the row stays
```

**Why a sentence comes back instead of the editor showing it itself:** only the page knows the name limits and talks to
the services; only the editor knows which box the problem belongs under. `null` = it worked, text = put this under the box.

**The delete sheet's four cases** (`DeleteWarning`), because the server treats them differently:
- nothing uses it: "No products use it."
- a category: "12 products use it. They keep everything else." (they only lose that one tick)
- a subcategory the server has: "This also deletes its 4 products. This can't be undone." The **button** says it too:
  "Delete Keychains and 4 products" (Q-S6). (`Product.subCategory` is `on_delete=CASCADE` on the server.)
- a phone-only subcategory (negative id): "Its 4 products stay, they just lose the subcategory." (the server never had it)

**Id swap (item 2):** a category added offline has id -2. When the sync engine gives it its real id, the page gets
`CategoriesRefreshed`, keeps the same pills ticked by name (as before), rebuilds the rows, and the editor moves anything
typed in that row to the new id (matched by the old name: `MoveTypingToNewIds`).

**Deleting something ticked on the Product tab:** it's taken out of `_values` too (a deleted category can't be sent with
the new product). New in Step 4.

**B-59 (found by the live check):** the editor calls the page's methods as plain `Func`s, and Blazor only redraws the
component whose button was pressed. So the page changed its rows but never passed them down, until some background refresh
redrew it by luck. `RebuildNameRowsAsync` now ends with `StateHasChanged()`.

**Look (FIX-7):** the same tinted card as the product form; 1 row per line on phones, 2 on Windows (768 px and wider). Each
row's label ("Rename Plushies") is for screen readers only: the box already shows the name.

**Item 14 ✓:** add (name limits, the button waits while it saves), name box + ✓ + delete per row, Enter saves, the problem
under that row. Delete now asks first (Q-P4). The old green / red lines are toasts.

**Checks:** productformcheck 80/80 (16 new `NameListRows` rows, failed first). `t_productform_live names` 32/32 (failed first
on the old page; then 30/32 = B-59), `names-offline` 3/3 (server stopped) + `names-back` 4/4 (reached the server, still
ticked after the id swap), `tabs` 8/8, `design` 58/58, `add` 35/35. uicheck `add-product --click` Categories tab at 390 /
1280, light + dark. cssrules, iconcheck, Windows + Android 0 errors. `AddProduct.razor` 768 → 565 lines.

## Step 5 · Edit Product on the shared pieces (2026-12-16) ✅

`/edit-product/{id}` is now drawn by the same `ProductForm` as Add (Step 3). The page keeps only its own jobs: load, keep
what's typed, save, delete, and send the photo / patterns. `EditProduct.razor` 1,004 → 607 lines (more than the plan's ~450: most of what's left
is comments and the photo / pattern methods). New `EditProduct.razor.css`. `ProductFormFields.MoreFields` is gone (nothing
used it any more; `ProductFormLayout` does that job, checked by productformcheck).

```
 EditProduct.razor
   OnInitializedAsync   cache reads, all at once: product, categories, subcategories, suggested SKU, product list, fields,
                        account settings  ->  ProductFormLayout.Sections(IsEdit = true)
                        product null = "Couldn't load that product." (+ Back to Inventory)
   FillValues(product)  every value into _values (ProductFormValues), ALSO of switched-off fields
                        _stockWhenLoaded (F3a-2), _loadedCustomValues (D6)
   <ProductForm Sections Values Problems ...>
      Photo:    <PhotoPicker OnPhotoReady = UploadPhotoAsync (sent at once)  OnRemove = AskRemovePhoto (sheet)>
      Patterns: <PatternEditor OnAdd = AddPatternAsync (sent at once)>
                   one <PatternRow> per saved pattern: OnOpen = OpenPatternAsync (K3 download), OnRemove = AskRemovePattern
   Save changes  -> SaveAsync: ProductFormChecks -> request (stock only if you changed it, custom values only if changed,
                    hidden built-ins sent back unchanged) -> UpdateProductAsync (outbox) -> Home toast
   Delete product -> sheet "Delete Bunny?" / "This can't be undone." -> DeleteProductAsync -> Home toast "Deleted "Bunny"."
   OnProductsRefreshed  a queued photo / pattern finished in the background: only the photo + pattern rows refresh
```

**Why the photo and patterns are sent at once, not on Save:** the product already exists, so there's nothing to wait for
(same as before 3.4). Add keeps them until Save because the product doesn't exist yet. That's why `PhotoPicker` and
`PatternEditor` only hand the ready item to the page: each page decides when to send.

**One sheet for two removes:** the photo's ✕ and a pattern's ✕ open the same `Modal`. `_removePattern` says which one
(`null` = the photo). Remove closes the sheet at once; the photo / row shows it's busy until the service answers. A failure:
the photo's sentence under the photo, a pattern's as a toast.

**Save and Delete:** Windows = one line under the card, Save left, Delete right (like before). Phones = only Save sticks to
the bottom of the screen (like Add); Delete waits at the end of the page. First try had both in the sticky bar: on a phone
each label broke onto two lines, and Delete sat right next to the thumb. (`.editp-actions` is `display: contents` on phones,
because a sticky box only sticks inside its own parent.)

**Items 16–24 ✓:** 16 loads from the cache, unknown id says so · 17 switched-off values kept (checked: Colour switched off,
still "Red" after Save) · 18 stock only sent when changed (checked: a "sale elsewhere" set the server to 9, Save kept 9) and
own values only when changed · 19 background photo / pattern refresh, boxes left alone · 20 photo sent at once, remove asks
(now a sheet) · 21 open a file with the token, remove asks (sheet), add sends at once · 22 same checks, own SKU not "taken",
Enter saves · 23 Save → Home toast, a failure is a toast and you stay · 24 Delete asks in a sheet → Home toast.
New: a Home toast after Delete; the browser's confirm boxes and the red / green lines are gone.

**Checks:** `t_productform_live edit` 52/52 (failed first on the old page). `edit-offline` 3/3 (server stopped: new price +
photo) + `edit-back` 3/3 (both reached the server). `design` 58/58, `add` 35/35, `tabs` 8/8, `names` 32/32 still pass.
productformcheck 80/80, data-2 formcheck 23/23 (its 2 `MoreFields` rows moved to productformcheck), uicheck
`edit-product/1096` 390 + 1280 light + dark, cssrules, iconcheck; Windows + Android 0 errors.
**B-61** written down (rate-limited changes also freeze background refreshes, like B-60).

## Step 6 (2026-12-16): DATA-5, "Change the other prices too?"

**What you see:** on Edit Product you change the price and press Save. If the product sits in a subcategory with other
products whose price is different, a sheet asks "Change the other prices too?", with "Keychains has 3 other products. Set
them all to $6.00?" and one row per product (name, old price crossed out, new price). Buttons: "Only this one" and the coral
"Change all 4" ("Change both" with 1 other). ✕ / Escape / tapping outside = Cancel: nothing saved, your typing stays.

**The flow (EditProduct.razor):**
```
Save pressed -> SaveAsync
   1. ProductFormChecks.Problems (as before): a problem -> shows under its box, stop
   2. read price + stock into _newPrice / _newStock
   3. GetCachedProductsAsync()                       the phone's saved products (works offline)
      SubcategoryPrices.OthersInSubcategory          same subcategory, not this product
      SubcategoryPrices.NeedChanging                 only those whose price is different
      SubcategoryPrices.ShouldAsk(price when loaded, new price, sub when loaded, new sub, how many need changing)
        yes -> _priceOthers = that list, open PriceForAllSheet, stop (the buttons carry on)
        no  -> SaveAndLeaveAsync(empty list)         = today's Save
"Only this one" -> SaveAndLeaveAsync(empty list)
"Change all"    -> SaveAndLeaveAsync(_priceOthers)

SaveAndLeaveAsync(others)
   SaveThisProductAsync      this product, exactly as before (stock only if changed, own values only if changed)
                             fails -> Problem toast, you stay, the others are NOT touched
   SaveOtherPricesAsync      foreach other: SubcategoryPrices.PriceOnlyRequest -> UpdateProductAsync (outbox)
                             counts the failures; one failure doesn't stop the rest
   Home toast                no others: "Saved changes to "Bunny"."   all worked: "Saved 4 products at $6.00."
                             some failed (problem toast): "Saved Mini keychain. 2 of 3 other prices couldn't be changed."
```

**Why the page remembers the price and subcategory from when it loaded** (`_priceWhenLoaded`, `_subCategoryWhenLoaded`,
next to `_stockWhenLoaded`): "did the price change?" means "did YOU change it on this page", like the stock rule.

**Why it reads the cache at Save time:** the list is then the newest the phone has (a product added a minute ago counts),
and it works offline because nothing asks the server.

**Why each other product is a normal update:** the outbox, offline, retries and the phone-only id swap already work for
updates, so "Change all" is the same as editing each product's price by hand. Only the price is new; the stock and your own
fields are left out (`PriceOnlyRequest`), so a sale on another phone isn't undone (checked: Star's stock 20 kept).

**PriceForAllSheet.razor** only draws: it gets the subcategory name, the new price and the list, and calls back
`OnOnlyThis` / `OnChangeAll`. The words come from `SubcategoryPrices` (`SheetText`, `ChangeAllLabel`, `MoneyText`,
`DoneMessage`), so the console check tests them. Money uses the device's format, like Home's table.

**Known limit (from Step 1, unchanged):** each other product is sent with this phone's saved name / categories; a change
made on another device a moment ago to one of those is overwritten. Same as editing them one by one.

**Checks:** productformcheck 89/89 (9 new rows failed first: no such functions). `t_productform_live price-all` 30/30
(failed first on Step 5's page: no sheet): no sheet when the price stays or the product is alone, the list leaves out a
product already at the new price, Escape saves nothing, "Only this one" changes one, "Change all" changes all four on the
server and nothing else, P34 Loose (no subcategory) untouched, 390 px fits. `price-all-offline` 3/3 (server stopped) +
`price-all-back` 2/2 (all four reached the server). `edit` 52/52 (one run had a timing miss on "Delete on the same line",
the next run passed; B-62), `add` 35/35, `design` 58/58. uicheck `edit-product` + `--fill` price + `--click` Save, 390 /
1280 light + dark (screenshots looked at). cssrules, iconcheck; Windows + Android 0 errors.

## Step 7 · clean-up + looks (2026-12-18) ✅
**What changed:** `wwwroot/app.css` went from 5,269 to 2,589 lines. Only CSS that **nothing in the app uses** was deleted; the
market pages keep all of theirs until the market redo.
- **How "unused" was found:** a script took every class name in app.css and searched every `.razor`, `.cs`, `.js` and `.html`
  file for it. 162 names were found nowhere. Careful: some class names are **built in code** (`tag--@s`, `showing-@_recordsTab`),
  so the search doesn't see the whole name. Those must stay (see B-64: one slipped through and the check caught it).
- **Three groups, three commits** (so each can be undone alone with `git revert`):
  A. the old Add / Edit Product pages (1,560 lines), B. the old top bar / side menu / footer (722 lines),
  C. old stats / dashboard bits (399 lines).
- **A rule shared with a used class** (`.gc-4, .gc-6, .gc-8 { ... }`) only lost the unused names; the rule stays.
- **The check: `uicheck/cssdiff.mjs`.** `node cssdiff.mjs before`, change the CSS, rebuild, `node cssdiff.mjs after`.
  For every page (14 of them, Edit product and a market / sale included) at 390 and 1280, light and dark, it reads the
  **computed style** of every element: the final colour, size, margin... the browser worked out. Deleting CSS nothing uses
  must leave every one of them the same. Pixels are compared too, but only as a hint: a clock, a refreshed list or a new
  device session changes pixels without any CSS changing. To stop false alarms it moves the mouse away, clears the focus,
  waits until two pictures in a row are the same, and opens a page that differs up to 3 more times.
- **Also: the top bar and phone menu are upright now.** app.css still makes the whole app italic (the old look); every new
  page switches that off for itself, but the bar never did. `NavBar.razor.css` now says `font-style: normal` too.
  Account and Sync issues are still italic: they're old pages, redone later.
- **Found, not done:** app.css holds many sections **twice** (an old copy and a newer one; the later one wins). Mostly the
  market's. Best cleaned in the market redo, with `cssdiff`.
- **Your title change kept** (Q-S15): Add / Edit Product titles in the normal text colour.

