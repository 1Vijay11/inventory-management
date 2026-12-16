# P3-3 · Home page: plan (approved 2026-12-15, all picks)

*Written and approved 2026-12-15 (all picks Q-H1…Q-H7). You said "continue with your best judgment", so the filter sheet (HOME-6) is in. Every pick below can still
change. Branch `v2/p3-3-home`. How it turns out will go in `flows/P3-3-home-explained.md`.*

Master plan step 3.3: **Home** in the Phase 2 look, with stat cards you pick, table columns you pick per device, sideways
scroll, more columns, low stock marker + filter, and the filter rework (HOME-1…8, FIX-15/16).

## 1. What Home does today (every item must still work after)

1. Loads products, categories, subcategories, fields and this device's layout from the cache (no waiting on the network).
2. Redraws when a background refresh brings newer products / categories / subcategories, or the layout changes (another
   device on the same profile, or Settings).
3. Shows a message passed from another page (`PendingPageMessage`, e.g. "Product saved").
4. Three stat cards: total value, total stock, total items. **They count only the rows that are shown** (search + filters).
5. Search by name, SKU (when SKUs are on) and subcategory name; every word must be found somewhere.
6. Filters: categories (a product must have ALL picked ones), "only out of stock", "only discontinued" (memory only,
   reset when the app closes).
