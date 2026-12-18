# P3-4 · Add / Edit Product: plan (written 2026-12-16; "continue" = OK with all picks)

*Master plan row 3.4: Add / Edit Product in the Phase 2 look, dynamic fields (DATA-2 UI), FIX-6, FIX-7, FIX-11, DATA-5.
Branch `v2/p3-4-add-edit-product` (made only after your OK). How it turns out goes in `flows/P3-4-add-edit-product-explained.md`.
No code until you OK this. Every pick below can still change.*

## 1. What the two pages do today (every item must still work after)

**Add Product (`/add-product`, 1,256 lines)**
1. Loads categories, subcategories, products (for the SKU check), fields and the suggested SKU from the cache.
2. Follows id swaps: when a phone-only category / subcategory gets its real id, the ticked ones stay ticked (matched by name).
3. Tabs: Add Product, CSV Import (an empty shell, never wired), Categories, Subcategories.
4. Product form: name, SKU (optional, "Use HAT-3" button, "already taken" check), price, quantity, discontinued, categories
   (tick boxes), subcategory (a plain browser `<select>`), then **More fields** (DATA-2 plain version, `FieldEditor`).
5. Photo, description and patterns follow their switch in Settings (D11). Photo: pick + preview. Patterns: File / Link / Notes,
   queued in a list, sent after the product is saved.
6. Errors show under each box only after the first Save press; Enter in a box saves.
7. Categories / Subcategories tabs: add a new one; each existing one is a name box + save (✓) + delete (✕), Enter saves, its
   error shows under it.
8. Works offline (outbox, negative ids), like products already do.

