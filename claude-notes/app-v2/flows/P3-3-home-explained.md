# P3-3 · The Home page, explained

Plan: `features/P3-3-home-page-plan.md`. Branch `v2/p3-3-home`. This doc grows one section per step.

## Step 1 (2026-12-15): the list carries every field + the low stock rule

Nothing you can see changed yet. Two things were added underneath, ready for the new columns and the low stock marker.

### Where Home's rows come from (unchanged)

```
products in the cache (ProductDetailResponse, one per product)
        │  ProductListBuilder.Build
        ▼
ProductListResponse.Products  =  rows for Home (ProductListItem)
   - a product with no subcategory   -> one "product" row
   - products sharing a subcategory  -> one "subcategory" row with the products as its Children
```

### What's new in that list

`ProductListItem` now has the DATA-2 fields too: `LowStockLevel`, `Cost`, `Colour`, `Size`, `CreatedAt` and `CustomValues`
(your own fields, keyed by the field's id as text: `{"17": "Chunky"}`). `ProductListBuilder.ToListItem` copies them across.

- **Why nothing on the server changed:** the cache already holds these fields (DATA-2). Home just wasn't passing them along.
- **Why the own-field values are copied into a new dictionary** (`new Dictionary<string, string>(product.CustomValues)`): if
  the row and the cached product shared one dictionary, changing a row's value would quietly change the cached product too.
- **Subcategory group rows leave them empty:** a group has no cost or colour of its own (its price / stock / value are worked
  out from its products, like before).

### `StockLevels`: the one rule for low and out of stock (`Services/Home/StockLevels.cs`)

| Method | Answer |
|---|---|
| `LevelFor(product, accountDefault)` | the product's own low stock level, else the account's default (Settings → Inventory), else none |
| `IsOut(product)` | stock is 0 |
| `IsLow(product, accountDefault)` | there is a level, and `0 < stock ≤ level` |

- **0 is "out", not "low"**, so a level of 0 means "never low".
- **A subcategory group row is never low or out**: its number is a sum, so colouring it would point at the wrong product.
- **Discontinued products still answer true here**, so the table can colour them; the stat cards leave them out (Q-H1,
  Step 3), because you don't restock something you've stopped making.
- **Why one class:** the table colour, the "only low stock" filter and the "Low stock" card must always agree. One rule in one
  place means they can't drift apart.

### The check: `minitests/p3-3/homecheck`

A console app that links the app's own files (no copies), like `settingstextcheck`. It needs a small `GlobalUsings.cs` of its
own because `ProductListBuilder` leans on the app's project-wide `using` lines.
Failed first (no `StockLevels`), now **35/35**: every new field copied (on its own and inside a group), an empty product stays
empty, the group row stays empty, the dictionary is a copy, and every low / out rule above.
Run: `cd claude-notes/app-v2/minitests/p3-3/homecheck` then `dotnet run`.

## Step 2 (2026-12-15): Home's filters and sort moved out of the page

Still nothing new to see. Home's search, filters and sort used to be methods inside `Home.razor` (`IsVisible`,
`MatchesSearch`, `VisibleProducts`, `SortProducts`). They now live in three small classes in `Services/Home/`, so the console
check can test every rule, and the page shrank by ~55 lines.

### How a filter pass works now

```
Home.razor  CurrentChoices()  ──►  HomeFilterChoices  (one plain object with every choice)
               │ reads from:
               │  TemporaryFilters.Current  search, categories, only out / low / discontinued, min / max price (memory only)
               │  _showOutOfStock / _showDiscontinued   (this device's layout, saved)
               │  _skuOn, _lowStockDefault              (the account's fields and settings)
               ▼
HomeFilter.VisibleRows(rows, choices)        the rows to draw (a group stays if any of its products is visible)
HomeFilter.VisibleChildren(group, choices)   a group's visible products
HomeFilter.IsVisible(product, groupName, choices)   the rule for one product
```

`IsVisible` checks, in order: the "only out / only low" chips, "only discontinued", the two Show switches, categories (every
picked one), price, search. Any "no" hides the product.

