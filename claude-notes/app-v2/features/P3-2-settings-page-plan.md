# P3-2 · Settings page: plan (approved 2026-12-15, all picks)

*Written and approved 2026-12-15 (all picks Q-S1…Q-S7; you may change things once you see it). Branch `v2/p3-2-settings`. How it turns out will go in `flows/P3-2-settings-explained.md`.*

Master plan step 3.2: the real **Settings** page replaces the temporary `/settings` (`Components/Pages/SettingsTemp.razor`,
DATA-4 Task 7 + DATA-2 Task 6). It covers **fields, categories on/off, low stock default, business profile + logo, theme picker,
layout profiles + "link this device"** (DATA-2/3/4 UI, DS-1/3, ACC-1/2), in the Phase 2 look.

## 1. What the temporary `/settings` page does today (every item must still work after)

**A. Account settings** (same on every device, online only, AD-2):
1. "Use categories" tick. 2. "Use subcategories" tick. 3. "Low stock level" number (empty = no low-stock warnings,
   `FieldLimits.LowStockMin`–`LowStockMax`). 4. One "Save account settings" button.

**B. Business profile** (online only):
5. Display name (max `DisplayNameMax`; empty on the server = the username is shown). 6. Business name (max `BusinessNameMax`).
7. Business type (7 choices from `BusinessProfileModel.BusinessTypes`, "Not picked" first). 8. "Save profile" button.
9. Logo: shows the current one (through the image cache), "Remove logo", or a file picker. A picked image is checked for
   15 MB, shrunk on the device (`PhotoShrinker`), checked like a product photo (`UploadRules.CheckPhoto` + storage quota), then uploaded.

