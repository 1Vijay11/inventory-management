# Project Status

*Last updated: 2026-12-18 (3.4 Step 7)*

## ▶ Now (2026-12-18): 3.4 Add / Edit Product, Step 7 ✅ (clean-up + looks) on `v2/p3-4-add-edit-product`
`app.css` 5,269 → 2,589 lines: every class nothing uses is gone, in 3 commits (old product pages, old bar / menu / footer, old
stats bits). New check `uicheck/cssdiff.mjs` (computed styles of 14 pages, 390 / 1280, light / dark, before vs after): 56/56
the same after all three. It caught one real mistake (B-64, fixed). Top bar + phone menu upright (no italics). Your title
change kept. Accent idea 1 tried and reverted (in the history). B-63 written down (market live dot ignores reduce motion).
Checks: cssdiff 56/56; uicheck add-product, edit-product, Categories tab at 390 / 1280 in light, dark and reduce motion all
pass; cssrules; iconcheck 97/0; Windows + Android 0 errors.
**Merged into main 2026-12-18** (`3f0ec22`): one reviewer on the branch diff found nothing serious (B-65, B-66 written down). Your phone + Windows app test (Step 8) can still happen on main.
**Next:** the next step of the master plan (`app-v2/06-master-plan.md`), in a new chat.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 6 ✅ (DATA-5 price sheet) on `v2/p3-4-add-edit-product`
On Edit Product, a new price on a product that shares its subcategory with others opens "Change the other prices too?":
the list of products that would change (old price crossed out), "Only this one" / coral "Change all 4". ✕ / Escape =
Cancel. "Change all" saves this product, then each other one's price as a normal update (outbox, works offline), then a
Home toast "Saved 4 products at $6.00." New `Components/Products/PriceForAllSheet.razor`; `SubcategoryPrices` got the
sheet's words + toast; `EditProduct.razor` Save split into ask / save this / save others. uicheck got `--fill`.
**B-62** written down (one timing miss in the `edit` check; passed on the next run).
Checks: productformcheck 89/89 (failed first), `t_productform_live price-all` 30/30 (failed first), `price-all-offline`
3/3 + `price-all-back` 2/2, `edit` 52/52, `add` 35/35, `design` 58/58; uicheck sheet 390 / 1280 light + dark; cssrules;
iconcheck; Windows + Android 0 errors.
**Next (Claude):** Step 7, clean-up + looks (old rules out of `app.css`, light / dark / reduce motion): design into the
plan first, for your OK.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 5 ✅ (Edit Product rebuilt) on `v2/p3-4-add-edit-product`
`/edit-product/{id}` is on the shared `ProductForm`: the product's name as the title, Photo & description → Add pattern →
Product details → More fields, "Save changes" (coral) + "Delete product". The photo and patterns are still sent at once;
removing either, and deleting the product, ask in a sheet (Q-S8, Q-S9). Toasts instead of the red / green lines, a Home
toast after Delete. Phones: only Save sticks to the bottom, Delete is at the end of the page (both in the bar wrapped).
`EditProduct.razor` 1,004 → 607 lines + new `EditProduct.razor.css`; `ProductFormFields.MoreFields` deleted.
Bug **B-61** written down (a rate-limited change freezes background refreshes, like B-60; hit after a day of live tests).
Checks: `t_productform_live edit` 52/52 (failed first), `edit-offline` 3/3 + `edit-back` 3/3, `design` 58/58, `add` 35/35,
`tabs` 8/8, `names` 32/32; productformcheck 80/80, data-2 formcheck 23/23; uicheck edit-product 390 / 1280 light + dark;
cssrules; iconcheck; Windows + Android 0 errors.
**Next (Claude):** Step 6, the DATA-5 "change the other prices too?" sheet: design into the plan first, for your OK.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 4 ✅ (Categories / Subcategories tabs) on `v2/p3-4-add-edit-product`
Both tabs are one new component, `Components/Products/NameListEditor.razor`: "New category" + Add (Enter too), then one row
per name (1 per line on phones, 2 on Windows: FIX-7) with "12 products" under the box, a ✓ only once the name changed, and
a trash button that asks in a sheet first (Q-P4). Deleting a subcategory the server has says it deletes its products, on
the button too (Q-S6). Add = toast + the box empties (Q-S7). Rules in `Services/Products/NameListRows.cs`. The page keeps its
checks and service calls; `AddProduct.razor` 768 → 565 lines (no more JS confirm box). uicheck got a `--click` option.
Bugs: **B-59** (new rows only showed after a refresh) found + fixed; **B-60** written down (one refused change in Sync
Issues stops every background refresh).
Checks: productformcheck 80/80 (16 new rows failed first), `t_productform_live names` 32/32 (failed first), `names-offline`
3/3 + `names-back` 4/4, `tabs` 8/8, `design` 58/58, `add` 35/35; uicheck Categories tab 390 / 1280 light + dark; cssrules;
iconcheck; Windows + Android 0 errors.
**Next (Claude):** Step 5, Edit Product rebuilt (+ delete sheet, toasts): design into the plan first, for your OK.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 3 ✅ (Add Product's Product tab) on `v2/p3-4-add-edit-product`
`/add-product` is in the new look: title "Add product", the Phase 2 tab strip (no CSV tab; Categories / Subcategories only
when on), the shared `ProductForm` (+ `PhotoPicker`, `PatternEditor`, `PatternRow`), one coral "Add product" button (sticks
to the bottom on phones), toasts instead of alert boxes. `AddProduct.razor` 1,256 → 768 lines (the old Categories /
Subcategories tabs are still inside: Step 4). New `AddProduct.razor.css`. Edit Product untouched.
Also: Home's "Inventory" title is the normal text colour again (your ask).
Checks: `t_productform_live add` 35/35 (failed first on the old page: 1/2), `tabs` 8/8, `add-offline` 2/2 (server stopped)
+ `add-back` 5/5 (product, photo, link reached the server), `design` 58/58; uicheck add-product 390 / 1280 light + dark;
productformcheck 64/64; cssrules; iconcheck; Windows + Android 0 errors. Bug **B-58** written down (a damaged PNG passes
the app's check, the server refuses it later).
**Next (Claude):** Step 4, the Categories / Subcategories tabs (FIX-6, FIX-7, delete sheet): design into the plan first.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 2 ✅ (shared form pieces) on `v2/p3-4-add-edit-product`
On `/design` ("Product form"), not yet on the real pages: `ProductForm`, `CategoryPicker`, `PhotoPicker`, `PatternEditor`,
`PatternRow` (`Components/Products/`), `FieldEditor` restyled (the old pages' More fields already show the new boxes).
`ProductFormValues` + `ProductFormChecks` (the 5 checks both pages repeated). Q-S1: date = the system's calendar
(`TextFieldType.Date`); Q-S2: checks moved now. `Segmented` can show icons. 6 Lucide icons added. Bug **B-57** (dark date icon)
found + fixed.
Checks: productformcheck 64/64 (new rows failed first), `t_productform_live design` 58/58, uicheck design 390 / 1280 light +
dark, `t_settings_live design` 42/42 + `device` 26/26, cssrules (+ Components/Products), iconcheck, Windows + Android 0 errors
(Android built into a scratch folder: Visual Studio holds `obj/.../android`).
**Next (Claude):** Step 3, Add Product's Product tab rebuilt with these pieces (design written into the plan first, then your OK).

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 1 ✅ on `v2/p3-4-add-edit-product`
Nothing visible yet. New in `Services/Products/`: `ProductFormLayout` (+ `ProductFormChoices`, `ProductFormSection`): which
sections / boxes the form shows and in what order (Add: details, more, photo, patterns; Edit: photo, patterns, details, more;
switched-off fields gone; same "never downloaded" fallback as `FieldService.IsOn`). `SubcategoryPrices` (DATA-5): who's in the
same subcategory, when to ask, who needs changing, the price-only update. Today's behaviour of both pages (24 items) written into
the new flow doc `app-v2/flows/P3-4-add-edit-product-explained.md`. Check `minitests/p3-4/productformcheck` failed first, now
42/42. Windows + Android 0 errors.
**Step 2's design** is written in the plan ("Step 2 in detail"): `ProductFormValues` + `ProductFormChecks` (the 5 checks both
pages repeat, moved to one place), `ProductForm`, `CategoryPicker`, `FieldEditor` restyled, `PhotoPicker`, `PatternEditor`,
`PatternRow`, a `/design` section; 2 questions (Q-S1 date box, Q-S2 checks move now).
**Next (you):** OK Step 2's design (or change it). Then I build it, `productformcheck` rows failing first.
Also done: Home + Settings titles now use the theme's text colour (`--color-accent-text`), your call; uicheck home + settings pass.

## ▶ Now (2026-12-16): 3.4 Add / Edit Product, Step 0 (mockups) ✅, on `v2/p3-4-add-edit-product`
Plan `app-v2/features/P3-4-add-edit-product-plan.md` (your "continue" = all picks Q-P1…Q-P7). Mockups:
`app-v2/design/product-form-mockups.html` (Add form, Categories tab, Edit + the DATA-5 price sheet, delete sheets; phone +
Windows, light + dark). Check `minitests/p2/uicheck/check-product-mockups.mjs` 17/17 (2 failed first: a real mockup bug, the ✓
always showing, and a wrong selector in the check). No app code yet.
**Round 2 (your changes, same day):** old page look, new Add order, Edit like before, photo hover, fields off = gone.
Rounds 3 + 4 (pill / tab colours, old icons, coral title): you said "looks much better". Step 1 design written into
the plan ("Step 1 in detail"). **Next (you):** OK Step 1's design. Then Step 1 (today's behaviour listed + `ProductFormLayout` +
`SubcategoryPrices`, `productformcheck` failing first).

## ▶ Now (2026-12-16): 3.3 Home page merged into main ✅ (not pushed)
You said go ahead after Step 7. One reviewer read the branch diff: no Critical, 2 Important fixed (**B-55**: the server's
30-item list limit could refuse every layout save once the columns list grew; now 60, and columns of deleted fields are dropped
on save. **B-56**: products inside a group, and the flat search list, ignored the sort). 9 Minor written down (flow doc
"Branch review"). Checks: homecheck 270/270 (new rows failed first), `t_api.py` 36/36, `t_home_live page` 66/66, `pickers`
36/36; Windows + Android 0 errors.
**Next:** the next phase in `app-v2/README.md` (plan first). Pushing to GitHub waits for your OK.


## ▶ Now (2026-12-16): 3.3 Home, Step 6 ✅ (clean-up + looks), on `v2/p3-3-home`
**Clean-up:** old Home styles out of `app.css`: 51 rules from each of its two copies (768 lines, deletions only), only rules
whose every class nothing uses any more. Kept (still used by Add / Edit Product and Market Detail): `dashboard-title`,
`filter-bar__toggle*`, `existing-item__*`, `table-head`, `th-*`, `product-link`, `sku-badge`, `subcategory-*`.
**Looks:** no change needed. uicheck now sets dark / reduce motion on any page via `/settings` (and puts the Look back).
**Checks:** uicheck `home` 390 + 1280 × light 4/4, dark 5/5, reduce motion 4/4, dark + reduce motion 5/5 (screenshots looked
at); `t_home_live page` 66/66, `pickers` 36/36; cssrules; iconcheck; Windows + Android 0 errors.
**Next (you): Step 7, your app test** of `/home` (phone + Windows). Then one reviewer on the branch diff, fixes, merge.


## ▶ Now (2026-12-15): 3.3 Home, Step 5b ✅ (your changes to Step 5), on `v2/p3-3-home`
No card limit, rows kept even (`HomeStats.CardsPerRow`: 6 = 3 + 3, 8 = 4 + 4, same on phone); stat cards pencil on the
title line; ⋯ on the table's header corner; Name moves like any column (always shown; the first column is the stuck one).
Checks: homecheck 262/262, `t_home_live pickers` 36/36, `page` 66/66, uicheck 390 + 1280, cssrules, iconcheck, Windows +
Android 0 errors. Known: 5 cards in a phone row break "Discontinued" inside the word.
**Next:** Step 6 (clean-up + light / dark / reduce motion), 7 your app test, one reviewer, merge.

## ▶ Now (2026-12-15): 3.3 Home, Step 5 ✅ (picker sheets + HOME-8), on `v2/p3-3-home`
**Built:** "Edit" under the stat cards opens **Stat cards** (switch per card, ↑ / ↓, at most 6); "⋯" above the table opens
**Table columns** (switch per column, Name locked first, ↑ / ↓, and "Colour low and out-of-stock numbers" = HOME-8). Every tap
saves at once in this device's layout (works offline). New: `Services/Home/HomePicker` + `HomePickerRow`,
`Components/Home/HomePickerList`, `StatCardsSheet`, `TableColumnsSheet`; `HomeLayout.MarkStock`; `StockStepper MarkLevels`.
**Server:** one line, `"mark_stock": "yes_no"` in `layout_settings.py`. Design written first in the plan ("Step 5 in detail");
my calls in decisions-log. Bug **B-54** found + fixed (a row moving between "shown" and "not shown" fell apart).
**Checks:** homecheck 256/256, layoutcheck 42/42, `t_api.py` 34/34 (new rows failed first each time); `t_home_live pickers`
31/31, `pickers-offline` 3/3 (server stopped) + `pickers-back` 2/2, `page` 66/66; uicheck home 390 + 1280; cssrules;
iconcheck; Windows + Android build 0 errors. Your Windows layout is back to its 8 columns + 3 cards. Dev server restarted from
my session (running).
**Next:** Step 6 (clean-up: old Home CSS out of `app.css`, light / dark / reduce motion on `/home`). Then 7 your app test,
one reviewer on the branch, merge.

## ▶ Now (2026-12-15): 3.3 Home, Step 4b ✅ (the Windows filter bar + price slider), on `v2/p3-3-home`
You said the Windows bar was "a mess" and asked for a price slider; then settled the look over mockups + 4 rounds of changes.
**Built:** Windows = ONE filter bar as wide as the table: the search fills the row, then [Categories ▾] [Price ▾] and the two
Show switches. Categories ▾ = Only show (Low / Out / Discontinued), a line, then the categories (like the old Home); its words
say what's on ("Out of stock", "2 filters"). Price ▾ = a two-handle slider, $0 to the dearest price rounded up to a whole
dollar, $1 steps; the handles push each other, never cross. Buttons = soft filled pills with a coral icon (tag, round $). The
phone's Filters button got the same look; its sheet uses the slider. Subcategory can't be sorted any more (it did nothing).
Sort headers (every table): even 96 px pills, words centred, like the old site's.
New: `UI/FilterButton`, `UI/RangeSlider`, `Home/HomePriceSlider` (replaces `HomePriceRange`, deleted). Icons `tag`,
`circle-dollar-sign`. Mockups: `app-v2/design/home-toolbar-mockups.html`.
**Checks:** homecheck 227/227; `t_home_live page` 66/66 (rewritten for the bar; it now starts by clearing a stopped run's
leftovers and waits for THIS run's products); uicheck home + design 390 / 1280; cssrules; iconcheck; t_cards_live 21/21;
t_selects_live 27/27; Windows + Android build 0 errors.
**Next:** Step 5 (picker sheets for cards + columns, HOME-8 `home.mark_stock`). Then 6 clean-up / looks, 7 your app test,
one reviewer on the branch, merge.

## ▶ Now (2026-12-15): 3.3 Home page, Step 4 ✅ on `v2/p3-3-home`
**Home is in the new look.** Stat cards (status cards are buttons = the "only" filter, Q-H3; phones show "$67.1K"), search as
you type, phone = Filters button + sheet (Show / Only / Categories / Price, count badge, Clear all, Done), Windows = one bar,
the table (`Table` + stepper, row tap = Edit, name is a button, groups fold open, flat matches while searching, Name stuck on
the left, sideways scroll in its own box, amber / red numbers), page size from Settings + Show more, No matches / No products
empty states, toasts instead of the old alert boxes. New: `HomeRows`, `HomeFilterText`, `Chip` (+ `/design`),
`Components/Home/` (sheet, chips, price boxes), `StatCard ShortValue`, icons `search` + `sliders-horizontal`.
Bugs found and fixed: B-50 (chips didn't redraw after a card tap), B-51 (long category chip widened the sheet), B-52 (big money
cut off on phone cards). Checks: `homecheck` 217/217 (new rows failed first), `t_home_live page` 47/47 twice, `offline` 3/3 +
the change reached the server after it came back, uicheck `home` 390 + 1280, `design`, `t_cards_live` 21/21, `t_selects_live`
27/27, cssrules, iconcheck; Windows + Android 0 errors. (I stopped and restarted the dev server for the offline run; it's running
again, now from my session.) Flow doc Step 4 section; decisions-log "Step 4" lists my calls.
**Next (Claude):** Step 5, the stat card + table column picker sheets + HOME-8 (`home.mark_stock`, the one server line).

## ▶ Now (2026-12-15): 3.3 Home page, Step 3 ✅ on `v2/p3-3-home`
You OK'd the Step 3 design (picks Q-H8…Q-H11). New in `Services/Home/`: `HomeColumn` + `HomeColumns` (14 built-in columns + your
own fields; offered only when their field is on; Name always first; each cell's text; widths for sideways scroll),
`HomeStatCard` + `HomeStats` (10 cards; totals follow search + filters, status counts count everything, discontinued not
counted low / out, "—" with no costs, at most 6). `HomeSort` sorts by any column (empty values last both ways; `skuOn` gone:
a column not offered = by name). Nothing visible changed yet. Checks: `homecheck` 179/179 (failed first), `t_home_same`
4/4; Windows + Android 0 errors. Flow doc Step 3 section.
**Next (Claude):** Step 4, the new Home page (§3 A–D, default columns / cards, no picker sheets yet) + `t_home_live` "page".

## ▶ Now (2026-12-15): 3.3 Home page, Step 2 ✅ on `v2/p3-3-home`
Home's search / filters / sort moved out of `Home.razor` into `Services/Home/HomeFilter.cs`, `HomeFilterChoices.cs`,
`HomeSort.cs` (same rules; equal values now always in name order). New memory-only filters ready for the sheet: only low stock,
min / max price (`TemporaryFilterSettings`, cleared by `Reset`). Home reads the account's low stock level (+ its `Changed` event).
Checks: `homecheck` 85/85 (failed first), new `t_home_same.mjs` 4/4 (old app vs new app: same rows, same order, same cards);
Windows + Android 0 errors. Flow doc Step 2 section.
**Next (Claude):** Step 3, `HomeColumns` + `HomeStats`. Exact design now written into the plan ("Step 3 · HomeColumns +
HomeStats", sections 3a–3e, picks Q-H8…Q-H11). **Waiting for your OK before any code.**

## ▶ Now (2026-12-15): 3.3 Home page, Step 1 ✅ on `v2/p3-3-home` (plan `app-v2/features/P3-3-home-page-plan.md`, all picks)
Nothing visible yet. Home's list (`ProductListItem`) now carries the DATA-2 fields (low stock level, cost, colour, size, date
added, own field values), copied by `ProductListBuilder`. New `Services/Home/StockLevels.cs`: the one low / out of stock rule
(low = `0 < stock ≤ level`, own level else the account default; group rows never). New C# check `minitests/p3-3/homecheck`:
failed first (no class), now 35/35. Windows + Android 0 errors. Flow doc `app-v2/flows/P3-3-home-explained.md`.
**Next (Claude):** Step 2, `HomeFilter` + `HomeSort` moved out of Home.razor (checks written against today's behaviour first),
then only-low + price range.

## ▶ Now (2026-12-15): 3.2 Settings page merged into main ✅ (not pushed)
You said Step 7a looks good. One reviewer read the branch diff: no Critical, 2 Important fixed (B-48: a background reload
finishing in the middle of a save could undo it; B-49: a field switch after two quick taps offline showed the wrong side and
leaked to the product forms; its check failed first), Minor #1 fixed, 8 Minor written down (flow doc "Known and left").
Checks: `t_settings_live` offline 11/11 twice, account 27/27, device 26/26, fields 39/39, design 42/42, `t_fields_live` 20/20;
Windows + Android 0 errors. Still open to watch: B-41 (logo slow to show, seen twice), B-42, B-43.
**Next:** Phase 3.3 (Home), plan first (see `app-v2/README.md`). Pushing to GitHub waits for your OK.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 7a ✅ (your app test, round 1) on `v2/p3-2-settings`
From your test: **B-46 fixed** (a select list inside a sheet, e.g. the new field's Kind, couldn't scroll to its end: it now
opens in place and the sheet is the only scroll box; CSS only, all selects in sheets). **Home sort / show out of stock /
show discontinued left Settings** (Home has them). **One "Layout" group**: Matches ▸, brand colour, Appearance, Reduce
motion, page size, rename / new / delete (the theme was already saved per layout; now the page shows it).
Checks: `t_settings_live fields` 39/39 (the new B-46 rows failed first), `device` 26/26 twice (B-47, a test-only fix),
`offline` 9/9 (server stopped and started again), `account` 27/27, `design` 42/42, `t_selects_live` 27/27,
`settingstextcheck` 52/52, uicheck `settings` light + dark at 390 + 1280; Windows + Android 0 errors.
**Next (you):** look at `/settings` again (anything else from your test?). Then one reviewer on the branch diff, fixes, merge.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 6 ✅ on `v2/p3-2-settings`
Clean-up: `SettingsTemp.razor` deleted (`/settings-temp` = "nothing at this address"); `/design` has no link now. No
`app.css` rule was freed (the old page only used Bootstrap); the ~95 old unused classes wait for the Bootstrap removal (Q-C1).
`uicheck --dark / --reduce-motion` now work on `/settings` (real Look controls, put back afterwards).
**B-45 fixed:** in dark mode the screen behind `/settings` and `/design` stayed white (Bootstrap's `<body>`). New rule in
`ui.css`: `body:has(.ui-screen)` takes the theme's page colour; pages in the new look put `ui-screen` on their outer box.
(Light mode: `/settings` now sits on soft cream instead of white.) New dark-only uicheck check failed first, now passes.
Checks: uicheck `settings` 390 + 1280 × light / dark / reduce motion / dark + reduce motion all pass (4/4 light, 5/5 dark),
`design` light + dark, `t_settings_live account` 27/27 (one earlier run 26/27: **B-41 logo seen a 2nd time**), `fields` 33/33,
cssrules, iconcheck; Windows + Android 0 errors. Flow doc Step 6 section.
**Next (you): Step 7, your app test** of `/settings` (B-41, B-42, B-43 to look at). Then one reviewer on the branch diff,
fixes, merge.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 5 ✅ on `v2/p3-2-settings`
`/settings` gained **Product fields** (new `Components/Settings/ProductFieldsGroup.razor`): one row per field (name + kind +
"Built-in" opens its sheet; a switch on the right turns it on / off at once), "Add a field" at the end. The sheet: rename,
options (pick lists, one per line), Move up / down (save at once, off at the ends), Delete for your own fields (the same
sheet asks first, with the product count). A bad name / options show under their box; offline = toast, sheet stays open.
The "More settings" row is gone (the old `/settings-temp` page still exists until Step 6). New: `Switch` `AriaLabel` mode
(words-less), `TextFieldType.LongText`, both on `/design`; `FieldService.CheckLabel` / `CheckOptions` now public.
Checks: `t_settings_live fields` 33/33 twice, `design` 42/42, `account` 27/27, `offline` 9/9 twice (server stopped),
`t_fields_live` 20/20, uicheck `settings` 4/4 at 390 + 1280, cssrules, iconcheck; Windows + Android 0 errors.
New bugs: **B-43** (phone: a toast covers the lowest box of an open sheet for a few seconds; open, your call) and B-44
(dev server's 1,000 / hour limit hit by test runs; not an app bug). Flow doc Step 5 section.
**Next (Claude):** Step 6, clean-up (delete `SettingsTemp.razor`, unused `app.css` rules) + light / dark / reduce motion checks.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 4 ✅ on `v2/p3-2-settings`
`/settings` gained **Look** (8 swatches + your own colour, Automatic / Light / Dark, Reduce motion) and **This device's
layout** (Matches ▸ sheet = link this device, Rename / New sheets, Home sort, show out of stock / discontinued, page size,
Delete with a sheet that asks first). Works offline (saved in this device's layout profile, sent later); make / rename /
delete need the internet. No profile yet (id 0): changes show but aren't kept, with a note. The theme goes on the page
first, then saves. **B-29 fixed**: a save writes only the settings column (`LayoutCacheWrites`).
Checks: `layoutcheck` 38/38 + `settingstextcheck` 52/52 (both failed first), `t_settings_live device` 24/24 twice,
`account` 27/27, uicheck `settings` 4/4 at 390 + 1280; Windows + Android 0 errors. New bug B-42 (dimmed page once after a
sheet closed, not reproduced). Flow doc Step 4 section.
`t_settings_live offline` 7/7 twice (server stopped): Look still changes offline and stays after a reload; rename says it
needs the internet. Server started again: the queued change was sent within ~40 s (server's `updated_at`).
**Next (Claude):** Step 5, Product fields group + field sheet.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 3 ✅ on `v2/p3-2-settings`
New `Components/Pages/Settings.razor` (+ `.razor.css`) at `/settings`: **Business** (logo, business name, your name, business
type) and **Inventory** (use categories, use subcategories, low stock level). Saves as you go (no Save buttons); offline =
the change goes back + the AD-2 toast; a refused value stays in its box with the reason under it; one save at a time (a
second change waits, never dropped). The old page moved to `/settings-temp` (opened by a temporary "More settings" row)
until Steps 4-5. New `SettingsText.ReadLowStock` / `LowStockText` (`settingstextcheck` failed first, now 40/40).
Checks: `t_settings_live account` 27/27 twice (dev server), uicheck `settings` 4/4 at 390 + 1280 (light), cssrules,
iconcheck; Windows + Android 0 errors. Bugs B-40 (fixed), B-41 (seen once, not reproduced). Flow doc Step 3 section.
`t_settings_live offline` 4/4 twice (dev server stopped by the user): switch flips back + toast, typed name goes back,
bad low stock still refused under the box. Dark / reduce motion on `/settings` are checked in Step 6.
**Next (Claude):** Step 4, Look + This device's layout (+ B-29).

## ▶ Now (2026-12-15): 3.2 Settings page, Step 2 ✅ on `v2/p3-2-settings`
The small text helpers moved out of the old Settings page into `Services/offline/SettingsText.cs` (`KindChoices`, `KindName`,
`OptionsFromText`, `ProductCount`), with no change in what they do; `SettingsTemp.razor` now calls them. New C# check
`minitests/p3-2/settingstextcheck`: failed first (no class), now 24/24. Windows + Android 0 errors.
**Next (Claude):** Step 3, the new `Settings.razor` (same `/settings` address) with Business + Inventory, and `t_settings_live`
part "account" on the dev server.

## ▶ Now (2026-12-15): 3.2 Settings page, Step 1 ✅ on `v2/p3-2-settings` (plan `app-v2/features/P3-2-settings-page-plan.md`)
New in `Components/UI/`: `Switch` (whole row flips it, role=switch), `SettingsGroup` + `SettingsRow` (grouped list, lines
between rows, 3 row shapes), `Segmented` (Automatic / Light / Dark as a radio group), `SwatchPicker` (8 swatches + "Your own
colour" = the device's colour picker). `ThemePalette.SwatchName` gives the swatches names for screen readers. All shown on
`/design` (#ds-settings); the real `/settings` page is unchanged so far. Checks: `t_settings_live design` 39/39 twice, uicheck
`/design` 4/4 at 390 + 1280 light / dark / reduce motion, cssrules, iconcheck, themecheck 85/85, t_theme_live 13/13; Windows +
Android 0 errors. Two bugs seen in screenshots and fixed with a check each (B-38 "Appea / rance", B-39 + on its own line).
Flow doc `app-v2/flows/P3-2-settings-explained.md`.
**Next (Claude):** Step 2, `SettingsText` + C# `settingstextcheck` (fails first).

## ▶ Now (2026-12-15): 3.1 merged ✅ · 3.2 Settings page: plan APPROVED (all picks), Step 1 next on `v2/p3-2-settings`
You looked at 3.1 and said it's fine. One reviewer read the branch diff and found no Critical or Important problems. Two small fixes, each with a failing check first:
B-35 (an emoji counted as 2 in the length tick; `passwordrulecheck` 48/50 → 50/50) and B-36 (the bold email under the card title
wasn't styled). B-37 is known and not fixed. Windows + Android 0 errors; merged into main (not pushed).
**Next (Claude):** Step 1 of `app-v2/features/P3-2-settings-page-plan.md` (Switch, SettingsGroup / SettingsRow, Segmented,
SwatchPicker on `/design` + `t_settings_live.mjs` part "design"). You OK'd all picks; you may change things once you see the page.

## ▶ Now (2026-12-15): Phase 3.1 auth pages built on `v2/p3-1-auth-pages` (plan `app-v2/features/P3-1-auth-pages-plan.md`)
Steps 1–6 ✅. Login, Signup, Verify, Forgot, Link Google, Accept Terms in the new look: new `AuthCard` + round `Checkbox`,
`PasswordRules` (DS-14 live ticks, same answers as the server), eye on every password box (DS-15), 6 code boxes (FIX-2), code sent
on the 6th digit (Q-A1), small checks under their box (Q-A2), no "6-digit" (Q-A3), no footer line (Q-A4), logo on the card (Q-A5).
Sign-in logic unchanged. `login-*` CSS gone from `app.css`. Checks: `passwordrulecheck` 44/44, `t_auth_live design` 19/19,
`t_auth_live pages` 42/42 twice (real sign-up, codes, reset, sign-in on the dev server), `t_fields_live` 20/20, uicheck on
`/design #ds-auth` light / dark / reduce motion / 1280; Windows + Android 0 errors. Flow doc `app-v2/flows/P3-1-auth-pages-explained.md`.
New bug-log rows B-32 (title outline, fixed), B-33 ("Invalid credentials" wording, open), B-34 (minimised window stops live checks).
**The Debug app is signed in as a throwaway test account (`p31_…`): sign out and back in as Jayden** (code in the runserver window).
**Next (you): the app test (plan Step 7)**: Accept Terms both versions, Google + Link Google on Android, code auto-fill on the
phone, a real sign-up. Then one reviewer on the branch diff, fixes, merge.

## ▶ Now (2026-12-14): Phase 2 Task 14 ✅ (FIX-1, plain words). **Phase 2 is done.**
Branch `v2/fix-1-messages`. New `Services/App/FriendlyMessages.cs`: every "no" from the API and every "no internet" goes
through it, so you never see "server", "HTTP", "cache", "sync" or a number like 404. The log keeps the numbers ("status 500").
`minitests/p2/messagecheck` (C#): failed first (no FriendlyMessages), now 70/70 (4 rows added after review + your server_error choice), and it also scans the app's code for any
sentence with a banned word left over (0). Windows + Android 0 errors. Sync issues page heading now "Sync problems".
One change from the table, on purpose: `bad_request`, `not_found` and `server_error` keep the API's own sentence (see decisions-log, 2026-12-14 Step 3).
**Next:** Phase 3 (see `app-v2/README.md`). Neon migrations wait until we go to production (you, 2026-12-14).

## ▶ Now (2026-12-13): Phase 2 Task 11 ✅ on `v2/ds-components`: Table, Tabs, Steps, Toast, Modal. Feature 4 built.
`t_overlays_live` 25/25 three runs in a row; every earlier live check, `iconcheck` 31 uses, tap sizes at 390 + 1280,
`themecheck` 85/85; Windows + Android 0 errors. `<ToastHost />` now sits in MainLayout.
Branch review done (no Critical; 6 Important + 1 re-graded, all fixed with a failing check first: toast fade, double Undo,
failing Undo, toasts from background threads, stuck pause, sheet cleanup on leaving, brand-coloured focus glow, shade token).
New checks: `cssrules.mjs`, `toastcheck` (C#), 4 more in `t_overlays_live` (29/29). Merged into main.
Then (2026-12-14, user feedback) `v2/ds-table-fix`: room at the table's edges, new `StockStepper` (- and +), the sideways fade
only when there's more to scroll. Review fixed (shadow under the fade, roll only on own tap, live region); 38/38; merged.
Task 12 ✅ (`v2/ds-close`): empty `Componenets` folder gone; `uicheck` gained `--dark` / `--reduce-motion`; `/design` passes
at 390 + 1280 in light, dark, reduce motion and dark + reduce motion (8/8 runs). **Feature 4 is closed.**
Review of Task 12 fixed (uicheck puts the saved theme back; `t_uicheck_restore` 0/3 → 3/3); merged.

## ▶ Now (2026-12-14): Phase 2 Task 13 ✅ merged (new top bar + menu). Feature 5 done.
New `NavBar` (bar + phone menu), MainLayout down to its own jobs (sync, theme, terms, markets), no footer, a new page fades
in, Windows pages stretch a little at the ends. `t_shell_live` 24/24 twice; uicheck on /home /market /settings /design at
390 + 1280 all pass; every earlier live check green; Windows + Android 0 errors.
You tested it ("all is good"), with one change: Sync problems only shows while a change couldn't be sent (menu row + the
bell pulses). Review fixed (a market page swapping its number no longer rebuilds; links in the bar from 1100 px so the bar
always fits; the stretch leaves floating boxes alone; plus a logo race, reduce motion from the computer, sideways wheels).
`t_shell_live` 32/32 twice; every check green; Windows + Android 0 errors.
**Next:** Feature 6 · FIX-1 messages (Task 14) on `v2/fix-1-messages`.

### Before: Phase 2 Task 10 ✅: Dropdown, DropdownItem, Select, MultiSelect (`t_selects_live` 27/27, new `wwwroot/js/ui.js`).

### Before: Phase 2 Task 9 ✅ on `v2/ds-components`: TextField, CodeInput.
`t_fields_live` 20/20. Found + fixed: fast typing lost letters (now every text box types through `@bind`).

### Before: Phase 2 Task 8 ✅ on `v2/ds-components`: Card, StatCard, Badge, EmptyState, Skeleton, ui-stagger.
On `/design` (Cards section). `t_cards_live` 21/21. Brand swatches changed to soft pastels (user: the first set was too
vibrant); a starting point to tune together.

### Before: Phase 2 Task 7 ✅ on `v2/ds-components`: Icon, Button, IconButton, haptics.
`v2/ds-tokens` merged into main. New `Components/UI/` (Icon via Lucide masks, Button 4 kinds × 3 sizes with Loading / Disabled
/ double-tap guard, IconButton 44 × 44, `IHapticService`), shown on `/design`. Checks: `t_buttons_live` 14/14, `iconcheck`,
`themecheck` 84/84, `uicheck design --within .ds-page` 4/4 at 390 + 1280; Windows + Android 0 errors.

### Before: Phase 2 Task 6 ✅ (merged): tokens, theme switching, dark mode, reduce motion.

### Task 6 details (2026-12-13): `v2/ds-tokens`: tokens.css, theme.js + ThemeService, dark mode, reduce motion.
The profile's theme now reaches the screen (MainLayout → ThemeService → theme.js); new setting `theme.reduce_motion`; Nunito
fonts stored in the app; first `/design` page (not in menus; Claude opens it in the Debug app). An old saved `#B9A5E8` reads as coral (lavender swatch is
now `#B8A4E8`). app.css's duplicate kept for now (deleting changes today's look). Checks: server 9/9 + t_api 31/31,
layoutcheck 33/33, themecheck 78/78, live `t_theme_live` 13/13; Windows + Android 0 errors.
Reviewed (no Critical; 1 Important fixed: amber on tinted backgrounds, themecheck 79/79 with a 3,000-brand sweep).
**Next:** **your look at `/design`**; then Feature 4 (DS-components, Task 7).

### Before: Phase 2 Task 5 ✅ on `v2/ds-tokens`: colour maths + palette engine, `themecheck` 75/75.
Soft outlines kept and the 8 swatches OK'd by the user.

### Before: Phase 2 Task 4 ✅ written: our design skill `.claude/skills/app-design-system/`.
The look (Task 3, round 4): coral, **Nunito + Nunito Sans**, today's top bar + menu, plain − / +, low / out of stock = amber /
red number, a row opens Edit product directly. **Next:** one reviewer on `v2/ds-direction`, fix, merge; then Feature 3 (Task 5,
the palette: now 31 colours, coral default `#E8927C`).

### Before: Phase 2 Task 3 (mockups) on `v2/ds-direction`, round 3 of the look.
Round 1 (new themes, tab bar) strayed too far → round 2 "Today's app, polished" → round 3 applies the user's notes (tap a row to
open it, one-click sort headers, softer subcategory rows, round ticks, lighter fonts, tinted stock number, name → Account &
security, business name top-left). Page: `app-v2/design/direction-mockups.html` (also a private claude.ai page);
`check-mockups.mjs` 11/11.

## Before: Phase 2 (design system) started. Plan `app-v2/features/P2-design-system-plan.md` approved.
**DS-tools (Tasks 1–2) ✅** on `v2/ds-tools`: debug port 9222 (Debug + Windows only), `uicheck` (today's Home 2/4), Playwright MCP
works (screenshot taken), skills vetted: only design-motion-principles installed (by the user, in `~/.claude/skills/`), 6 skipped.
**Q20 answered:** no favourite app; follow Apple's design guidance; nothing fancy (no glass, no glossy backgrounds, no loud
gradients); goal = the app feels alive; the small details matter most. No app name yet (ignore it). Logo = today's PNG redrawn as a
real, polished SVG (+ a proper app icon). Default theme: Claude suggests, the user takes it; lots of back and forth expected.
**Next:** review + merge `v2/ds-tools`, then Task 3 (mockups) on `v2/ds-direction`.
Also open: push + Neon migrations 0043 + 0044 + 0045 together after a backup (needs the user's OK).

## Before (2026-12-13): DATA-2 ✅ merged into main (user's app test passed). Not pushed.
User kept low stock / cost / colour / size as "last save wins" (like name / price).
**Task 8 (so far)** (`76f0901`, `3e57eec`): flow doc `app-v2/flows/DATA-2-fields-explained.md`, Privacy Policy EN + FR,
`TERMS_VERSION` 2026-12-13 (DemoShop's terms updated on the dev DB), limits table, T-6, decisions log. One reviewer: no Critical;
fixed 2 (unknown field kind blocked Save on Edit → formcheck 25/25; a first create named like a built-in → `t_review_fixes` 4/4).
Re-ruled: low stock / cost / colour / size are "last save wins" across devices (like name / price), asked the user. 4 minors deferred.
Merge after the app test passes; push (with 0043 + 0044 + 0045 to Neon after a backup) only with the user's OK.
**Task 7 ✅** (`ed16558`): `Components/Products/FieldEditor.razor` (one box per kind; a pick-list value no longer in the list is
kept and greyed), `ProductFormFields` (shared by Add + Edit: which boxes, loading values, the checks, filling the request with ONLY
the changed custom values; `formcheck` 21/21). Add / Edit Product: SKU / description / photo / patterns follow their switch (hidden
values are still sent unchanged), new "More fields" section. SKU off: Home column + search + SKU sort (falls back to name),
market pages, sale pages and Sync Issues titles. Windows + Android 0 errors. Click-throughs moved to the user's app test.
**Task 6 ✅** (`f3a023f`): "Product fields" section on the temporary `/settings` page: on/off, rename, ↑/↓, pick-list options
(one per line), add your own field (name + kind + options), delete with "Delete X? This removes it from N products." (inline
Yes / Cancel). Online only. Windows build 0 errors. The click-through test moves to the user's app test (Task 8).
**Task 5 ✅** (`7425da6`): phone `FieldValueRules` (same rules + sentences as the server; `fieldcheck` 59/59), `FieldService`
(cache-first list, `IsOn`, create / update / move / delete online only with the AD-2 message, `CountValuesAsync` from the product
cache), `ProductCustomValues` (JSON ↔ Dictionary, merge). Product cache / response / request carry low stock, cost, colour, size,
created at (create only) and custom values (an edit sends ONLY the changed ones and merges them into the cached row at once). Sale
lines get `UnitCostSnapshot` (empty for a phone-made sale until the server's copy arrives). No cache bump (D15): `cachecheck` 14/14
on a copy of the real Windows cache (new columns + table added, products + outbox kept). Windows + Android build 0 errors.
Known (ruling): an edit queued by the OLD app sends empty low stock / cost / colour / size, which would clear a value set on
another device before it syncs.
**Task 2 ✅** (`9d842ca`): `field_values.py` (`clean_custom_value`, `merge_custom_values`, `custom_fields_by_id`) + readers
`read_decimal`, `read_date`, `read_choice_list`. `t_field_values` 68/68.
**Task 3 ✅** (`eec94b8`): `fields/`, `fields/create/`, `fields/<id>/update/`, `fields/<id>/delete/` (30-field cap with the user-row
lock, labels unique ignoring capitals, delete removes values in one transaction). `t_fields_api` 36/36 (incl. 2 creates at once).
**Task 4 ✅** (`b1a4efc`): product JSON + create / update carry low stock, cost, colour, size, created at (phone's time, D8) and
`custom_values` (merge, stale ids ignored + logged); sale lines remember the cost; export has `fields.csv`, the new columns, one column
per custom field, `unit_cost`; `seed_demo` gives DemoShop cost / low stock / 2 custom fields (t_seed 9/9, same 586 sales).
`t_product_values_api` 29/29. Regression: `t_sku_api` 16/16, DATA-4 `t_api` 31/31, `t_logo` 12/12, audit `t_api.py` = baseline
(17 PASS + 3 INFO, only T-RL-2; audit DB migrated to 0045). Bug log B-31 (DemoShop terms after a bump, test data only).
**Task 1 ✅** (`50b824b`): migration **0045** (`FieldDefinition` + `ensure_builtins`, Product `low_stock_level` / `cost` / `colour` /
`size` / `created_at` / `custom_values`, SaleItem `unit_cost_snapshot`, backfill: every existing account gets the 9 built-ins with
SKU / description / photo / patterns on), limits, read-only admin. Applied to the dev DB. Mini tests: `t_models` 17/17,
`t_migration` 6/6 (300 products unchanged, 3 accounts backfilled); DATA-4 `t_models` 8/8; `check` + `makemigrations --check` clean.
## 2026-12-13: DATA-2 step plan APPROVED
(Approved 2026-12-13 as written. Original note below.)
## 2026-12-12: DATA-2 step plan written
`app-v2/features/DATA-2-step-plan.md`: 8 tasks (server models 0045 → value rules → field endpoints → products / sales carry the
values → phone cache + `FieldService` → fields on `/settings` → plain dynamic Add / Edit Product + SKU off → finish). Needs the user's
eye: Q-F1…Q-F9 (picks unchanged from the design) and new D1–D17, mainly **D2** (every custom value travels and is stored as text),
**D6** (an edit only sends changed custom values; the server merges them), **D7** (a value for a deleted field is ignored, never a
400), **D11** (built-in boxes stay where they are; new fields go in a "More fields" section until 3.4), **D15** (no cache version bump).
No code changed. Branch `v2/data-2-fields` gets made when the plan is approved.

## ▶ Now (2026-12-12): DATA-4 (settings, business profile, layout profiles, KI-1) built on `v2/data-4-settings`
All 8 plan tasks done (`app-v2/features/DATA-4-step-plan.md`): migration 0044, endpoints + `layout_settings.py`, logo, phone cache +
services + layout sync, device picks its profile (Home uses it, `AppSettingsService` removed), KI-1 reset, temporary `/settings`,
Privacy Policy EN + FR + `TERMS_VERSION` 2026-12-12. Mini tests: t_models 8/8, t_api 31/31, t_logo 12/12, layoutcheck 21/21.
Reviewed (1 reviewer, "ready with fixes"): B-25 + B-26 fixed, minors B-27…B-30 in the bug log. Merged into `main` (not pushed).
Flow doc: `app-v2/flows/DATA-4-settings-explained.md`. **Next (user):** the DATA-4 app test (cases a–h, in the chat), then the DATA-1
one. Migration 0044 goes to Neon together with 0043, after a backup. **Next feature:** DATA-2 step plan (design exists).

## 2026-12-12: DATA-1 (optional text SKU) merged into `main` (not pushed)
Built on `v2/data-1-sku`: migration 0043, API checks, `SkuRules` (suggest / natural sort / search), app models and pages, cache v2,
and B-23. One reviewer read the branch diff ("with fixes", no critical findings), and its findings are fixed (skucheck 23/23, t_sku_api 16/16,
t_migration 5/5, Android 0 errors; Windows compiled, but the copy was blocked by the app being open).
**Not pushed:** migration 0043 can't be undone. Push only after the user's app test (plan Task 4 Step 6, a–h) and a Neon backup.
Flow doc: `app-v2/flows/DATA-1-sku-explained.md`. DATA-1's app test (Task 4 Step 6, a–h) is still owed.

## ▶ Now (2026-12-12): P1-prep + full review fixes merged into `main`
The baseline (audit stages 1–12) and P1-prep were reviewed by 5 agents, and the important findings were fixed (bug log B-9…B-24, B-23 moved
into DATA-1). Windows and Android build with 0 errors. Everything is fast-forwarded into `main`.
**User's app test still open:** P1-prep Task 5 (DemoShop, update panel), plus B-17 (account deleted while on /accept-terms) and a
double tap on Complete Sale. **Next feature:** DATA-1 on `v2/data-1-sku` (migration 0043; includes B-23).
**Before installing on the real phone:** let it finish syncing first (the cache rebuild drops unsent changes, AD-5).

## ▶ Now (2026-12-11): App v2 planning (`app-v2/`)
The user's notes dump was cleaned up into `app-v2/01-wishlist.md` (ids FIX / DS / HOME / MKT / DATA / ACC / IO / NOTIF / ADMIN /
PAY / SQ / TEST / WEB). `app-v2/02-gaps-and-questions.md` = what the code changes about the plan + questions Q1–Q26 (Top 8 first,
each with Claude's pick) + push-back P1–P5 + new ideas. `app-v2/03-design-and-skills.md` = skills to vet, motion principles for
this app, "never again" design rules. **No code changed.**
**Round 1 answered 2026-12-11** (Q1–Q5, Q8, Q11, push-back; logged in `decisions-log.md`). New: `app-v2/04-carried-over.md`
(old roadmap / audit items still open) and `app-v2/05-bug-and-test-log.md` (every bug gets a row the same day).
**Round 2 answered 2026-12-11** (Q6, Q7, Q8, Q9, Q10, Q11, Q27). Round 3 asked: Q28–Q34 + big concerns C-new-1…5
(`02-gaps-and-questions.md` Part E/F).
**Round 3 answered 2026-12-11** (Q28–Q34 + C-new-1…5). Baseline committed on branch `baseline/security-audit-done` (`6aebf23`).
**P4 answered** (lifetime grants for contacted businesses + 3-month trial for everyone). **Stage 4 plan written 2026-12-11:**
`app-v2/06-master-plan.md` (phases 0–7, AD-1…AD-14, coverage table) + `features/P1-prep.md` and `features/DATA-1-optional-sku.md`
(step by step) + `features/DATA-4-…` and `features/DATA-2-…` (design level).
**Plan approved 2026-12-11 with one correction** (no extra backend endpoints: DATA-1 / DATA-4 / DATA-2 / AD-8 revised, rule in
`working-rules.md` §4).
**✅ P1-prep built 2026-12-11** on branch `v2/p1-prep` (4 commits; every snippet in `app-v2/snippets/P1-prep-snippets.md`):
- Task 1 `seed_demo`: local-only demo account **DemoShop** (150 products, 14 markets incl. a past-midnight "Night Market", 586 sales).
  Mini test 9/9.
- Task 2 cache versions (`CacheSchema.CurrentVersion = 1`, `PRAGMA user_version`): tested on Windows (rebuild once, no second rebuild,
  "1 unsent change dropped" warning, newer file left alone). Flow doc `cache-flow-complete.md` §1b.
- Task 3 "please update": server `AppVersionMiddleware` + `MIN_APP_VERSION` (8/8 + 1/1), app header + `UpdateRequiredPanel` + sync
  keeps rows on 426. Flow doc `auth/03-auth-flow-explained.md` §21.
- Task 4 bugs B-2 (device name types, old 6/7 → new 7/7) + B-3 (category cache transaction).
- Regression: audit DB rebuilt, all scripts = Stage 12 exactly (83 PASS + 3 INFO + 2 known FAILs). Review: self-review (no agents).
**▶ Next (user): the P1-prep app test** (list in the chat / `features/P1-prep.md` Task 5), then OK to merge. Then DATA-1
(`features/DATA-1-optional-sku.md`) on branch `v2/data-1-sku`.
Still with the user (Phase 0): the Phase 4 tests, and an OK to merge the baseline branch into `main`.

## ▶ Now (2026-11-30): Security & architecture audit
Phases 1–3 done 2026-11-30, **no project code changed** (user: testing + planning only, no unit tests yet, git later).
Docs: `audit/01-…` review, `02-…` plan, `03-findings-log.md` results (64 checks: 41 held, 22 proven bugs), `04-change-plan.md`
(W1–W13, full new flows, no code), `05-suggested-tests.md` (test ideas).
Proven worst: A-1 Google linking CSRF (victim lands in attacker's account), B-1 stock lost updates with parallel sales/taps,
B-2 one over-long name blocks the whole offline queue, A-9 DEBUG page shows the signup password (dev tunnel), A-3 20 code guesses
per sign-in / no per-account email cap. Authorization (cross-user access) held in every test.
**2026-11-30: user confirmed the findings with their own testing and asked for a fix plan → `audit/06-fix-plan.md` written.**
**Approved 2026-11-30** (all defaults, CSV skipped). Phase 4 (live Google +
app behaviour, needs the user) whenever convenient. Throwaway DB `inventory_audit` left in place for Phase 4 (fake users only).

**F0 (mostly) ✅ 2026-11-30:** scripts in `audit/retest/`; `inventory_devcopy` made (same counts as dev). Baseline: only `t_auth.py`
run so far (matches the known FAIL list); `t_api.py` baseline not run.
**F1 ✅ applied by Claude 2026-11-30 (Steps 1–4); Step 5 is the user's:**
- `.env` `DEBUG=False` → a crash on dev shows a plain "Server Error (500)".
- `api_views.py`: `@sensitive_variables(...)` on 30 functions that hold a password, code, challenge, ticket, token or verifier + the import;
  unused `Token` import removed. New `inventory/error_page_filter.py` + `DEFAULT_EXCEPTION_REPORTER_FILTER` in settings: secrets are
  hidden on the error page even with DEBUG on (Django's own filter is off when DEBUG is on: found while testing, user chose this fix).
- `urls.py` + settings `SERVE_MEDIA_LOCALLY` (default off): `/media/` → 404 unless switched on.
- `rest_framework.authtoken` gone: `migrate authtoken zero` run on audit DB → devcopy → dev (4 old rows deleted), app removed from settings.
- Tests: debug page shows `********` (T-OPS-3 now PASS); `/media/` 404 off / 200 on; `check` + `makemigrations --check` clean;
  `t_auth.py` FAIL list unchanged (only the known bugs), T-TOK-1 + T-TOK-7 PASS (T-TOK-7 rewritten, it imported the removed model).
- **User to do (Step 5, in admin):** dev DB has 2 superusers: id 2 (no app tokens) and id 1 (1 app token). Make one staff-only
  admin account and untick superuser/staff on the everyday one, until "app tokens belonging to superusers" = 0.
- Heads-up: with DEBUG off, `/media/` isn't served on your PC (the app doesn't need it); Django admin still has its styling (whitenoise).

**F2 ✅ applied by Claude 2026-11-30 (Steps 1–5):** new `inventory/one_time.py` (`use_attempt`, `use_once`: one conditional database
UPDATE each). Used by `login_verify`, `password_set`, `password_reset`, `account_delete` (code path), `google_link_confirm` (password
tries + ticket), `google_start` (connect ticket), `google_callback` (state), `google_exchange`, `activate_account`. No old
`attempts += 1` / `used_at = now; save()` left. No migration, no app change, same messages.
- Tests (audit DB): T-2FA-6b PASS (≤ 5 compared, = DB count, 6 rounds); `t_auth.py` only the 8 known FAILs; `t_google.py` T-GOOG-5, 6
  + new 6c (20 parallel wrong passwords → 5 checked) + 6d (10 parallel right → 1 token) PASS, only T-GOOG-9, 11 FAIL (known, F6);
  extra checks: password_set/delete code path 7/7, 10 parallel activation opens → 1 activation.
- Retest scripts changed: `t_race_strong.py` counts every reply that compared a code; `t_google.py` has 6c/6d and unique Google ids.
- ⚠️ For F6: rebuild `inventory_audit` before trusting T-GOOG-8 / T-GOOG-12. They use fixed ids, and this run's T-GOOG-8 text names an
  attacker account from an earlier run.
- Audit server (port 8001) was left running by Claude; stop it when you like.

**F3a ✅ applied by Claude 2026-11-30 (Steps 1–4):** new `inventory/stock.py` (`remove_stock` = lock row + one
`greatest(stock − q, 0)` UPDATE + read back, returns (new stock, was it clamped); `add_stock`; `add_to_snapshot`). Used by
`change_stock`, `sale_create`, `sale_update`, `sale_delete`, `sale_item_delete`: no view saves the product row for a stock change.
Stock loops run in product-id order (no deadlocks). `sale_create` / `sale_update` replies gain `stock_clamped_product_ids` (`[]` normally).
No migration, no app change yet (F3b), `change_stock` reply unchanged.
- Tests (audit DB): `t_api.py` baseline first (F0's missing half): T-RACE-5/5b/9 FAIL → after F3a all PASS, rest unchanged.
  Extra script (scratchpad, `t_f3a_extra.py`) 10/10 stock checks incl. no deadlock with opposite-order two-product sales.
- Audit server (port 8001) restarted by Claude with the new code and left running.
**F3a-2 ✅ applied by Claude 2026-11-30 (user picked option b):** a product edit only sends `stock_quantity` when the user typed a
different number. `CreateProductRequest.StockQuantity` is `int?` + left out of the JSON when null; `EditProduct.razor` remembers
`_stockWhenLoaded`; `ProductService` keeps the cached stock for such an edit. Build 0 errors; JSON check 5/5; server check 2/2.
**User to test:** open Edit Product, change only the name, save → the stock on Home doesn't jump back; change the stock → it's saved.

**F3b ✅ Step 1 applied by Claude 2026-11-30 (redesigned, user picked "phone check + log"):** the plan's version couldn't work since
M9 (sales are queued; the server's list arrives in the background sync). Now `SaleService.BuildStockNoticeAsync` compares what's
taken off with the phone's cached stock BEFORE changing it; `CreateSaleAsync` / `UpdateSaleAsync` return a 4th value
`StockNotice`; SaleNew / SaleEdit add it to the green message. `SaleWithItemsResponse.StockClampedProductIds` + `MarketSyncSteps.LogStockClamped`
write the server's list to the app log. Build 0 errors; real server reply parsed correctly.
**User to test (F3b Step 2):** product with stock 1 → sell 3 → "Sale completed — $X. Stock for <name> was lower than the amount
sold — check your count.", Home shows 0; edit a sale up past the stock → "Sale updated." + the notice; a normal sale → no notice.

**F3c ✅ applied by Claude 2026-11-30 on the AUDIT DB (Steps 1, 3, 4); Step 2 waits on the user for the dev DB:**
9 database rules in `models.py` (one running market per user; sale money ≥ 0; sale line quantity ≥ 1 + prices ≥ 0; expense ≥ 0),
migration `0033_market_and_money_rules` (first step `check_existing_rows` lists breaking rows and stops, nothing applied),
`market_create` turns the one-running-market refusal into the usual 400. Tests: 20 parallel starts → 1 running, 0 × 500; forced
except path → 400; stop-with-list proven with planted rows; `t_api.py` unchanged.
- Dev data: the copy stopped on **Sale 20** (discount $34 on $6, total −$26). User: all dev data is test data, Claude may fix it →
  discount 0.00, total 8.00 on devcopy + dev. **0033 applied: audit → devcopy → dev ✅** (rules confirmed in Postgres).
  If the app has Sale 20 cached, its next sales refresh picks up the new total.

**F3d ✅ applied by Claude 2026-11-30 (redesigned: user picked "market sends its start too"):** `Sale.sold_at` (migrations 0034 add +
fill from `created_at`, 0035 required) and `Market.started_at` now accepts the phone's time (was `auto_now_add`). Server readers
`read_device_time` / `read_market_started_at` (7 days back … 5 min ahead, else now) / `read_sold_at` (D2 window, nearest edge, never
refused). App: start + sale requests carry the phone's time (left out when unknown), `SaleModel.SoldAt` + `SaleTime`
(`SoldAt ?? CreatedAt`) used by both stats builders, MarketDetail and SaleEdit. Server 18/18, wire round trip 3/3, build 0 errors,
`t_api.py` unchanged. **0034 + 0035 applied: audit → devcopy → dev.** Audit server restarted with the new code.
**User to test (F3d Step 5, app part):** stop Django (or go offline) → start a market → record a sale → wait ~10 min → start Django →
after sync the market page shows the start time and the sale at the times you did them, not the sync time.
- Still sync time (not in scope): `ended_at` of a market ENDED offline.

**F4 ✅ done 2026-12-01 (Stage 4)** — plan revised before coding (`audit/06-fix-plan.md` "F4 REVISED", R1–R5). App only:
`OutboxEntry.ServerErrorCount` + `NextAttemptAt`; `OutboxService` (`GetNextPendingAsync` skips waiting rows, `IsStuck` = Failed /
Blocked / waiting used by `HasStuckCreateAsync` + `HasProductProblemAsync`, new `HasEarlierWaitingRowAsync`, `UndoServerErrorAsync`,
`RetryAsync` resets both); `SyncEngine` (constants, 5xx → wait 30 s/2/5/15 min, Failed at 5, carries on; 3 different rows in a row →
undo + whole-queue pause). Build 0 errors, waits back to normal. User test a ✅ (b skipped, c not run). Flow: `cache-flow-complete.md` §5b.
- Incident during the test: a 6.7-million-character category hung the app (42 MB cache). Cache cleaned by Claude with the app
  closed (backup in scratchpad): 3 categories + 4 outbox rows gone, product 1320 emptied of them, its 3 edits unblocked, 136 KB.
- **User decided: F5e (full form validation on every field, expanded) comes next, before F5a.**

**F5e Step 1 ✅ 2026-12-01:** new `Services/offline/FieldLimits.cs` (one const per field + `CheckText` / `CheckWholeNumber` /
`CheckMoney` / `CheckWebLink` / `IsWebLink`), `NameRules` uses it (3–100), new master table `audit/limits-table.md` (numbers +
sentences, F5a copies them). Build 0 errors. Nothing calls the checkers yet except `NameRules`.
**F5e Step 2 ✅ 2026-12-01:** every service write method checks sizes BEFORE the cache / outbox: `ProductService`
(`CheckProductRequest` for create + update, `CheckPattern` for pattern adds; a batch of patterns is all checked before any is queued),
`MarketService` (start: name + notes; notes; expense: description + amount, old "under 255" wording replaced), `SaleService` (≤ 200
lines, quantity 1–10,000, `CheckSaleMoney`: discount, tip, subtotal, total), Category/SubCategory via `NameRules` (already). Log
lines use `FieldLimits.ShortForLog`. `CheckText` now counts the max on the raw text (like `maxlength`). Build 0 errors; throwaway
check (scratchpad `limitcheck`) 55/55, 12 ms for all the 1,000,000-character cases.
**F5e Step 3 ✅ 2026-12-01:** AddProduct (product form + Categories / Subcategories tabs, new + inline rename) and EditProduct: every
text box has `maxlength`, number boxes `min` / `max` (AddProduct SKU is a text box: `inputmode="numeric" maxlength="10"`), Save checks
use `FieldLimits` (name, SKU, price, stock; description + pattern notes in the red message), pattern Add file / Add link check name +
http(s) link. EditProduct shows a stored non-http(s) link as plain text. **User asked: never save spaces before/after a text** →
`ProductService.CleanProductRequest` (trims name, description, pattern notes; rounds price to cents) + pattern name/link trimmed;
`CheckText` back to counting the trimmed text (all services trim now). Build 0 errors; checker test 57/57.
**User to test (product pages):** paste 10,000 characters into each box → stops at its limit; "  Bunny  " saves as "Bunny";
price 1.234 shows 1.23; 101st character in a category rename can't be typed; a normal add/edit still works.
**F5e Step 4 ✅ 2026-12-01:** MarketStart (name, notes), MarketDetail (2 searches, notes, expense description + amount), SaleNew
(search, discount, tip; Add-to-cart refuses a 201st product / 10,001st of one product), SaleEdit (quantity `max`, discount, tip,
quantities on Save), Home search: `maxlength` / `max` on every box + Save checks via `FieldLimits`. New `MoneyTextMax = 12` for money
typed in text boxes. Build 0 errors.
**User to test (market pages):** paste 10,000 characters into each box → stops at its limit (searches at 100, money at 12);
expense 1,000,000 → "Amount must be from 0.00 to 999,999.99."; tip 100000 → "Tip must be from 0.00 to 99,999.99."; SaleEdit quantity
10001 → "Quantity must be a whole number from 1 to 10,000."; a normal start / sale / edit / expense still works.
**F5e Step 5 ✅ 2026-12-01:** Login, Signup, LinkGoogle, VerifyCode, ForgotPassword, AccountSettings: username ≤ 30, email ≤ 254,
every password box ≤ 128 (new `FieldLimits.CheckPasswordLength`, never trimmed), codes exactly 6 digits 0–9 (new `CheckCode`, the old
hard-coded `maxlength="6"` now `CodeLength`), "type DELETE" box 6. Checks run before the busy flag. Build 0 errors; checker test 71/71.
Flow doc: `auth/03-auth-flow-explained.md` §15.
**▶ Next: F5e Step 6 = the user's app test** (plan Step 6): paste 10,000 characters into every box → each stops at its limit; one
character over (e.g. a category rename) → Save shows the message and the outbox count doesn't change; normal saves on every page still
work; sign in / sign up / verify code / forgot password / change password still work. Then F5 stage: F5a (server readers) in a NEW chat.
**F5a plan written 2026-12-01** (`audit/06-fix-plan.md` → "F5a REVISED": decisions R1–R4, Steps 1–7). **Approved 2026-12-01 (all defaults).**
**F5a Step 1 ✅ 2026-12-01:** new `inventory/limits.py` (one constant per server-checked row of `limits-table.md`, money as `Decimal`).
Nothing uses it yet.
**F5e Step 6 ✅ 2026-12-01 (user's app test: "it all seems to work") → F5e complete.**
**F5a Step 2 ✅ 2026-12-01:** new `inventory/readers.py` (`read_text`, `read_whole_number`, `read_money`, `read_yes_no`,
`read_id_list`, `read_web_link`, `body_as_dict` + `format_whole_number` / `format_money`); `limits.py` + `ID_MIN` / `ID_MAX` (ids are
BigAutoField). `check` clean, smoke test 9/9. No view uses them yet.
**F5a Step 3 ✅ 2026-12-01:** `read_device_time`, `read_market_started_at`, `read_sold_at` moved unchanged from `api_views.py` to
the bottom of `readers.py` (+ logger `inventory.readers`); `api_views.py` gets `from . import readers`, calls
`readers.read_market_started_at` (market_create) / `readers.read_sold_at` (sale_create); unused `parse_datetime` +
`datetime_timezone` imports removed (CRLF line endings kept). Tests: `check` clean; `t_api.py` same verdicts as the previous run
(known FAILs T-IN-1, 3, 6, T-RACE-7, T-RL-2); time checks 5/5 (scratchpad `t_f5a3_times.py`). Audit server (8001) restarted with the
new code and left running.
**F5a Step 4 ✅ 2026-12-01:** `password_rules.PasswordMaxLength` (new password > `limits.PASSWORD_MAX` → "Password must be 128
characters or fewer.") added FIRST in `AUTH_PASSWORD_VALIDATORS` (its sentence comes first when several rules fail). Covers signup,
change, set, reset; sign-in unchanged. Tests (audit DB, scratchpad `t_f5a4_password.py`) 5/5: 129 → 400, 128 → 201 + can sign in,
200-character sign-in → the normal 401 "Invalid credentials". Audit server restarted again.
**F5a Step 5 ✅ 2026-12-01:** app `FieldLimits.CheckText` refuses `'\0'` after trimming, before the lengths ("{Label} contains a
character that can't be saved.", same as the server; `NameRules` gets it for free). `limits-table.md`: new sentence row, "Open points"
replaced by a "Server-only sentences" table. Windows build 0 errors; checker test 77/77 (copied to this chat's scratchpad
`limitcheck`, 6 new NUL / tab / line-break cases).
**F5a Step 6 ✅ 2026-12-01:** readers test 206/206 (every T-IN-1 value, hard cases, every limit / limit + 1, good values cleaned,
sentences exactly as `limits-table.md`; 9 giant inputs in 38 ms). Scratchpad `t_f5a6_readers.py`.
**F5a ✅ COMPLETE 2026-12-01** (Step 7 notes: decisions-log, limits-table). Nothing in the app changed for users except the
password cap and the NUL refusal. **▶ Next: F5b** (product / category / subcategory / pattern views use the readers; Sonnet,
medium). Same chat is fine: F5b–F5d are the same stage.
**F5b plan written 2026-12-01** (`audit/06-fix-plan.md` → "F5b REVISED": findings, decisions P1–P6, 5 mini-steps).
**Approved 2026-12-01, with one change by the user (P1): NO title-casing of category / subcategory names**, they're stored exactly
as typed (trimmed) so people can keep e.g. `iPhone cases` or a lowercase acronym. Server drops its 4 `.title()` calls; the app drops
`NameRules.ToServerTitleCase` + its 4 call sites so phone and server agree.
**F5b Step 1 ✅ 2026-12-01:** `api_views.py`: `change_stock` (unknown action → 400 `Action must be "add" or "minus".`),
`create_category`, `edit_category`, `create_subcategory`, `edit_subcategory` read the body through `readers` (body must be an
object, name 3–100, saved as typed, duplicate check unchanged); `from . import limits` added. App: `NameRules.ToServerTitleCase`
deleted, `CategoryService` + `SubCategoryService` use the trimmed name. `limits-table.md`: no-title-casing rule + new sentence.
Tests: `check` clean; audit server 69/69 (101 chars, 100 × ß, `iPhone cases`, `mini hats`, duplicates in other capitals, wrong
kinds, list bodies, stock actions, someone else's id still 404); Windows build 0 errors. Audit server restarted.
**F5b Step 2 ✅ 2026-12-01:** `create_product` reads the body and every field through `readers` BEFORE creating anything, in the
order name, sku (+ the unchanged "already taken, next available" message), price, stock, description, pattern notes,
discontinued (left out = false, null / "banana" = 400), categories (≤ 100 ids, then only the user's), sub_category (null / left
out = none, else an id ≥ 1; P3). Reply unchanged. Tests: `check` clean; audit server 76/76 (the 10 T-IN-1 rows, every limit and
limit + 1, wrong kinds, list bodies, nothing saved by a refused request, numbers sent as text still work, trimming, someone else's
category ignored, same sku for another user). Audit server restarted. **F5b Step 3 ✅ 2026-12-01:** `update_product` (partial update) reads each field only `if "x" in data`, through `readers`. It first
reads EVERY sent field and saves only after all passed, so one bad field = no change at all (the old code saved the good ones
and then crashed on the bad one). P2: a sent `name` must be valid (3–255, empty refused); P3: `sub_category` null = take it off,
else an id ≥ 1; `categories` must be a list when sent (`null` refused, so a product's categories can't be wiped by accident).
Unchanged: SKU-taken message, sending your own sku back, someone else's category / subcategory id ignored, 404 for another user's
product (even with a bad body). Tests: `check` clean; audit server 73/73. Audit server restarted. **F5b Step 4 ✅ 2026-12-01:** `add_pattern` (the one the app uses): body must be an object, `name` 1–255 ("Pattern name …"), `type`
"link" / "file" (left out = file; P5), link through `read_web_link` (http / https only, ≤ 500, so `javascript:` is refused: T-IN-6),
file branch unchanged. `add_pattern_files` (batch form): every row's name and link checked BEFORE anything is saved (one bad row =
nothing saved, files included); skipped rows stay skipped and the link cursor follows `create_pattern_files`. Tests: `check` clean;
audit server 51/51 (T-IN-1 pattern rows, T-IN-6, every wrong kind, JSON + multipart, trimming, capitals kept, nothing saved by a
refused request, empty-name row skipped with the right link on the next row, good file row + bad link row = nothing saved,
another user's product 404). Audit server restarted. **F5b Step 5 ✅ automated part 2026-12-01:** whole `t_api.py` on the audit server: T-IN-1 only the 4 market rows left (F5c), T-IN-6
now PASS, every other earlier PASS unchanged; known FAILs T-IN-3 (F5d), T-RACE-7 (F10a), T-RL-2. **T-RACE-6 failed once and is
FLAKY since before F5b** (a parallel same-key request sometimes gets "already exists" instead of the replay; measured old code
17 / 100 rounds vs new 12 / 100; fix belongs to F10a, written into that task). The dev server on 8000 auto-reloaded and runs the
new code. **F5b ✅ COMPLETE 2026-12-01: the user's app click-through passed ("it all works").**
**F5c plan written 2026-12-01** (`audit/06-fix-plan.md` → "F5c REVISED": the 4 remaining T-IN-1 crashes explained, findings,
decisions S1–S5, 4 mini-steps). **Approved 2026-12-01 (all defaults).**
**F5c Step 1 ✅ 2026-12-01:** `market_create` (name 1–255, notes 0–5,000, then the unchanged "already running" check),
`market_update` (partial: each field only if sent, both read before saving), `market_expense_create` (`market_id` read as an id:
malformed = 400, a real-looking id that isn't the user's = 404 as before (S2); description 1–255; amount 0–999,999.99). The T-IN-1
rows expense `1e12` and market name `{"x": 1}` are now 400. Tests: `check` clean; audit server 79/79. Audit server restarted.
**F5c Step 2 ✅ 2026-12-01:** `sale_create` reads everything through `readers`: body, `market_id` (S2), payment / customer
(unchanged), discount + tip (left out = 0, `null` refused), `items` (list, ≤ 200 entries (S1), each an object, `product_id` as an id,
`quantity` 1–10,000), the MERGED quantity per product, then subtotal ≤ 999,999.99, discount ≤ subtotal (S4), total ≤ 999,999.99.
The T-IN-1 rows tip `1e9` and quantity `10**9` are now 400. Tests: `check` clean; audit server 89/89 (every refusal creates no sale
and changes no stock; good sales, merged duplicates, numbers as text, exactly 200 entries, quantity 10,000, total exactly
999,999.99, D1 stock clamping, F3d `sold_at` clamping, ended market, someone else's market / product). Audit server restarted.
**✅ FINDING RESOLVED 2026-12-01 (user: "use your proposed fix"): a product worth 100 million or more (price × stock) used to break
`GET products/` for that account with a 500. `max_digits` 10 → 20 on the `total_value` serializer fields; audit 11/11, the app's real
model parses it. Details: `06-fix-plan.md` after F5c.**
**F5c Step 3 ✅ 2026-12-01:** `sale_update` (partial) reads each sent field through `readers`: body, payment / customer (unchanged),
discount + tip (0–99,999.99), `quantities` (must be an object; each key a whole number that is one of THIS sale's lines, else
`Item <key> isn't part of this sale.` with the key cut at 30 characters (S5); each quantity 1–10,000), then on the NEW subtotal:
subtotal ≤ 999,999.99, discount ≤ subtotal (S4), total ≤ 999,999.99. Nothing is saved until everything passed (a good change
next to a bad field changes nothing; tested on sales, lines and stock). Tests: `check` clean; audit server 63/63 (also: stock
still follows a quantity change, D1 clamping, someone else's sale 404 even with a bad body). Audit server restarted.
**F5c Step 4 ✅ automated part 2026-12-01:** the old `read_money(value)` / `read_whole_number(value)` helpers are DELETED from
`api_views.py` (proved: no bare caller, nothing imports them; also the `InvalidOperation` import only they used). Whole `t_api.py`
on the audit server: **T-IN-1 now PASS (0 of 25 crash)**, T-IN-6 PASS, T-RACE-5 / 5b / 6 / 8 / 9 and every T-AZ / T-FILE PASS;
known FAILs: T-IN-3 (F5d: the script POSTs to a PUT-only URL, so 405), T-RACE-7 (F10a), T-RL-2, and **T-RACE-10 (parallel same-SKU
creates answer 500: pre-existing and timing-dependent, written up as "F5x PROPOSED" in `06-fix-plan.md`, waiting for the user)**.
**F5c ✅ COMPLETE 2026-12-01: the user's app click-through worked.** **F5x (unique-value races: 500 → 400 + idempotency re-check)
approved by the user 2026-12-01.**
**F5x ✅ DONE 2026-12-01:** a race for the same SKU / category name / subcategory name now answers the same 400 as the normal check
instead of a 500 (6 views: `create_product`, `update_product`, `create_category`, `create_subcategory`, `edit_category`,
`edit_subcategory`; new `sku_taken_response()` helper), and `idempotency.py` replays the winner's saved answer when a non-2xx
answer lost a race (this also fixes the T-RACE-6 flake). Probe: bad rounds **88 → 0**; sentences test 18/18; all earlier scratch
tests unchanged; `t_api.py`: T-RACE-10 PASS, T-RACE-6 PASS, T-IN-1 PASS, only T-IN-3 (F5d) / T-RACE-7 (F10a) / T-RL-2 FAIL.
The dev server on 8000 reloaded onto the new code. **F5b + F5c + F5x are complete.**
**F5d plan written 2026-12-01** (`audit/06-fix-plan.md` → "F5d REVISED": what the server answers today, exactly what the app
reads, decisions E1–E6, 6 steps incl. a baseline and YOUR app test). **Approved 2026-12-01 (all defaults).**
**F5d Step 0 ✅:** audit DB rebuilt; baselines `t_auth` 31 / 8 known FAILs, `t_google` 12 / 4, `t_api` 21 / 3; 29 real replies saved.
**F5d Step 1 ✅ 2026-12-01:** new `inventory/renderers.py` (`ErrorCodeJSONRenderer`: an error reply with an `error` and no `code`
gets one: its own `status` word, else the default for the HTTP status; 2xx never touched) set in `DEFAULT_RENDERER_CLASSES`;
`api_exception_handler` turns DRF's `{"detail"}` into `{"error", "code"}` (sentences: sign in again / no permission / Not found. /
kind of request not allowed / must be JSON / body isn't valid JSON), 429 gains `code: throttled`; `lockout_response` gains
`code: locked_out`. Comparison with the 29 real replies from Step 0: **65/65**: our own errors = the old body + `code` and nothing
else changed (`attempts_left`, `resend_in`, `email_hint`, `status` intact), success replies identical, HTML cases unchanged yet.
**F5d Step 2 ✅ 2026-12-01:** new `inventory/error_views.py` + `handler400` / `handler404` / `handler500` in `urls.py`: under `/api/`
a too-big body → JSON 400 `request_too_big`, any other 400 (e.g. a bad Host) → `bad_request`, an unknown URL → JSON 404 `not_found`,
a crash → JSON 500 `{error, code: server_error, error_id}` (8 hex chars, a fresh one each time, the SAME id in the server log with
method / path / exception type, nothing internal in the reply). Outside `/api/` Django's normal pages are unchanged (admin, legal
pages, unknown pages, a crash outside `/api/`). Audit tooling: `audit_urls.py` (crash routes, tooling only), `audit_settings.py`,
`t_api.py` T-IN-3 fixed (it POSTed to a PUT-only URL), README: `createcachetable` after a rebuild. 65/65 + 22/22.
**F5d Step 3 ✅:** the 29 raw server bodies through the app's REAL `ReadJsonAsync` + `AuthStatusResponse`: 119/119 (nothing throws;
`"account_deleted"` / `"terms_required"` appear ONLY in their own replies, so the app's text search can't sign anyone out by
mistake; `attempts_left`, `resend_in`, `email_hint`, `challenge_token`, `status` all still read).
**F5d Step 4 ✅ 2026-12-01:** audit DB rebuilt, then `t_auth` 31/31, `t_google` 12/12, `t_api` 21/21 results with verdicts IDENTICAL to
the Step 0 baseline except **T-IN-3 FAIL → PASS** (intended); every scratch test (69, 76, 73, 51, 79, 89, 63, 11, 18) at its expected
count with 0 tracebacks; F5x race probe 0 bad rounds. Remaining known FAILs: t_auth 8, t_google 4 (F6), T-RACE-7 (F10a), T-RL-2.
Flow doc: `auth/03-auth-flow-explained.md` §16 "What an error reply looks like now". The dev server on 8000 reloaded onto the new code.
~~**▶ Next: Step 5 = YOUR app test (Review Focus 3).** After it, F5 (Stage 5) is complete → Stage 6 (Google, F6a–c) in a NEW chat.~~
(User moved on to Stage 6 on 2026-12-01.)

**F6 (Stage 6, Google: decide after the proof) ✅ applied by Claude 2026-12-01** — user: "refactor according to the plan, give
feedback and concerns, but continue". Plan + Claude's rulings G1–G12: `audit/06-fix-plan.md` → "F6 REVISED". Flow doc:
`auth/03-auth-flow-explained.md` §12–§13 rewritten.
- **F6a:** `google_callback` only saves Google's sub + email on the one-time code; `google_start` ignores any `link_ticket`.
  Models: `OAuthAttempt.link_user`, `AppLoginCode.result` + `.user` removed; `SocialIdentity` unique (user, provider).
  Migration **0036** (pre-check lists users with 2+ identities and stops) applied audit → devcopy → dev.
- **F6b:** new `decide_google_account` + `can_replace_squatter` (replace `find_or_create_google_user`), called by
  `google_exchange` after PKCE. Squatter replaced only if not activated, never signed in, no products / markets / Google link, not
  staff, has a security row. Exchange body checked (list / number bodies → 400, were 500). Races: "look again" (G11).
- **F6c:** `google_exchange` reads the token (no `@authentication_classes([])`); `intent: "connect"` → new
  `connect_google_from_settings` (signed in → 20/hour limit → already connected? → password → someone else's Google? → link +
  notice email). `google_link_ticket` view + URL + `checks.py` name deleted; `make_link_ticket` has no `user`; migration **0037**
  (connect tickets deleted, `LinkTicket.user` removed) applied audit → devcopy → dev. App: `GoogleExchangeRequest` + `Intent` /
  `Password` (left out when null), `AuthService.RunGoogleBrowserAsync()` (no parameter), `ConnectGoogleAsync` (no ticket call).
- **Tests:** `t_google.py` **16/16 PASS** (was 4 FAIL: T-GOOG-8, 9, 11, 12 now PASS; new 9b, 13, 14, 15); `t_auth.py` only the 8
  known FAILs; `t_api.py` only T-RACE-7 + T-RL-2; race probe 120/120; `check` clean; app build 0 errors; wire check 3/3.
- **Servers:** the dev server (8000) reloaded onto the new code. ⚠️ The OLD audit server on **8001 still runs the old code** against the
  migrated audit DB (Claude wasn't allowed to stop it): stop it, or restart it, before using it. Claude's test server on 8002 was stopped.

**▶ Next (user):**
1. **F6c Step 4, app test with real Google:** (a) Settings → Connect Google → right password → pick a Google account → "Google is
   connected" + a notice email; (b) disconnect, then Connect with a WRONG password → you go through Google, then "That password isn't
   right." (you are NOT signed out); (c) signed out → Continue with Google with an account already linked → signed in;
   (d) Continue with Google whose email belongs to your password account (not linked) → the "enter its password" page still works.
2. ~~Decide F6y~~ **F6y ✅ DONE 2026-12-01** (user: "yes do both"): `MAX_ENTRIES` 1,000,000 + daily sweep of expired cache rows;
   a count survives 5,000 other-IP rows; `t_google` 16/16, `t_api` only the 2 known FAILs.
   **CACHE-RACE ✅ DONE 2026-12-01** (user's report "savePoint is not valid" on first sign-in): the app's cache connection is opened
   without `FullMutex`, so sqlite-net's own lock stays on (proof: old way 56/200 rounds with wrong rows, new way 0). Build 0 errors.
   **User to test:** close the app (the open copy is the old build), run the new one, sign out → sign in with a running market a few
   times → Home loads with all categories, no error. Flow doc: `cache-flow-complete.md` §1.
   **User's idea (2026-12-01, not planned yet):** fill the WHOLE cache once on a first sign-in, and show "not downloaded yet" instead
   of "no data" when there's no cache and no internet. Claude recommended it; waiting for the user to say "write the plan".
   **User tested 2026-12-01: "it's working"**, except an account switch keeps the old account's running market (lands on its id) →
   written down as **KI-1 in `known-issues.md`** (with filters + settings that are device-wide, not per account), to fix later.
   The smaller F6 items + the first-download idea are KI-2…KI-5 there.
3. Read the 3 concerns under "F6 REVISED" → "Concerns for the user".
Then **Stage 7 (F7a–c) in a NEW chat.**

**F7 plan written 2026-12-01** (`audit/06-fix-plan.md` → "F7 REVISED": 10 findings, decisions U1–U13, steps for F7a / F7b / F7c).
Two decisions change D4 and need the user's eye: **U2** (sign-in codes and reset codes get separate daily budgets, 10 + 5, so a
stranger who knows only your email can't block your sign-in) and **U3** (only wrong SIGN-IN codes count towards the warning /
pause, because a stranger can make wrong reset codes). Plus **U5** (a password change lifts the pause too).
**Approved 2026-12-01 (all U1–U13 as written).** Model: Opus, medium, this chat.
**F7a ✅ 2026-12-01:** `login_resend` keeps the tries (no `attempts = 0`) and saves only the 4 fields it changes. 5/5 mini tests
(T-2FA-8 shape → 5 guesses, was 20+; parallel guesses + resend lose nothing; an old-code challenge verifies on the new code).
No app change. Audit server with the new code: **port 8002** (started by Claude; 8001 still runs old code).
**F7b ✅ 2026-12-01:** new `inventory/user_limits.py` (daily budgets 10 account codes / 5 reset codes, warning at 3 wrong sign-in
codes, pause at 10, restart at a password reset or change, user-row lock for exact counts) wired into `api_login`, `login_verify`,
`login_resend`, `password_set_start`, `account_delete_start`, `password_forgot`, `password_reset`, `password_change`. Tests 18/18
(functions) + 21/21 (views) + lock proof; whole suites: T-2FA-8 + T-2FA-9 now PASS, nothing else changed. Test tooling:
`lib.clear_code_limits`. Flow doc §17. Privacy Policy EN + FR §3.2 lists the new security-log events. No app change.
**F7c ✅ 2026-12-01:** every Google sign-in to an EXISTING account emails "New sign-in to your account … with Google on <device>
(<platform>)" (new `send_google_sign_in_notice`; `decide_google_account` answers `"created"` for a new account, which gets no
email; link-confirm unchanged). Tests 5/5 + `t_google` 16/16. Flow doc §12.
**Stage 7 code is COMPLETE (F7a + F7b + F7c).** Claude's 8002 audit server was stopped at the end; the OLD audit server on
**8001 still runs pre-F6 code** (stop it, or restart it, before using it).
**▶ Next: YOUR short app test for Stage 7** (dev server on 8000 already runs the new code):
1. Sign in with your password, type a WRONG code 3 times → a "Someone tried to sign in" email arrives (the sign-in still works
   with the right code afterwards).
2. Forgot password → reset → sign in → works.
3. Sign out → Continue with Google (an account that already exists) → a "New sign-in to your account" email naming your device.
4. (Optional) 10 wrong codes over 2 sign-ins → Login shows "Sign-in is paused for your safety…"; a password reset ends it.
Then Stage 8 (F8a–e) in a NEW chat.

**F8 plan written 2026-12-02** (`audit/06-fix-plan.md` → "F8 REVISED": 11 findings, decisions V1–V13, steps for F8a / F8b / F8c /
F8e). **F8d moves to Stage 9** (right after F9a, V11). Dev DB report (read-only): all 14 usernames pass the new rule; **3** users share
your Gmail address (ids 1, 2, 7); ids 2–10 have no security row; id 3 has no email; 5 owner-less categories. Needs the user's eye:
**V3** (sign-in ignores username capitals), **V6** (Claude gives ids 2, 7, 3 plus-addresses of your Gmail), **V10** (lockouts use the
real username, not what was typed), **V12** (dev's first cleanup deletes test accounts 10 + 11). ~~Waiting for the user's OK.~~
**Approved 2026-12-02 (all defaults).** The user deleted every dev user except `Jayden` (old test accounts) → the email-clash command
and backfill migration (F8b Steps 1–2) dropped; Claude mirrored the deletion on `inventory_devcopy`.
**F8a ✅ 2026-12-02:** new `inventory/account_rules.py` (`check_username`, `username_from_email`), `limits.py` `USERNAME_MIN/MAX`;
`api_signup` uses the rules + turns the database's "taken" refusal into the normal 400; Google accounts get tidy usernames; the
activation email escapes the username; migration **0038** (unique `lower(username)` index, pre-check) applied audit → devcopy → dev;
app `FieldLimits.CheckUsername` + Signup hint. Tests: 33/33, 21/21, migration stop / apply / reverse, T-AUTH-4 + T-AUTH-6 PASS,
capitals race 10/10, app = server 332/332, Windows build 0 errors. Audit server with the new code: **port 8002** (started by Claude;
8001 still runs old pre-F6 code). ~~Next: F8b~~
**F8b ✅ code 2026-12-02:** `account_rules.find_user_by_email` (email_key only) replaces `find_account_by_email` + every
`User.email__iexact` (signup, resend_activation, Google ×2, link-confirm, forgot-password); `get_user_security` never crashes
(email taken → row without email + `email_clash` needs_attention event). Tests 15/15, T-AUTH-15 + T-AUTH-8 PASS.
**⚠️ Needs the user's choice: T-GOOG-9b** "no security row" case now answers 200 (a new Google account is made, the old one is
untouched) instead of 409, because the new finder never searches `User.email`. Only accounts made in Django admin /
`createsuperuser` can lack a row. Claude's pick: accept + update the test. Other option: every new user gets a row automatically.
**F8f sub-plan written 2026-12-02 (user's request): new Google accounts choose their username on "One last step"** (C1–C7 in
`06-fix-plan.md`). **Approved 2026-12-02.** Order: F8c → F8f → F8e.
**T-GOOG-9b: user chose "a"** → the test now expects "no security row → a new account, old one kept"; `t_google` 16/16.
**F8c ✅ 2026-12-02:** `account_rules.username_for_sign_in` (email → its username; username ignoring capitals → its real spelling;
not found → typed text); `api_login` uses it, and a non-text password no longer crashes (500 → 401). App: Login "Username or
email" (≤ 254), Account page "You can sign in with <username> or your email." Tests 22/22 (T-AUTH-7 PASS, one lockout counter,
timing OK). App compiled 0 errors (the .exe copy was blocked because the app was open: rebuild after closing it).
**User to test (F8c):** close the app, build, sign in with your EMAIL + password → code → in; sign in with `jayden` (lowercase) →
code → in; Account & security shows "You can sign in with Jayden or your email." ~~Next: F8f~~
**F8f ✅ code 2026-12-02:** `terms_accept` takes an optional `username` on the FIRST acceptance only (checked before anything is
saved; username + terms saved together; a race → 400 taken; `username_chosen` event). App: "One last step" has a Username box
prefilled with the suggestion (`FieldLimits.CheckUsername` first), `AcceptTermsRequest.Username` (left out when null),
`AccountService.AcceptTermsAsync(username)` refreshes the profile after success. Tests 16/16; app compiled 0 errors.
**User to test (F8f, needs a Google account not yet used with the app):** close + rebuild the app → Continue with Google → "One last
step" shows a Username box with a suggestion → change it → Home, top-left shows your name → sign out, Continue with Google again →
same name. ~~Next: F8e~~
**F8e ✅ 2026-12-02:** `can_replace_squatter` → `account_rules.is_unused_unactivated_account` and `delete_user_account` moved to
`account_rules.py` (pure moves); `cleanup.py` step 7 deletes never-activated, unused accounts older than 7 days (same rule as the Google
squatter check). Privacy Policy EN + FR §7 row. Dev data: the 5 owner-less categories (0 products) deleted on devcopy + dev.
Tests 12/12, `t_google` 16/16.
**All Stage 8 code is done (F8a, F8b, F8c, F8f, F8e; F8d moved to Stage 9).**
**✅ STAGE 8 COMPLETE 2026-12-02** (finish details in `06-fix-plan.md` after "Stage 8 finish"). Audit DB rebuilt from scratch; suites:
`t_auth` 29 PASS, only T-AUTH-5 + T-AUTH-11 FAIL (both Stage 9); `t_race_strong` PASS; `t_api` only T-RACE-7 + T-RL-2; `t_google`
16/16. Flow doc `auth/03-auth-flow-explained.md` §18 "Usernames and email". Test ideas for later: `audit/05-suggested-tests.md` B18
(UN-1…28) + F8 (UA-1…8). 3 unreferenced dev media files deleted. **No audit server is running now** (8001 + 8002 stopped).
⚠️ **The dev server on 8000 isn't running** (it was already stopped at the finish; Claude didn't touch it): start it again before
testing the app.
**User's app tests still open:** Stage 7 (warning email, reset, Google notice), F8a (`bad name!` on Signup), F8c (sign in with
email; with `jayden` lowercase; Account page line), F8f (needs a Google account not yet used with the app).
**F9a ✅ 2026-12-02 (server):** signup emails a 6-digit "verify your email" code in the background and replies 201
`code_required` + `verify_email: true`; a right verify code at `login/verify/` activates AND signs in; sign-in on an unactivated
account with the right password → a new verify code (was 403); `find_open_login_code` takes a purpose list; resend keeps the
code's kind; wrong verify codes don't feed the F7b warning/pause (X7); signup checks the existing email LAST (X2); non-text email
/ password → 400, no 500. Audit scripts: `lib.make_user` uses the code, T-AUTH-12 updated, new `t_verify.py` (T-VER-0…5, 1b, 9:
all PASS). `t_auth` only T-AUTH-5 FAIL (F8d); T-AUTH-11 PASS is hollow until F9b rewrites it; `t_google` 16/16; `t_race_strong`
PASS. Flow doc §10 rewritten. **Audit server on 8001 is running** (Claude started it). Between now and F9c the dev app's Signup
still opens Check Email (no link comes); Login already reaches the code page. ~~Next: F8d~~
**F8d ✅ 2026-12-02 (server):** an email that already has an account gets the SAME 201 `code_required` reply as a new one (decoy
challenge, no account, password hashed once for equal timing) + "someone tried to sign up with your email" to the owner, at most
once a day (shows their username). New table `DecoyChallenge` (migration **0039**, applied audit → devcopy → dev): a decoy answers
like a real code on `login/verify/`, `login/resend/` and `password/reset/` (4…1 tries left, same waits); forgot-password uses it too
(X12). Cleanup deletes old decoys. Tests: `t_verify.py` 15/15 (new T-VER-6, 7, 8, 10, 11, 12 + T-AUTH-5: real vs decoy replies
identical, 254 ms vs 245 ms); `t_auth` all PASS (T-AUTH-5 rewritten for the new reply); `t_google` 16/16; `t_race_strong` PASS.
Flow doc §10 (signup with an existing email + Decoys) and §14 (forgot). ~~Next: F9b~~
**F9b ✅ 2026-12-02 (server):** the activation link is gone: `ActivationLink` (migration **0040**, applied audit → devcopy → dev;
devcopy + dev had 0 link rows and 0 unactivated accounts), `send_activation_email`, `resend_activation` + URL, `ActivateThrottle`
+ the `auth_activate` rate, `checks.py` name, cleanup row, `PUBLIC_API_BASE` (only the link used it), the `escape` import.
`activate/<secret>/` = a "This link is no longer used" page that never touches the database. Privacy Policy EN + FR: no more
activation links (drafts, no version change). Tests: T-AUTH-11 rewritten → PASS; T-VER-13 (Review Focus 5: an account made
before 0040 with a real old link → the link changes nothing → sign-in → verify code → activated) PASS, one-off; `t_auth` 31/31,
`t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` only T-RACE-7 + T-RL-2. `known-issues.md` KI-F9b: remove the
old link page around 2027-03. ~~Next: F9c~~
**F9c ✅ code 2026-12-02 (app):** `AuthStatusResponse.VerifyEmail`; `AuthService.KeepPendingCode(info)` shared by `SignupAsync` +
`LoginAsync`, new `IsVerifyingEmail` (cleared by `ClearPendingCode`); Signup → `/verify-code`; Verify Code says "Verify your email
… Enter it to finish creating your account." when verifying; removed `CheckEmail.razor`, `/check-email`, `ResendActivationAsync`,
`ResendActivationRequest.cs`, `PendingActivationUsername` / `EmailHint`, the 403 not_activated branches. Windows build: 0 errors.
**✅ STAGE 9 CODE COMPLETE.** **Audit server on 8001 is running** (Claude). Dev server on 8000: NOT running (start it to test).
**User to test (F9c, Windows + Android):** start the dev server → rebuild the app → (1) Sign up with a new email → "Verify your
email" → code from the email (the subject line has it) → Home. (2) Sign up again, enter `000000` five times → back to sign in.
(3) Sign up, close the app, open it, sign in → "Verify your email" → right code → Home. (4) Sign up with YOUR existing email →
the same code page, no code arrives, your inbox gets "Someone tried to sign up…" (once a day). (5) A normal sign-in still says
"Enter your code". ~~Next: the Stage 9 finish~~
**✅ STAGE 9 COMPLETE 2026-12-02** (server + app code; the user's app tests are still open). Audit DB dropped and rebuilt
from all 40 migrations; every suite on it: `t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS,
`t_api` 16 PASS + 3 INFO, only the known T-RACE-7 (F10a) + T-RL-2 FAIL. Audit findings closed this stage: **A-5** (T-AUTH-5)
and **A-8** (T-AUTH-11). Results saved in Claude's scratchpad, then `results.jsonl` / `emails/` / `media/` cleared.
**No audit server is running** (8001 stopped). **The dev server on 8000 isn't running either**: start it before testing the app.
**User's app tests still open:** F9c (the 5 steps above), plus the older ones: Stage 7 (warning email, reset, Google notice),
F8a (`bad name!` on Signup), F8c (sign in with email; with `jayden` lowercase; Account page line), F8f (needs a Google account
not yet used with the app).
**▶ Stage 10 plan written 2026-12-02, WAITING FOR THE USER'S OK:** `audit/06-fix-plan.md` → "F10 REVISED" (findings 1–13,
decisions Y1–Y7). Main changes from the original plan: no `method` column / no migration (Y1: every idempotent view takes one method),
upload limit 200/hour instead of 60 (Y3: a 429'd upload holds up the whole outbox queue), NLog network package Debug-only (Y7).
~~**▶ Next: Stage 10 (F10a → F10c → F10d → F10e) in a NEW chat.**~~
**Stage 10 plan APPROVED 2026-12-02 (all defaults).**
**F10a ✅ 2026-12-02 (server):** `idempotency.py`: `is_valid_request_id` (≤ 64 characters + a UUID, else 400 `invalid_request_id`) and
`answer_from_saved` (saved reply only for the same `path`, else 422 `request_id_reused`) used by all 3 lookups. No migration (Y1).
Probe 6/6, `t_api` T-RACE-7 PASS + T-RACE-6 PASS, only T-RL-2 FAIL. ~~Next: F10c~~
**F10c ✅ 2026-12-02 (server):** `UploadThrottle` (scope `file_upload`, settings `200/hour`) with `UserRateThrottle` on
`upload_product_image`, `add_pattern`, `add_pattern_files`. Probe on a scratch server at 3/hour: uploads 1–3 OK, the 4th → 429
"Please wait 60 minutes" + `resend_in` 3600, normal call + photo download still 200. `t_api` unchanged (only T-RL-2). No app change.
**Audit server on 8001 is running** (Claude, restarted with the F10c code). ~~Next: F10d~~
**F10d ✅ code 2026-12-02 (app):** `AuthHeaderHandler.IsOurServer` (scheme + host + port = `ApiConfig.BaseUrl`, else no token + Warn;
the 401 branch uses `sentToken`); `ImageCacheService.ToFullUrl` → `string?`, only addresses starting with one `/`, and
`DownloadImageAsync` logs + returns false for the rest. Windows build 0 errors; throwaway check (scratchpad `f10dcheck`) 15/15.
**User to test (F10d):** start the dev server, rebuild the app → photos on Home + Edit Product load, a pattern file opens,
sign-in / sign-out as normal. ~~Next: F10e~~
**F10e ✅ 2026-12-02 (app):** `NLog.Targets.Network` pinned to **6.0.0** (what NuGet already picked; "5.3.5" never existed).
**Changed from Y7:** NOT Debug-only (see decisions-log): the Release app still contains the package, but no network target
(proved: Release dll 0 `NetworkTarget` references, Debug dll 1). Debug + Release Windows builds 0 errors, 0 NU1603.
**User to test (F10e):** a Debug run with Logazmic open still shows log lines. ~~Next: the Stage 10 finish~~
**✅ STAGE 10 COMPLETE 2026-12-02.** Audit DB dropped and rebuilt from all 40 migrations; `t_auth` 31/31, `t_verify` 15/15,
`t_google` 16/16, `t_race_strong` PASS, `t_api` 17 PASS + 3 INFO, only T-RL-2 FAIL (accepted). Findings closed: **B-5** (T-RACE-7),
**B-12** (rate limit; the proxy body cap stays W13), **A-19**, **B-17** (marked in `03-findings-log.md`). Results in Claude's scratchpad
(`finish10/`), then `results.jsonl` / `emails/` / `media/` cleared. **No audit server is running. The dev server on 8000 isn't either.**
**User's app tests still open:** F10d (photos load, a pattern opens, sign-in/out), F10e (Logazmic in a Debug run), F9c (5 steps above),
Stage 7 (warning email, reset, Google notice), F8a, F8c, F8f.
~~**▶ Stage 11 plan written 2026-12-02, WAITING FOR THE USER'S OK**~~ **Approved 2026-12-02 (all defaults Z1–Z7).**
**✅ STAGE 11 COMPLETE 2026-12-02 (server only, no app change):** new `TermsAcceptance` table (one row per acceptance, never edited,
CASCADE with the account; `how` = signup / first_time / re_accept / before_history). Migration **0041** (table + backfill that stops on
"version but no time") applied **audit → devcopy → dev** (dev: 2 `before_history` rows, Jayden + DELETEthisAccountWhenever).
`api_signup` + `terms_accept` add a row in the same atomic block with the same time + IP; accepting the SAME version again = "accepted",
no row, original time kept (Z1); `account_export` adds `terms_history`; admin read-only, delete left on so deleting users in admin
still works (Z5, proved both ways); Privacy Policy EN + FR §3.1 "each version …" (draft, no bump, lawyer question 10).
Tests: Step 1 migration stop / apply / reverse + admin 9/9; Step 2 19/19; Step 3 8/8; finish: audit DB rebuilt from 41 migrations,
`t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` only T-RL-2 = identical to Stage 10.
Flow doc: `auth/03-auth-flow-explained.md` §19. ⚠️ Deploy order: `migrate` BEFORE starting this code (else deleting any user fails).
**No audit server is running. The dev server on 8000 isn't either** (start it before testing; dev DB is already migrated).
**User to test (F11, 2 min):** start the dev server → app → Settings → Download my data → `account.json` has `terms_history` with one
`before_history` entry.
~~**▶ Next: Stage 12**~~
**✅ STAGE 12 (Steps 1–3) COMPLETE 2026-12-02: THE AUDIT FIX PLAN IS DONE** except Step 4, which is yours. Plan: `audit/06-fix-plan.md`
→ "F12 REVISED" (Q1–Q6). No app or server code changed.
- **Findings log** (`audit/03-findings-log.md`): every finding has its outcome; new §1b scoreboard: **22 FAIL → 2 FAIL, both on
  purpose** (T-RL-2 accepted; T-VOL-1 = the CSV export, waiting for the CSV rework). Not fixed on purpose: B-6, B-7, B-11, A-17.
- **Docs:** `auth/03-auth-flow-explained.md` §20 "The rules in one place"; `cache-flow-complete.md` §5 (429 / 403 / 422) + §9 (the
  Stage 3 + 5 server fixes).
- **Final re-test:** audit DB rebuilt from 41 migrations, every script: 83 PASS + 3 INFO + those 2 FAILs. New tooling in
  `audit/retest/`: `t_logscan.py` (T-OPS-2: 0 secrets in the server log or the Windows app log) and `t_ops3.py` (debug page masks
  the password: PASS). No audit server is running; the dev server on 8000 isn't either.
- ⚠️ **A-11 still open on dev:** `Jayden` is superuser + staff AND signs in to the app. Fix = checklist Part A (2 minutes, admin).
**▶ Next (you): `audit/08-phase4-checklist.md`** = Part A (admin account), Part B (all 22 open app tests from Stages 3–11, in one
table), Part C (real Google with 2 throwaway test accounts), Part D (T-CLI-1…8). Tell Claude the numbers that didn't match; each gets
a small plan. After that, the roadmap's next items that don't need deployment: G-c (repo), K5 (old pattern files), the KI list.
~~**▶ Next: Stage 11 (F11: terms acceptance history, migration 0041).**~~ Same chat is fine (guide: F10–F12 share one); the plan
needs an "F11 REVISED" after reading the code, as usual. The model guide says F10–F12 can share one chat: F10a Sonnet /
medium, F10c–e Sonnet / low. Opening message: *"Read CLAUDE.md, then `claude-notes/audit/06-fix-plan.md` and
`project-status.md`. We're doing Stage 10."*
~~**▶ Stage 9 plan written 2026-12-02, WAITING FOR THE USER'S OK:** `audit/06-fix-plan.md` → "F9 REVISED" (findings 1–10,
decisions X1–X19, steps). Main new idea: a decoy challenge that acts like a real code (X11, table `DecoyChallenge`, migration 0039),
also used by forgot-password (X12). Migrations: 0039 decoy, 0040 remove ActivationLink, F10a = 0041.~~ APPROVED (all defaults).
~~**▶ Next: Stage 9 (F9a → F8d → F9b → F9c) in a NEW chat.**~~ Opening message: *"Read CLAUDE.md, then `claude-notes/audit/06-fix-plan.md`
and `project-status.md`. We're doing Stage 9."* (F9a must also fix the signup non-text 500, see the note at the top of Stage 9.)
~~**▶ Next: the user's app click-through for F5b** (add a product, edit it, rename a category: a lowercase first letter must
stay lowercase, add a link pattern, change stock with +/−; a normal save everywhere must still work). Then F5c (market views).~~

~~**▶ Next: F5e in a NEW chat (stage boundary).**~~ Opening message: *"Read CLAUDE.md, then `claude-notes/audit/06-fix-plan.md` and
`project-status.md`. We're doing Task F5e."* The model guide said Sonnet/low for the old small F5e; the expanded one touches ~15
files (services + every form): Sonnet, medium.

**▶ Stage 3 (F3a–F3d) done.** Waiting on the user's app tests (F3a-2, F3b, F3d). **Next: F4 (sync engine backs off on server errors)
in a NEW chat (stage boundary): Opus, high.**

## Done (before market mode)
- Login / signup / token auth (`AuthService`, `SecureTokenStore`).
- Inventory list (`Home.razor`), add product, edit product — full **read cache + write cache**:
  SQLite per user (`LocalDatabaseService`), outbox (`OutboxService`), sync engine (`SyncEngine`),
  negative ids for phone-only categories/subcategories/patterns, id swap after sync,
  `SyncIssues.razor` for failed changes, idempotency keys on the Django side (`idempotency.py`).
- Product grouping into subcategory rows is done in C# (`ProductListBuilder`), not Django.

## Parked on purpose (don't build unless asked)
~~Better auth~~ (now planned, see "Next: Auth" below), CSV import/export, design changes, everything in `IdeasExplanied/RandomThoughts.md`.

## Now: Market Mode
Plan: `market-mode/01-market-plan.md`

| Step | What | Status |
|---|---|---|
| M0 | Write the plan + docs | ✅ approved 2026-11-21 |
| M1 | Backend: 5 GET endpoints | ✅ built 2026-11-21 |
| M2 | C# models + cache tables | ✅ built 2026-11-21 |
| M3 | Services read side (cache first) | ✅ built 2026-11-21 — compiles; **user to run-test** (steps below) |
| M4 | Stats in C# + check against Django's `services.py` numbers | ✅ built 2026-11-21 — 332/332 checks match Python |
| M5 | Read-only pages (dashboard, detail, charts) | ✅ built 2026-11-21 — compiles; **user to run-test** |
| M6 | Backend: write endpoints | ✅ built + tested 2026-11-21 (done early, user asked for the whole backend) |
| M7 | Online writes in C# (start/end, sales, expenses, cart) | ✅ built 2026-11-21 — compiles, wire format checked; **user to run-test** |
| M8 | Remove old stats/cart endpoints + dead code | ✅ done 2026-11-21 |
| M9 | Write cache (offline) | ✅ built 2026-11-21 — compiles, outbox rules tested 34/34; **user to run-test** |

## Backend market API — finished 2026-11-21 (M1 + M6 + M8)
Full reference with Postman bodies: `market-mode/02-backend-endpoints.md`.
- `api_views.py` — old market section deleted, new "MARKET MODE" section: 5 `xxx_to_json` helpers, `read_money`,
  `read_whole_number`, `recalculate_sale_totals`, and 14 hand-written views (5 GETs + 9 writes, all `@idempotent`).
  Also cleaned: unused imports, duplicate `edit_category` / `edit_subcategory`.
- `api_url.py` — new market URL block; duplicate category lines removed.
- `serializers.py` — unused market serializers + `ProductListSerializer` removed.
- **Tested 2026-11-21:** a script ran every endpoint (happy path + every error check + idempotent replay) against the
  real DB inside a transaction that was rolled back afterwards: 40/40 passed, DB unchanged. Django web pages still 200.
  Script kept at the scratchpad (not in the repo); re-create from this description if needed.

## C# so far (M2)
- `Models/Markets/MarketModels.cs` — the 5 server models.
- `Models/Markets/MarketCacheEntries.cs` — the 5 cache tables + `CartLineCacheEntry` (phone-only cart).
- `Services/offline/LocalDatabaseService.cs` — creates / clears the 6 new tables.
- `GlobalUsings.cs` — added `Models.Markets`.
- Windows build: succeeds, 0 errors.

## M3 — what was built (2026-11-21)
- `Services/Markets/IMarketService.cs` + `MarketService.cs` — markets, stock snapshots, expenses (read only).
  Also tells AppState which market is running.
- `Services/Sales/ISaleService.cs` + `SaleService.cs` — sales, sale items (read only).
- `Services/offline/CacheCompare.cs` — shared "is the server list the same as the cache?" check that treats
  23.0 and 23 as the same (SQLite stores decimals as floating point numbers).
- `AppStateService` / `IAppStateService` — new `ActiveMarketChanged` event; `SetActiveMarket` only fires when it really changed.
- `MainLayout.razor` — loads markets once at startup (fills the cache, lights up the "live market" pill), redraws on `ActiveMarketChanged`.
- `MauiProgram.cs` — registered both services. `GlobalUsings.cs` — two namespaces.
- Windows build: succeeds, 0 errors. **Not run-tested by Claude** (needs the app window + Django running).

### How the user can test M3
1. Run Django + the app, signed in. You have a running market ("tsetadd 2"), so the red "live" pill should appear in
   the nav bar a moment after startup.
2. The log should show `Loaded 0 market(s) from the local cache` on the very first run, then
   `Saved 15 market(s) to the local cache`. On the next run: `Loaded 15 market(s)` and `found no changes`.
3. Stop Django, restart the app: the pill still shows (it comes from the cache now).
   (Snapshots/sales/expenses only load when a market page asks for them — that comes in M5.)
4. Heads-up: `LogService.LogPath` points at an old folder (`...\Blazor_Maui_Inventory_Webapp\...`) — check that's where you expect the log.

## M4 — what was built (2026-11-21)
- `Models/Markets/MarketStatsModels.cs`, `Services/Markets/MarketStatsBuilder.cs`, `Services/Markets/DashboardStatsBuilder.cs`.
- Verified against Python on real data: 332 checks, 0 differences. Details + deliberate differences in
  `market-mode/04-stats-in-csharp.md`.
- Build note: the normal build failed only because the app was open (exe locked). Compiled clean into a separate folder.

## M5 — what was built (2026-11-21)
- `Components/Pages/Market/MarketDashboard.razor` (`/market`) and `MarketDetail.razor` (`/market/{id}`) — HTML copied
  from the Django templates, all numbers from the stats builders, redraw on `MarketDataRefreshed` / `SalesRefreshed`.
- `Components/Market/` — 3 shared pieces used by both pages: `SoldRowsList.razor` (ranked list with expandable
  subcategory groups), `CustomerMixPanel.razor`, `CategoryColourPanels.razor`.
- `Services/Markets/MarketFormat.cs` — money / dates / labels / bar widths, so both pages format the same way.
- `IProductService.GetCachedProductsAsync()` — flat product list from the cache (the stats need subcategory + categories).
- Charts: `wwwroot/js/charts.js` (one function per chart, look copied from the templates) + Chart.js 4.4.1 saved in
  `wwwroot/js/vendor/chart.umd.min.js` so charts work offline. Both added to `index.html`.
- Everything the old page did with JavaScript or page reloads is now C#: tabs, expand/collapse, Sale History
  sort + search (live as you type), Inventory Sold search.
- **Read-only:** notes and expenses are shown but not editable; no End Market button yet (M7).
- Links that point at M7 pages (`/market/start`, `/sale/new`, `/sale/{id}/edit`) show "nothing at this address" until M7.

### How the user can test M5
1. Nav → Market: dashboard with 14 ended markets, total revenue $32,764.99, hourly chart, best-seller tabs.
2. Tap a past market (e.g. market 6 → $861, 8 sales). Hours read 8 PM → 11 PM. Try What's Selling tabs, expanding a
   subcategory, Sale History sort dropdowns + search ("cash", "9", "#12"), Inventory Sold search.
3. Stop Django, reopen the app → both pages still load from the cache, charts still draw.

## M7 — what was built (2026-11-21)
- `Models/Markets/MarketRequests.cs` — request bodies, the two reply shapes, `CartLineModel`.
- `Services/Markets/MarketApi.cs` — offline message + turning a Django "no" into a sentence.
- `MarketService` — `StartMarketAsync`, `EndMarketAsync`, `SaveNotesAsync`, `AddExpenseAsync`, `DeleteExpenseAsync`.
- `SaleService` — cart (`GetCartAsync`, `AddToCartAsync`, `RemoveOneFromCartAsync`, `ClearCartAsync`) +
  `CreateSaleAsync`, `UpdateSaleAsync`, `DeleteSaleAsync`, `RemoveSaleItemAsync`. Now also gets `IProductService`.
- `IProductService.AdjustCachedStockAsync(...)` — a sale's stock change copied into the product cache + inventory redraw.
- `MarketFormat` — `ReadMoney(...)` and `CustomerTypes`.
- `Components/Market/MessageBar.razor` — shared success/error banners (same behaviour as Home.razor's).
- Pages: `MarketStart.razor` (`/market/start`), `SaleNew.razor` (`/sale/new`), `SaleEdit.razor` (`/sale/{id}/edit`);
  `MarketDetail.razor` got editable notes, add/remove expenses, End Market + confirm popup; dashboard shows handed-over messages.
- **Wire check 2026-11-21:** the C# request classes were serialized with the app's JSON settings, sent to the real
  endpoints inside a rolled-back transaction (all 200/201), and the replies parsed back by the C# models correctly.

### How the user can test M7
1. Dashboard → (end "tsetadd 2" first if you don't want it running) → Start Market → lands on the new market with a green message.
2. Log New Sale: search ("whale"), Add a few, × removes one, close + reopen the app → cart still there.
   Pick payment / customer, type a discount + tip (summary updates as you type) → Complete Sale → back on the market
   page with "Sale #N completed — $X". The inventory page shows the lower stock straight away.
3. On the market page: Edit a sale (change a quantity, remove a line, delete it), save notes, add + remove an expense.
4. End Market Session → confirm popup → dashboard with "'X' has ended.", nav "live" pill disappears.
5. Stop Django → try Complete Sale → "You need to be online to do this for now. Your cart is still saved."

## M9 — what was built (2026-11-21)
Full class-by-class explanation: `market-mode/06-offline-write-cache.md`. Whole-app flow: `cache-flow-complete.md`.
- Market / sale / expense writes are phone-first + outbox, exactly like products (`-1` ids, statuses, blocking, id swaps).
- New: `MarketSyncSteps.cs`, `Models/Offline/MarketPayloads.cs`. Changed: outbox models/service, `SyncEngine`,
  `MarketService`, `SaleService`, `ProductService`, `SyncIssues.razor`, market pages. Deleted: `MarketApi.cs`.
- **404 behaviour changed app-wide:** delete → done; anything else → Failed + `IsGoneOnServer`, blocks everything
  about that thing (and sales of a gone product) until Retry/Discard. Discarding a product used in unsent sales warns
  and deletes that market activity.
- **Nav fix:** `AppState.ActiveMarketId`; "Go to Market"/"Current Market" and the launch redirect go to `/market/{id}`.
- Test steps: `06-offline-write-cache.md` §9.

## Next step (market mode)
Market mode plan is complete (M1–M9). User run-tests M3–M9. Then: whatever the user picks next
(open items: SQLite package security advisory, Bootstrap/fonts from CDN offline, product photos on the sale page).

## 🗺️ The plan now: `roadmap-to-launch.md` (trimmed by the user 2026-11-28)

Only two parts: **Part 1** files: compression + private R2 storage (K1–K5) → **Part 2** legal & publishing (prerequisites: domain,
real email, production settings; then L1–L8). Everything else (testing phase, production phase, retiring web pages, admin dashboard,
Apple/iOS/Square) was **removed from the plan on purpose**: don't plan or build it unless the user brings it back.
**Waiting on:** the user's OK + 3 open questions at the bottom of the roadmap. **Next step after the OK:** K1.

**2026-11-28: full legal + security audit plan written** (`legal/01-legal-security-audit-plan.md`, Canada only, today's app only).
New order: Stage A (user tests A9b–A10) → G-a…G-f audit fixes → K1–K5 → P-1…P-3 → L0–L8 → Stage E launch checklist.
**User's answers same day:** deployment is "keep in mind, not now" (release is months away); French documents yes; placeholders for
names (`{INSERT_LEGAL_NAME_HERE}` etc.); GitHub items moved to the future new-repo audit; D-2–D-5 use Claude's defaults.
New gap **G25** (Google signups skip the terms/18+ boxes) → fix **G-g**.
**▶ Next: Stage A**: the user runs `auth/06-stage-a-test-checklist.md` and reports failed step numbers. Then G-a…G-f, K1–K4, L2/L3 drafts.
**G-g ✅ applied by Claude 2026-11-28** (while the user tests): new Google accounts saved with no terms version / 18+ → Accept Terms page
("One last step" wording via new `/me/` field `terms_never_accepted`). Files: `api_views.py` (`find_or_create_google_user`, `current_user`),
`CurrentUserResponse.cs`, `IAppStateService.cs`, `AppStateService.cs`, `AcceptTerms.razor`, `Login.razor`. Backend check 11/11 in a
rolled-back transaction; Windows build 0 errors. **User to test:** checklist 10.2.
**G-a ✅ applied by Claude 2026-11-28**: no more Google Fonts / jsDelivr. New: `wwwroot/css/fonts.css`, `wwwroot/fonts/poppins/` (10 woff2 +
`OFL.txt`), `wwwroot/css/vendor/bootstrap.min.css`, `wwwroot/js/vendor/bootstrap.bundle.min.js`; `index.html` points at them. Build 0 errors.
**User to test:** checklist 12.
**G-b ✅ applied by Claude 2026-11-28**: `LogService.cs` (log in `AppDataDirectory/logs/app.log` everywhere, Logazmic `#if DEBUG`,
`ClearLog` deletes the folder safely), `AuthService.cs` (ClearLog at the end of `LogoutAsync` + `DeleteAccountAsync`). Debug + Release
build 0 errors; NLog clear/restart sequence tested 4/4 in a throwaway console app. **User to test:** checklist 13.
**G-d ✅ applied by Claude 2026-11-28**: `settings.py` (SessionAuthentication removed from REST_FRAMEWORK; new `ADMIN_URL` from env,
default `admin/`), `urls.py` (`path(settings.ADMIN_URL, ...)`). Test client 4/4 + 5/5 (rolled back), `manage.py check` clean.
**User to test:** checklist 14.
**G-e ✅ applied by Claude 2026-11-28**: new `inventory/cleanup.py` (`delete_old_rows`, `start_daily_cleanup_if_due`), new
`inventory/middleware.py` (`DailyCleanupMiddleware`, added to MIDDLEWARE before axes), `cleanup_auth_rows` now calls `delete_old_rows`,
`AXES_DISABLE_ACCESS_LOG = True`. Test 10/10 (rolled back). ⚠️ Claude also ran the real command once on the dev database: it deleted
36 already-expired one-time rows (codes, links, Google attempts, a ticket), nothing live. **User to test:** checklist 15.
**G-f ✅ applied by Claude 2026-11-28**: `api_views.py` `google_start` scope `openid email` (was `openid email profile`; name never used).
Redirect checked (rolled back). **User to test:** checklist 16.
**All G-steps that aren't GitHub are now built (G-a, b, d, e, f, g).** G-c waits for the new-repo audit.
Next: user finishes Stage A + checklists 10.2, 12–16 → then K1 (files) or L2 drafts, user's pick.
**L2 drafts ✅ written by Claude 2026-11-28**: `legal/drafts/` (Privacy Policy, Terms, delete-account, home; EN + FR) + `README.md`
(placeholders, `needs K1/K2/K4` sentences, claim → code sources, 6 lawyer questions, publishing checklist). **User to review.**
New gap **G26** found while drafting (other devices keep a deleted account's cache).
**L3 drafts ✅ written by Claude 2026-11-28**: `legal/internal/` (7 files + README). **User to review.**
**Everything in the audit that can be done before deployment is now drafted or built**, except G26 (small fix) and Part 1 files (K1–K4).
**G26 ✅ applied by Claude 2026-11-28** (option A, `legal/02-g26-plan.md`): backend `DeletedAccountToken` (migration 0031, applied),
`inventory/authentication.py`, `account_delete`, `cleanup.py`, settings; app `SessionEvents`, `AuthHeaderHandler`, `AuthService`
(+`IAuthService`), `MainLayout`, `Login`. Test 8/8 (rolled back); builds 0 errors. **User to test:** checklist 17.
**K1 ✅ applied by Claude 2026-11-28** (details: `auth/05-a10k-private-media-plan.md` top): new `inventory/files.py`; `models.py`
upload_to → random names; `serializers.py` image/file → `/api/files/...`; `api_views.py` upload checks, `delete_product` deletes files,
2 download views + `FileDownloadThrottle`; `api_url.py` 2 routes; settings `file_download` rate. No migration, no app change.
Test 17/17 (rolled back, temp media). **User to test:** checklist 18.
**K2 ✅ applied by Claude 2026-11-28** (details: `auth/05-a10k-private-media-plan.md` top): `media_processing.py`, `files.py` (cap,
thumbnails, quota), migration 0032 (applied), views/serializer/`/me/`/route, `process_existing_media` command, pikepdf in requirements;
app Account page storage bar. Test 19/20 (the 1 = test assumption), build 0 errors. **User to test:** checklist 19 (incl. running
`process_existing_media` on the 20 old files when ready).
**K3 ✅ applied by Claude 2026-11-28** (details: `auth/05-a10k-private-media-plan.md` top): `PhotoShrinker.cs` (Windows + Android
platform decoders, upright), Add/Edit Product limits + shrink, `ImageCacheService.GetLocalFileAsync`, `ProductService.OpenPatternFileAsync`,
Edit Product pattern open. Thumbnails: no list shows photos, nothing to change. Windows build 0 errors; Android code compiles alone 0/0;
Windows shrink tested on a sideways GPS photo. **User to test:** checklist 20 (incl. building Android in VS).
**Part 1 (files) is done apart from K4 (R2, deploy-time) and K5 (import old pattern files: needs to know where they are).**
**K3b ✅ applied by Claude 2026-11-28** (user found a refused file turning into a Sync Issue): pattern types widened to documents
(Word/Excel/PowerPoint/OpenDocument/RTF/text, no zips, no macros) in `files.py` + new app `UploadRules.cs` with the SAME rules, checked
before anything is queued. Cross-check: app = server on 26/26 sample files (verdict + message). **User to test:** checklist 21.
**Legal documents now open INSIDE the app (full-screen panel, offline copy) via `GET /api/legal/<page>/`; web pages kept only for Google/Play (2026-11-28).** **Legal pages + accepting ✅ applied by Claude 2026-11-28** (`legal/03-legal-pages-plan.md`): documents moved to
`Inventory_management_django_backend/legal_documents/` and served at `/privacy/`, `/terms/`, `/delete-account/` (+ `/fr/`) with a Draft
banner; app links everywhere you agree; Terms check is now the DEFAULT for every API view + `inventory.W001` safety net; "What's changed"
(`TERMS_CHANGES`) on the re-accept page. **User to test:** checklist 22.
**2026-11-28: TERMS_VERSION set to "2026-11-28" (full drafts published) → every account re-accepts once.** **How to publish a policy change from now on:** edit `legal_documents/*.md` (EN + FR) → new date in `TERMS_VERSION` → one-line `TERMS_CHANGES`.
**Android build fixed 2026-11-28** (aapt2 path-length limit → Android temp files moved to `%LocalAppData%bmiobj`; see decisions-log).
Next: user's results (checklists 1–22) → fix failures.

## Next: Auth (user asked 2026-11-21)
Plan: `auth/01-auth-plan.md` (main) + `auth/02-backend-auth.md` (backend detail). **Approved 2026-11-22.** Working mode: snippets only, small steps with mini tests (working-rules §8).
The Django web app is being retired; only `/api/` stays. New accounts: activation button in an email; every password sign-in: a 6-digit emailed code.

| Step | What | Status |
|---|---|---|
| A0 | Plan written | ✅ approved 2026-11-22 (answers in plan §10) |
| A1 | Urgent clean-up (A1a secret key + password print + DEBUG/hosts, A1b debug print + check --deploy, A1c Android backup + debug-only http) | ✅ A1a ✅ done + 4/4 tests passed 2026-11-22 (key in .env, DEBUG off by default, ALLOWED_HOSTS from .env, password print gone); A1b ✅ done (debug print gone, check --deploy: only the 4 https warnings, fixed at deploy time); A1c ✅ done 2026-11-22 (allowBackup=false, http config attached only in Debug via MainApplication attribute) |
| A2 | Retire web pages, drop SessionAuthentication | ⬜ |
| A3 | Knox tokens + devices + app reacts to 401 (outbox kept). Mini-steps: **A3a** knox tokens from login/signup (Postman test) · A3b logout endpoint + app calls it · A3c app reacts to 401 · A3d devices list + revoke + 10-device limit | ✅ A3a ✅ done 2026-11-22 (knox installed, login/signup return knox tokens + expiry, 30-day sliding); A3b ✅ done (logout/ + logout-all/ endpoints, app tells server on logout, offline logout still works); A3c ✅ done (SessionEvents noticeboard, AuthHeaderHandler clears a rejected token + raises it, MainLayout → /login, Login shows message; injected as `Sessions`); A3d ✅ done (DeviceSession → knox token CASCADE, create_device_token helper, sessions/ list + delete, 10-device cap, app sends device_name/platform). **A3 complete.** Flow doc: `auth/03-auth-flow-explained.md` |
| A4 | Activate account by email button. Mini-steps: **A4a** UserSecurity table (activated, email_key, terms, 18+) · A4b activation email + link page, signup gives no token · A4c login refuses not-activated + resend · A4d app: CheckEmail page + messages | ✅ A4a ✅ done 2026-11-22 (UserSecurity table, admin, get_user_security helper; real account row ticked activated by hand); A4b ✅ done (ActivationLink hashed secret, console email, activate page, signup = no token + email/terms/18+ checks); A4c ✅ done (login: password first, then 403 not_activated; activate/resend/ with same reply always + 1/min); A4d ✅ done (Check Email page, signup boxes, login → Check Email when not activated, resend with 60 s countdown). **A4 complete.** |
| A5 | Code on every password sign-in (2FA). Mini-steps: **A5a** backend (EmailCode, login → code_required, login/verify/, login/resend/) · A5b app (VerifyCode page) | ✅ A5a ✅ done 2026-11-22 (EmailCode hashed code+challenge, login → code_required, login/verify/ 5 tries, login/resend/ 1/min max 5); A5b ✅ done (VerifyCode page, challenge kept private in AuthService memory, resend countdown from server, device name sent with verify). **A5 complete.** |
| A6 | User's real account fix-up (manual, plan §7) | ✅ done in A4a (row added + activated ticked in admin) |
| A7 | Google sign-in (Django as middleman). Mini-steps: **A7a** setup: Google Cloud dev project + ngrok fixed domain + .env (no code) · A7b Django start + callback (browser test) · A7c Django exchange (Postman) · A7d app (WebAuthenticator, PKCE, button) · A7e Windows Google sign-in (WinUIEx) | 🟨 A7a ✅ setup done 2026-11-22 (ngrok dev domain in ALLOWED_HOSTS, Google dev project in Testing + Web client + callback URL, GOOGLE_* + PUBLIC_API_BASE in .env); A7b ✅ done (SocialIdentity, OAuthAttempt, AppLoginCode; google/start/ + google/callback/; AppSchemeRedirect for vividlyhooked://); A7c ✅ done (google/exchange/: one-time code + PKCE verifier → token, link_required → 409); A7d ✅ + A7e ✅ done (Android + Windows Google sign-in; Windows passes WinUIEx's own `state` through as windows_state). **A7 complete.** |
| A8 | Connect/disconnect Google, "account already exists" flow. Mini-steps: **A8a** backend (LinkTicket, google/link-ticket/, google/link/confirm/, google/disconnect/, me/ fields) · A8b app (Settings section + LinkAccount page) | ✅ A8a applied by Claude 2026-11-22 (backend; fixed activate/resend/ URL-order bug). A8b applied by Claude 2026-11-22 (app: AccountSettings page at /account + nav links, LinkGoogle page, AuthService refactor: shared RunGoogleBrowserAsync, ConfirmGoogleLinkAsync, ConnectGoogleAsync, DisconnectGoogleAsync; me/ fields in AppState). ✅ Built + tested by user 2026-11-22. **A8 complete.** |
| A9 | Account & Security page. Mini-steps: **A9a** signed-in devices + sign out one / all others · A9b change password + set password (Google-only) · A9c forgot password · A9d delete account (required by Play + Apple) · A9e download my data (data only: JSON + CSV, no photo/pattern files) · A9f terms re-accept | 🟨 A9a ✅ (devices list, sign out one / all others; logout-all keep_current). A9b applied by Claude 2026-11-22: password/change/ (signs out other devices), password/set/start/ + password/set/ (Google-only, emailed code), settings.APP_NAME used in all emails/pages. A9c applied by Claude 2026-11-22: password/forgot/ (always same reply + decoy challenge) + password/reset/ (signs out every device, activates if needed), ForgotPassword page + link on Login. A9d applied by Claude 2026-11-22: account/delete/start/ (Google-only code) + account/delete/ (typed DELETE + password/code; deletes photo + pattern FILES then user → CASCADE; goodbye email), app: Delete account card (unsent-changes warning) + AuthService.DeleteAccountAsync wipes token/cache/photos/pending files. A9e applied by Claude 2026-11-22: account/export/ (POST, 3/day throttle) returns a zip (account.json + 9 CSVs + README, no photo/pattern files), app: "Your data" card → Windows saves to Downloads, phones open the share sheet. A9f applied by Claude 2026-11-22: /me/ returns terms_ok + terms_version_required; terms/accept/ (both boxes, version must match settings.TERMS_VERSION else 409); app: AcceptTerms page (/accept-terms), Routes guard + MainLayout send users there, /account stays open (export/delete without agreeing). Real terms links come in A11. A9b–A9f not built/tested yet |
| A10 | Security sweep (lockouts, limits, audit, alerts). Plan: `auth/04-a10-security-plan.md` (A10a–A10k) | 🟨 plan agreed 2026-11-24 (admin deferred to A13 dashboard; terms check yes; 12+ chars + capital + special; notices stored, no new emails). A10a applied by Claude 2026-11-24: rate limits on every auth view (per IP signed-out, per user signed-in), default 1000/hour, DB cache (`createcachetable`), TRUSTED_PROXY_HOPS, throttle errors → {error, resend_in}. A10b applied by Claude 2026-11-24: django-axes (5 wrong → 15 min per username+IP), `check_password` helper for all 6 password checks, JSON lockout reply. A10c applied by Claude 2026-11-24: AuthEvent audit log (needs_attention flag, username kept), log_auth_event in check_password/create_device_token + every account action, last_login set at sign-in, read-only admin, `cleanup_auth_rows` command. A10e applied by Claude 2026-11-24: Argon2 hashing, 12+ chars with capital + lowercase + number + special (`inventory/password_rules.py`), signup now uses the shared rules, app hints updated. A10f applied by Claude 2026-11-24: forgot-password + resend-activation emails sent in a background thread (`send_in_background`), so replies take the same time with or without an account. A10g applied by Claude 2026-11-24: HasAcceptedTerms on 36 inventory/market views (403 terms_required); app: AuthHeaderHandler → SessionEvents.TermsRequired → MainLayout → /accept-terms; SyncEngine keeps rows Pending on 403 terms_required AND on 429 (fixes an A10a gap). A10i applied by Claude 2026-11-24: HTTPS_ONLY env switch (SSL redirect, proxy header, secure cookies, HSTS 1 h to start); `check --deploy` clean with it on. A10j applied by Claude 2026-11-24: BlankSecretsFilter + LOGGING, print → logger, pip-audit fixes (Django 5.2.19, DRF 3.18.3, pillow 13.0.0, dotenv 1.2.4, sqlparse 0.6.1). Claude's smoke test of A10a–A10g on a project copy: 22/22 pass. dotnet audit: SQLitePCLRaw advisory → sqlite-net-pcl bumped to 1.11.285 (user rebuilt, audit clean 2026-11-24). Consent-IP fix applied 2026-11-24 (UserSecurity.terms_accepted_ip at signup / Google signup / re-accept; admin + export). User still to: test in the app. A10k plan written 2026-11-24 (`auth/05-a10k-private-media-plan.md`): waiting for the user's OK + 3 answers (storage, pattern file types, existing files). |
| A11 | Legal pages + Google verification + Play forms | ⬜ needs S5–S7 |
| A12 | Sign in with Apple | ⏸️ later (needs a Mac) |

## ⚠️ Before launch: switch email from the terminal to real sending (user, 2026-11-22)
Right now `EMAIL_BACKEND` is the **console** backend: activation links and sign-in codes are only **printed in the runserver terminal**.
The logic is finished and works; only delivery is missing. Before real users:
1. `settings.py` needs the SMTP lines (`EMAIL_HOST`, `EMAIL_PORT`, `EMAIL_USE_TLS`, `EMAIL_HOST_USER`, `EMAIL_HOST_PASSWORD`, `EMAIL_TIMEOUT`)
   reading from `.env`. The snippet was given 2026-11-22; check whether it's in.
2. Pick an email provider (S2), send from `no-reply@<domain>`, add SPF/DKIM/DMARC DNS records (needs the domain, S1).
3. `.env` / Render: `EMAIL_BACKEND=django.core.mail.backends.smtp.EmailBackend` + the provider's SMTP values.
   (Gmail + App password also works for quick personal testing, not for launch.)
4. ~~`PUBLIC_API_BASE` = the real https domain~~ (removed in F9b: no email has a link any more).

