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