**Edit Product (`/edit-product/{id}`, 1,004 lines)**: the same form filled in, plus: the saved photo (image cache), saved
pattern files (open with the token, delete one), Created at in More fields, every value kept even for switched-off fields
(nothing is wiped), Delete Product (asks first with the browser's confirm box), Save → back to Home with "Product saved".

*Step 1 writes this list out in full from the code before anything moves (like Home's §1), so nothing gets lost.*

## 2. What you asked for (wishlist, answers, design rules)

| Id | What you wrote | Where it lands |
|---|---|---|
| DATA-2 (UI) | Add Product only shows the fields that are on; your own fields too | §3 B, Steps 1–3, 5 |
| DATA-2 D11 | "Full ordering of every field comes with the 3.4 redesign" | §3 B (Settings order) |
| DATA-3 | Categories / subcategories can be turned off | Their tabs and boxes hide when off (§3 A) |
| FIX-6 | Tab strip not centred, doesn't stretch to the box below | §3 A, the `Tabs` component full width |
| FIX-7 | Category / subcategory edit lists on phones: 3 per row is squashed, 1 (maybe 2) | §3 C: 1 per row on phones, 2 on Windows |
| FIX-11 | Style every dropdown / multi-select (category on Add Product…) | Categories = `MultiSelect`, subcategory and pick lists = `Select` |
| DATA-5 | Editing a subcategory's price offers to change all its products' prices ("yes" changes every child) | §3 E, Step 6 |
| Design | One coral button per screen, label above every box, 44 px targets, sheets not browser pop-ups, toasts not alert boxes, no spinners, phone first | All steps |

## 3. The new pages

```
 Phone (390 px)                         Windows (1280 px)
 ┌────────────────────────────┐         ┌────────────────────────────────────────────────┐
 │ Add product                │         │ Add product                                     │
 │ [Product|Categories|Subcat]│ ← full  │ [ Product  |  Categories  |  Subcategories    ] │
 │ ┌────────────────────────┐ │  width  │ ┌─────────────────────────────────────────────┐ │
 │ │ Name                   │ │         │ │ Name                        Price     Stock │ │
 │ │ Price        Stock     │ │         │ │ Categories ▾                Subcategory ▾   │ │
 │ │ Categories ▾           │ │         │ │ ○ Discontinued                              │ │
 │ │ Subcategory ▾          │ │         │ │ ── your fields, in Settings order ──        │ │
 │ │ ○ Discontinued         │ │         │ │ SKU · Photo · Description · Cost · ...      │ │
 │ │ ── your fields ──      │ │         │ └─────────────────────────────────────────────┘ │
 │ │ SKU / Photo / Cost ... │ │         │                                 [ Add product ] │
 │ └────────────────────────┘ │         └────────────────────────────────────────────────┘
 │ [      Add product      ]  │ ← sticks to the bottom on phones
 └────────────────────────────┘
```

### A. Tabs (FIX-6, DATA-3)
- The Phase 2 `Tabs`, as wide as the card under it, labels centred. **CSV Import tab goes** (it was never wired; Excel import is
  IO-2, its own phase later). (Q-P1)
- Categories tab only when categories are on; Subcategories tab only when subcategories are on. Both off = no tab strip.

### B. The product form (DATA-2, FIX-11)
- **Always first, always on:** Name, Price, Stock (the product can't exist without them). Then Categories (`MultiSelect`, when
  on), Subcategory (`Select`, when on), Discontinued (`Switch` row).
- **Then every switched-on field in its Settings order**: SKU, Photo, Description, Patterns, Low stock level, Cost, Colour,
  Size, Created at (Edit only), and your own fields. No "More fields" heading any more: one list. (Q-P2)
- Every box is a Phase 2 component (`TextField`, `Select`, `Switch`, money / number / date boxes). No browser-default control left
  (never-again rule 5). Pick lists (your own "choice" fields) use `Select`.
- Errors: same rules as today (under the box, after the first Save press, same sentences as the server).
- **The Save button** (the one coral button): at the end of the form on Windows; on phones it sticks to the bottom of the screen
  so a long form never hides it. (Q-P3)

### C. Categories / Subcategories tabs (FIX-7)
- "New category" box + Add button on top.
- Below: one row per category, **1 per row on phones, 2 on Windows**: name box, Save (✓) shown only when the name changed, Delete.
- **Delete asks first in a sheet** ("Delete Plushies? 12 products use it. They keep everything else.") instead of deleting on one
  tap. (Q-P4)

### D. Edit Product extras
- Saved photo + saved pattern files as today (open, delete one).
- **Delete product** = a danger button at the bottom; it asks in a sheet, not the browser's confirm box.
- Success / failure messages become toasts (`ToastHost`), like Home.

### E. DATA-5: the subcategory price prompt (Q-P5)
**How Claude reads it:** a subcategory has no price of its own (the server works it out as the cheapest product in it). So the
place you "edit a subcategory's price" is editing the price of a product that sits in a subcategory. When you Save a product
whose **price changed** and which **is in a subcategory with other products**, a sheet asks:

> **Change the other prices too?** Keychains has 4 other products. Set them all to $6.00?
> [ Only this one ]   [ Change all 5 ]

- "Change all" saves this product, then each other product in that subcategory with the new price, through the **normal
  product update and the outbox** (one update each, works offline, same as editing them one by one). No new endpoint (working
  rules §4: the app knows the products from its cache).
- Only the price changes on the others; nothing else.
- No prompt on Add Product, or when the price didn't change.

## Round 2 after the mockups (user, 2026-12-16): these REPLACE §3 B and §3 D where they differ

*Categories / Subcategories tabs: "perfect", unchanged (§3 A, §3 C).*

- **Look = the old page's**, made with the new tokens: a narrower tinted card (about 720 px on Windows), coral headings in
  capitals with a line after them (PRODUCT DETAILS, MORE FIELDS...), labels in capitals, **at most two boxes in a row**,
  Name and SKU side by side, Price and Quantity side by side (SKU off = Name takes the row). Upright text, no italics
  (design rule), the four allowed weights.
- **Add Product, top to bottom:** Product details (Name + SKU, Price + Quantity, Discontinued, Categories, Subcategory) →
  More fields (your own fields + the extra built-ins, Settings order) → Photo & description (the old hero: photo box left,
  description right) → Pattern files (the old File / Link / Notes panel). Replaces Q-P2.
- **Edit Product = nearly the old page** (it's also the "view product" page): Photo + name and Description on top → Add pattern
  (+ saved files) → Product details → More fields → Save changes (left) / Delete product (right) under the card.
- **Photo: no "Add / Change photo" button.** The photo box itself is the button (click = file picker, like before). Windows:
  "Change photo" and a ✕ (remove) show when the mouse is over it (or it has keyboard focus). Phones have no hover: a small
  camera badge on the photo, and the ✕ always shows.
- **Categories = the old tick pills** (round tick, whole pill is the target), not a dropdown. Subcategory and your own pick
  lists use the styled `Select` (FIX-11).
- **Switched off = gone:** categories off → no Categories tab and no Categories box; subcategories off → no Subcategories tab
  and no Subcategory box; both off → no tab strip.
- Mockup: `design/product-form-mockups.html` round 2; `check-product-mockups.mjs` 35/35 (order of sections, two per row,
  hover photo, switched-off fields, plus round 1's checks).

## 4. New code and why it's split this way

Both pages repeat the same ~600 lines of form today. Like Home's `Services/Home/`, the rules move into plain C# (testable by a
console check), and the form boxes become small shared components that **both** pages use. Each page keeps only its own job:
load, save, delete.

| New / changed | Job |
|---|---|
| `Services/Products/ProductFormLayout.cs` | Which boxes show and in what order (fields on, Settings order, categories / subcategories on, Add vs Edit). Replaces `MoreFields`. |
| `Services/Products/SubcategoryPrices.cs` | DATA-5: should we ask? which other products would change? (from the cached list) |
| `Components/Products/ProductForm.razor` | The whole form, drawn from `ProductFormLayout` (uses the pieces below). Both pages use it. |
| `Components/Products/PhotoPicker.razor`, `PatternEditor.razor`, `CategoryPicker.razor` | One job each. `FieldEditor` (already there) moves to the Phase 2 boxes. |
| `Components/Products/NameListEditor.razor` | The Categories / Subcategories tab (the two are the same shape: one component, two uses). |
| `Components/Products/PriceForAllSheet.razor` | The DATA-5 sheet. |
| `AddProduct.razor`, `EditProduct.razor` | Rebuilt, much shorter. |

Plain `foreach` / `if`, one job per method, comments say why.

## 5. Steps (one commit each, each with a check that fails first where there's logic)

**Step 0 · Mockups** (the layout changes a lot: design before testing). `app-v2/design/product-form-mockups.html`: Add form,
Categories tab, Edit form, DATA-5 sheet, phone + Windows, light + dark. You pick / change, then I build.
*✅ Built 2026-12-16; `check-product-mockups.mjs` 17/17. Waiting for your look.*

**Step 1 · Today's behaviour written down + `ProductFormLayout` + `SubcategoryPrices`.** New C# check
`minitests/p3-4/productformcheck` (fails first): order follows Settings, off fields hidden, categories / subcategories off,
Created at only on Edit, switched-off values kept on Edit; DATA-5 asks only when price changed + others exist, lists the right
products (also ones still with a negative id).

**Step 2 · Shared pieces** (`ProductForm`, `PhotoPicker`, `PatternEditor`, `CategoryPicker`, `FieldEditor` restyled). Test:
on `/design` + uicheck 390 / 1280.

**Step 3 · Add Product, Product tab rebuilt.** Test: new `t_product_live.mjs` part "add": every field kind, errors, SKU taken /
"Use", photo, patterns queued, own fields saved, offline add reaches the server later.

**Step 4 · Categories / Subcategories tabs** (FIX-6, FIX-7, delete sheet). Test: part "names": add, rename (Enter), delete asks,
id swap keeps ticks; uicheck at 390 (1 per row) + 1280 (2 per row).

**Step 5 · Edit Product rebuilt** (+ delete sheet, toasts). Test: part "edit": values load, hidden fields kept, pattern open /
delete, delete product, Save → Home toast.

**Step 6 · DATA-5 sheet.** Test: `productformcheck` rows + part "price-all": only this one / change all, offline then online.

**Step 7 · Clean-up + looks:** old rules out of `app.css` (`dashboard-title`, `filter-bar__toggle*`, `existing-item__*`,
`form-card*`, `category-checkbox*`, `pattern-*`... only when nothing uses them; Market Detail still uses some), uicheck light /
dark / reduce motion at 390 + 1280.

**Step 8 · Your app test** (phone + Windows), then one reviewer on the branch diff, fixes, merge.

**Privacy Policy:** no new data is collected (DATA-5 only changes prices you already store). No update.

## 6. Questions (my pick first)

- **Q-P1 CSV tab:** remove it now (pick; import comes with IO-2) / keep the empty shell.
- **Q-P2 Form order:** Name, Price, Stock, Categories, Subcategory, Discontinued fixed at the top, then the rest in Settings order
  (pick) / Photo stays a big picture at the top like today, the rest in order.
- **Q-P3 Save on phones:** sticks to the bottom of the screen (pick) / at the end of the form.
- **Q-P4 Delete a category:** asks first in a sheet with the product count (pick) / deletes at once like today.
- **Q-P5 DATA-5:** the prompt on saving a product's new price, as in §3 E (pick) / instead add a Price box to each row of the
  Subcategories tab that sets every product in it.
- **Q-P6 Add vs Edit:** two pages sharing one `ProductForm` (pick) / one page for both.
- **Q-P7 Leftovers from 3.3:** the 9 Minor items stay written down for later (pick) / fold them into this branch.

## Step 1 in detail (written 2026-12-16 after the mockups were OK'd, before any code)

Nothing visible changes in Step 1. Plain C# in `Services/Products/` (no MAUI, no UI types), so a console check can link the
app's own files, like `homecheck`.

*✅ Built 2026-12-16: productformcheck 42/42 (failed first), Windows + Android 0 errors. Flow doc "Step 1".*

**1a · Today's behaviour, written down first.** §1's list is expanded from the code of both pages into the flow doc
`flows/P3-4-add-edit-product-explained.md` ("What the pages do today"), item by item, so Steps 3 + 5 can tick every one off.

**1b · `ProductFormLayout.cs` (static): which sections and boxes show, in what order.** Replaces `ProductFormFields.MoreFields`
(the rest of `ProductFormFields`, the value checks and `FillRequest`, stays as it is).

```
class ProductFormChoices          what the page hands in
    bool IsEdit
    bool CategoriesOn, SubcategoriesOn      (AccountSettingsModel)
    List<FieldDefinitionModel> Fields       (FieldService, already in Settings order)

class ProductFormSection          one section of the form
    string Key        "details", "more", "photo", "patterns"
    string Title      "Product details", "More fields", "Photo & description", "Pattern files (optional)" / "Add pattern"
    List<string> Boxes   what to draw, in order: "name", "sku", "price", "stock", "discontinued", "categories",
                         "subcategory", "photo", "description", "patterns", or a field's ValueKey ("cost", "17")

List<ProductFormSection> Sections(ProductFormChoices choices)
```

Rules (from the round 2 answers):
- **details:** name, sku (only when SKU is on), price, stock, discontinued, categories (only when on), subcategory (only when on).
- **more:** every switched-on field that isn't one of the old blocks (sku / description / photo / patterns), in Settings order.
  `created_at` only on Edit. No section at all when it would be empty.
- **photo:** photo (when on) + description (when on); no section when both are off.
- **patterns:** when Patterns is on. Title "Pattern files (optional)" on Add, "Add pattern" on Edit.
- **Order:** Add = details, more, photo, patterns. Edit = photo, patterns, details, more.
- A field the app doesn't know the kind of (a newer app made it) still gets its box (`FieldEditor` shows it read-only, as today).

**1c · `SubcategoryPrices.cs` (static): DATA-5, the question and what "Change all" sends.**

```
List<ProductDetailResponse> OthersInSubcategory(int productId, int? subCategoryId, List<ProductDetailResponse> cached)
    The other products in the same subcategory (from the cache, so it works offline). Empty when there's no subcategory.
    Products with a phone-only (negative) id count too: they're real products waiting to be sent.

bool ShouldAsk(decimal oldPrice, decimal newPrice, int? oldSubCategoryId, int? newSubCategoryId, int othersCount)
    true only when: the price changed, the product STAYS in the same subcategory (moving it to another one is not
    "editing that subcategory's price"), and there is at least one other product in it.

List<ProductDetailResponse> NeedChanging(List<ProductDetailResponse> others, decimal newPrice)
    Only the ones whose price is different (one already at $7.00 isn't sent again). The sheet lists these.

CreateProductRequest PriceOnlyRequest(ProductDetailResponse other, decimal newPrice)
    The normal update request filled from the cached product with ONLY the price changed: stock left out (null, the
    F3a-2 rule), custom values left out (null = unchanged, D6), created_at left out. Goes through UpdateProductAsync,
    so the outbox, offline and the id swap all work as for any edit.
```
*Known limit (written down, not fixed):* the update sends the cached name / description / categories of each other product.
If another device changed one of those a moment ago and this phone hasn't heard yet, that change is overwritten. It's the same
as editing those products one by one on this phone today, so no new risk; a price-only endpoint would avoid it, but working
rules §4 say no new endpoint when the app can do it.

**1d · The check: `minitests/p3-4/productformcheck`** (a console app like `homecheck`, linking the app's files; fails first:
no `ProductFormLayout`, no `SubcategoryPrices`). Rows:
- Add order is details / more / photo / patterns; Edit order is photo / patterns / details / more.
- SKU off: no "sku" box. Categories off: no "categories" box. Subcategories off: no "subcategory" box.
- More fields: in Settings order (an own field at position 3 comes before Cost at position 7), old blocks never in it,
  created_at only on Edit, switched-off fields left out, nothing left = no section.
- Photo and Description both off: no photo section; Patterns off: no patterns section; titles differ on Add / Edit.
- `OthersInSubcategory`: leaves out the product itself, other subcategories and no-subcategory products; keeps negative ids.
- `ShouldAsk`: same price = no; moved to another subcategory = no; no subcategory = no; alone in it = no; changed + others = yes.
- `NeedChanging`: one already at the new price is left out.
- `PriceOnlyRequest`: price is the new one; name / SKU / categories / subcategory / cost... copied; StockQuantity, CustomValues,
  CreatedAt are null.

Then `MoreFields` callers (both pages) are switched to `ProductFormLayout` in Steps 3 + 5, not now (the old pages keep working
untouched until they're rebuilt).

## Step 2 in detail (written 2026-12-16, before any code)

*✅ Built 2026-12-16 (your "continue with both picks"): productformcheck 64/64, t_productform_live design 58/58, Windows +
Android 0 errors. Flow doc "Step 2".*

**Goal:** the form's pieces exist, look like the round 4 mockup and work on `/design`. The two real pages are **not touched**
(they change in Steps 3 + 5), so nothing you use today moves yet.

**2a · Two small plain C# classes (logic, so the check fails first).** Today both pages hold their own copy of the typed values
and of five checks (`ComputeNameError`, `...Sku...`, `...Price...`, `...Stock...`, `...TextBoxes...`). The shared form needs them
in one place, so they move into `Services/Products/` (no MAUI, console-testable). *This is one more piece than §5 listed for
Step 2: without it the form can't show its errors on `/design`.*

```
class ProductFormValues          everything typed or picked in the form, kept by the page, handed to ProductForm
    string Name, Sku, PriceText, StockText, Description, PatternNotes
    bool Discontinued
    List<int> CategoryIds;  string SubCategoryId ("" = none)
    Dictionary<string, string> FieldValues      (More fields, keyed by ProductFormFields.ValueKey, as today)

static class ProductFormChecks
    Dictionary<string, string> Problems(ProductFormValues values, ProductFormChecksInput input)
        box key -> the sentence to show under it ("name", "sku", "price", "stock", "description", a field's ValueKey).
        Only boxes that are shown are checked (SKU off = no SKU check). Same sentences as today / the server.
    input = the shown fields, the SKUs already taken, the suggested SKU, the loaded custom values ({} on Add)
```
Price and Quantity become text boxes (the Phase 2 `TextField` holds text; the old `type="number"` boxes were browser controls),
so the check reads the number: price with the same rule as a money field (`FieldValueRules`, "6", "6.5", "6.00"), quantity a
whole number; empty quantity still counts as 0, like today.

**2b · The pieces, in `Components/Products/`** (each `.razor` + `.razor.css`, tokens only):

| Piece | What it draws | What it hands back |
|---|---|---|
| `ProductForm` | The card: one section per `ProductFormLayout` section, coral capital heading with a line after it, at most 2 boxes a row (Windows); phones 1 a row except Price + Quantity side by side. Name / SKU (+ "Use KEY-05" link under SKU), Price (`$` inside) / Quantity, Discontinued (`Switch` row), Categories, Subcategory (`Select`, "No subcategory" first), then More fields, Photo & description, Patterns | `Values` changed in place; `OnEnter` (Enter in a box = Save, as today). Errors come in as `Problems` (shown only when the page passes them, i.e. after the first Save) |
| `CategoryPicker` | The old tick pills, made from the existing `Chip` (round tick, whole pill is the target, 44 px) | the ticked ids |
| `FieldEditor` (restyled) | Text / whole / decimal / money (`$`) / long text = `TextField`; pick list and Yes / No = `Select` (Yes / No keeps a "Not set" option, so "not filled in" stays different from "no"); an option taken out of the list still shows "(not in the list any more)"; Created at and unknown kinds = read-only text, as today | the text, as today |
| `PhotoPicker` | The photo box IS the button (no Add / Change button). Empty: "Click to add image". Windows: "Change photo" + ✕ on hover / keyboard focus. Phones: camera badge, ✕ always shown. Reads, shrinks and checks the picked photo (the code both pages repeat today, word for word) | `OnPhotoReady(photo)` and `OnRemove`; the **page** decides: Add keeps it until Save, Edit uploads at once (as today) |
| `PatternEditor` | File / Link / Notes (`Segmented`), the name + file / URL boxes, "Choose file" (a styled button over the hidden file input), Add file / Add link, the error line; Notes = the pattern notes box | `OnAdd(PatternQueueItem)` after the same checks as today; the page queues it (Add) or sends it (Edit) |
| `PatternRow` | One saved / queued pattern: file or link icon, the name (a link to open when it can be opened, "(uploads when you're back online)", "not a web link" text, as today), ✕ remove | `OnOpen`, `OnRemove`. The page lists its rows inside `PatternEditor` |

Why the photo / pattern pieces don't save anything themselves: Add and Edit save at different times (Add after the product
exists, Edit at once). Keeping that in the page means each piece has one job and works the same on both pages.

**2c · `/design`, new section "Product form"**: the whole `ProductForm` with made-up categories and one field of every kind,
and switches above it: Add / Edit, SKU on, Categories on, Subcategories on, Show errors. Nothing is saved.

**2d · Checks**
- `productformcheck` new rows (fail first): empty name / too long; SKU taken says "Next available: KEY-05"; SKU off = no SKU
  problem; price empty / "abc" / too big / "6.5" fine; quantity empty = fine (0), "2.5" / negative refused; a More field
  with a bad value; an unchanged custom value on Edit is never a problem (today's review fix).
- `uicheck design` at 390 + 1280, light + dark (44 px targets, no sideways scroll), screenshots looked at.
- New `t_productform_live.mjs` part "design": switches hide the right boxes, a pill ticks / unticks, File / Link / Notes swap,
  Add link with a bad URL shows the error, Show errors puts the sentences under the right boxes, Tab reaches the photo box and
  its "Change photo" shows.
- `cssrules`, `iconcheck`, Windows + Android build 0 errors.

**Questions (my pick first):**
- **Q-S1 Date fields** (your own "date" kind): a `TextField` box that opens the phone's / Windows' own calendar (pick: it's the
  system's date picker, not a browser dropdown, and it always gives the date in the form the server wants) / a box where you
  type the date yourself (2026-12-31).
- **Q-S2 Checks move now** (2a, pick) / leave them in the pages and only pass errors in (the form can't show errors on `/design`).

## Step 3 in detail (written 2026-12-16, before any code; your "START" = OK with both picks)

**Goal:** `/add-product`'s Product tab is drawn by `ProductForm` and the Step 2 pieces. Every Add item of the flow doc's list
(1–13) still works. The Categories / Subcategories tabs keep their old insides until Step 4. Edit Product is not touched.

**3a · The page keeps only its own jobs**
- Load (item 1), the same as today: categories, subcategories, suggested SKU, taken SKUs, fields, plus the account settings
  (categories / subcategories on). It builds `ProductFormLayout.Sections(...)` (Add, fields in Settings order).
- Id swaps (item 2): the same two listeners, now updating `Values.CategoryIds` / `Values.SubCategoryId` (matched by name).
- One `ProductFormValues` replaces the ~20 loose fields (`_name`, `_sku`, `_price`...); `ProductFormChecks.Problems(...)`
  replaces the 5 `Compute...Error` methods and `AnyFieldError`.
- `<ProductForm>` gets `Problems` only after the first Save press (item 9). `OnEnter` = Save.
- Photo slot = `<PhotoPicker>`: `OnPhotoReady` keeps the photo until Save, `OnRemove` clears it (item 10).
- Patterns slot = `<PatternEditor OnAdd>` + one `<PatternRow>` per queued pattern; its ✕ takes it out of the queue (item 11).

**3b · Save (items 12–13), same order as today:** checks → `ReadPrice` / `ReadStock` (empty quantity = 0) →
`CreateProductRequest` + `FillRequest` → `CreateProductAsync` → photo → queued patterns → Home with the same "Added ..."
message (or the warning). **Q-S4 (pick):** a failure is a toast (Problem tone), you stay on the page with what you typed; the
old red / green alert boxes go. The Save button is the one coral `Button` ("Add product", plus icon); while it saves it uses the
Button's own `Loading` shimmer (taps ignored, no spinner; this replaces the plan's "Adding…" words: the Button already has it).
On phones it sticks to the bottom of the screen (Q-P3); on Windows it sits under the card.

**3c · Tab strip (FIX-6, Q-P1; Q-S3 pick: now):** the Phase 2 `Tabs`, full width, labels centred. CSV Import tab + panel gone.
Categories off = no Categories tab; Subcategories off = no Subcategories tab; both off = no strip. The old category /
subcategory panels sit under it unchanged (Step 4 rebuilds them). Page title in the new look ("Add product", theme text colour,
like Settings), the card about 720 px wide on Windows (round 2).

**3d · Old code:** the old form markup and its methods leave `AddProduct.razor` (about 1,256 lines → roughly 600; the old
tabs' code stays until Step 4). `ProductFormFields.MoreFields` stays until Edit stops using it (Step 5). Old CSS waits for Step 7.

**3e · Checks** (in `t_productform_live.mjs`, which already says its later parts test the real pages; not a new
`t_product_live.mjs`):
- Part **"add"** (written first, fails on the old page): makes throwaway P34 fields on the dev account (Cost, Colour on; own
  choice / yes-no / date / whole-number fields), then: no errors before Save, the sentences after, SKU taken + "Use", Enter
  saves, photo picked / removed / picked again, 2 patterns queued and ✕ one, every kind saved on the server, photo + pattern
  reached the server, Home's "Added ..." toast; a refused save (server-side) toasts and keeps the typing. Puts the fields back.
- Part **"add-offline"** (dev server stopped) + **"add-back"** (started again): the product, photo and pattern reach the server.
- Part **"tabs"**: no CSV tab, strip as wide as the card, categories / subcategories off hide their tabs (and boxes).
- uicheck `add-product` 390 + 1280, light + dark; productformcheck still 64/64; cssrules, iconcheck, Windows + Android 0 errors.
- Then: flow doc "Step 3" (items 1–13 ticked), project-status, decisions-log.

## Step 4 in detail (written 2026-12-16, before any code; your "ok" = OK with Q-S5, Q-S6, Q-S7 picks)

**Goal:** both tabs on `/add-product` get the new look from the mockup ("perfect", round 2). Flow doc item 14 still works. Product tab and Edit Product are not touched.

**4a · One component, used twice: `Components/Products/NameListEditor.razor`**
- The two tabs are the same shape, so one component does both. `Kind` = "category" or "subcategory" sets the words.
- Top: a "New category" `TextField` + an "Add" `Button` (the one coral button on this tab). Enter in the box adds too.
- Below: "Your categories", then one row per name: a name `TextField`, "12 products" in small text, a ✓ that only shows once the name has changed, and a trash `IconButton`.
- **FIX-7:** 1 row per line on phones, 2 per line on Windows (768 px and wider), in the same ~720 px card as the Product tab.
- Each row's problem (too short, name taken, the server's sentence) shows under that row's box, like today.
- The component only draws the rows and remembers what you typed. The **page** still makes the service calls (create / edit / delete), so the save code sits where it does today, just without the old markup.

**4b · Plain C# rules: `Services/Products/NameListRows.cs` (testable, like `SubcategoryPrices`)**
- `Build(names, cachedProducts)`: the rows sorted by name, each with how many products use it. Counted from the product list the page already loads, so no new cache read and it works offline.
- `DeleteWarning(kind, id, count)`: the sentence for the sheet. There are 4 cases, because the server treats them differently:
  - no products: "Delete Plushies?"
  - category: "12 products use it. They keep everything else."
  - subcategory on the server: "This also deletes its 4 products. This can't be undone."
  - subcategory that's only on this phone (negative id): "Its 4 products stay, they just lose the subcategory."
- These sentences are today's, moved out of the page.

**4c · Delete asks in a sheet (Q-P4)**
- The trash button opens a `Modal` (a bottom sheet on phones, a dialog on Windows) with that sentence and two buttons: Cancel and a danger "Delete". The browser's `confirm` box goes.
- While it deletes, the Delete button shows its Loading shimmer. A failure is a toast and the row stays.

**4d · Id swaps (item 2)**
- The page already listens for refreshes. Rows and counts are rebuilt from the fresh list. A rename you typed but haven't saved on a phone-only row moves to its new id (matched by the old name), so the swap doesn't lose your typing.

**4e · Old code goes**
- The old tab markup, the ~280 lines of `Handle...Category / Subcategory` code that is repeated twice, the `JS` confirm call and the green / red alert boxes. `AddProduct.razor` should come out around 500 lines. The old CSS waits for Step 7.

**Questions (my pick first)**
- **Q-S5 Product count on each row:** show it, like the mockup (pick) / leave it out.
- **Q-S6 Deleting a subcategory deletes its products on the server:** say so in red and name the button "Delete Keychains and 4 products" (pick) / the same plain "Delete" as categories.
- **Q-S7 After Add:** a toast "Added Plushies", and the box empties (pick) / the old green line above the box.

**Checks (failing first where there's logic)**
- `productformcheck`: new `NameListRows` rows (sorting, counts incl. phone-only ids, all 4 warning cases). These fail first.
- `t_productform_live` part **"names"**: add (button + Enter), name limits, ✓ hidden until changed, rename with Enter, error under the row, delete sheet Cancel / Delete with the right sentence, deleting a subcategory removes its products on the server. Also **"names-offline"** + **"names-back"**: a category added offline is ticked on the Product tab and stays ticked after the id swap.
- uicheck `add-product` categories tab at 390 (1 per line) and 1280 (2 per line), light + dark; cssrules, iconcheck, Windows + Android 0 errors.
- After that I update the notes: flow doc "Step 4" (item 14 ticked), project-status and decisions-log.

## Step 5 in detail (written 2026-12-16, before any code; your "ok" = OK with Q-S8, Q-S9, Q-S10 picks)

*✅ Built 2026-12-16: `t_productform_live edit` 52/52 (failed first), edit-offline 3/3 + edit-back 3/3, Windows + Android 0
errors. One change while building: on phones only Save sticks to the bottom; Delete waits at the end of the page (both in
the bar wrapped onto two lines). Flow doc "Step 5".*

**Goal:** `/edit-product/{id}` drawn by the shared `ProductForm` + Step 2 pieces, in the round 2 look. Flow doc items 16–24 all still work. Add Product is not touched. DATA-5 waits for Step 6.

**5a · Layout (round 2, "nearly the old page")**
- Title = the product's name (theme text colour), same ~720 px card as Add. No tab strip on Edit.
- Order from `ProductFormLayout` (Edit): Photo & description → Add pattern (+ saved files) → Product details → More fields (Created at read-only).
- Under the card: "Save changes" (the one coral button, left; sticks to the bottom on phones like Add) and "Delete product" (danger, right).

**5b · The page keeps only its own jobs**
- Load (16): same cache reads; unknown product = "Couldn't load that product." in the card, with a Back to Home link.
- One `ProductFormValues` filled from the product, **switched-off field values kept** (17); loaded stock + loaded custom values remembered so Save only sends what changed (18, F3a-2, D6).
- `ProductFormChecks.Problems` replaces the page's 5 checks (22, own SKU not "taken"); shown after the first Save press; Enter saves.
- Background refresh (19): photo and pattern rows update by themselves; boxes you are typing in are left alone.
- `ProductFormFields.MoreFields` deleted (nothing uses it after this).

**5c · Photo and patterns (send at once, as today)**
- `PhotoPicker`: `OnPhotoReady` uploads straight away (20); `OnRemove` asks in a sheet, then removes.
- `PatternEditor OnAdd` sends at once; one `PatternRow` per saved file / link: open (token download, 21), ✕ asks in a sheet, then removes.

**5d · Sheets and toasts (no browser boxes left)**
- Delete product: `Modal` "Delete Bunny? This can't be undone." Cancel / danger Delete (Loading shimmer while it deletes) → Home with a toast "Deleted Bunny".
- Save (23): Home toast "Saved changes to "Bunny" (SKU BUN-01)."; a failure = Problem toast, you stay with your typing.
- The `JS` confirm call and the red / green alert boxes go. ~1,004 lines → about 450. Old CSS waits for Step 7.

**Questions (my pick first)**
- Q-S8 Removing the photo / one pattern: asks in a sheet like today's confirm (pick) / removes at once with an Undo toast.
- Q-S9 Delete product sentence: plain "This can't be undone." (pick) / also say how many pattern files go with it.
- Q-S10 Leaving with unsaved typing: nothing, like today (pick) / ask "Leave without saving?".

**Checks (failing first where there's logic)**
- `t_productform_live` part **"edit"** (written first, fails on the old page): values + switched-off values load, stock untouched unless changed, errors after Save, photo replace / remove sheet, pattern add / open / remove sheet, Save → Home toast, delete sheet Cancel / Delete gone from server.
- **"edit-offline"** + **"edit-back"**: an edit and a photo made offline reach the server.
- productformcheck still green; uicheck `edit-product` 390 + 1280 light + dark; cssrules, iconcheck, Windows + Android 0 errors.
- Then: plan "Step 5 in detail" copied into `claude-notes`, flow doc "Step 5" (16–24 ticked), project-status, decisions-log.

## Step 6 in detail (written 2026-12-16, before any code; your "ok" = OK with Q-S11, Q-S12, Q-S13 picks)

*✅ Built 2026-12-16: productformcheck 89/89 (failed first), `t_productform_live price-all` 30/30 (failed first: no sheet),
price-all-offline 3/3 + price-all-back 2/2, Windows + Android 0 errors. Two small changes while building: the others are
read from the cache at the moment you press Save (not the list from when the page opened, so it's the newest), and with
only 1 other product the button says "Change both" (not "Change all 2"). Flow doc "Step 6".*

**Goal:** you change a product's price on Edit Product and press Save. If other products are in the same subcategory, a sheet asks whether their prices should change too. Add Product is not touched. No server change and no new endpoint: the app finds the other products in its own saved copy (working rules §4).

**6a · When the sheet shows (uses Step 1's `SubcategoryPrices`, already tested)**
- Save runs the 5 checks first, as today. A problem shows under its box, and no sheet opens.
- Then `ShouldAsk(old price, new price, old sub, new sub, others)`. The old price and old subcategory are what the page loaded.
- It asks only when the price changed, the product stays in the same subcategory, and at least one other product would change (`NeedChanging`). If they all already have the new price, it doesn't ask.
- The other products come from the list the page already loads (`GetProductsAsync`), so this works offline.
- If it doesn't ask, Save works exactly like today.

**6b · The sheet (`Components/Products/PriceForAllSheet.razor`, a `Modal`, looks like the mockup)**
- Title: "Change the other prices too?"
- Text: "Keychains has 3 other products. Set them all to $6.00?"
- A list with one row per product that would change: its name, the old price crossed out, then the new price. A long list scrolls inside the sheet.
- Buttons: "Only this one" (Secondary) and "Change all 4" (Primary, coral). Closing the sheet (✕ / outside / Esc) = Cancel: nothing is saved and your typing stays.
- The sheet only draws and reports which button you pressed. The page does the saving, like the other sheets in Step 5.

**6c · What each button does**
- **Only this one:** today's Save, unchanged.
- **Change all:** 1) save this product (today's code). If that fails: a Problem toast, you stay on the page, and the others aren't touched.
- 2) Then go through each other product with a plain `foreach`. `PriceOnlyRequest` + `UpdateProductAsync` send one update per product through the outbox, so it works offline and new (negative-id) products are swapped later, as for any edit.
- 3) Count the ones that worked. One that fails doesn't stop the rest.
- 4) Back to Home with a toast. All worked: "Saved 4 products at $6.00." Some failed: "Saved Mini keychain. 2 of 3 other prices couldn't be changed."
- Only the price changes on the others. Stock, own fields and Created at are left out (the F3a-2 / D6 rules, already in `PriceOnlyRequest`).
- Save's spinner stays on through the whole run, and pressing Save twice is still ignored.

**6d · Page changes (`EditProduct.razor`)**
- Save is split in two: `SaveAsync` (checks, then ask or save) and `SaveThisProductAsync` (today's steps 2–3, returns success). A new `SaveOthersAsync` saves the other products.
- New fields: the remembered old price, the other products' list, and `_priceSheetOpen`.

**Known limit (already written in Step 1, unchanged)**
Each other product is sent with this phone's saved name and categories. If another device changed one of those a moment ago, that change is lost. Editing the products one by one has the same risk.

**Questions (my pick first)**
- Q-S11 Which button is coral: "Change all" (my pick, like the mockup) / "Only this one" (the safer choice gets the colour).
- Q-S12 Close the sheet without picking: Cancel, nothing saved (my pick) / counts as "Only this one".
- Q-S13 Toast when all worked: one line with the count (my pick) / name every product.

**Checks (failing first)**
- `productformcheck`: new rows for the toast text (all / some failed) and "everyone already at the new price = no sheet". They fail before the code exists.
- `t_productform_live` new part "price-all", written first so it fails on today's page. The sheet shows only when it should, and the list and button text are right. "Only this one" changes 1 product; "Change all" changes every product on the server, and stock and the other fields stay the same. Closing the sheet saves nothing.
- "price-all-offline" + "price-all-back": "Change all" with the server stopped, then every price reaches the server once it is back.
- Edit, design and add parts still pass. uicheck sheet 390 / 1280, light + dark. cssrules, iconcheck, Windows + Android 0 errors.
- Then the notes: plan copied into claude-notes, flow doc "Step 6", project-status, decisions-log.

## Design round 5 (user, 2026-12-17: "match the mockup", before Step 7; no full re-test per change, one pass at the end)
Your list, and how each is done (all CSS / small component options, nothing about saving changes):
1. **Tab strip (Product / Categories / Subcategories):** icons (plus, layout-grid, list) like the mockup; the round 3 look
   (bar colour with a thin outline, coral-brown words, raised white pill). `Tabs` gets an optional `Icons` list (like `Segmented`).
2. **Category pills:** a round tick circle on every pill, filled coral with a ✓ when on, a small "pop" when ticked
   (none with reduce motion). `Chip` gets `Tick="true"`; Home's chips stay as they are.
3. **Subcategory dropdown (and the form's other pick lists):** the same round circles in the list. `Select` gets `RoundTicks`.
4. **Slightly bolder:** inside the form, labels 600 → 700, typed text 400 → 500, pills 500 → 600, section titles a size up.
   Nothing above 700 (the design rule's heaviest weight).
5. **"Use 344444445":** no longer on its own row: a small soft button INSIDE the SKU box on the right (`TextField` gets a
   `Trailing` slot). Still optional (an empty SKU stays empty); filling it in automatically would give products a SKU you
   didn't ask for, so not that.
6. **Pattern File / Link / Notes switch:** the mockup's: hugs its words (not full width), bar colour with a thin outline,
   coral-brown words, white raised pill. "Add file" in the soft coral look.
7. **Colours / layout:** the card plain white (`--color-surface`, user: match the Categories tab and the other pages),
   Discontinued's switch right beside its label, the page's short line under "Add product".
   *Note:* the mockup is drawn in the coral theme; this account uses the blush (pink) brand colour, so the app is pinker.
8. **Categories / Subcategories tabs:** the mockup's: white card, "New category" as a plain label, Add without the +,
   "Your categories" as a small soft heading, each row = box, "12 products" beside it, then the trash (soft until hovered).

## Step 7 · Clean-up + looks: the detailed plan (2026-12-18; user: all groups, keep the TRY, "polish in maui, only maui") ✅ done

**What we found.** `wwwroot/app.css` is 5,269 lines. A script listed every class name in it and searched every `.razor`,
`.cs`, `.js` and `.html` file for it: **162 class names are used nowhere** (`tag--card` / `tag--cash` look unused but are
built in code as `tag--@...`, so they stay). They fall into three groups:
- **A. The old Add / Edit Product pages (66):** `add-tab`, `category-checkbox*`, `csv-dropzone*`, `edit-*`, `existing-*`,
  `form-card*`, `form-*`, `pattern-*`, `filter-bar__toggle*`, `dashboard-title / -subtitle`, `tab-panel`, `span-2`.
  This is what Step 7 was planned for.
- **B. The old top bar, side menu and footer (47):** `nav-*`, `nav-drawer*`, `nav-user-*`, `site-footer*`,
  `inventory-navbar`, `offcanvas-header`, `mm-back`. Replaced in Phase 2; nothing uses them now.
- **C. Old stats / dashboard bits (49):** `acard*`, `metric*`, `legend-*`, `chart-grid`, `perf-grid`, `gc-*`, `mini-stat*`,
  `page-head*`, `bs-*`, `showing-*`, `split-stat__legend`, `table-responsive`, `segmented__btn`, `sn-search-form`, `org`, `w3`.

**How (one commit per group, so any group can be put back on its own):**
1. Before anything: screenshots of every page (Home, Add product + its 2 tabs, Edit product, Market, Market detail,
   Settings, Sign in) at 390 and 1280, light and dark. Saved as "before".
2. Delete group A's rules. A rule shared with a class that IS used (`.form-input, .ui-field__input {...}`) only loses the
   unused name, the rule stays. `@media` blocks that end up empty go too. → commit.
3. Same for group B → commit. Then group C → commit (if you OK B and C).
4. "After" screenshots, compared pixel by pixel with "before": **nothing may look different**. Any page that changed =
   a rule was still needed: put it back.
5. The looks pass the plan asked for: uicheck add-product + edit-product (+ the 2 tabs and the sheets) at 390 / 1280,
   light, dark and reduce motion; cssrules; iconcheck; Windows + Android build 0 errors. → commit.
6. Notes: flow doc "Step 7", project-status, decisions-log → commit.

**Questions (my pick first)**
- Q-S14 Which groups go: A + B + C, everything nothing uses (pick: the old web app's look isn't coming back, and each group
  is its own commit to undo) / only A (the Step 7 plan as written).
- Q-S15 Your uncommitted "TRY" in `AddProduct.razor.css` + `EditProduct.razor.css` (page titles in the normal text colour,
  like Home's "Inventory"): keep it, I commit it as yours (pick) / drop it (titles back to the theme colour).
