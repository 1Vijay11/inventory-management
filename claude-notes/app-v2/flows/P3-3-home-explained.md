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

## Step 4 (2026-12-15): the new Home page

Home is rebuilt in the new look (plan §3 A–D). The stat card / column picker sheets come in Step 5; until then the page shows
this device's saved cards and columns (the defaults).

### The page, top to bottom (`Components/Pages/Home.razor`)

1. **Title** "Inventory". While loading: three skeleton cards and a skeleton box (no "Loading...", no spinner).
2. **Stat cards** (`HomeStats.Cards`): this device's cards, in its order, max 6. They arrive 45 ms apart (`ui-stagger`).
   A status card (Low stock / Out of stock / Discontinued) is a **button**: tap = turn that "only" filter on, tap again = off
   (Q-H3). The other cards are plain. Phones show `ShortValue` (money in whole dollars, "$67.1K" from 10,000); Windows shows the
   full `Value` and the hint ("of what's shown" / "in your inventory").
3. **Search box**: filters as you type, no Search button.
4. **Phone:** a **Filters** button next to the search, with a coral count of the filters that are on. It opens
   `HomeFilterSheet`. **Windows:** the **bar** (Categories drop-down, Only chips, Min / Max price, the two Show switches).
   Both are always on the page; `Home.razor.css` hides one of them (768 px is the line, like every other new-look page).
5. **The table** (`Table` + `TableRow` + `StockStepper`), then **Show N more** when there are more rows than the page size.
6. **Empty states:** no products at all = "No products yet" + Add product. Nothing matches = "No matches" + "Clear search and
   filters".
7. **Messages** from another page ("Product saved") are toasts now, not the old Bootstrap boxes.

### What happens when you…

| You… | What runs | Saved where |
|---|---|---|
| type in search | `SetSearch` → `TemporaryFilters.Current.CurrentSearch`, back to the first page | memory only |
| tap a chip / category / type a price | the component writes `TemporaryFilters.Current`, then calls `FiltersChanged` (first page again) | memory only |
| flip a Show switch | `SetShowOutOfStock` / `SetShowDiscontinued` → `SaveLayout()` | this device's layout (works offline) |
| tap a column header | `ApplySort` → `HomeSort.Sort` → `SaveLayout()` | this device's layout |
| tap a row / a product name | `OpenProduct` → `/edit-product/{id}` | — |
| tap a group row / its name | `ToggleGroup` (adds / removes its id in `_openGroupIds`) | memory only |
| tap - or + | `ChangeStockAsync` (below) | the phone's outbox, sent later |
| tap Show more | `_shownLimit += page size` | memory only |

Every redraw works the rows out again from scratch: `CurrentChoices()` gathers the choices from their three homes
(TemporaryFilters, the layout, the account), then `HomeRows.Build` picks the lines, and each cell asks
`HomeColumns.TextFor`. Nothing is cached on the page, so it can never show a stale filter.

### Which lines the table draws (`Services/Home/HomeRows.cs`, new)

- A **shut group** = one group row (name, "3 items", cheapest price, summed stock and value). An **open** group = the group row,
  then its shown products under it (`data-kind="child"`, name indented, a soft fade-in).
- **While searching**, matches show **flat** (design rule): no group rows, and a product in a shut group still shows. Each
  flat match still knows its group's name (for the Subcategory column).
- **Page size** (from Settings, now used: plan Q-R1): the first N rows, where a group counts as 1 and the products under an open
  group don't count; while searching each match counts. `CountAll` says how many there are, so the page knows whether to offer
  "Show more". Search and filters always look at **every** product, not just the shown page.

### Search + filters (`Components/Home/`)

| File | Job |
|---|---|
| `HomeFilterSheet.razor` | The phone's sheet (`Modal`): **Show** (2 switches, this device), **Only** (chips), **Categories** (a chip each, only when categories are on), **Price**. Filters work as you tap; **Done** only closes; **Clear all** clears the filters (not the Show switches). |
| `HomeOnlyChips.razor` | Low stock / Out of stock / Discontinued chips. Used in the sheet and in the Windows bar. |
| `HomePriceRange.razor` | Min / Max boxes. Reads each key with `HomeFilterText.ReadPrice`; not a price = a line under the box ("Type a price, like 12.50") and no limit until fixed; Min over Max = a line saying nothing matches. |

