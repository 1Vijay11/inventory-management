# Components: how each piece looks and behaves

Every piece is a component in `Components/UI/` (Tasks 7-11 fix their parameters). Pages use the component, never their own copy.
The mockup page shows each one working: `claude-notes/app-v2/design/direction-mockups.html`.

## Top bar and menu (Task 13)

- Sticky, `--color-bar`, `--shadow-2`. Padded with `env(safe-area-inset-top)` so the **iPhone camera and clock never cover it**.
- Left: logo (round, 36 px) + **business name**; no business name set = the **app's name** and icon.
- Right: the **bell** (red dot when something needs you) and, on phones, the menu button. When changes couldn't be sent the
  bell **pulses** (rocks a little, its dot sends out rings) until it's sorted; still with reduce motion.
- Phone menu slides in from the right (`--dur-page`, `--ease-in-out`) over a dim shade. Order: pages (current page in coral), a
  line, Settings (and **Sync problems with its red count, only while a change couldn't be sent**: never a normal menu item,
  user 2026-12-14), then at the bottom **your name** (avatar + "Your name / Account & security" + a
  chevron: the whole box is the button to Account & security), then Sign out in red. No separate "Account & security" item.
- Windows: the page links sit in the bar (current one coral, with dark text); the name button opens a small menu with the same
  name box, Settings and Sign out.
- The menu closes after you pick something (never-again 8).
- In code (Task 13): `Components/UI/NavBar.razor`, shown by MainLayout on every signed-in page. Links in the bar from 1100 px
  up (that's what the bar needs with a market running); the menu button below. The bell is a small `<Dropdown>` (red dot + "N changes couldn't be sent" when the outbox has failed
  changes) until Phase 3.8. No business name = the app's name and icon (`AppName` / `AppIcon` at the top of NavBar's code).
  Each page sits in `<div class="app-page" @key=...>` keyed by the KIND of page (`market/#`), so a different page fades in (`--dur-small`; instant with reduce motion), and
  on Windows the page stretches a little past its ends (`appUi.startElasticScroll`). No footer.

## Bell and notifications (Phase 3.8)

Each notification has a round icon coloured by kind: **sync problems red** (`danger` on `danger-soft`), **low stock amber**
(`warning` on `warning-soft`), news neutral. Later: an option to vibrate / pulse the bell for major problems (NOTIF-8).

## Buttons (Task 7)

| Kind | Look | When |
|---|---|---|
| Primary | `--color-accent` with `--color-on-accent` text, 600, soft coral glow under it | **One per screen**: the main thing to do |
| Secondary | Surface with a 1.5 px `--color-border` outline, 500 | Cancel, other choices |
| Ghost | No background, `--color-accent-text`, 500 | Small actions (Export, Clear) |
| Danger | `--color-danger-soft` with `--color-danger` text | Delete |

All: at least 44 px tall, `--radius-md`, 16 px text. Press: scale down a little over `--dur-press`, spring back with
`--ease-spring`. Loading: a shimmer inside, same width, ignores taps (a double tap does nothing). Icon buttons are 44 x 44 even with
a 20 px icon, and need a label (it becomes the tooltip and what screen readers say).

In code (Task 7, `Components/UI/`): `<Button Variant="ButtonVariant.Primary" Size="ButtonSize.Large" Icon="save" Loading="_saving"
OnClick="SaveAsync">Save</Button>`, `<IconButton Icon="plus" Label="Add one" OnClick="..." />`, `<Icon Name="check" />`. Never a
plain `<button>` or an `<img>` icon on a new page. A Button ignores taps while its OnClick runs; an IconButton counts every tap.
New icon = copy its Lucide SVG (same version) into `wwwroot/icons/`; `iconcheck.mjs` checks the names.

## The inventory table (Task 11 + the Home page)

- **Tap anywhere on a product row to go straight to Edit product** (it shows every detail, so there is no separate details page).
  Rows tint `--color-accent-soft` on hover / press and show a pointer.