- **Only low + only out together = low OR out** ("needs restocking"). A product can't be both, so "both at once" would always
  show nothing. (Claude's call, 2026-12-15.)
- **Price:** both ends included; either can be empty; Min more than Max shows nothing (the filter sheet in Step 4 will say why).
- **Out of stock now uses `StockLevels.IsOut`**, the one rule from Step 1 (same answer as the old `stock == 0`).

### Sorting: `HomeSort.Sort(rows, sortKey, skuOn)`

Same rules as before (`name`, `price`, `stock_quantity`, `sku` natural order with no-SKU last both ways; `-` in front = the
other way; SKUs off or an unknown key = by name). It returns a **new** list; the page keeps it (`SortRows()`).
**One change on purpose:** equal values (two products at the same price) now always go in name order, so the list can't
reshuffle on its own between two sorts.

### Where the low stock level comes from

Home now also reads the account settings (`IAccountSettingsService`, a cache read) for the low stock level, and listens to its
`Changed` event, so a change in Settings or on another device is used straight away. Nothing shows it yet (Step 4).

### Checks

- `homecheck` **85/85** (50 new rows: every old rule written against how the page behaved, then only-low and price). Failed
  first: the three classes didn't exist.
- **New `t_home_same.mjs`** (in `p2/uicheck`): records what Home shows (card numbers + every row, in order) for 4 views (no
  search, "a", "e s", only out of stock) on the old app, then compares them on the rebuilt app: **4/4 the same**.
- Windows + Android 0 errors.

## Step 3 (2026-12-15): every column and every stat card, as plain C#

Still nothing new to see (Step 4 draws them). Four new files in `Services/Home/` describe **what** Home can show; the page will
only decide **where**.

### The pieces

```
Settings (fields on / off, categories on / off)        this device's layout (Home.Columns, Home.StatCards, Home.Sort)
        │                                                        │
        ▼                                                        ▼
HomeColumns.Offered(builtInsOn, ownFields, cats, subcats) ─► HomeColumns.ToShow(savedKeys, offered) ─► the columns to draw
        │                                                                                     each cell: HomeColumns.TextFor
        └──────────────────────────────────────────────► HomeSort.Sort(rows, sortKey, offered)
HomeStats.Offered(builtInsOn, cats, subcats) ─────────► HomeStats.Cards(savedKeys, offered, rows, filterChoices, counts)
```

- `HomeColumn` / `HomeStatCard`: plain classes, one column / one card (key, title, width, how it sorts... / label, hint, value).
- **"Offered" vs "to show":** `Offered` = every column (or card) you *could* pick right now. A column whose field is off in
  Settings (SKU, Cost, Colour, Size, Low stock level, Date added, categories, subcategories, a switched-off own field) isn't
  offered. `ToShow` / `Cards` = your saved list, in your order, keeping only what's offered.
- **Why a column isn't removed from your saved list when its field goes off:** turn the field back on and the column comes back
  where it was, with nothing to redo.
- **Name is always the first column** (`ToShow` adds it or moves it): a row needs a name to tap.
- **At most 6 cards** (`HomeStats.MaxCards`); a 7th saved one is left out.

### What a cell says (`HomeColumns.TextFor`)

Money uses the device's currency format (`$18.00`), dates the device's short date. Profit = price − cost, empty when there's no
cost. "Low at" shows only the product's **own** level; empty means it uses the account's (Q-H8). Own fields are saved as text
(`"4.5"`, `"true"`, `"2026-12-31"`), so the field's kind says how to show them (`$4.50`, `Yes`, a date). A saved value that
can't be read is shown exactly as saved instead of crashing the page. A **group row** fills only name, price (its cheapest
product), stock and value (sums); every other cell is empty, because a group has no cost or colour of its own.

### Sorting by any column (`HomeSort`, changed)

- `Sort(rows, sortKey, offered)`: the old `skuOn` is gone. "SKUs off" now simply means the `sku` column isn't offered, and a
  key that isn't offered sorts by name: the same answer as before, from one rule instead of a special case.
- The page passes **offered** (not only the shown columns), so a saved sort keeps working while its column is hidden.
- Each column says how it compares (`SortAs`): `text` (capitals ignored), `number`, `date`, or `sku` (natural order).
  **A row with no value always goes last, both ways**, like a product with no SKU did. Ties: name order (Step 2).
- For now `Home.razor` builds a tiny offered list (just "is SKU on?"), because today's page only sorts by name / SKU / price /
  stock. Step 4 passes the real one.

### The stat cards (`HomeStats`)

| Card | Counts | How |
|---|---|---|
| Stock value, Units, Products | what's shown | price × stock / stock / rows (a group = 1), over the rows search + filters leave; inside a group only its visible products (the old page's `VisibleTotals`, moved here) |
| Cost of stock, Profit if all sold | what's shown | cost × stock / (price − cost) × stock, only products with a cost; **"—"** when none has one (Q-H9) |
| Low stock, Out of stock | everything | `StockLevels.IsLow` / `IsOut`, **discontinued products skipped** (Q-H1) |
| Discontinued | everything | discontinued products |
| Categories, Subcategories | everything | the counts the page passes in from the cache's lists (so an empty category counts too) |

Each card also carries its hint ("of what's shown" / "in your inventory") and `OnlyFilter` (`low` / `out` / `discontinued`):
the filter that tapping it turns on in Step 4 (Q-H3).

### Checks

- `homecheck` **179/179** (94 new rows; failed first: the four classes didn't exist). The 12 old sort rows kept their expected
  answers, only the call changed. The check now runs in one fixed culture (en-US), so `$` and dates read the same everywhere.
- `t_home_same.mjs compare` **4/4**: Home shows the same rows, order and card numbers as before.
- Windows + Android 0 errors.