**C. Layout profile** (this device; settings work offline, make / rename / delete need the internet):
10. "This device uses" picker (switching = "link this device" to another device's profile). 11. The offline note when the device
    has no profile yet (id 0). 12. Home sort (8 choices). 13. Show out of stock. 14. Show discontinued. 15. Page size 10–500.
16. Theme mode: same as the device / light / dark. 17. The column list (shown only, read-only). 18. "Save layout"
    (refused with a sentence when the profile id is 0). 19. Rename this profile. 20. New profile = a copy of this one, and this
    device moves to it. 21. Delete this profile (off when it's the only one; the device moves to the first one left).

**D. Product fields** (online only):
22. Each field: on/off tick, name box + "Save name", ↑ / ↓ (off at the ends), its kind and "built-in" / "your own field".
23. Pick-list fields: options box (one per line, blank lines skipped) + "Save options". 24. Your own fields: Delete → inline
    "Delete X? This removes it from N products." (N counted on the phone) → Yes / Cancel. 25. Add your own field: name, kind
    (8 kinds), options when it's a pick list.

**E. Page behaviour**: 26. One message line (green done / red problem) for the last action. 27. One action at a time
(double-tap guard). 28. A background refresh (account settings, profiles, fields) reloads the page, except while saving.
29. Event handlers removed when you leave. 30. The "TEMP LINK TO DESIGN" at the top.

## 2. What you asked for (wishlist, answers, master plan)

| Id | What you wrote | Where it lands |
|---|---|---|
| DS-1 + Q8 | Themes: pick ONE brand colour (8 one-tap swatches, a colour wheel, or from the logo); the app builds light + dark from it, readable whatever you pick | "Look" group: 8 swatches + "Your own colour" (Q-S3) |
| DS-19 | Dark mode for each theme | "Look" group: Automatic / Light / Dark |
| DS-20 / P2-D7 | The app's own Reduce motion switch (its box was promised for this page) | "Look" group |
| DS-9 | Theme change blends instead of flashing | Already in `ThemeService` (cross-fade); checked, not rebuilt |
| DS-3 | Everyone picks a theme in setup | Setup is 3.7; this page builds the same pickers so 3.7 can reuse them |
| DATA-3 | Turn categories and/or subcategories on or off | "Inventory" group, 2 switches |
| DATA-2a + Q25 | Low stock: one account default, each product can override | "Inventory" group |
| DATA-2 (all) | Fields: built-in + suggested + your own; on/off, rename, order, pick lists, delete | "Product fields" group |
| DATA-1 | SKU can be turned off (hidden, kept) | It's a field row like the others |
| DATA-4 + Q5 + Q27 | Account settings on the server; device settings in layout profiles; "link this device" = stay matched | Groups are split and labelled "All your devices" vs "This device" |
| ACC-1 + Q7 | Display name; top-left shows business name + logo, else the app's name + icon | "Business" group (the bar already follows it) |
| ACC-2 + Q23 | Business name, logo, business type (only used later to pre-tick fields in setup) | "Business" group |
| AD-2 | Account settings need the internet, with the plain sentence | Every "All your devices" change |
| FIX-1 | Plain words | Every sentence still from the services / `FriendlyMessages` |

Not on this page: table columns and stat cards (HOME-3, page 3.3), the setup wizard and device setup (3.7), pulling the colour from
the logo (Q-S3), the Account & security page (3.5).

## 3. The new page, top to bottom (one scrolling page, Apple-style grouped lists)

Large title "Settings". Groups, each with a small heading and a grey line saying where it's saved:

1. **Business** · *All your devices*: logo (tap to change, "Remove"), business name, your name (display name), business type.
2. **Look** · *This device*: brand colour (8 round swatches + "Your own colour"), Appearance (Automatic / Light / Dark),
   Reduce motion switch. A change shows at once.
3. **This device's layout**: "Matches: Desktop ▸" (pick another profile = link this device to it), Rename, "Make a new layout
   from this one", Delete. Plus today's Home items: sort, show out of stock, show discontinued, page size (3.3 may move these to Home).
4. **Inventory** · *All your devices*: Use categories, Use subcategories (switches), Low stock level.
5. **Product fields** · *All your devices*: one row per field (switch + name + kind). Tap a row → a sheet (`Modal`) with rename,
   options (pick lists), Move up / Move down, Delete (your own fields; asks first with the product count). "Add a field" at the end
   opens the same sheet empty.

Phone: full width, 16 px sides. Windows: one centred column, 720 px max. One coral button per screen: on the page itself there
is none (things save as you change them, Q-S1); in a sheet it's its Save / Add.

## 4. Phase 2 pieces it uses, and what's new

Uses: `Card`, `TextField`, `Select`, `Button`, `IconButton`, `Icon`, `Modal` (field sheet + delete questions), `ToastHost`
(done / problem messages, with the failed switch flipping back), `Skeleton` (first load, no "Loading..."), `Badge` ("Built-in").

New (shown on `/design` first, like every Phase 2 piece):
- **`Switch`** (`Components/UI/Switch.razor`): the on/off switch from the mockups (`.switch`), whole row 44 px, `role="switch"`.
  Nothing in Phase 2 has one yet; Home's filters (3.3) will reuse it.
- **`SettingsGroup` + `SettingsRow`**: the grouped list (heading, where-it's-saved line, rows with a label on the left and the
  control or a ▸ on the right). Why: 5 groups × several rows would otherwise copy the same markup ~25 times.
- **`SwatchPicker`**: the 8 round swatches + "Your own colour", one row, ticks the chosen one. Reused by setup (3.7).
- **`Segmented`** (Automatic / Light / Dark): 3 buttons in one pill, like iPhone settings. Small; could be `Tabs` instead, but
  tabs mean "switch page" to a screen reader, so a separate piece is clearer.

Also: the small text helpers now inside the page (`OptionsFromText`, `KindName`, the "1 product / N products" sentence) move to a
plain class `Services/offline/SettingsText.cs` so a C# check can test them.

## 5. Steps (one commit each, each with its mini test; failing check first where there's logic)

**Step 1 · `Switch`, `SettingsGroup` / `SettingsRow`, `Segmented`, `SwatchPicker`** on `/design`.
Test: new `t_settings_live.mjs` part "design": switch flips by tapping anywhere on the row + Space, `aria-checked` follows,
segmented arrow keys, swatch tick moves, 44 px targets, light + dark; uicheck `/design` at 390 + 1280.

**Step 2 · `SettingsText`** (moved helpers). Test: new C# `settingstextcheck`: fails first (no class), then options splitting,
kind names, product-count sentence.

**Step 3 · New `Settings.razor` (same `/settings` address) with Business + Inventory** (the two "all your devices" groups).
Save rules from Q-S1; offline → switch flips back + the AD-2 sentence; logo pick / remove with today's checks.
Test: `t_settings_live.mjs` part "account" on the dev server: each item A1–A3, B5–B9 saved and still there after a reload;
too-long name / bad low stock message; offline sentence (server stopped).

**Step 4 · Look + This device's layout.** Theme changes save to the profile (offline OK, synced later) and show at once;
link / rename / new / delete profile with today's rules (C10–C21). Fix **B-29** here (a save only writes `SettingsJson`), because
saving on every change makes that window more likely. Test: part "device": every C item, theme survives a restart, a second
window on the same profile follows; `layoutcheck` still green + a new row for B-29 (fails first).

### Step 4 in detail (written 2026-12-15, before any Step 4 code; OK'd by you the same day)

**The two new groups** (between Business and Inventory, like section 3):

- **Look** · *This device · works offline*: `SwatchPicker` (brand colour), `Segmented` Appearance (Automatic / Light /
  Dark = `system` / `light` / `dark`), `Switch` Reduce motion. A change goes on the page at once (`ThemeService.ApplyAsync`),
  then saves to this device's layout profile (`SaveSettingsAsync`: phone first, outbox, sent later). MainLayout already
  re-applies the theme on `ProfilesChanged`, so a restart and a matched device both get it with no new code.
- **This device's layout** · *This device and any device that matches it*:
  1. "Matches" row showing the profile's name + ▸. Tap → a `Modal` listing the profiles (a tick on the current one);
     tapping another links this device to it (`UseProfileAsync`) and the whole page redraws with its look and layout.
  2. "Rename" row → `Modal` with a name box + Save (the sheet's one coral button). A refused name stays in the box with the
     reason under it.
  3. "Make a new layout from this one" row → `Modal` with a name box + "Make it". This device moves to the new one (today's rule).
  4. Home sort (`Select`), Show out of stock + Show discontinued (`Switch`), Page size (box that saves on leave / Enter,
     like low stock).
  5. "Delete this layout" (red row, off when it's the only one) → `Modal` with a red Delete (Q-S7). The device moves to
     the first one left (today's rule).
  Make / rename / delete need the internet: offline the sheet stays open and its toast says the service's sentence.

**No layout profile yet (id 0, a brand-new device that was offline at its first start).** Today the old page refuses
"Save layout". **My pick:** the Look and Home items still change the page (so the app feels alive), but a note under the
group says "Not kept yet: connect to the internet once so this device gets its own layout." Rename / new / delete rows are
off. Nothing is queued (there's no id to send it to).

**Page size check.** New `SettingsText.ReadPageSize(text)` + rows in `settingstextcheck` (fails first): empty, letters,
9, 10, 500, 501, " 50 " → refused / taken with a plain sentence ("Page size must be from 10 to 500.").

**B-29 fix.** Today `SaveSettingsAsync` reads the cached row, changes `SettingsJson`, and writes the WHOLE row back. A
background refresh landing between the read and the write has its new name / time overwritten by the old ones. Saving on
every switch makes that more likely. Fix: write only the settings column, in one statement
(`UPDATE LayoutProfileCache SET SettingsJson = ? WHERE Id = ?`), so there's no stale copy to write back. It goes in a tiny new
class `Services/Settings/LayoutCacheWrites.cs` (no MAUI in it) so `layoutcheck` can run it on a real SQLite file.
New `layoutcheck` rows (written first, they fail because the class doesn't exist yet): the settings are saved; a name +
time changed by a "refresh" after the row was read are still there after the save; an id that's gone returns false. Plus
one row that replays today's whole-row write and shows it loses the name (so you can see the bug was real).
`layoutcheck` gains the `sqlite-net-pcl` package (the same version as the app).

**Checks for Step 4:** `t_settings_live.mjs` part "device" (dev server): every C item (C10-C21) through the new rows; a
swatch / appearance / reduce motion change shows at once and is still there after the app restarts; a change made on the
server to the same profile (like a matched device would) shows after a refresh; uicheck `settings` at 390 + 1280;
`layoutcheck` + `settingstextcheck` green; Windows + Android 0 errors. Plus part "offline" gains: a theme change works with
the server stopped and is sent once it's back.

**Step 5 · Product fields group + field sheet.** Every D item through the sheet. Test: part "fields": on/off, rename, options,
move, add each kind, delete with the count, refused name (duplicate / too long) shows under the box; `t_fields_live` still green.

### Step 5 in detail (written 2026-12-15, before any Step 5 code; OK'd by you the same day, all picks)

**Where the code goes.** `Settings.razor` is already ~1,080 lines. The fields group only talks to `IFieldService` and shares
nothing with the other groups, so it gets its own file: **`Components/Settings/ProductFieldsGroup.razor`** (+ `.razor.css`),
next to `Components/Products/` and `Components/Market/`. `Settings.razor` just writes `<ProductFieldsGroup />` where the
temporary "More settings" group is now (that group goes). Q-F1 below.

**The group** · *Product fields · All your devices · needs the internet to change*. Note under it: "Which boxes the product
form shows, in this order." One row per field, in form order:
- **Left part = one button** (opens the field's sheet): the field's name, and under it a small grey line with its kind
  ("Money", "Pick list · 3 options") and a `Badge` "Built-in" for built-in fields. A ▸ at its right end.
- **Right part = the on/off switch** for that field ("Show on the product form"). It saves at once, like the Inventory
  switches: offline it flips back and the toast gives the AD-2 sentence (`FieldService.OfflineMessage`).
- Why two parts: today's `Switch` makes the whole row its target, and a row can't be a switch and a button at once.
  So `Switch` gains an **`AriaLabel`** parameter. With no words given (`ChildContent` empty) it draws only the switch,
  still with a 44 px target, and screen readers say "Show Cost on the product form, switch, on". Shown on `/design` first,
  like every new piece. Q-F2 below.
- Last row: **"Add a field"** (a ▸ row), which opens the same sheet with empty boxes.

**The field sheet** (`Modal`, title = the field's name). From top to bottom:
1. **Name** box (`TextField`, max 40).
2. **Options** box (pick lists only): one option per line (`SettingsText.OptionsFromText`, like today), with a hint
   "One option per line."
3. **Move up / Move down** (two small buttons; off at the ends, D22). These save **at once**, and the sheet stays open so you
   can tap again. The list behind the sheet moves too.
4. **Delete this field** (your own fields only, red text button). *(As built: the SAME sheet changes to the question, to avoid
   two sheets swapping in one tap, see decisions-log Step 5.)* This **swaps** the sheet for the delete sheet, which asks
   "Delete Yarn weight? This removes it from 4 products." with the count from `CountValuesAsync` (Q-S7). Built-in fields have no
   Delete, like today (Q-S4).
5. Footer: Cancel + **Save** (the sheet's one coral button). Save sends the name and the options in **one**
   `UpdateAsync` (only the parts that changed; nothing changed = it just closes).

**The add sheet** (same `Modal`, title "Add a field"): Name, **Kind** (`Select`, the 8 `SettingsText.KindChoices`), Options
(shown only when Kind is "Pick list"), footer Cancel + **Add**. After a successful add the sheet closes and the toast says
`Added "Yarn weight".`

**Where a "no" shows (the same idea as Steps 3–4):**
- A name or options problem shows **under its own box** and the sheet stays open. To know *which* box, the sheet runs the
  phone checks itself before sending. The service already has them, but they are `private`: **`FieldService.CheckLabel` and
  `CheckOptions` become `public static`** (no change in what they do). This is easier to follow than guessing the box from the
  sentence.
- Offline: the toast says the AD-2 sentence, the sheet **stays open** so nothing typed is lost (like Rename layout).
- Anything else (30 custom fields already, the server refusing something the phone didn't catch): a toast.

**Saving rules:** one save at a time (`RunOneAtATimeAsync` + `_sheetBusy`, the same as the page's), the Save / Add button shows
`Loading` while it's sent. A background refresh (`Fields.Changed`) redraws the list, but not while a save is running, and never
touches the boxes of an open sheet.

**Words:** the toasts are "Field saved.", "Moved.", `Added "X".`, `Deleted "X".`, "X is on the product form now." /
"X is off the product form. Its values are kept." (that second one says why switching off is safe).

**Checks for Step 5:**
- `t_settings_live.mjs` part **"fields"** (dev server, a throwaway field each run, deleted at the end): switch a built-in field off
  and on (still that way after a reload); rename; a duplicate name ("Cost") and a 41-character name show under the name box;
  add each of the 8 kinds; a pick list with options, then edit its options; an empty option list refused under the options box;
  Move up / down (order after a reload, buttons off at the ends); delete shows the right product count and the row is gone;
  built-in fields have no Delete.
- Part **"design"** gains rows for the words-less `Switch` (`aria-label` read out, 44 px target, Space flips it).
- Part **"offline"** gains: a field switch flips back with the toast; the sheet stays open on Save with the toast.
- `t_fields_live` still green; uicheck `settings` at 390 + 1280; Windows + Android 0 errors.
- There's no new logic in a plain class (only `private` → `public` checks), so no new C# check. The live part covers them.

**Questions for Step 5 (my pick first; "all picks" if fine):**
- **Q-F1 · Own file for the fields group?** **Pick:** yes, `Components/Settings/ProductFieldsGroup.razor`. Otherwise
  `Settings.razor` grows to ~1,450 lines. Other choice: keep everything in `Settings.razor` like Steps 3–4.
- **Q-F2 · The switch on the row.** **Pick:** the switch stays on the row (as in section 3: one tap turns a field off) with
  the new `AriaLabel` mode. Other choice: the row only opens the sheet, shows "On" / "Off" before the ▸, and the switch lives
  in the sheet. Simpler code, but turning a field off then takes 3 taps.
- **Q-F3 · Move up / down in the sheet save at once.** **Pick:** yes, like the old ↑ / ↓ (the sheet stays open). Other choice:
  the moves wait for Save. Harder to follow, because the list behind the sheet wouldn't move.

**Step 6 · Clean-up + notes.** Delete `SettingsTemp.razor` and the design link (Q-S6); remove any now-unused `app.css` rules (searched
first). uicheck `/settings` at 390 + 1280, light / dark / reduce motion; Windows + Android 0 errors. Flow doc, `project-status.md`,
`decisions-log.md`, bug log. No new data is collected, so no Privacy Policy change.

### Step 6 in detail (written 2026-12-15, before any Step 6 code; waiting for your OK)

**What I found when I searched first:**
- `SettingsTemp.razor` (489 lines, `/settings-temp`) is opened by nothing any more: Step 5 removed the "More settings" row.
  No test, menu or `.cs` file points at it. Its "TEMP LINK TO DEISGN" is the **only** link to `/design` in the app.
- Every service method and `SettingsText` helper it calls is also used by `Settings.razor` or `ProductFieldsGroup.razor`, so
  deleting the page leaves no dead C# behind.
- It only uses **Bootstrap** classes (`card`, `btn`, `form-check` …), not `app.css` ones. So deleting it frees **no** `app.css`
  rules. This branch never changed `app.css`, and the new Settings files' own CSS (`Settings.razor.css`,
  `ProductFieldsGroup.razor.css`) has no unused rules.
- `app.css` does have ~95 classes nothing uses (the old top bar `nav-*`, old footer `site-footer*`, `page-head*`, `metric*` …),
  but those were freed by Phase 2 (Task 13), not by Settings, and a few only *look* unused because the page builds the name
  (`metric--@kind`, `tag--@kind`, `gc-@n`). The decisions log already says they go "with Bootstrap in Phase 3". Q-C1 below.

**What Step 6 changes:**
1. Delete `Components/Pages/SettingsTemp.razor`. (`/settings-temp` then shows the app's normal "not found".)
2. **`uicheck` learns `/settings`'s own Look controls.** Today `--dark` / `--reduce-motion` only work on `/design` (they press
   that page's preview switches). On `/settings` it will press the real ones instead: Appearance = Dark
   (`[data-test="look-mode"] [data-value="dark"]`) and the Reduce motion switch (`look-reduce-motion`). Before pressing, it
   **writes down** what Appearance and Reduce motion were, and in its `finally` puts **both back** (like `back-to-profile` on
   `/design`). These are real saves (this device's layout profile, sent to the dev server), so the "put back" matters.
   `/design` keeps working exactly as today.
3. Notes: flow doc (Step 6 section + the "Step 6 deletes both" line), `project-status.md`, `decisions-log.md`, bug log (any
   new bug the screenshots show, same day).

**Checks for Step 6:**
- `uicheck settings` at 390 + 1280 in **light, dark, reduce motion, dark + reduce motion** (8 runs), each 4/4, and I look at
  every screenshot myself (dark knob, swatches' ticks, sheet colours, the field rows' "Built-in" badge in dark).
- After the runs: Appearance and Reduce motion on `/settings` are what they were before (checked by reading them).
- `uicheck design --dark --reduce-motion` still 4/4 (the `/design` path didn't break).
- `/settings-temp` no longer opens the old page; `cssrules`, `iconcheck`; `t_settings_live account` + `fields` once each
  (nothing on the page changed, so once is enough); Windows + Android 0 errors.

**Questions for Step 6 (my pick first; "all picks" if fine):**
- **Q-C1 · The ~95 old unused `app.css` classes.** **Pick:** leave them for now. They aren't Settings', some are only
  *named* unused (built names), and the decisions log already puts them with the Bootstrap removal later in Phase 3, where
  each page clears its own. Other choice: remove the clearly-dead groups now (`nav-*`, `site-footer*`, `nav-drawer*`,
  `nav-user-*`: ~65 classes, the old top bar and footer), with screenshots of every page before / after.
- **Q-C2 · `/design` with no link.** **Pick:** as Q-S6 said: no link anywhere; I open it by its address. Nothing to add.

**Step 7 · Your app test**, then one reviewer on the branch diff, fixes, merge.

### Step 7a · Your app test, round 1 (2026-12-15; plan written before any code, waiting for your OK)

You said: (1) some select boxes (e.g. the new field's **Kind**) can't scroll to the end and cut parts off; (2) remove from
Settings the things Home already has (show out of stock, show discontinued, sort); (3) the layout part should include the
theme, so the theme follows the layout across the account. Otherwise it looks good.

**1 · Select lists cut off in a sheet (B-46).** Measured in the app at 390 px: the "Add a field" sheet's middle part (the
part that scrolls) is only **213 px** tall, and the Kind list opens **inside** it, 336 px tall, with its **own** scroll. So
there are two scroll boxes, one inside the other. The list's last options sit under Cancel / Add, and on a touchscreen,
scrolling the list never moves the sheet (the list holds on to the scroll on purpose, so the page behind doesn't move).
Every `Select`, `MultiSelect` and `Dropdown` inside a sheet does the same; on the page itself it's fine (the page is the only
scroll box there).
- **Fix (pick):** inside a sheet, the list opens **in place**: it pushes the boxes under it down instead of floating over them,
  and it has no scroll of its own, so the sheet is the **only** thing that scrolls. Then the code that already scrolls an
  opening list into view (`appUi.showWhole`) brings the whole list up. Two CSS rules (`Dropdown.razor.css`:
  `.ui-modal .ui-dropdown__panel` not floating; `Select.razor.css` / `MultiSelect.razor.css`: no height limit inside
  `.ui-modal`). No C# change. Outside sheets nothing changes.
- Other choice: on phones every select opens its choices as its own sheet (like iPhone). Bigger change, a new piece.
- **Check first (fails today):** `t_settings_live` part "fields" opens Add a field at 390 px, opens Kind, and checks the
  **last** option (Date) can be scrolled to, is fully above the Cancel / Add bar, and picks when tapped. Same for the Kind list
  at 1280.

**2 · Remove Home's own choices from Settings.** Home already has **Sort** (column headers), **Show out-of-stock** and **Show
discontinued** (its filter bar), and they save into the same layout profile. So "Home sort", "Show out of stock" and "Show
discontinued" go from Settings (the rows, their `Set...Async` methods, `SortOptions` and `SettingsText.SortChoices` if
nothing else uses it). The saved values don't change; Home keeps using them.
- **Page size stays** (Q-R1): Home has no way to change it, so removing it would leave no way at all.

**3 · The theme belongs to the layout.** How it's saved already works the way you describe: the brand colour, Appearance and
Reduce motion are stored **in the layout profile** (`LayoutSettings.Theme`), so every device that matches a layout already
shares its theme, and switching a device to another layout switches its theme. What's wrong is the **page**: "Look" sits in
its own group saying "This device", which hides that. So:
- **One group, "Layout"** (Q-R2), under the note "This device, and any device that matches it · works offline". Rows in
  this order: **Matches ▸** (first, so you see which layout you're changing), **Brand colour**, **Appearance**, **Reduce
  motion**, **Page size**, then Rename / Make a new layout / Delete.
- The "not kept yet" note (no layout profile on a brand-new offline device) stays, once, on that group.
- No data or server change; the C# that saves the theme is the same (`SaveThemeAsync`).

**Checks:** the new B-46 check (fails first, then passes); `t_settings_live` parts `device` + `offline` updated (no sort /
out of stock / discontinued rows; the Look checks look inside the Layout group); `account`, `fields`, `design` once each;
uicheck `settings` at 390 + 1280 light / dark; `t_selects_live` (the selects on `/design`, outside sheets: unchanged);
Windows + Android 0 errors. Notes: flow doc, status, decisions, bug log.

**Questions (my pick first; "all picks" if fine):**
- **Q-R1 · Page size.** **Pick:** keep it in the Layout group (Home can't change it). Other choice: remove it too, and Home
  gets a "show 100 / 250 / 500" choice in 3.3.
- **Q-R2 · One "Layout" group with the theme inside.** **Pick:** yes, as above. Other choice: keep "Look" as its own group
  just above, with its note changed to "Part of this layout · all devices that match it".
- **Q-R3 · Select in a sheet.** **Pick:** the list opens in place inside sheets (small CSS fix). Other choice: an iPhone-style
  choices sheet on phones.

## 6. Questions (my pick first; say "all picks" if fine)

- **Q-S1 · Save as you go, or Save buttons?** **Pick:** like iPhone settings: switches, swatches and picks save at once; a text box
  saves when you leave it or press Enter (a small tick shows it saved). No page-level Save buttons. If an "all devices" change fails
  (offline), it goes back to how it was and a toast says why.
- **Q-S2 · One long page or tabs?** **Pick:** one page with the 5 groups (Windows too); it's ~1.5 phone screens without the
  fields list. Tabs hide things.
- **Q-S3 · "Your own colour".** **Pick:** the device's own colour picker (one tap opens it), and the palette engine makes any
  colour readable, like the swatches. "From your logo" waits for the setup wizard (3.7), where the logo is uploaded first.
- **Q-S4 · Reordering fields.** **Pick:** Move up / Move down inside the field's sheet (dragging is fiddly on a phone and hard
  with a screen reader). Built-in fields can be renamed, switched and moved but never deleted, like today.
- **Q-S5 · Home's sort / show out of stock / discontinued / page size.** **Pick:** keep them here under "This device's layout"
  for now; 3.3 (Home) decides whether they move to Home's own filter sheet.
- **Q-S6 · The `/design` page link.** **Pick:** removed from Settings; Claude opens `/design` by its address (only debug builds
  ever needed it).
- **Q-S7 · Deleting a layout profile or a field.** **Pick:** a `Modal` with a red "Delete" (instead of today's inline Yes / Cancel),
  same sentence with the product count.
