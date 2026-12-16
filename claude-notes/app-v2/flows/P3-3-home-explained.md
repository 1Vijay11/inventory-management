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