`HomeFilterText` (Services/Home, new) holds their small rules so `homecheck` can test them: `ReadPrice` (empty = no limit, a typed
"$" is fine, the device's own number format, nothing below 0), `PriceProblem`, `ActiveCount` (the coral number).

**Why the chips and price boxes take their values as parameters (B-50):** Blazor only redraws a child component when one of its
parameters changed. At first the chips read `TemporaryFilters` themselves, so tapping the Low stock *card* changed the rows but
the bar's Low stock *chip* stayed off. Now the page (or the sheet) hands them the current values.

`Chip` (Components/UI, new, on `/design` "Choosing"): a round on / off button (`aria-pressed`), tick when on, 44 px tall, never
wider than its box (a long word ends in "…", B-51).

### The table (HOME-3, HOME-4, HOME-7)

- Columns = `HomeColumns.ToShow(layout's keys, HomeColumns.Offered(...))`. `ToTableColumn` turns each into the `Table`'s kind
  (HomeColumns has no UI types, so homecheck can use it). Stock sits in the middle (the stepper), numbers on the right.
- **Sideways scroll (Q-H5):** the table's min-width is the columns' widths added up (`HomeColumns.TableWidth`, passed as a CSS
  variable). Narrower than that, it scrolls sideways inside its own box; the page never does. The **Name column sticks** on the
  left (`position: sticky` in `Home.razor.css`; each cell takes its row's background so nothing shows through).
- **Low / out (HOME-7):** the stepper's number is amber at or under `LowAtFor(product)` (its own level, else the account's;
  0 or none = never amber) and red at 0.
- SKU = a small monospace badge; categories = `Badge` pills; discontinued names are muted grey.

### Stock - and + (`ChangeStockAsync`)

1. The number changes **at once** (StockStepper rule: set it before anything we wait for, or a quick second tap is lost), and the
   product's value and its group's totals are added up again (`SetStock`, `UpdateGroupTotals`).
2. Then it waits its turn (`_stockSaveLock`: one save at a time) and saves through `ProductService.ChangeStockAsync`: on the
   phone at once, sent to the server later. **Works offline.**
3. If the save says no: that one step is put back and a toast says "That change wasn't saved. Try again."

### What Home listens to

Products / categories / subcategories refreshed (background), the layout changed (another device on the profile, or Settings),
the account settings changed (low stock level, categories / subcategories on or off), and **the fields changed** (new in Step 4:
switching Cost on adds its column). Each re-reads what it needs and redraws.

### Checks

- `homecheck` 217/217 (Step 4 rows written first, they failed: no `HomeRows` / `HomeFilterText` / `ShortValue`).
- New `uicheck/t_home_live.mjs page` 47/47 twice, on the dev server: makes 5 throwaway "P33" products in the dev database,
  checks cards, flat search, every filter in the bar and the sheet + its count, the card shortcut, sort + reload, row tap vs +
  tap, stepper colours, group fold, page size 10 + Show more, No matches, phone cards and sheet; deletes them after.
- `t_home_live offline` 3/3 with the dev server stopped (+ works, stays after a reload), then `page-cleanup` with the server
  back: the change reached the server.
- uicheck `home` 4/4 at 390 + 1280, `design` 4/4, `t_cards_live` 21/21, `t_selects_live` 27/27, cssrules, iconcheck;
  Windows + Android 0 errors.

## Step 4b: the Windows filter bar + price slider

You said the first bar was "a mess" (4 kinds of control, wrapping into uneven lines) and the price boxes should be a slider.
The final look, picked over mockups (`app-v2/design/home-toolbar-mockups.html`, option A) and four rounds of your changes:

```
Windows:  [ Search..................... ] [Categories ▾] [Price ▾]  Out of stock (o)  Discontinued (o)   Clear filters
Phone:    [ Search ........ ] [Filters 2]   -> the sheet (Show, Only, Categories, Price slider)
```

- **One bar, as wide as the table.** `.home-tools` holds the search and `.home-bar`; on Windows the search has `flex: 1 1
  240px` so it fills whatever the buttons leave. Under 240 px the buttons wrap below it instead of squashing it.
- **`UI/FilterButton`**: a `Dropdown` whose button is a soft filled pill with an icon in front. `Text` says what's on, `Active`
  turns it coral-soft. The panel's contents are whatever you put inside it; filters work as you tap (no Apply). A long name
  wraps inside the panel instead of making it scroll sideways.
- **Categories ▾** holds the stock choices too (you asked for the old Home's layout): "Only show" Low / Out / Discontinued,
  a line (`.home-bar__line`), then the categories. Its words come from `HomeFilterText.CategoryButtonText`: nothing on =
  "Categories"; one thing = its name; more = "2 filters"; categories switched off = "Stock" (the panel then has stock only).
- **Show** = the two switches right in the bar (they're this device's settings, kept in the layout, not cleared by Clear filters).
- **Price ▾ = `Home/HomePriceSlider`** (also in the phone sheet), built on **`UI/RangeSlider`**: two real `<input type=range>`
  on one track, so each handle works with a mouse, a finger, the arrow keys and a screen reader ("Lowest price" / "Highest
  price"). The handles **push each other** (drag the high one under the low one and the low one comes down with it).
  Left end $0, right end `HomeFilterText.SliderTop` = the dearest price rounded UP to a whole dollar ($1,234.56 -> $1,235),
  so the slider moves in $1 steps. A handle at its end = no limit (`FromSlider` gives null), so the default filters nothing and
  a dearer product added later still shows. Gone: `HomePriceRange` (the two boxes), `ReadPrice`, `PriceProblem`, `StepFor`.
- **Sort headers (every `Table`)**: each pill is at least 96 px with its words in the middle, like the old site, so "SKU" is
  as easy to hit as "Subcategory". **Subcategory can't be sorted**: the list's rows are groups and single products, and
  neither has a subcategory of its own (a group IS one), so every row compared "" and the list never moved.

Checks: `homecheck` 227/227 (slider top, button words, subcategory not sortable: written first, failed first);
`t_home_live page` 66/66 (one bar, panel order, the push both ways, arrow keys, Show switches, slider top = server's dearest
rounded up); uicheck home + design at 390 / 1280; Windows + Android build 0 errors.

### Known and left (for Step 5 / 6 or your test)

- On a phone the default columns (530 px) don't fit, so price and stock need a sideways scroll. Step 5's column sheet fixes it
  your way.
- The table box is at most 70 % of the screen tall and scrolls by itself (the `Table`'s sideways mode).
- The "No products yet" empty state wasn't run live (it needs an account with no products).
- Light / dark / reduce motion on `/home` are Step 6.

## Step 5 (2026-12-15): the two picker sheets + HOME-8

```
Cards row ...                        [✎ Edit]  -> Stat cards sheet
[Search] [Filters]
                                         [⋯]   -> Table columns sheet (+ "Colour low and out-of-stock numbers")
Name ↑  SKU  Price  Stock ...
```

### The pieces
| File | Job |
|---|---|
| `Services/Home/HomePickerRow.cs` | One row of a sheet: Key, Title, On, Locked, CanMoveUp, CanMoveDown |
| `Services/Home/HomePicker.cs` | The rules (plain C#, `homecheck`): `ColumnRows` / `CardRows` (which rows, in what order), `TurnOn`, `TurnOff`, `Move`, `CanTurnOnMore` |
| `Components/Home/HomePickerList.razor` | Draws the rows (shared by both sheets): shown ones with ↑ ↓ and a switch, then "Not shown" |
| `Components/Home/StatCardsSheet.razor` | The Stat cards sheet (at most 6) |
| `Components/Home/TableColumnsSheet.razor` | The Table columns sheet + the HOME-8 switch |
| `Models/Settings/LayoutSettings.cs` | `HomeLayout.MarkStock` (on unless switched off), read as `mark_stock` |
| `Components/UI/StockStepper.razor` | `MarkLevels` (false = no amber / red) |
| Server `layout_settings.py` | One line: `"mark_stock": "yes_no"` in `SECTIONS["home"]`. Without it the server threw the key away, so your other devices would never get the choice. |

### What happens when you flip a switch in a sheet
1. The switch tells `HomePickerList`, which tells the sheet ("this row").
2. The sheet asks `HomePicker` for a **new** list (`TurnOff` removes the key; `TurnOn` adds it at the end). It never changes the
   old list, so the page only changes when the new one is ready.
3. The sheet hands the new list to the page (`SetColumns` / `SetStatCards`). The page keeps it, works the columns out again
   (`RefreshColumns`) and calls `SaveLayout`.
4. `SaveLayout` writes sort, show switches, **columns, stat cards and mark stock** into this device's layout profile and calls
   `LayoutProfiles.SaveSettingsAsync`: saved on the device at once, sent to the server in the background (offline = later).
5. Blazor redraws: the sheet's rows come from the new list (the row jumps to the right place), and the table / cards behind
   the sheet change at the same moment.

↑ / ↓ work the same way with `HomePicker.Move`: the key swaps with the nearest neighbour **you can see**. A key in the saved
list whose field is off (say Cost) has no row and isn't a neighbour; it stays where it is, so switching Cost on again in
Settings brings its column back in its old place. Nothing can go above Name.

### Rules worth knowing
- The sheet lists the shown ones first (saved order), then the others in the fixed order (built-ins, then your own fields).
- Name: always first, switch locked on, no arrows. Stat cards: none locked, at most 6 (`HomeStats.MaxCards`); at 6 the off
  switches grey out and the sheet says "6 at most: turn one off first".
- HOME-8 off = only the colour goes. The "only low stock" filter, the Low / Out cards and the "Low at" column still work.
  The - button still stops at 0.
- **Why two boxes in `HomePickerList` (B-54):** the shown rows and the not-shown rows each sit in their own box. With one box
  and two loops, a row moving from one loop to the other kept its `@key`, Blazor reused the old element and dropped all its
  attributes, so the row fell apart. A key only counts inside its own box, so a row that changes box is just drawn new.

### Checks
`homecheck` 256/256 (29 new rows, failed first: no `HomePicker`); `layoutcheck` 42/42 (4 new `mark_stock` rows, failed
first); server `t_api.py` 34/34 (3 new rows failed first, then the one server line); `t_home_live pickers` 31/31 (the first
run found B-54); `pickers-offline` 3/3 with the dev server stopped + `pickers-back` 2/2 (the change reached the server once it
was back); `t_home_live page` 66/66; uicheck home 390 + 1280; cssrules; iconcheck; Windows + Android build 0 errors.

### Known and left
- On a phone, "Edit" and "⋯" each take a line of their own (Edit under the cards, ⋯ above the table). Your call in Step 7.
- "Another device follows" is checked by changing the layout on the server and reopening Home (like Settings' check), not
  with a real second device.

## Step 5b (2026-12-15): your changes after seeing Step 5

```
Inventory                                   [✎]   <- stat cards sheet (pencil on the title line)
[card][card][card]                                <- any number, in even rows (6 = 3 + 3, 8 = 4 + 4)
[card][card][card]
[Search........] [Categories ▾] [Price ▾] ...
┌ Name ↑   SKU   Price   Stock ...          ⋯ ┐   <- columns sheet: ON the table, its header's top-right corner
```

- **No card limit, even rows.** `HomeStats.CardsPerRow(count)`: up to 5 = one row; more = the fewest rows of at most 5, shared
  out evenly (6 -> 3 a row, 7 -> 4 + 3, 8 -> 4 + 4, 11 -> 4 + 4 + 3). The page writes it into the cards' style
  (`--home-card-cols`) and the grid uses it. Same rule on phone and Windows (your pick). With 4 or more in a phone row the
  box gets `home-cards--tight`: less room at the card's sides, a 15 px number, and the label may use two lines.
  `MaxCards`, `CanTurnOnMore` and the "6 at most" line are gone.
- **Pencil beside the title** (`.home-head`: title left, pencil right). Nothing sits between the cards and the filter bar.
- **⋯ on the table.** It's placed over the table box's top-right corner (`.home-table__more`, `position: absolute`), not inside
  the part that scrolls, so it never scrolls away. It has the table's own background with a short fade on its left, so a
  header sliding under it doesn't show through. The last header has extra room on its right.
- **Name moves.** `HomeColumns.ToShow` puts Name where it's saved (first only when it's missing). In the sheet Name has
  arrows; only its switch is locked. `HomePicker.Move` has no "locked key" any more. The sticky column is simply
  **whichever column is first** (`th:first-child`), so with SKU first, SKU stays in sight while scrolling sideways.

Checks: homecheck 262/262 (new rows failed first); `t_home_live pickers` 36/36 (⋯ inside the header, pencil on the title
line, Name ↓ then SKU is the stuck column, 6 = 3 a row, a 7th card = 4 a row); `page` 66/66 (after resetting the dev server's
request limit, B-44); uicheck home 390 + 1280; cssrules; iconcheck; Windows + Android build 0 errors.

Known: with 5 cards in one phone row, a long label breaks inside the word ("Disconti / nued"). Everything else fits.

## Step 6 (2026-12-16): clean-up + light / dark / reduce motion

**Old Home styles out of `app.css`.** `app.css` holds TWO copies of the old styles (the second, older copy wins; see the note in
the file). Both copies had a "Home Page" section. A rule went only when **every** class it names is used by no page or
component any more (searched in every `.razor`, `.cs`, `.js` and `.html` file, as a whole class name). 51 rules out of each
copy, 768 lines: `stat-card*`, `filter-bar` (search, input, button, badge, menu, apply, search button, toggle label),
`table-card` (and the table rules hanging under it), `th-btn--static`, `export-btn`, `product-row`, `discontinued-pill` /
`-row`, `product-link--discontinued`, `price-cell`, `stock-control` / `-btn` / `-value`, `category-tag`, `empty-state*`.
Comments left with nothing under them went too. Nothing else in the file changed (the diff is deletions only).

**What stays, and why:** these old classes are still used by pages not in the new look yet, so they stay until those pages move:
- Add / Edit Product: `dashboard-title`, `dashboard-subtitle`, `filter-bar__toggle` (+ `-track`, `-thumb`: their old switch),
  `existing-item__edit-input`, `existing-item__save`.
- Market Detail (+ `SoldRowsList`, Market Dashboard): `table-head`, `th-btn`, `th-sort-indicator`, `th-dropdown-*`,
  `product-link` (+ `--indented`), `sku-badge`, `subcategory-*`.
The section's heading now says this ("Old Home page styles: what is left").

**Looks.** Home already used only tokens (colours) and the shared timings (`--dur-press`, `--dur-small`, `--dur-page`), which
reduce motion sets to 0; the group fold-open animation is also switched off by hand under reduce motion. So no CSS change was
needed for dark or reduce motion; the checks below prove it.

**uicheck learned to check any page in dark / reduce motion.** Before, `--dark` / `--reduce-motion` only worked on `/design`
and `/settings` (the pages with Look controls). Now, for any other page (e.g. `home`), it opens `/settings`, sets the Look with
the real controls (writing down what it was), opens the page, checks it, then goes back to `/settings` and puts the Look back.

Checks: uicheck `home` at 390 + 1280 in light (4/4), dark (5/5, including "the screen behind the page is the theme's page
colour"), reduce motion (4/4) and dark + reduce motion (5/5), plus my own look at the dark + light screenshots;
`t_home_live page` 66/66, `pickers` 36/36; cssrules; iconcheck (78 uses); Windows + Android build 0 errors.

## Branch review (2026-12-16): one reviewer on the branch diff, before the merge

**Fixed (Important):**
- **B-55, the server's list limit.** The server allowed 30 items per settings list; the columns list can now be 14 built-ins +
  30 own fields. Over 30, the server refused the whole layout save, so every later layout change stayed on this device.
  Now: the limit is 60 (`layout_settings.py`), and every Home save first drops the columns of fields that no longer exist
  (`HomePicker.DropMissingFields`). A field that's only switched OFF keeps its column (so it comes back in its place); if the
  field list couldn't be read (empty), nothing is dropped.
- **B-56, sort inside groups.** `HomeSort.Sort` now also sorts each group's own products with the same rule (into a new list).
  While searching, `HomeRows.Build` collects every match (standalone + inside groups), sorts them as ONE list
  (`HomeSort.SortFlat`), and only then cuts to the page size, so the cheapest match is on the first page wherever it sits.
  That's why `Build` now takes the sort key and the offered columns.

**Known and left (Minor, written down for later):**
1. While searching, the "Products" card counts a group as 1 though the table shows its matches one by one.
2. Out / Low cards skip discontinued products (Q-H1), but the "only out / low" filter doesn't: with Show discontinued on, the
   card can say 3 and the tap list 4.
3. A group row's stock / value / cheapest price are over ALL its products, while "N items" counts only the shown ones.
4. A category picked in the filter that was renamed / deleted on another device stays picked (hides everything; Clear
   filters fixes it).
5. ↓ on Name does nothing if an old profile's list has no "name" in it.
6. The stuck (sticky) column is whichever column is first, not always Name (the CSS comment still says Name).
7. The 96 px sort pill makes 90 px columns ("Low at", own number fields) a bit wider than planned.
8. Two quick picker taps can briefly show the older list (a reload after the first save); the next reload fixes it.
9. With no stat cards at all, an empty gap is left where they were.

Checks after the fixes: homecheck 270/270, `t_api.py` 36/36, `t_home_live page` 66/66, `pickers` 36/36; Windows build 0
errors; Android 0 errors (built into a scratch folder: Visual Studio held a file in the normal one).