- **The product name is a real button** (focusable, Enter opens Edit) so the keyboard and screen readers can open it too. The
  whole-row click is the extra, bigger target for a finger or mouse. The row itself is not a button (the stepper's buttons sit
  inside it, and buttons can't hold buttons).
- **No ... button on rows.**
- **Stock stepper:** plain - and + icons in `--color-accent-text`, **no circle or badge behind them**. Each button's tap area is
  48 x 52 px (bigger than it looks) and a tap there **only changes the stock, never opens the row**. The number rolls up or down
  when it changes.
- **Low / out of stock = the number's colour only**: amber (`--color-warning`) for low, red (`--color-danger`) for out. No words
  under the name, no pill behind the number.
- **Sort headers are plain buttons**: one click sorts by that column, the same header again flips the order. Hover shows today's
  soft pill (`--color-bar` + `--color-border`); the sorted one keeps the pill with `--color-accent-line` and an arrow, in
  `--color-accent-text`. Every pill is at least 96 px with its words centred (user, 2026-12-15: "like the old site, every
  header the same size"), so short titles are as easy to hit as long ones. No dropdown menus on headers.
- **Subcategories** keep their own colour, softer than today: the group row `--color-row-group` with a chevron that turns when open
  and "3 items" in muted text; its products `--color-row-group-child`, name indented (indent the name, not the row, so the columns
  stay lined up). Folding open / shut animates the height (`--dur-page`).
- **Category** = a pill: `--color-tag` with a `--color-tag-border` outline, 13 px, 500, fully round (today's look).
  **SKU** = a small badge: same colours, `--radius-sm`, monospace, 13 px, **400** (lighter than today).
- **Searching shows matching products flat**: group rows hide, and products inside a folded group still show.
- Windows: the table scrolls sideways inside its own box if it must; the page never does. Phone: Name, Price, Stock only.
- A column picker (the columns icon above the table) uses the round ticks below.
- In code (Task 11): `<Table Columns="_columns" SortKey=".." SortAscending=".." OnSort="..">` with
  `<TableRow OnClick="...">` rows the page writes; number cells `<td class="is-end">`; a button inside a row needs
  `@onclick:stopPropagation="true"`. `ScrollSideways="true"` for Windows tables that can't fit.
  Stock: `<StockStepper Value="p.Stock" ValueChanged="..." ItemName="@p.Name" LowAt="p.LowStockAlert" />` in a `<td class="is-center">`;
  the handler sets `p.Stock` before any await (then saves through the outbox), and sortable rows get `@key="p"` on their `<TableRow>`.
  The first and last columns keep 16 px from the table's sides; nothing may sit against the rounded edge.

## Settings pieces (Phase 3.2)

- **Switch:** iPhone-style on / off. Words on the left, a 44 x 26 track on the right (soft outline colour off, coral on), a
  20 px knob (white; near-white `--color-text` in dark). The whole row (>= 44 px) is the target; `role="switch"`.
  For on / off settings and filters. A round tick (`Checkbox`) is for agreeing to something or picking items in a list.
- **Grouped list:** small Nunito heading (18 px), a muted line saying where it's saved ("All your devices" / "This device"),
  a white card (`--radius-lg`, `--shadow-1`) of rows with thin `--color-border-soft` lines between them, an optional note under it.
- **Row that opens something:** the whole row is the button: label, value in muted text, coral chevron. No "Edit" buttons.
- **Segmented** (one of 2-4 short choices, e.g. Automatic / Light / Dark): like Tabs, hugging its words; a radio group.
- **Brand colour:** 8 round swatches (36 px dot in a 44 px target), the chosen one ticked with a ring, then "Your own colour"
  (dashed + circle that opens the device's colour picker).
- In code: `<SettingsGroup Title Where Note>` holding `<Switch @bind-Checked Hint>Words</Switch>`,
  `<SettingsRow Label Hint> control </SettingsRow>` (`Stacked="true"` = control under the label; no Label = the control fills
  the row), `<SettingsRow Label Value OnClick />` (whole-row button), `<Segmented Items Label @bind-Value />`,
  `<SwatchPicker @bind-Value />` (`AllowOwn="false"` hides "Your own colour"). Shown on `/design` `#ds-settings`.

## Search and filters

- Search filters as you type (no Search button), 16 px text, a soft coral ring when focused.
- **Phone:** search + one **Filters** button; the toggles (out of stock, discontinued, only low stock) and categories live in a
  bottom sheet. A coral count on the button shows how many filters are on. **Windows:** everything stays in one bar.
- No matches: an empty state ("No matches", what to do, a Clear search button).
- On / off filters are **chips** (Phase 3.3): round, 44 px tall, a tick + coral-soft when on, `aria-pressed`, never wider than
  their box (a long word ends in "…"). In code: `<Chip Pressed="x" PressedChanged="..." title="full words">Low stock</Chip>`.
  Shown on `/design` "Choosing". Home's own pieces: `Components/Home/` (filter sheet, only chips, price slider).
- A filter in a Windows bar is a **FilterButton** (Phase 3.3): a soft filled pill (`--color-card-1`, no outline) with a coral
  icon in front and a chevron after; it opens a small panel; its words say what's on; coral-soft + `--color-accent-line` when
  on. 48 px tall, the same as a search box beside it. `<FilterButton Text=".." Active="x" Icon="tag">...panel...</FilterButton>`.
- A "from ... to" number is a **RangeSlider** (two handles, they push each other, never cross; each handle is a real range
  input with its own name). `<RangeSlider Min="0" Max="38" Low=".." High=".." OnChange=".." LowLabel=".." HighLabel=".." />`.

## Dropdowns, menus, multi-select (Task 10)

- `--color-surface-raised`, `--shadow-3`, `--radius-lg`, 8 px padding; rows 46 px tall, `--radius-md`, whole row is the target.
- **Grow from their button** (scale .96 + fade, origin at the button) in `--dur-small`; close a little faster. Can be reopened
  mid-close. Escape or a tap outside closes. Picking an item closes a single-choice menu.
- **Round ticks** in multi-select: a 24 px circle that fills coral and draws a dark tick (`--ease-spring`); presses in a little.
  Never square checkboxes.
- Multi-select: only the options scroll, with a fade at the bottom edge; **Clear / Apply stay visible** below them.
- In code (Task 10): a menu = `<Dropdown Label="More actions" AlignEnd="true"><Trigger><Icon Name="ellipsis" /></Trigger>
  <ChildContent><DropdownItem Icon="pencil" OnClick="...">Edit</DropdownItem>...</ChildContent></Dropdown>` (an item closes
  the menu by itself; `Danger="true"` for Delete). One choice: `<Select Label="Category" Options="_options" @bind-Value="_x" />`;
  several: `<MultiSelect Label="Markets" Options="_options" @bind-Values="_list" />`. Options are `(Value, Label)` string pairs.

## Text boxes (Task 9)

- Label above (15 px, 600), a real `<label for>`. Box 48 px tall, `--radius-md`, surface with a 1.5 px `--color-border` outline.
- **Focus:** the outline becomes 2 px `--color-focus` with a soft `--glow-accent` ring, and the **label warms to coral**
  (`--dur-small`).
- **Error:** box turns `--color-danger-soft` with a red outline, the label goes red, and the message (icon + plain words saying what
  to do) **slides in** under the box. Checked as you type once you've left the box.
- **Save while something is wrong:** the bad box gives **one small shake** (about 340 ms), and focus goes to it.
- Money boxes show "$" inside on the left. Password boxes have the eye button.
- In code (Task 9): `<TextField Label="Price" Type="TextFieldType.Decimal" Prefix="$" @bind-Value="_price" Error="@_priceError"
  OnBlur="..." />` (Types: Text, Email, Password, Number, Decimal; `Hint`, `LiveRules` for password rules, `@ref` +
  `FocusAndShakeAsync()` for "Save while wrong"). The 6-digit code: `<CodeInput Label="Code from your email" @bind-Value="_code" />`.
- **Any `<input>` you type in must use `@bind` (or `@bind:get` / `@bind:set` with `@bind:event="oninput"`), never
  `value="@x"` + `@oninput`.** In the app each key goes to C# and back; with the plain way a fast typist loses letters.

## Toasts (Task 11)

Dark bar (`--color-toast`), `--radius-lg`, `--shadow-3`, at the bottom. A round icon (green tick, red for offline / problems), the
text (500), and an action in `--color-toast-action` when it can be undone ("Undo"). Says exactly what happened ("Product saved",
"Bee keychain deleted"); offline: "You're offline. Your change is saved on this device and is sent when you're back online." Slides up and un-blurs in;
leaves faster than it came. Stays while hovered / focused.
In code (Task 11): `Toasts.Show("Product saved", ToastTone.Success)` or `Toasts.Show("Bee keychain deleted",
ToastTone.Success, "Undo", UndoAsync)` (inject `IToastService Toasts`). Don't use MessageBar on new pages.

## Empty states (Task 8)

A soft rounded square with a line icon in coral, a short title (Nunito, 700, 18 px), one or two lines saying what to do next, and
the button that does it. No apologies, no jokes. In code: `<EmptyState Icon="package" Title="..." Text="..." ActionText="..." OnAction="..." />`.

## Loading (Task 8)

A skeleton shaped like the real layout (grey-pink lines with a slow shimmer). **Never a spinner.** The shimmer stops with reduce
motion. In code: `<Skeleton Shape="SkeletonShape.Line" Width="70%" />` (Line / Box / Circle); a StatCard has `Loading`.

## Stat cards (Task 8)

Phone: **one row of three small cards** (label 13 px, value 20 px Nunito 700; money in whole dollars so it fits). Windows: bigger
(value 28 px) with a one-line hint under it. Each card a different soft tint (`--color-card-1/2/3`), `--shadow-1`, no outline.
They arrive one after another (45 ms apart) when Home first opens: put `class="ui-stagger"` on the row.
In code: `<StatCard Label Value Hint Icon Tint="1-3" Loading />` (phones hide the hint and the icon). Badges:
`<Badge Text Tone="BadgeTone.Neutral|Accent|Success|Warning|Danger" />`. Cards: `<Card Elevation="1-3">`; with `OnClick` the
whole card is one button (put no other buttons inside).

## Sheets and dialogs (Task 11)

Phone: bottom sheet (`--radius-xl` top corners, a grab handle, title + close button, sticky buttons at the bottom), slides up over
a dim shade (`--dur-page`). Windows: a centred dialog. Escape or tapping the shade closes. Focus stays inside while open.
In code (Task 11): `<Modal @bind-Open="_editing" Title="Edit market"> ...fields... <Footer> <Button>Cancel</Button>
<Button Variant="ButtonVariant.Primary">Save market</Button> </Footer> </Modal>`. Tabs: `<Tabs Items="_tabs" @bind-Active="_tab" />`;
progress: `<Steps Count="4" Current="_step" Labels="_labels" />`.

## Motion moments

| Moment | What happens |
|---|---|
| Press | Gives a little (scale ~.96) in 100 ms, springs back in ~220 ms |
| Menu / dropdown | Grows from its button |
| Home opens | Stat cards arrive in order, 45 ms apart |
| Open a product | Edit page slides in from the right; the list slides a little left and dims |
| Stock changes | The number rolls up (more) or down (less) |
| Sale saved | The one moment of joy: the tick pops once, a bit past full size |
| Light / dark switch | Cross-fade (View Transitions), no flash |
| Reduce motion | Everything becomes an instant change |

Nothing loops on its own (except a loading shimmer), nothing blocks a second tap.

## Living next to the old CSS (until every page has moved, Phase 3)

- Today's `app.css` makes the whole app **italic** (the `html` rule). A new-look page or component sets `font-style: normal`
  on its root. (Task 13's new layout can drop the italic for good.)
- Blazor focuses the page's `h1` after every page change (`FocusOnNavigate`, for screen readers). A new-look title gets
  `:focus { outline: none; }`: that focus wasn't the user's doing. Real controls keep their `:focus-visible` ring.
- `app.css` has a second, older copy of its first part (from "BASE VIEW CSS"); the second one wins. Don't add to either:
  new styles go in `tokens.css` values + the component's own `.razor.css`.
- Try a theme on `/design` (preview only, nothing saved). Every new component gets a section there (plan Feature 4).
- Check it with `node uicheck.mjs design --within .ds-page` (390 and `--width 1280`): `--within` skips today's top bar.

## Layers (which one sits on top)

Menus 900 (the invisible tap-outside layer) / 901 (the panel) / 902 (an open menu's own button) → sheets and dialogs 950 →
toasts 1000 (on top of everything, so "Undo" can always be tapped). The top bar is 800 (under its own menus, over the page);
the phone side menu is 950 (shade) / 951 (menu), like a sheet. Entrance animations use `animation-fill-mode: backwards`, never `both` / `forwards`
(a held last frame blocks later fades and presses, and traps menus and sheets inside the element); `cssrules.mjs` checks it.
