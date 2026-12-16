# P3-2 · The Settings page, explained

Plan: `features/P3-2-settings-page-plan.md`. Branch `v2/p3-2-settings`. This doc grows one section per step.

## Step 1 (2026-12-15): the four new pieces

The Settings page is a list of groups (like iPhone settings). Before building the page, four small pieces were made in
`Components/UI/` and shown on `/design` (section "Settings pieces", `#ds-settings`), the same way every Phase 2 piece was.
Nothing on the real `/settings` page changed yet.

### `Switch` (on / off)

```razor
<Switch @bind-Checked="_useCategories" Hint="Shown on Home">Use categories</Switch>
```

- **Same idea as `Checkbox`** (3.1): a real `<input type="checkbox">` sits inside a `<label>`, invisible. Because it is inside the
  label, a tap **anywhere on the row** flips it, Space flips it, and the browser does all of that for free. `role="switch"`
  makes a screen reader say "switch, on" instead of "checkbox, ticked".
- What you see is drawn next to the input: a 44 x 26 **track** (soft outline colour when off, coral when on) and a 20 px
  **knob** that slides 18 px to the right. While you press, the knob stretches a little (like the iPhone's).
- The knob is white in light mode (`--color-surface-raised`). In dark mode that token is dark brown, so a dark-mode rule
  gives the knob the near-white text colour instead (`:root[data-mode="dark"] .ui-switch__knob`).
- Words on the left, switch on the right, row at least 44 px: the whole row is the target.

### `SettingsGroup` + `SettingsRow` (the grouped list)

```razor
<SettingsGroup Title="Inventory" Where="All your devices" Note="Empty = no low-stock warnings.">
    <Switch ...>Use categories</Switch>
    <SettingsRow Label="Appearance"> <Segmented ... /> </SettingsRow>
    <SettingsRow Label="This device matches" Value="Desktop" OnClick="OpenProfiles" />
    <SettingsRow> <TextField Label="Low stock level" ... /> </SettingsRow>
</SettingsGroup>
```

- **Why they exist:** 5 groups x several rows would otherwise copy the same markup ~25 times on one page.
- `SettingsGroup` draws the small heading, the grey "where it's saved" line, a white card for the rows, and an optional note
  under the card. Its heading names the section for screen readers (`aria-labelledby`, each group gets its own id).
- **The thin line between rows:** every row (SettingsRow and Switch) carries the class `ui-row-line`. The group's CSS says "a
  `ui-row-line` right after another `ui-row-line` gets a 1 px line on top". So the first row has no line, and a page never draws
  its own dividers. (`::deep` is needed because the rows are other components with their own scoped CSS.)
- `SettingsRow` has three shapes, picked by what you give it:
  1. **`OnClick`** → the whole row is one `<button>`: label, then the value in muted text, then a coral chevron. It reaches
     the card's edges so the press tint fills the row. One tap at a time while `OnClick` runs (the same guard as `Button`).
  2. **`Label` + a control** → label left, control right. If the control is too wide to fit beside the label (the
     Automatic / Light / Dark pill on a phone), it moves **under** the label instead of squeezing it (bug B-38).
     `Stacked="true"` always puts it under (used for the colour swatches).
  3. **Only a control** → it fills the row (a `TextField`, which brings its own label).

### `Segmented` (Automatic / Light / Dark)

```razor
<Segmented Items="_appearanceItems" @bind-Value="_mode" Label="Appearance" />
```

- Looks like `Tabs` (a raised pill on a soft bar) but is a **radio group**: tabs tell a screen reader "this switches what's
  shown below", which isn't true here. So: `role="radiogroup"` with one `role="radio"` button per choice.
- Keyboard, the normal radio way (code copied from `Tabs`): only the chosen one is in the Tab order; the arrow keys pick the
  next / previous one at once and move the focus to it (past the last goes round to the first).
- Tapping the one already chosen does nothing (the page isn't told twice).
- Dark mode: the bar colour and the raised pill are the same brown there, so the track uses the page colour (`--color-bg`)
  to make the pill visible.

### `SwatchPicker` (the brand colour)

```razor
<SwatchPicker @bind-Value="_brand" />
```

- The 8 one-tap colours come from `ThemePalette.Swatches`. Their names ("Coral", "Blush"...) come from a new small helper
  `ThemePalette.SwatchName(hex)` next to that list, so a screen reader says the name and not "#EFA9B3". Keep the two in the
  same order when the swatches are tuned.
- The 8 are a radio group (same keys as `Segmented`). The chosen one shows a dark tick (readable on every soft swatch) and a ring.
- **"Your own colour" (Q-S3):** the 9th circle has an invisible `<input type="color">` lying over it, so one tap opens the
  device's own colour picker. It uses `@bind:event="onchange"`, so the page hears about the colour **once, when the picker
  closes**, not on every drag (the page will save it). The colour is turned into "#RRGGBB" capitals like the swatches.
  If the saved colour isn't one of the 8, this circle shows it with the tick; otherwise it's an empty dashed circle with a +.
- The 9 circles wrap as one row (`display: contents` on the radio group so it adds no box of its own, bug B-39).
- The swatch colour is written on the element (`style="background:#..."`): it's the user's data, not a design colour, so it
  isn't in the CSS (the "colours only from tokens" rule is about the CSS).

### Checks

- `minitests/p2/uicheck/t_settings_live.mjs design` (app running + signed in): **39/39, twice in a row**. Switch (tap on the
  words, on the empty middle of the row, Space, focus ring, off can't change, aria-checked), group (heading, where-line, note,
  lines between rows), rows (whole-row button, tap + Enter, long label wraps, long value ends in ...), Segmented (radios, tap,
  arrows + focus, wraps round, 44 px, label never cut), swatches (names, tap, tick, arrow, own colour, + on Lilac's line),
  44 px targets + no sideways scroll at 390 and 1280, dark colours, and it puts everything back.
- `uicheck design --within .ds-page`: 4/4 at 390 + 1280, light, dark, dark + reduce motion. `cssrules` (30 files) and
  `iconcheck` (56 uses) pass. `themecheck` 85/85 (ThemePalette changed). `t_theme_live` 13/13. Windows + Android 0 errors.
- One check had to be loosened: on a 150 % screen a 1 px line measures 0.67 px, so "a line is there" means "more than 0".

## Step 2 (2026-12-15): `SettingsText`, the small text helpers

The old Settings page (`SettingsTemp.razor`) had four small helpers written inside the page. Code inside a `.razor` page can
only be tried by opening the app, so they moved to a plain class, `Services/offline/SettingsText.cs`, that a small C# check
can run on its own. **Nothing changed in what they do**: the same lines, now in one place both the old page and the new
page (Step 3) use.

| Helper | What it does | Used for |
|---|---|---|
| `KindChoices` | the 8 kinds a NEW field can have, each with its plain name ("Short text", "Pick list"...) | the "add a field" list |
| `KindName(kind)` | `"yes_no"` → `"Yes / no"`; also `"photo"` → `"Photo"`, `"patterns"` → `"Pattern files"` (built-in only); a kind it doesn't know is shown as it is | the grey line under each field |
| `OptionsFromText(text)` | the options box (one per line) → a list: each line trimmed, blank lines skipped, `null` → empty list | saving a pick list's options |
| `ProductCount(n)` | `1` → `"1 product"`, anything else → `"N products"` | "Delete Colour? This removes it from 3 products." |

Two things worth knowing:
- `OptionsFromText` **doesn't** refuse repeats ("Red" twice). That's the save's job: `FieldValueRules.CleanOptions` refuses it
  with "The option "Red" is in the list twice." One job per method.
- Windows line ends (`\r\n`) work because `Trim()` also removes the leftover `\r`.

The page now calls them as `SettingsText.KindName(field.Kind)` and so on. `Services.Offline` is already in `GlobalUsings.cs`,
so the page needed no new `@using`.

### Checks

- New `minitests/p3-2/settingstextcheck` (C#, links the app's `SettingsText.cs`, no copy; run `dotnet run`). It **failed
  first** (the class didn't exist, so it couldn't build), then **24/24**: options splitting (8 cases: spaces, blank lines,
  `\r\n`, spaces inside an option, empty, only blanks, null, repeats kept), every kind name + an unknown kind, the 8 kinds in
  the add list (photo / patterns not in it), and 0 / 1 / 2 / 250 products.
- Windows + Android 0 errors.

## Step 3 (2026-12-15): the new `Settings.razor` with Business + Inventory

The real page now lives at `/settings` (`Components/Pages/Settings.razor` + `.razor.css`). It has the two groups whose
settings change **all your devices**: Business and Inventory. The old page moved to **`/settings-temp`** (same code, only
its address changed) because Look, layout and product fields still live there until Steps 4-5. A temporary last group,
"More settings", opens it. Step 6 deletes both. *(Done: Step 5 removed the row, Step 6 deleted the page.)*

### What's on the page

```
Settings                                   (h1, 28 px)
Business · All your devices · needs the internet to change
  Logo          [picture] [Add a logo / Change] [Remove]
  Business name [............]  "Shown top-left with your logo."
  Your name     [............]
  Business type [Not picked  v]
Inventory · All your devices · needs the internet to change
  Use categories            (switch)
  Use subcategories         (switch)
  Low stock level [....]    note: empty = no low-stock warnings
More settings (temporary) -> /settings-temp
```

Phone: full width with 16 px sides. Windows: one column, 720 px at most, centred. While the cache is read the first time,
grey skeleton shapes show instead of "Loading...".

### How a change is saved (Q-S1: no Save buttons)

Every item maps to one call on `IAccountSettingsService` (the same service the old page used, unchanged except one line):

| You do | The page calls | Sent with it |
|---|---|---|
| flip Use categories / subcategories | `SaveSettingsAsync` | the other two settings **as saved now** |
| leave the Low stock box, or press Enter | `SaveSettingsAsync` | the two switches as saved now |
| leave Business name / Your name, or press Enter | `SaveProfileAsync` | the other two profile values **as saved now** |
| pick a Business type | `SaveProfileAsync` | the two names as saved now |
| pick a logo / tap Remove | `UploadLogoAsync` / `RemoveLogoAsync` | (its own call) |

**"As saved now"** matters. Say you type a new business name but haven't left the box yet, then pick a business type: the
type's save sends the OLD business name. A half-typed box is never sent by another box's save.

The page keeps two copies of everything:
- `_savedSettings` / `_savedProfile`: what the cache (and so the server) has;
- the shown values (`_useCategories`, `_lowStockText`, `_businessName`...): what you see, which can be ahead of the saved
  copy for a moment (a switch moves at once) or wrong (a typed "abc").

A text box only saves if its text is different from the saved copy, so leaving a box you didn't change sends nothing,
and Enter followed by leaving the box sends only once.

### What happens when it fails

| Why | Switch / Business type | Text box |
|---|---|---|
| **No internet** (the service returns the AD-2 sentence) | goes back to how it was + toast "Connect to the internet to change this. It changes it on all your devices." | the text goes back to the saved value + the same toast |
| **Refused** (phone check or server: empty name, "abc", 100001) | goes back + toast with the reason | the text **stays**, the reason shows under the box, nothing is saved |
| Logo problem (too big, not a picture, no storage left) | - | toast with the reason |

The page tells "no internet" apart by comparing the error with `AccountSettingsService.OfflineMessage`.

**The low stock box** reads its text with the new `SettingsText.ReadLowStock` (Step 2's class): empty = "no warnings"
(null), digits 0-100,000 = that number, anything else ("abc", "-1", "2.5", "1,000") = the sentence "Low stock level must
be a whole number from 0 to 100,000.". That sentence now lives once, in `SettingsText.LowStockProblem`, and
`AccountSettingsService` uses it too (it had its own copy). `SettingsText.LowStockText` does the opposite (null -> "").

**The "Saved" tick:** after a text box saves, a small green tick + "Saved" shows on its label's line, at the right, for 2
seconds. It sits there with `position: absolute` so nothing on the page moves when it comes and goes. Its `<span
role="status">` is always on the page (empty most of the time), so a screen reader hears "Saved" when the words appear.

### One save at a time (`RunOneAtATimeAsync`)

Two quick changes (flip a switch, then the other one, before the first save finished) must not cross. Each save:
1. waits its turn (`SemaphoreSlim` with 1 place: a queue of one);
2. builds what it sends from the saved copy **at that moment** (so it includes what the save before it saved);
3. updates the saved copy when it succeeds.

The old page did "one save at a time" by **ignoring** a second tap. Here that would be wrong: the second switch would show
"on" but never be saved. Waiting instead keeps every tap.

While any save is running (`_savesRunning > 0`), a background refresh (`AccountSettings.Changed`) doesn't redraw the page:
it could briefly show the value from before the save. When no save is running it reloads everything from the cache, but a
box you're typing in keeps its text: only a box still showing the old saved value takes the new one.

### The logo row

- No logo: a soft coral square with the shop icon, and "Add a logo". With one: the picture (56 px, shown whole, never
  cropped), "Change" and a red "Remove". While it's shrinking / uploading, a skeleton circle takes the picture's place.
- The picker is the same trick as Switch and "Your own colour": an invisible `<input type="file">` (Blazor's `InputFile`)
  lies over a label that looks like a small secondary button. A tap anywhere on it opens the device's picker; Tab reaches it,
  and the focus ring goes round the label (`:focus-within`). Bug B-40: lying "inside" the label made it 41 px tall (the
  border isn't inside); it now covers the border too (`inset: -1.5px`).
- The checks before uploading are the old page's, in the same order: under 15 MB, shrink on the device (`PhotoShrinker`),
  `UploadRules.CheckPhoto`, then the storage quota. Removing doesn't ask first (a logo can be picked again).
- The top bar follows by itself: `NavBar` listens to `AccountSettings.Changed`.

### Checks

- `minitests/p3-2/settingstextcheck`: 16 new rows for `ReadLowStock` + `LowStockText`. **Failed first** (no such method),
  then **40/40**.
- `t_settings_live.mjs account` (dev server, app signed in): **27/27, twice in a row** on a freshly started app. Every
  item A1-A3, B5-B7, B9: changed, still there after the page reloads; the 4 bad low stock values refused under the box and
  not saved; empty name refused; the tick shows and leaves; the top bar shows the new business name; no Save button; 44 px
  + no sideways scroll at 390 and 1280; then every value put back (it skips the logo if the account already has one).
- `t_settings_live.mjs offline` (dev server stopped): **4/4, twice**. The switch flips back by itself with the "Connect to
  the internet..." toast, a typed business name goes back with nothing under the box, and a bad low stock level is still
  refused under the box (that check runs on the phone, no server needed).
- `uicheck settings`: 4/4 at 390 and 1280 (light). Dark / reduce motion on `/settings` wait for Step 6 (uicheck can only
  switch them on `/design`; setting `data-mode` by hand doesn't apply the dark palette, which theme.js writes).
- `cssrules`, `iconcheck` (60 uses) pass; no raw colour in `Settings.razor.css` (searched by hand: cssrules only reads
  `Components/UI`). Windows + Android 0 errors.

## Step 4 (2026-12-15): Look + This device's layout (+ B-29)

Two more groups on `/settings`, between Business and Inventory. Both belong to **this device's layout profile** (DATA-4),
so unlike Business / Inventory they **work offline**: a change is saved on the phone at once and sent later by the outbox.

### What's on the page

- **Look** · *This device · works offline*: the 8 swatches + "Your own colour" (`SwatchPicker`), Appearance Automatic /
  Light / Dark (`Segmented`; `system` / `light` / `dark` in the profile), Reduce motion (`Switch`).
- **This device's layout** · *This device, and any device that matches it*:
  - "Matches  Windows ▸": opens a sheet listing your layouts, a tick on this device's one. Tapping another = "link this
    device" (`UseProfileAsync`): the page redraws with that layout's look and Home items.
  - "Rename this layout ▸" and "Make a new layout from this one ▸": each opens a sheet with a name box and one coral button.
  - Home sort (`Select`), Show out of stock, Show discontinued (`Switch`es), Page size (a box that saves on leave / Enter,
    with the "Saved" tick, like low stock; 10 to 500, `SettingsText.ReadPageSize`).
  - A red "Delete this layout" (off when it's the only one) opens a sheet asking first (Q-S7).
- The "More settings" row at the end now only says "Product fields" (Step 5 moves them).

### How a Look change shows at once

1. You tap a swatch. The page shows the tick straight away (`_brand = brand`).
2. `SetBrandAsync` waits its turn (`RunOneAtATimeAsync`, the same one-at-a-time line as Step 3).
3. It copies what's saved (`_savedLayout.Copy()`), changes only the brand, and calls `SaveThemeAsync`:
   - `AppTheme.ApplyAsync(wanted.Theme)` puts it on the page first (theme.js cross-fades, unless reduce motion is on);
   - then `SaveLayoutAsync` saves the whole settings to this device's profile (`LayoutProfiles.SaveSettingsAsync`: outbox
     row first, then the cache, then `ProfilesChanged`);
   - if that fails (very rare: it's only the phone's own database), the old theme goes back on the page and a toast says why.
4. MainLayout hears `ProfilesChanged` and re-applies the theme from the cache. That's also what happens when the app starts,
   and when a matched device's change comes in with a refresh. So there's no new code for "survives a restart" or "follows
   another device".

Appearance, Reduce motion and the Home items work the same way (Home items skip the theme step).

### No layout profile yet (id 0)

A brand-new device that was offline at its very first start has no profile yet (LayoutProfileService, step 5). Then:
the Look and Home items still change the page, `SaveLayoutAsync` keeps the change in the page only (nothing to queue it
for), and both groups show the note "Not kept yet: connect to the internet once so this device gets its own layout."
Matches / Rename / New / Delete are off.

### The sheets (online only)

| Sheet | Calls | Works | Offline | Refused |
|---|---|---|---|---|
| Matches | `UseProfileAsync`, then re-read | closes, toast "This device now matches ..." | works (it's only this device's choice) | - |
| Rename | `RenameAsync` | closes, toast | sheet stays open + toast "Connect to the internet..." | stays, reason under the box (empty, too long, name used) |
| New | `CreateAsync` (a copy of this layout), then `UseProfileAsync` | closes, toast; this device matches the new one | same as Rename | same, plus "at most 10" |
| Delete | `DeleteAsync` | closes, toast "Deleted X. This device now matches Y." (GetCurrentAsync moved it to the first one left) | toast | toast ("You need at least one layout profile.") |

### B-29: why a save now writes only the settings

Before: `SaveSettingsAsync` read the cached row (`FindAsync`), changed its `SettingsJson`, and wrote the WHOLE row back
(`UpdateAsync`). A background refresh can land between that read and that write (e.g. the profile was renamed on another
device). The write then put the OLD name and time over the new ones. Saving on every switch made that more likely.

Now: `LayoutCacheWrites.SaveSettingsJson(db, id, json)` runs one SQL statement,
`UPDATE LayoutProfileCache SET SettingsJson = ? WHERE Id = ?`. It never holds an old copy of the row, so there is nothing
stale to write back. It lives in its own tiny class (no MAUI) so `layoutcheck` can run it on a real SQLite file. The service
still does `FindAsync` first, only to say "That layout profile no longer exists." before queueing anything.

### Checks

- `minitests/p3-2/settingstextcheck`: `ReadPageSize` (10 rows) and `PageSizeText` (2 rows). **Failed first** both times
  (no such method), now **52/52**.
- `minitests/data-4/layoutcheck`: 5 new rows on a real SQLite file. **Failed first** (no `LayoutCacheWrites`), now
  **38/38**. One row replays the old whole-row write and shows it really did put the old name back.
- `t_settings_live.mjs device` (dev server, app signed in): **24/24, twice in a row**. Each Look change shows on the page at
  once (the page's coral / `data-mode` / `data-reduce-motion` change) and is still there after the app's page reloads; C12-C15
  saved and kept, 4 bad page sizes refused under the box; rename (empty refused); a theme change made in the dev database
  (like a matched device) shows here after a refresh, without undoing this device's name or sort; new layout (a used name
  refused), pick, delete (asks first); 44 px + no sideways scroll at 390 and 1280; everything put back.
- `t_settings_live.mjs account` again: **27/27** (Step 3 still fine). uicheck `settings` 4/4 at 390 + 1280 (light).
- `t_settings_live.mjs offline` gained 3 rows for Step 4 (reduce motion changes offline and stays; rename says it needs the
  internet). **7/7 twice** with the dev server stopped. Started again, the queued change reached the server within ~40 s.
- Bug B-42 (a dimmed page once after a sheet closed; not reproduced) is in the bug log.

## Step 5 (2026-12-15): Product fields

The last group on `/settings`. It replaces the temporary "More settings" row, so nothing on `/settings` sends you to the
old page any more (`/settings-temp` still exists until Step 6 deletes it). Every change here changes the product form on
**every device**, so like Business / Inventory it **needs the internet** (AD-2).

### Where the code is (Q-F1)

`Components/Settings/ProductFieldsGroup.razor` (+ `.razor.css`). `Settings.razor` only writes `<ProductFieldsGroup />`.
Why a file of its own: the group only talks to `IFieldService` and shares nothing with the other groups, and `Settings.razor`
was already ~1,080 lines. The new folder is added to `Components/_Imports.razor`, next to `Components/Products`.
The group copies `Settings.razor`'s ideas, with its own copy of each: `RunOneAtATimeAsync` (one save at a time),
`_savesRunning` (a background refresh doesn't redraw while a save runs), `_sheetBusy` (a sheet's buttons wait), and
`OnFieldsChanged` (`Fields.Changed` → re-read the list; it never touches the boxes of an open sheet).

### What's on the page

One row per field, in form order:

```
| SKU                                ▸ | (switch) |
| Short text  [Built-in]               |          |
```

- The **left part is one button** (name, the kind line, the "Built-in" badge, a ▸). It opens the field's sheet.
  The kind line for a pick list also counts the options: "Pick list · 3 options" (`KindLine`).
- The **right part is the on/off switch** (Q-F2). A row can't be both a button and a switch (the `Switch` makes its whole
  row the target), so `Switch` got an **`AriaLabel`** mode: give it no words, only `AriaLabel`, and it draws just the
  switch (52 × 44 target, no row line) and screen readers say "Show SKU on the product form, switch, on".
- Last row: "Add a field ▸".

### The switch

`SetOnAsync(field, on)`: the switch shows the change at once (`field.Enabled = on`), then waits its turn and calls
`Fields.UpdateAsync(id, { Enabled = on })`. Worked → re-read the list + toast ("X is off the product form. Its values are
kept."). Didn't (offline, or the server said no) → it flips back + the toast says why.

### The field's sheet

Name box, Options box (pick lists only, one per line; the new **`TextFieldType.LongText`** = the same `TextField` drawn
as a several-line `<textarea>`), Move up / Move down, and for your own fields "Delete this field".

**Save** (`SaveEditAsync`), in 3 numbered steps in the code:
1. What changed? The name (trimmed) and / or the options (`SettingsText.OptionsFromText`, compared line by line with
   `SameOptions`). Nothing → the sheet just closes.
2. The phone's checks first, so each reason goes under **its own box**: `FieldService.CheckLabel` (empty, too long, a name
   another field has, capitals ignored) and `FieldService.CheckOptions` (at least one, each 1-50 letters, no repeats).
   These were `private` inside FieldService; Step 5 only made them `public static`, they do the same as before.
3. One `UpdateAsync` with only what changed. Worked → sheet closes, toast "Field saved.". Offline (or anything else) →
   toast, and the **sheet stays open** so nothing typed is lost.

**Move up / Move down** (Q-F3) save at once (`Fields.MoveAsync`, which swaps the field with its neighbour), the list behind
the sheet moves, and the sheet stays open so you can tap again. Off at the ends: the sheet only keeps the field's **id**
(`_editId`) and looks the field up in the fresh list each time (`EditField`), so "first / last" is always up to date.

**Delete** (your own fields only; built-in ones can't be deleted, Q-S4): `CountValuesAsync` counts the products with a
value (on the phone, from the product cache), then the **same sheet** changes to the question "Delete Yarn weight? This
removes it from 4 products." with Cancel (back to the boxes) and a red Delete (Q-S7). Why the same sheet and not a second
one: closing one sheet and opening another in the same tap is the kind of moment where B-42 (a page left dimmed) was seen.

### "Add a field"

A second sheet: Name, Kind (`Select` with the 8 `SettingsText.KindChoices`), Options (only when Kind is "Pick list"), Add.
Same order as Save: phone checks under their boxes first, then `Fields.CreateAsync`; offline / "at most 30 custom
fields" → toast, the sheet stays open.

| Action | Calls | Worked | Offline | Refused |
|---|---|---|---|---|
| Switch | `UpdateAsync(Enabled)` | toast | flips back + toast | flips back + toast |
| Save (sheet) | `UpdateAsync(Label and / or Choices)` | closes, toast | stays open + toast | name / options: under the box; else toast |
| Move up / down | `MoveAsync` | list moves, sheet stays | toast | toast |
| Delete | `CountValuesAsync`, then `DeleteAsync` | closes, toast | question stays + toast | toast |
| Add | `CreateAsync` | closes, toast | stays open + toast | under the box; "at most 30" toast |

### Checks

- `t_settings_live.mjs fields` (new part, dev server): **33/33, twice**. Switch a built-in field off / on (kept after a
  reload); Built-in badge; no Delete on a built-in; "SKU" (another field's name in capitals) and an empty name refused
  under the box; maxlength 40; rename a built-in and back; add each of the 7 other kinds and a pick list (blank lines
  skipped → "3 options"); an empty option list refused under the options box; edit options (kept after a reload, shown one
  per line); Move up / down (sheet stays open, kept after a reload, off at the ends); Delete asks with the product count,
  Cancel goes back, Delete removes it; 44 px + no sideways scroll at 390 and 1280 (the sheet too); every "P35 ..." test
  field deleted at the end, built-in put back.
- Part `design` gained 3 rows for the words-less `Switch`: **42/42**. Part `account` checks the new group is there and
  "More settings" is gone: **27/27**. Part `offline` gained 2 rows (a field switch flips back with the toast; a sheet's
  Save offline keeps the sheet open with the typed name): **9/9 twice** with the dev server stopped.
- `t_fields_live` 20/20; uicheck `settings` 4/4 at 390 + 1280 (light), `design` light + dark; `cssrules`; `iconcheck`
  65 uses; Windows + Android 0 errors.
- New in the bug log: **B-43** (on a phone, a toast sits over the lowest box of an open sheet for a few seconds, open) and
  **B-44** (not an app bug: ~4 live runs in an hour hit the dev server's 1,000 requests / hour; how to reset it locally).

## Step 6 (2026-12-15): clean-up, and dark / reduce motion checked

### What went

- **`SettingsTemp.razor`** (the old page at `/settings-temp`) is deleted. Nothing opened it any more (Step 5 removed the
  "More settings" row), and every service method and `SettingsText` helper it called is still used by `Settings.razor` or
  `ProductFieldsGroup.razor`, so no C# was left unused. `/settings-temp` now shows the app's normal "Sorry, there's nothing
  at this address."
- Its "TEMP LINK TO DEISGN" went with it. `/design` has **no link anywhere** now (Q-S6); Claude opens it by its address.
- **No `app.css` rules** went: the old page only used Bootstrap classes, and this branch never touched `app.css`. The ~95
  old unused classes there (old top bar, footer ...) wait for the Bootstrap removal later in Phase 3 (Q-C1).

### The screen behind the page (B-45, found by the dark checks)

The dark screenshots showed `/settings` dark only **inside its cards**: the page's light headings sat on white. Why: the
theme puts its colours on `<html>` (`--color-bg` and the rest), and each new-look page paints its own box with them, but
`<body>` is painted by **Bootstrap**, which is always white. `/design` had the same problem (its rounded box sits on white).

The fix is one rule in `wwwroot/css/ui.css`:

```css
body:has(.ui-screen) {
    background-color: var(--color-bg);
    ...
}
```

Read it as: "while the page shows something with the class `ui-screen`, paint the body with the theme's page colour".
`Settings.razor` and `Design.razor` put `ui-screen` on their outer box. Why not just paint `body` always: today's old pages
(Home, Market ...) still use Bootstrap's dark text, which would become unreadable on a dark screen. So each page rebuilt in
Phase 3 adds `ui-screen`; once all of them have it, the rule can become a plain `body` rule.

In light mode this changes `/settings` too: the page behind the cards is now the theme's soft cream (`--color-bg`)
instead of pure white, the same as the sign-in pages (`AuthCard`).

### uicheck on `/settings` in dark and reduce motion

`uicheck`'s `--dark` / `--reduce-motion` used to work on `/design` only (they press its preview switches). On `/settings` they
now press the **real** Look controls: Appearance = Dark and the Reduce motion switch. Those **save** (this device's layout),
so uicheck first writes down what Appearance and Reduce motion were, and in its `finally` (it runs even if a check crashes)
puts both back. `/design` works as before. With `--dark` it also runs a 5th check, **"the screen behind the page is the
theme's page colour"** (`findWrongPageBackground` in `checks.mjs`): it paints a throwaway box with `--color-bg` and compares
that colour with `<body>`'s. Only with `--dark`, because old pages in light mode would fail it.

### Checks

- uicheck `settings` at 390 + 1280 in light, dark, reduce motion, dark + reduce motion: 4/4 light, **5/5** dark (8 runs);
  the new check failed first (white `rgb(255, 255, 255)` vs `rgb(26, 19, 17)`). Afterwards Appearance = Automatic and
  Reduce motion = off, as before. Every screenshot looked at.
- uicheck `design --within .ds-page` light 4/4 and dark + reduce motion 5/5 at 390 + 1280.
- `t_settings_live account` 27/27 (one run before that: 26/27, B9 = B-41's logo seen a 2nd time), `fields` 33/33.
  The dev server's request counts were reset first (B-44).
- `cssrules`, `iconcheck` (65 uses); Windows + Android 0 errors.

## Step 7a (2026-12-15): your app test, round 1

You found three things. All three are changed; nothing about how data is saved changed.

### 1 · Select lists cut off inside a sheet (B-46)

**What happened:** a sheet (`Modal`) has three parts: title, a middle that scrolls, and the Cancel / Save bar. In "Add a
field" the middle was only 213 px tall on a phone. A dropdown panel normally **floats** under its box (`position: absolute`),
and a Select's list has its **own** scroll (up to 320 px). So the Kind list hung out of the small middle, its last options
sat under the bar, and a finger scrolling the list only scrolled the list (it keeps the scroll to itself on purpose, so the
page behind doesn't move). The sheet never moved, so "Pick list" couldn't be reached.

**The fix (CSS only, 3 files):**
- `Dropdown.razor.css`: `.ui-modal .ui-dropdown__panel { position: relative; top: auto; margin-top: 6px; }`. Inside a sheet
  the panel is part of the page flow: it pushes the boxes under it down. `relative` (not `static`) so it keeps its
  `z-index` above the invisible "tap outside to close" layer; with `static` a tap on an option would close the list instead.
- `Select.razor.css` / `MultiSelect.razor.css`: inside `.ui-modal` the list has no height limit and no scroll (MultiSelect's
  "there's more" fade goes too, as nothing is hidden). Now the sheet's middle is the **only** scroll box, and the code that
  already scrolls an opening list into view (`appUi.showWhole` in `ui.js`) scrolls the sheet to show all of it.
- Outside sheets nothing changed: on a page, the page is the only scroll box anyway.
- Scoped CSS note: Blazor adds its "only this component" mark to the **last** part of a selector, so
  `.ui-modal .ui-select__list` inside `Select.razor.css` still works although `.ui-modal` belongs to another component.

### 2 · Home's own choices left Settings

Home already changes **Sort** (its column menus), **Show out-of-stock** and **Show discontinued** (its filter bar), and
saves them in the same layout profile (`Home.razor` → `SaveLayout()`). So Settings no longer shows them: gone are the three
rows, `SetSortAsync` / `SetShowOutOfStockAsync` / `SetShowDiscontinuedAsync`, `SortOptions`, and
`SettingsText.SortChoices` (nothing else used it). The saved values are untouched. **Page size stays** (Q-R1): Home has no
way to change it.

### 3 · One "Layout" group, with the theme inside

The theme (brand colour, Appearance, Reduce motion) was **already** saved in the layout profile (`LayoutSettings.Theme`),
so devices that match a layout already share its theme, and moving a device to another layout already changes its
theme. The page hid that by showing "Look · This device" as its own group. Now there is one group, **"Layout"** ·
"This device, and any device that matches it · works offline":

1. **Matches ▸** (first: you see which layout you're about to change)
2. Brand colour · Appearance · Reduce motion
3. Page size
4. Rename this layout ▸ · Make a new layout from this one ▸ · Delete this layout

The saving code is the same as Step 4 (`SaveThemeAsync`, `SaveLayoutAsync`), only the markup moved.

### Checks

- `t_settings_live fields` gained the B-46 rows (at 390 and 1280: the Kind list has no scroll of its own; after scrolling
  the sheet to its end the last option is fully above Cancel / Add; a tap picks it). **Failed first** (4 rows), now
  **39/39**.
- `t_settings_live device` gained 3 rows (one "Layout" group with the theme inside and no Look group; Matches is its first
  row; sort / out of stock / discontinued are not on Settings) and lost the Home-choice rows: **26/26 twice** (after B-47,
  a test-only fix).
- `offline` 9/9 (dev server stopped, then started again), `account` 27/27, `design` 42/42, `t_selects_live` 27/27,
  `settingstextcheck` 52/52, uicheck `settings` 390 + 1280 light 4/4 and dark 5/5, `cssrules`; screenshots looked at
  (Layout group, the open Kind list); Windows + Android 0 errors.

## Branch review (2026-12-15): two timing fixes

One reviewer read the branch diff: no Critical, two Important, nine Minor.

**B-48 · a reload that finishes in the middle of a save.** `LoadAsync` used to read a bit, show a bit, read more, show
more. Between its waits the page is free, so a tap can save and finish. The reload then showed older values over it, and
the next save started from those older values. Now `LoadAsync` works in three steps:
1. **read** everything (account settings, business profile, logo, this device's layout, the layout list);
2. **check** `_savesStarted`: it counts every save ever started on the page (`RunOneAtATimeAsync` adds 1). If the number
   changed while reading, a save started in between, so what was read may be older: **throw it away** (the save's own
   values are newer, and the next refresh brings the rest);
3. **show** it (`ShowLayout` puts the layout part on the page; the layout sheets call it after their own change too).
`ProductFieldsGroup.LoadAsync` uses the same counter.

**B-49 · the field switch after two quick taps offline.** A failed switch used to set `!on`. Two failed taps in a row then
ended on the wrong side. Now a failure reads the saved list again (`LoadAsync`). And the group keeps its **own copies** of
the fields (`CopyOf`): `FieldService` keeps the list it hands out for `IsOn` (the product forms ask it which boxes to show),
so changing those objects here would have shown a not-yet-saved choice on the product forms.

**Safety net:** `RunOneAtATimeAsync` (both files) now catches anything a save throws, logs it, and shows "Couldn't save
that." So a sheet's busy buttons always stop (Minor #1).

**Known and left (Minor, written down):** a refresh skipped during a save isn't redone afterwards (the next visit or
refresh shows it); the three account settings are always sent together (plan choice); `LayoutCacheWrites`' "nothing
written" answer isn't passed on; the in-sheet dropdown rule applies to every sheet (only selects use dropdowns in sheets
today); arrow keys in Segmented / SwatchPicker also scroll; the logo's skeleton shows only once its save starts; a failed
first load shows the "not kept yet" note; saving the business name can store the username as the display name (as before).

Checks: `t_settings_live offline` 11/11 twice (2 new rows failed first), `account` 27/27, `device` 26/26, `fields` 39/39,
`design` 42/42, `t_fields_live` 20/20; Windows + Android 0 errors.

