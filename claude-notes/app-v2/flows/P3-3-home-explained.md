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
