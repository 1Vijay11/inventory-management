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
- Subcategory group rows: name, price (cheapest product, like today), stock (sum), value (sum); the others empty.
  *(Written 2026-12-15, Step 3 design: there is no "cost of stock" column, so that part of the old line was dropped.)*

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

*Step 4 built 2026-12-15 ✅. Added on the way (decisions-log 2026-12-15 "Step 4"): `HomeRows` + `HomeFilterText`
(Services/Home), `Chip` (UI), `HomeOnlyChips` + `HomePriceRange` (Components/Home, shared by the sheet and the Windows bar),
`HomeStatCard.ShortValue` (phone money: "$9,999", then "$67.1K").*

**Step 4b · Tidy Windows filter row + price slider** (user, 2026-12-15, after seeing Step 4: "so many options all over the
place, nothing organized"; "max and min price ... a slider instead of typing"). **OK'd 2026-12-15: filter bar (not the top bar), row of buttons, slider $0 to dearest, slider only.**
**✅ Built 2026-12-15, CHANGED from the plan below after you saw it** (mockup A, then your changes): the search sits IN the
bar and fills it; Stock moved inside Categories ▾ (at the top, a line, then the categories); Show = two switches in the bar
(no drop-down); slider top = dearest price rounded up to a whole dollar, $1 steps; handles push each other (never cross);
Subcategory not sortable; sort header pills even (96 px, centred). The flow doc "Step 4b" has the final version.

*What's wrong now:* the Windows bar has 4 kinds of control in a wrapping row (a drop-down, 3 chips, 2 text boxes, 2 switches),
each with its own label height, so it wraps into two uneven lines, and nothing says which filters are on.

*New Windows row (pick Q-H12 = B):* one tidy line under the search, every filter a small **button that opens a panel**, and
the button's words say what's on:
```
[Search products.........................]
[Categories ▾] [Stock ▾] [Price ▾] [Show ▾]                Clear filters
 "2 categories"  "Low, Out"  "$5 – $20"
```
- Categories ▾ = the round-tick list (today's MultiSelect). Stock ▾ = Low / Out / Discontinued (ticks). Price ▾ = the slider.
  Show ▾ = the two Show switches (this device). A button with something on turns coral-soft (like a chip that's on).
- "Clear filters" only shows when a filter is on. Phone keeps its Filters button + sheet (same sections, slider inside).

*Price slider (replaces the Min / Max boxes, phone and Windows):* one bar with two handles. Left end = $0, right end = your
dearest product's price (rounded up to a whole dollar). A handle at its end = no limit, so the default is "Any price". The two
values show above it ("$5 – $20", or "Any price"). Built from two real `<input type="range">` on one track, so each handle works
with arrow keys and screen readers ("Lowest price, 5 dollars"). Steps of $1 (prices under $100), $5 (up to $1,000), else $10.
The handles can't cross. `HomeFilterText` gets `SliderTop(highestPrice)` + `StepFor(top)` (homecheck rows first); the
"min over max" line goes away (it can't happen). `ReadPrice` stays unused → removed.

*New pieces:* `UI/RangeSlider` (two handles, on `/design`), `UI/FilterButton` (button + panel, built on `Dropdown`),
`Home/HomePriceSlider` (replaces `HomePriceRange`). Checks: homecheck rows, `t_home_live page` updated (bar → buttons, price by
keyboard on the slider), uicheck 390 + 1280.

**Step 5 · The two picker sheets + HOME-8** (+ the server line and its test). Test: `t_home_live` part "pickers": turn a column off
/ on / move it, a stat card on / off / move, marker switch; each survives a reload, works offline, and a second window on the same
profile follows; `layoutcheck` still green; Django test for `mark_stock`.

**Step 6 · Clean-up + looks:** old Home CSS out of `app.css` (`stat-card`, `filter-bar`, `th-*`, `stock-*`... only when nothing
else uses it, `cssrules` checks), uicheck `/home` light / dark / reduce motion at 390 + 1280.
*✅ Built 2026-12-16: 51 dead rules out of each of `app.css`'s two copies (768 lines); the rest is still used by Add / Edit
Product + Market Detail. uicheck can now set dark / reduce motion on any page (via /settings). Flow doc "Step 6".*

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

**Step 3 · `HomeColumns` + `HomeStats`** (exact design written 2026-12-15 after Step 2; **OK'd 2026-12-15, built ✅**)

Both are plain C# in `Services/Home/` with no MAUI and no UI types (so `homecheck` can link them). The page turns a `HomeColumn`
into the `Table`'s `TableColumn` in Step 4 (one small method there).

*What the page hands them.* Built-in fields are switched on / off in Settings, and `FieldService.IsOn(key)` already has the
"never downloaded yet" fallback. So the page doesn't pass the raw field list for built-ins; it fills a plain
`HashSet<string> builtInsOn` (a `foreach` over the built-in keys, asking `IsOn`), and passes the own fields as the
`List<FieldDefinitionModel>` it already has. Categories / subcategories on / off come from `AccountSettingsModel`.

**3a · `Services/Home/HomeColumn.cs`: one column, a plain class**

| Property | Type | Meaning |
|---|---|---|
| `Key` | string | what the layout saves: `"price"`, `"field_17"` |
| `Title` | string | the header: `"Price"`, `"Yarn weight"` |
| `Width` | int | its width in px (from its width kind, table below) |
| `AlignEnd` | bool | numbers and money sit on the right |
| `Sortable` | bool | the header sorts (all but categories) |
| `SortAs` | string | `"text"`, `"number"`, `"date"`, `"sku"` (how `HomeSort` compares it) |
| `FieldKind` | string | own fields only: `FieldValueRules.KindMoney`... ("" for built-ins) |

Width kinds: name 180 · short text 100 · text 140 · long text 200 · money 110 · number 90 · stock 140 (fits the - n + stepper) ·
date 120.

**3b · `Services/Home/HomeColumns.cs` (static)**

```
List<HomeColumn> Offered(HashSet<string> builtInsOn, List<FieldDefinitionModel> ownFields, bool categoriesOn, bool subcategoriesOn)
    Every column that can be picked right now, in this fixed order: the built-ins (table below), then own fields in their
    Settings order. A column whose field is off is left out. Disabled own fields are left out.
List<HomeColumn> ToShow(List<string> savedKeys, List<HomeColumn> offered)
    The layout's keys, in its order, turned into columns. Name is always first (added if missing, moved if not first).
    A key that isn't offered (field off, deleted own field, a key from a newer app) is skipped here but NOT removed from the
    layout, so turning the field back on brings the column back. A key listed twice shows once.
string TextFor(HomeColumn column, ProductListItem row, string? groupName)
    What one cell says. groupName = the subcategory a product sits in (null for a standalone product or a group row).
    Never throws: a stored own value that can't be read (an old or odd value) is shown as it was saved.
decimal? NumberFor(HomeColumn column, ProductListItem row)      for SortAs "number" ("" / no value = null)
DateTime? DateFor(HomeColumn column, ProductListItem row)       for SortAs "date"
int TableWidth(List<HomeColumn> columns)                        sum of the widths; the page sets it as the table's
                                                                min-width, so the box scrolls sideways when it doesn't fit
```

The built-in columns (fixed order = the order the picker sheet lists them):

| Key | Title | Shown when | Width | Sort as | A product row says | A group row says |
|---|---|---|---|---|---|---|
| `name` | Name | always | name | text | its name | the group's name |
| `sku` | SKU | SKU on | short | sku | the SKU or "" | "" |
| `price` | Price | always | money | number | `$18.00` | cheapest product (today) |
| `stock_quantity` | Stock | always | stock | number | `4` (the page draws the stepper) | sum |
| `total_value` | Value | always | money | number | price × stock | sum |
| `categories` | Categories | categories on | long | (not sortable) | `Plushies, Gifts` (the page draws tags) | "" |
| `subcategory` | Subcategory | subcategories on | text | text | its group's name, or "" | "" |
| `discontinued` | Discontinued | always | short | text | `Yes` or "" | "" |
| `cost` | Cost | Cost on | money | number | `$6.00` or "" | "" |
| `profit` | Profit | Cost on | money | number | price − cost, "" when no cost | "" |
| `colour` | Colour | Colour on | text | text | the colour or "" | "" |
| `size` | Size | Size on | short | text | the size or "" | "" |
| `low_stock_level` | Low at | Low stock level on | number | number | its **own** level, "" when it uses the default | "" |
| `created_at` | Added | Date added on | date | date | the device's short date | "" |

Own fields (`field_<id>`, title = the field's name), by kind:

| Kind | Width | Sort as | Shown as |
|---|---|---|---|
| text, choice | text | text | as saved |
| long text | long | text | as saved (the table wraps it) |
| whole number, decimal | number | number | as saved (`4.5`) |
| money | money | number | `$4.50` |
| yes / no | short | text | `Yes` / `No` |
| date | date | date | the device's short date |

Money uses the device's currency format, like today's page (`ToString("C")`).

**3c · `HomeSort` learns every column**
- New shape: `Sort(List<ProductListItem> rows, string sortKey, List<HomeColumn> offered)`. The page passes `Offered(...)` (not
  only the shown columns), so a saved sort keeps working while its column is hidden.
- It finds the column for the key. Not found (SKU off, field off, unknown key) = by name, same as today's SKU-off rule. So the
  `skuOn` parameter goes: "SKU off" now simply means the `sku` column isn't offered.
- Compares by `SortAs`: `sku` = today's natural order, no SKU last both ways; `number` / `date` = as numbers / dates;
  `text` = ignore capitals. **An empty value always goes last, both ways** (like no-SKU today). Ties = name order (Step 2).
- The 85 existing `homecheck` rows keep their expected answers; only the call changes to the new shape.

**3d · `Services/Home/HomeStatCard.cs` + `HomeStats.cs`**

`HomeStatCard` (plain class): `Key`, `Label`, `Hint`, `CountsEverything` (bool: false = "of what's shown", true = "in your
inventory"), `OnlyFilter` (`"low"`, `"out"`, `"discontinued"` or "" = what tapping it turns on, Q-H3), `Value` (text, filled
by `Cards`).

```
List<HomeStatCard> Offered(HashSet<string> builtInsOn, bool categoriesOn, bool subcategoriesOn)
    Every card that can be picked right now, in the order of the §3 A table (cost / profit only when Cost is on, ...).
List<HomeStatCard> Cards(List<string> savedKeys, List<HomeStatCard> offered, List<ProductListItem> allRows,
                         HomeFilterChoices choices, int categoryCount, int subcategoryCount)
    The layout's keys in its order, skipping ones not offered, at most 6 (Q-H6), each with its Value worked out.
```

How each value is worked out (one small private method per card, plain `foreach`):
- **Shown** cards walk `HomeFilter.VisibleRows(allRows, choices)`, and inside a group only `HomeFilter.VisibleChildren` (this is
  today's `VisibleTotals`, moved out of the page).
  - `total_value` = sum of price × stock · `total_stock` = sum of stock · `total_items` = products, a group counts 1 (today)
  - `total_cost` = cost × stock, `potential_profit` = (price − cost) × stock, both only over products that have a cost.
    **No shown product has a cost → "—"**, so it doesn't look like a real $0.00.
- **Everything** cards walk every product (each group's products too), ignoring search and filters:
  - `low_stock` = `StockLevels.IsLow`, `out_of_stock` = `StockLevels.IsOut`, both **skipping discontinued** (Q-H1)
  - `discontinued` = discontinued products
  - `categories` / `subcategories` = the counts the page passes in (from the cache's category / subcategory lists, so empty
    categories count too)
- Hint: "of what's shown" or "in your inventory".

**3e · `homecheck` rows (written first, they fail: no classes)**
- Columns: `Offered` with everything on (all 14 + own fields in Settings order); with SKU / Cost / categories / subcategories /
  Date added off (each one gone); a disabled own field gone. `ToShow`: saved order kept, Name forced first, unknown key skipped,
  a doubled key once, an off field skipped while still in the saved list.
- `TextFor`: price / value money, empty cost "", profit with and without cost, categories joined, subcategory for a child vs a
  standalone product, discontinued Yes / "", low level own vs none, date, each own-field kind (money `4.5` → `$4.50`, yes / no,
  date, a broken stored value shown as saved), group row's cells.
- `TableWidth` of the phone default (name, sku, price, stock = 180+100+110+140 = 530).
- Sort: each new column both ways, empty last both ways, own number field as numbers (`9` before `10`), a hidden-but-offered
  column still sorts, a not-offered key = by name.
- Stats on a small set (standalone products + a group, some discontinued, one with no cost): every card's value; a search that
  hides rows changes the shown cards but not low / out / discontinued; discontinued low / out not counted; "—" with no costs;
  `Cards`: order kept, an off card skipped, a 7th dropped.
- The check runs with one fixed culture (like `settingstextcheck`) so `$` and dates read the same on every machine.

Nothing visible on Home changes in Step 3 except the sort call (same order as today). `t_home_same` is run again to prove it.

**Picks in this design (say if you want any different):**
- **Q-H8 · "Low at" column shows the product's own level only** (empty = it uses the account's level). Showing the account's level
  in every empty row would hide which products have their own.
- **Q-H9 · Cost / profit cards show "—" when no shown product has a cost**, instead of $0.00.
- **Q-H10 · Short header titles** ("Value", "Low at", "Added") so columns stay narrow on a phone.
- **Q-H11 · Dates in the device's own short format** (e.g. 2026-12-15 or 15/12/2026, whatever the phone / Windows is set to).

### Step 5 in detail (written 2026-12-15 before any code; follows §3 E, which you OK'd with "all picks")

*✅ Built 2026-12-15 as written below (one bug found on the way, B-54). The flow doc "Step 5" has how it turned out.*

**What you see**
```
 Cards row ...                         [✎ Edit]        Table sheet ("Table columns", kept on this device)
 [Search] [Filters]                                     Name            Always shown            (locked on)
                                         [⋯]            SKU                      [↑] [↓]   (o)  on
 Name ↑   SKU   Price   Stock                           Price                    [↑] [↓]   (o)  on
                                                        Stock                    [↑] [↓]   (o)  on
                                                        ─ not shown ─
                                                        Value                              ( )  off
                                                        Cost ...                           ( )  off
                                                        ─────────────
                                                        Colour low and out-of-stock numbers (o)
                                                                                     [ Done ]
```
- **Edit** (a small ghost button with a pencil, under the cards on a phone, at the end of the cards row on Windows) opens the
  **Stat cards** sheet. **⋯** (an `IconButton`, `ellipsis`, top-right above the table) opens the **Table columns** sheet.
- Each sheet is a `Modal` (bottom sheet on a phone, dialog on Windows). One row per item: its name on the left, **↑ / ↓**
  (`IconButton`s, 44 px) for the ones that are on, then a words-less `Switch` on the right (like the Settings field rows).
  The ones that are **on come first, in their saved order**; the ones that are off follow, in the fixed order, after a small
  "Not shown" heading. Turning one on puts it **at the end** of the shown ones. ↑ is off on the first, ↓ on the last.
- **Name** (columns) is listed first, its switch on and locked, hint "Always shown", no arrows. Nothing can move above it.
- **Stat cards: at most 6.** With 6 on, the off switches are greyed and the heading says "6 at most: turn one off first".
- **Table sheet's last row:** "Colour low and out-of-stock numbers" (`Switch`, on by default) = HOME-8.
- Everything saves **the moment it's tapped** (this device's layout, works offline, like the Show switches). Footer: **Done**.

**The rules, as plain C# (homecheck, rows written first, they fail first)** — new `Services/Home/HomePicker.cs` +
`HomePickerRow.cs` (Key, Title, On, Locked, CanMoveUp, CanMoveDown):
- `ColumnRows(savedKeys, offeredColumns)` / `CardRows(savedKeys, offeredCards)`: the rows in the order above. A saved key
  that isn't offered (field off, deleted field) gets no row; a key saved twice shows once.
- `TurnOn(savedKeys, key)` -> a new list with the key added at the end. `TurnOff(savedKeys, key)` -> a new list without it
  (Name can't be turned off: list unchanged).
- `Move(savedKeys, key, up, offeredKeys, lockedKey)` -> a new list where the key swaps with the nearest **offered** key in
  that direction. **Keys that aren't offered stay in the list where they are** (so turning their field back on brings the
  column back, §3 C). Never swaps with Name; at an end = list unchanged.
- `CanTurnOnMore(rows, max)`: fewer than `max` on (cards: `HomeStats.MaxCards`).
- They never change the list they're given (the page's copy is only replaced once the new one is ready).

**HOME-8 (`home.mark_stock`)**
- `HomeLayout.MarkStock` (bool, default true), read by `LayoutSettings.FromJson` as `"mark_stock"` (a missing or broken value
  = true). `layoutcheck` rows: default true, `false` read, `"no"` (wrong type) keeps true, written back as `mark_stock`.
- Server: one line in `layout_settings.py` `SECTIONS["home"]`: `"mark_stock": "yes_no"`. Before that line the server dropped
  the key, so the choice wouldn't reach your other devices. `t_api.py` rows: saved when true / false, `"no"` refused (400).
- `StockStepper` gets `MarkLevels` (default true). Off = the number keeps the normal text colour at low and at 0 (the - still
  stops at 0). The only-low filter, the stat cards and the "Low at" column don't change: they're choices of their own.

**The page (`Home.razor`)**: `SaveLayout` also writes Columns, StatCards and MarkStock. Each sheet hands back a new key list
(or the new mark-stock value); the page stores it, works the columns / cards out again, redraws and saves. Two new
components, `Components/Home/StatCardsSheet.razor` and `TableColumnsSheet.razor`, share one list component
`Components/Home/HomePickerList.razor` (the rows above), so the row drawing is written once.

**Checks:** `homecheck` (new rows first), `layoutcheck`, `t_api.py`; `t_home_live pickers` on the dev server: a column off /
on / moved shows in the table header at once and after a reload; a card on / off / moved likewise, the 7th refused; the marker
switch removes / brings back amber + red; a change made on the server (another device on the same layout) shows after a
refresh; `t_home_live pickers-offline` (server stopped): a column change still works and stays after a reload, then reaches
the server once it's back. uicheck `/home` 390 + 1280 with a sheet open; Windows + Android build.

**My calls in this design (say if you want any different):** arrows instead of drag (drag is fiddly on a phone and needs a
library; arrows work with a screen reader); off ones listed under a "Not shown" heading; a new one goes to the end; ↑/↓ only
on shown ones (moving a hidden one would do nothing you can see).

### Step 5b · your changes after seeing Step 5 (2026-12-15, picks answered the same day)

You said: the cards should "almost always fit perfectly" with **no limit**; the two edit buttons were "horribly out of place";
the ⋯ belongs **on** the table; Name should move like any column.

- **Cards: no limit, even rows, the same rule on phone and Windows** (your pick, even though 5 in a phone row are ~65 px).
  Up to 5 = one row of all of them. More = the fewest rows of at most 5, as even as possible: 6 = 3 + 3, 7 = 4 + 3, 8 = 4 + 4,
  9 = 5 + 4, 10 = 5 + 5, 11 = 4 + 4 + 3. As plain C#: `HomeStats.CardsPerRow(count)` = `ceil(count / rows)` with
  `rows = ceil(count / 5)`; the page sets it as the grid's column count. With 4 or more in a row the card's words and number
  get smaller (phone) so "$67.1K" still fits. **Q-H6 (at most 6) is dropped**: `MaxCards`, `CanTurnOnMore` and the sheet's
  "6 at most" line go. (The server already allows 30 items in a list; there are 10 cards.)
- **Stat cards button = a pencil beside the "Inventory" title** (right end of the title line, your pick). Nothing between the
  cards and the filter bar any more.
- **⋯ sits on the table**: in its header row's top-right corner, pinned to the table box's right edge (so it stays in sight
  while the table scrolls sideways). The last header gets room so its title isn't covered.
- **Name moves like any column, always shown** (your pick): it gets ↑ / ↓, its switch stays locked on. `ToShow` no longer
  forces it first: it goes where it's saved (added first only when it's missing). **Whatever column is first stays stuck on
  the left** while scrolling sideways (that's how the sticky column already works). `HomePicker.Move` no longer refuses Name.
  The Step 3 homecheck rows "Name forced first / moved if not first" change their expected answers on purpose.
- Checks: homecheck rows first (CardsPerRow, Name movable, no 6 limit) failing first; `t_home_live pickers` updated (pencil,
  ⋯ inside the table, 7 cards allowed, Name moved last and back, the first column is the stuck one); uicheck home 390 + 1280
  with 5 and 8 cards (nothing cut off).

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
