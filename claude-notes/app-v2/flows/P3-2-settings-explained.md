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