7. "Show out of stock" and "Show discontinued" switches (saved in this device's layout, work offline).
8. Sort by name / SKU (natural order, no-SKU last) / price / stock, both ways, saved in the layout.
9. Subcategory groups: a group row with summed price / stock / value that folds open to its products.
10. Stock - and + on every product (saved on the phone, sent later); can't go below 0; a second tap waits.
11. A product name opens Edit product.
12. SKU column hidden when SKUs are switched off; a saved "sort by SKU" then sorts by name.
13. "No products found" when there are none.

## 2. What you asked for (wishlist, answers, design rules)

| Id | What you wrote | Where it lands |
|---|---|---|
| HOME-1 | Stat cards smaller and cleaner | §3 A, Step 4 (the Phase 2 `StatCard`: phone = a row of three small cards) |
| HOME-2 | Pick your stat cards, many more to choose from | §3 A + §3 E, Steps 3 + 5 |
| HOME-3 | Table columns chosen per device, opened from a "⋯" on the table; few on phones, all on Windows | §3 C + §3 E, Step 5 |
| HOME-4 | Smooth sideways scroll when the columns don't fit | §3 C, Step 4 |
| HOME-5 | Many more columns (DATA-2 fields) | §3 C, Steps 1 + 3 |
| HOME-6 | Filter bar rework (experiment): one row on phones, fewer big toggles, price range, more toggles | §3 B, Steps 2 + 4 |
| HOME-7 | "Only low stock" filter + a colour marker in the stock column | §3 B + §3 C, Steps 1 + 2 + 4 |
| HOME-8 | Whether the out-of-stock markers show at all is a choice | §3 E, Step 5 (+ one server line) |
| FIX-15 | Filter dropdown: the Apply button always visible, only the options scroll, with a fade | The filter sheet: its buttons stick to the bottom (the `Modal` already does this) |
| FIX-16 | Filter dropdown: the whole row is the tap target | The filter sheet uses chips and `Switch` rows (the whole row flips them) |
| Q5 | Columns, stat cards, sort, page size, show out of stock / discontinued = this device; search + category filter = memory only | Kept exactly |
| Q-R1 / 3.2 | Page size stays in Settings; Home's sort / show switches are changed on Home only | Kept. Home now **uses** the page size (today it ignores it) |
| Design | Tap a row → Edit product; name is a real button; no "…" on rows; low = amber number, out = red number; sort headers are plain buttons (no dropdowns); search shows matches flat; phone = search + one Filters button + sheet, Windows = one bar | Step 4 |

**One place where the wishlist wins over the design notes:** the design notes say "Phone: Name, Price, Stock only". HOME-3 says
you choose, so the phone **starts** with name, SKU, price, stock (the default the layout already has) and you can change it.

## 3. The new page, top to bottom

```
 Phone (390 px)                                  Windows (1280 px)
 ┌──────────────────────────────┐                ┌───────────────────────────────────────────────────────────┐
 │ Inventory                    │                │ Inventory                                                  │
 │ ┌───────┐┌───────┐┌───────┐  │                │ ┌──────────┐┌──────────┐┌──────────┐┌──────────┐          │
 │ │Value  ││Out    ││Low    │  │                │ │Value     ││Out       ││Low       ││Products  │  Edit    │
 │ │$1,284 ││ 3     ││ 5     │  │                │ │$1,284.50 ││ 3        ││ 5        ││ 42       │          │
 │ └───────┘└───────┘└───────┘  │                │ └──────────┘└──────────┘└──────────┘└──────────┘          │
 │                     Edit     │                │ [Search…........] Categories ▾  Only: low · out · disc.   │
 │ [Search……………]  [Filters ②]  │                │  Price [min]-[max]   ◉ Show out of stock  ○ Show disc.    │
 │                         ⋯    │                │                                                      ⋯    │
 │ Name ↑        Price  Stock   │                │ Name ↑   SKU    Price   Stock   Value   Categories  Cost … │
 │ Bunny         $18   - 4 +    │                │ Bunny    BUN-01 $18.00  - 4 +   $72.00  Plushies    $6.00  │
 │ ▸ Keychains   $6    23       │                │ ▸ Keychains 3 items …                                      │
 │ Coaster       $14   - 2 +  ← amber           │  (scrolls sideways inside its box when it doesn't fit)     │
 │ [ Show 100 more ]            │                └───────────────────────────────────────────────────────────┘
 └──────────────────────────────┘
```

### A. Stat cards (HOME-1, HOME-2)
- A row of the cards this device picked, in its order, using `StatCard` (phone: three to a row, no hint; Windows: bigger with a
  hint). More than three on a phone wraps to a second row. They arrive 45 ms apart when Home opens (`ui-stagger`).
- A small **Edit** link under (phone) / beside (Windows) the cards opens the stat card sheet (§3 E).
- The cards to choose from (Step 3, `HomeStats`):

| Key | Label | What it counts |
|---|---|---|
| `total_value` | Stock value | price × stock, shown rows |
| `total_stock` | Units | stock, shown rows |
| `total_items` | Products | products (a subcategory group = 1, like today), shown rows |
| `low_stock` | Low stock | products that are low (rule below), **whole inventory** |
| `out_of_stock` | Out of stock | products with 0 stock, whole inventory |
| `discontinued` | Discontinued | discontinued products, whole inventory |
| `categories` | Categories | how many categories (only offered when categories are on) |
| `subcategories` | Subcategories | how many subcategories (only when subcategories are on) |
| `total_cost` | Cost of stock | cost × stock, shown rows, products with a cost only (only when the Cost field is on) |
| `potential_profit` | Profit if all sold | (price − cost) × stock, shown rows, products with a cost only (only when Cost is on) |

  **Why two kinds:** the totals keep today's rule (they follow search and filters, so "what is this filtered set worth?" works). The
  status counts always count everything, otherwise "Out of stock: 0" would show just because out-of-stock rows are hidden. The
  hint says which ("of what's shown" / "in your inventory"). (Q-H2)
- Tapping a status card (low / out / discontinued) turns on that "only" filter, a shortcut. (Q-H3)

### B. Search and filters (HOME-6, HOME-7, FIX-15, FIX-16)
- Search box: filters as you type, no Search button (same matching rules as today, item 5).
- **Phone:** search + one **Filters** button with a coral count of active filters. It opens a bottom sheet (`Modal`):
  1. **Show** (saved for this device): Show out of stock, Show discontinued (`Switch` rows).
  2. **Only** (memory only): Only low stock (new), Only out of stock, Only discontinued (chips).
  3. **Categories** (memory only, when categories are on): chips; a product must have every picked one (today's rule).
  4. **Price** (memory only, new): Min and Max boxes (number boxes, not a slider: a slider is fiddly on a phone and hard with a
     screen reader). Either can be empty.
  5. Bottom, always visible: **Clear all** and **Done**. Filters apply as you tap (no separate Apply step), so Done just closes.
- **Windows:** the same choices in one bar above the table (Categories is a `MultiSelect` dropdown there).
- Sort is **not** in the sheet: the column headers sort (design rule). (Q-H4)
- No matches → empty state "No matches" with a **Clear search and filters** button. No products at all → "No products yet" with
  an **Add product** button.

### C. The table (HOME-3, HOME-4, HOME-5, HOME-7)
- The Phase 2 `Table` + `TableRow` + `StockStepper`. Tap a row = Edit product; the name is a real button; the stepper's taps never
  open the row. Subcategory groups fold open (animated), "3 items" in muted text; searching shows matches flat.
- Columns = this device's `Home.Columns`, in its order. **Name is always first and can't be turned off** (a row needs a name to
  tap). A column whose field is switched off (SKU off, Cost off, categories off, a deleted own field) is skipped but stays in the
  list, so turning the field back on brings it back.
- The columns to choose from (Step 3, `HomeColumns`):
  - Today's list: name, SKU, price, stock, categories, subcategory, total value, discontinued
  - New built-in fields: cost, profit (price − cost), colour, size, low stock level, date added
  - **Every own field** you made in Settings (key `field_17`, the field's id), shown as text (money / number / date / yes-no
    formatted by kind).
- **Sorting:** every column except categories sorts with one click on its header (same header again flips it). Numbers compare
  as numbers, text ignores capitals, SKU keeps its natural order, empty values always go last. Sort is saved as today
  (`price`, `-price`, `field_17`...).
- **Sideways scroll:** the table works out whether the chosen columns fit (a width per column kind). If not, it scrolls sideways
  inside its own box on phone **and** Windows; the page never does (the `Table`'s `ScrollSideways`, its fade only shows when
  there's more to scroll). Name stays visible while scrolling (sticky first column). (Q-H5)
- **Low stock (HOME-7):** low = the product's own low stock level, or else the account's default; no level = never low. Low
  means `0 < stock ≤ level`; 0 is "out", not "low". Discontinued products are never counted low or out in the stat cards
  (they're not meant to be restocked). (Q-H1) Marker = the stock number's colour: amber low, red out (design rule).
- **Page size:** shows the first N rows (Settings' page size) then a **Show N more** button. Searching / filtering works over all
  products, not just the shown page.
- Subcategory group rows: sums in stock / total value / cost of stock columns, the others empty.

### D. Messages
- `PendingPageMessage` and stock errors become **toasts** (the Phase 2 `ToastHost`), not the old Bootstrap alert boxes.

### E. The two picker sheets (HOME-2, HOME-3, HOME-8)
- **Stat cards sheet** (from **Edit**): one `Switch` row per card that can be offered, Move up / Move down in each row's menu
  (like the field sheet in Settings), at most 6 on. Saves at once to this device's layout (works offline).
- **Table sheet** (from the **⋯** at the top-right of the table): one `Switch` row per column (Name shown but locked), Move up /
  Move down, and at the bottom **Colour low and out-of-stock numbers** (HOME-8, on by default). Saves at once.
- **Server:** `layout_settings.py` throws away keys it doesn't know, so HOME-8's new `home.mark_stock` (yes / no) needs one line
  added to `SECTIONS["home"]` + one row in its test. That's the only backend change. (Column and stat card names are already
  any short text, so new ones need nothing.)

## 4. New code and why it's split this way

Home.razor is 760 lines today and the filtering / sorting / totals live inside the page, where only a live test can reach them.
Like `SettingsText` in 3.2, the logic moves into plain C# classes with no MAUI in them, so a console check can test every rule:

| New / changed | Job |
|---|---|
| `ProductListItem` + `ProductListBuilder` (changed) | Carry the new fields (low stock level, cost, colour, size, date added, own field values) from the cache rows into the list. No server change: the cache already has them. |
| `Services/Home/StockLevels.cs` | `LevelFor(product, accountDefault)`, `IsLow`, `IsOut`: the one low stock rule (the market pages can use it later). |
| `Services/Home/HomeFilter.cs` | Today's `IsVisible` / `MatchesSearch` moved out of the page, plus only-low and price range. |
| `Services/Home/HomeSort.cs` | Today's `SortProducts`, plus every new column. |
| `Services/Home/HomeColumns.cs` | Every column: key, title, which field it needs, its width kind, and its value as text for a row. |
| `Services/Home/HomeStats.cs` | Every stat card: key, label, hint, and its value from the products. |
| `Components/Pages/Home.razor` (+ `.razor.css`) | Rebuilt in the new look; only the page jobs left (load, events, layout, stock change). |
| `Components/Home/HomeFilterSheet.razor`, `StatCardsSheet.razor`, `TableColumnsSheet.razor` | The three sheets, so Home.razor stays readable. |

Plain `foreach` / `if` throughout, one job per method, comments say why (working rules §2).

## 5. Steps (one commit each, each with its mini test; failing check first where there's logic)

**Step 1 · The list carries every field + `StockLevels`.** Test: new C# `minitests/p3-3/homecheck`: fails first (no class), then
the builder copies each field (also for products inside a subcategory) and every low / out rule (own level, account default, none,
0, discontinued).

**Step 2 · `HomeFilter` + `HomeSort` moved out of the page** (Home looks the same). Then only-low and price range. Test:
`homecheck` rows for every rule in §1 items 5–8 (copied from today's code first, so moving can't change them), then the new ones.

**Step 3 · `HomeColumns` + `HomeStats`.** Test: `homecheck` rows: each column's text (money, empty cost, own field kinds), columns
skipped when their field is off, each stat card on a small product set, the "shown rows vs everything" rule.

**Step 4 · The new Home page** (§3 A–D, using the defaults: no picker sheets yet). Test: new `t_home_live.mjs` part "page" on the
dev server: cards show the right numbers, search, every filter in the sheet + count badge, sort by a header and it's still there
after a reload, a row tap opens Edit but a + tap doesn't, stock - / + (and offline), subcategory fold, page size + Show more,
empty states; uicheck `/home` at 390 + 1280.

**Step 5 · The two picker sheets + HOME-8** (+ the server line and its test). Test: `t_home_live` part "pickers": turn a column off
/ on / move it, a stat card on / off / move, marker switch; each survives a reload, works offline, and a second window on the same
profile follows; `layoutcheck` still green; Django test for `mark_stock`.

**Step 6 · Clean-up + looks:** old Home CSS out of `app.css` (`stat-card`, `filter-bar`, `th-*`, `stock-*`... only when nothing
else uses it, `cssrules` checks), uicheck `/home` light / dark / reduce motion at 390 + 1280.

**Step 7 · Your app test** (phone + Windows). Then one reviewer on the branch diff, fixes, merge.

Privacy Policy: no new data is collected (column and card choices are layout settings, already listed). No update.


### Steps 1–3 in detail (written 2026-12-15 after your "all picks", before any code)

Everything new in Steps 1–3 is plain C# with no MAUI, so `homecheck` (a console app, like `settingstextcheck`) links the app's own
files (no copies) and checks them. New namespace `Blazor_Maui_Inventory_webapp.Services.Home`, added to `GlobalUsings.cs`.

**Step 1 · the list carries every field + `StockLevels`**
- `ProductListItem` gets: `int? LowStockLevel`, `decimal? Cost`, `string Colour = ""`, `string Size = ""`, `DateTime? CreatedAt`,
  `Dictionary<string, string> CustomValues = new()` (same names and meaning as `ProductDetailResponse`).
- `ProductListBuilder.ToListItem` copies them (a copy of the dictionary, so editing the list can't change the cache's object).
  Subcategory group rows leave them empty: a group has no cost / colour of its own.
- `Services/Home/StockLevels.cs` (static):
  - `int? LevelFor(ProductListItem product, int? accountDefault)`: the product's own level, else the account's, else null.
  - `bool IsOut(ProductListItem product)`: a product with stock 0 or less.
  - `bool IsLow(ProductListItem product, int? accountDefault)`: a product with a level and `0 < stock ≤ level`.
  - A subcategory group row is never low or out (its number is a sum; colouring it would point at the wrong product).
  - Discontinued products still get `true` here (the table colours them, Q-H1); the stat cards skip them in Step 3.
- `minitests/p3-3/homecheck` (fails first: no `StockLevels`, no new properties), rows:
  builder copies each new field (standalone + inside a group, own values), group row's fields empty, the dictionary is a copy;
  `LevelFor` own / default / both (own wins) / neither; `IsOut` 0 vs 1; `IsLow` stock 3 level 3 = low, 4 level 3 = no,
  0 level 3 = no (out, not low), level 0 = never, no level = never, group row = never, discontinued = still true.

**Step 2 · `HomeFilter` + `HomeSort`** (Home looks the same)
- `Services/Home/HomeFilterChoices.cs`: a plain class with everything one filter pass needs: `Search`, `ShowOutOfStock`,
  `ShowDiscontinued`, `OnlyOutOfStock`, `OnlyDiscontinued`, `OnlyLowStock`, `Categories` (list), `MinPrice` / `MaxPrice`
  (`decimal?`), `SkuOn`, `LowStockDefault`. The page fills it from `TemporaryFilters` + the layout + settings.
- `HomeFilter.IsVisible(ProductListItem item, string? subCategoryName, HomeFilterChoices choices)` and
  `HomeFilter.VisibleRows(List<ProductListItem> rows, HomeFilterChoices choices)`: today's rules moved word for word first
  (checked), then only-low + price range (price compares the product's own price, both ends included).
- `HomeSort.Sort(List<ProductListItem> rows, string sortKey, bool skuOn)`: today's `SortProducts` moved (returns a new list), with
  ties broken by name so the order never reshuffles. Step 3 adds the new columns' keys.
- `homecheck` rows for each of §1 items 5–8 written against today's behaviour **before** the move, then the new filters.

**Step 3 · `HomeColumns` + `HomeStats`** (the exact interfaces get written here before Step 3 starts, once Step 2 shows what the
page passes around): every column's key / title / field it needs / width kind / sortable / text for a row; every stat card's
key / label / hint / value. `homecheck` rows from §3 A + C.

## 6. Questions (my pick first) · **answered 2026-12-15: all picks**

- **Q-H1 · Low stock rule.** **Pick:** `0 < stock ≤ level` (the product's own level, else the account default, else never).
  Discontinued products aren't counted as low or out in the cards, but their numbers are still coloured in the table.
- **Q-H2 · What the cards count.** **Pick:** totals (value, units, products, cost, profit) follow search + filters like today;
  status counts (low, out, discontinued) and category counts always count everything.
- **Q-H3 · Tapping a status card turns on its "only" filter.** **Pick:** yes (tap again to turn it off).
- **Q-H4 · Sort in the filter sheet too?** **Pick:** no, the headers only (design rule; a hidden column can't be sorted, which is
  fine: show it to sort by it).
- **Q-H5 · Sideways scroll on phones too, with Name stuck on the left.** **Pick:** yes. Without it, picking more columns on a phone
  would squash them.
- **Q-H6 · At most 6 stat cards.** **Pick:** 6 (two rows on a phone); more would push the table off the first screen.
- **Q-H7 · Default stat cards.** **Pick:** keep the layout's current default (Stock value, Out of stock, Low stock) on every
  device. Today's page shows value / units / products, so your Windows page will change unless you pick those back.
