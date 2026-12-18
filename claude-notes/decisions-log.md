# Decisions Log

Newest at the top. Each entry: what was decided, and why.

## Open — waiting on the user
- Unanswered questions in `app-v2/02` get raised when a feature needs them.

## 2026-12-18 — Accent idea 1: every theme's button as strong as coral's (user: "lets apply idea 1")
- **The button colour (`--color-accent`) keeps the brand's hue but gets coral's lightness and strength, measured in OKLCH**
  (light L 0.743 / C 0.110, dark L 0.769 / C 0.104). *Why:* the swatches are soft pastels, lighter and weaker than coral, and the
  old maths used the swatch itself, so buttons stood out from the bar only 1.5-1.7:1 (coral 2.1:1). Now all are 2.0-2.1:1.
  OKLCH, not HSL, because in OKLCH the same lightness looks equally light for every hue.
- **A hue that can't be that strong on screen** gets the strongest it can show (the hue never shifts).
- **A grey brand (strength under 0.02) keeps a grey button.** *Why:* a grey has no real hue; the maths would invent a colour.
- **Hover = 0.03 OKLCH lightness towards the ink** (was 0.04 HSL): about the same step.
- **Only the button colours changed**: backgrounds, text, status colours and the 8 swatches themselves didn't. Coral keeps its
  hand-picked palette.
- **Done on `v2/p3-4-add-edit-product`** (one branch at a time; it's a small theme change).
- Idea 2 (a totally different contrast colour, `design/accent-idea-2-contrast-lab.html`) stays an experiment for later.

## 2026-12-16 — P3-4 Step 6 (DATA-5 price sheet) (user: "ok" = Q-S11, Q-S12, Q-S13 picks)
- **Q-S11: "Change all" is the coral button**, like the mockup.
- **Q-S12: closing the sheet (✕, Escape, outside) = Cancel**: nothing saved, typing kept.
- **Q-S13: the toast after "Change all" is one line with the count** ("Saved 4 products at $6.00.").
- *Claude's calls while building (all can change):*
- **The other products are read from the cache when you press Save**, not from the list loaded with the page. *Why:* newest
  list, still offline.
- **1 other product = "Change both"** instead of "Change all 2". *Why:* reads naturally.
- **Some failed = a Problem toast** on Home naming how many. *Why:* this product was saved, but you should know some weren't.
- **uicheck got `--fill "<box>" "<text>"`** (types before `--click`). *Why:* the sheet only opens after a typed new price.

## 2026-12-16 — P3-4 Step 5 (Edit Product) (user: "ok" = Q-S8, Q-S9, Q-S10 picks)
- **Q-S8: removing the photo or one pattern asks first in a sheet** (like the old confirm box), no Undo toast.
- **Q-S9: the delete sheet just says "This can't be undone."** (no pattern count).
- **Q-S10: leaving with unsaved typing doesn't ask** (like today).
- *Claude's calls while building (all can change):*
- **Phones: only Save sticks to the bottom; Delete product sits at the end of the page.** *Why:* with both in the bar each
  label broke onto two lines, and Delete was right under the thumb. Windows keeps both on one line (Save left, Delete right).
- **One sheet for "remove photo" and "remove pattern"** (which one = `_removePattern`, null = photo). *Why:* same words and
  buttons, one Modal instead of two.
- **A Home toast after Delete** ("Deleted "Bunny"."). *Why:* the page goes away, so something should say it worked.
- **A small "Back to Inventory" link above the title** (the old page had one; there's no back arrow on Windows).
- **`ProductFormFields.MoreFields` deleted**, and data-2 formcheck's 2 rows for it dropped (productformcheck covers the same
  rules through `ProductFormLayout`). *Why:* the plan said it goes once Edit stops using it; nothing else did.

## 2026-12-16 — P3-4 Step 4 design (user: "ok" = Q-S5, Q-S6, Q-S7 picks)
- **Q-S5: each row shows how many products use it** (like the mockup).
- **Q-S6: deleting a subcategory that's on the server names the cost on the button** ("Delete Keychains and 4 products"),
  because the server deletes those products too. Categories and phone-only subcategories get a plain "Delete".
- **Q-S7: after Add, a toast "Added Plushies"** and the box empties (no green line).
- *Claude's calls while building (all can change):*
- **Counts come from `GetCachedProductsAsync()`**, not the grouped product list the page loads for SKUs (the plan said that
  one). *Why:* the cached products carry category ids and the subcategory id; the grouped list only has category names.
- **The editor gets the page's methods as `Func`s that return null or a sentence** (like `PatternEditor.OnAdd`). *Why:* the
  page knows the rules and services, the editor knows which box the sentence goes under. Cost: the page must redraw itself
  (B-59).
- **Delete also gives a toast** ("Deleted "Plushies"."), and a deleted category / subcategory is taken off the Product tab's
  ticks. *Why:* the sheet closes, so something should say it happened; a deleted id can't be sent with the new product.
- **Each row's label is for screen readers only** ("Rename Plushies"). *Why:* the box shows the name; a visible label on
  every row would double the list's height.
- **uicheck `--click "<selector>"`** presses something (a tab) before checking. *Why:* the Categories tab has no address of
  its own; the app shouldn't get a test-only one.
- **B-60 not fixed here** (one refused change stops every background refresh). *Why:* outside 3.4, and it needs your call.

## 2026-12-16 — P3-4 Step 2 (user: "continue with both picks" = Q-S1, Q-S2; the rest are Claude's calls, all can change)
- **Q-S1: date fields open the system's own calendar** (`TextFieldType.Date`). *Why:* not a browser dropdown, and it always
  gives "2026-12-31", the form the server wants.
- **Q-S2: the checks moved now** into `ProductFormChecks` (+ `ProductFormValues`, `ProductFormCheckInput`). *Why:* the form
  shows its errors on `/design`, and the two pages stop having two copies.
- **Price / Quantity are text boxes**; "abc" in Price gets the range sentence ("Price must be from 0.00 to 9,999.99."), not a
  new one. *Why:* one sentence that says what IS allowed; `FieldLimits.FormatMoney` / `FormatWholeNumber` made public for it.
- **Description / pattern notes problems show under their own box** (before: the red message at the top). *Why:* the form
  now has an error line under every box; the sentence is the same.
- **Only boxes on the form are checked.** *Why:* a hidden box can't be fixed by the user; its value came from the server.
- **Photo / pattern pieces never save**; they hand the photo / pattern to the page. *Why:* Add and Edit save at different
  times. `PatternEditor.OnAdd` is a `Func` returning null or a sentence (an EventCallback can't answer).
- **Hover vs finger is chosen with `@media (hover: ...)`**, not screen width. *Why:* that's what the user asked ("phones have
  no hover"); a touch laptop gets the always-visible X.
- **`Segmented` can show icons** (optional `Icons` list). *Why:* the user wanted the old File / Link / Notes icons back (round 3).
- **cssrules now also checks `Components/Products`.**
- **Yes / No keeps "Not set"** as its first option (as before), so empty stays different from "no".

## 2026-12-16 — P3-4 Step 3 (user: "START" = Q-S3 tab strip now, Q-S4 failure = toast; the rest are Claude's calls)
- **Q-S3: the new tab strip now** (CSV Import gone, Categories / Subcategories tabs only when on, no strip when both off),
  with the old category / subcategory panels under it until Step 4. *Why:* the strip belongs to the whole page.
- **Q-S4: a failed save is a toast** and you stay on the page with what you typed. *Why:* no alert boxes (design rules).
  *Found:* `CreateProductAsync` always goes through the outbox, so a server refusal never reaches this page; the toast only
  covers the app's own checks (the server's answer shows later in Sync Issues, as before).
- **Save waits with the Button's own `Loading` shimmer**, not "Adding…" words. *Why:* the Button already does that (and
  ignores a second tap).
- **The live checks went into `t_productform_live.mjs`** (parts add / add-offline / add-back / tabs), not a new
  `t_product_live.mjs`. *Why:* that file already says its later parts test the real pages.
- **Page title in the theme colour** (`--color-accent-text`), like Settings; only Home's stays the normal colour.

## 2026-12-16 — Home's title back to its old colour (user)
- "Change the inventory title back to the original colour, I liked it more before": Home's "Inventory" is the normal text
  colour again (the one line taken out of `Home.razor.css`). Settings and the coming Add / Edit titles keep the theme colour.

## 2026-12-16 — Page titles follow the theme (user)
- "Yes, however should match the overall theme": every page title uses `--color-accent-text` (worked out from the brand
  colour; themecheck already proves it is >= 4.5:1 on every background for any brand, light + dark). Done now for Home and
  Settings (one line each); Add / Edit get it in Steps 3 + 5; the design skill says so for every later page.
  Checked: uicheck home 4/4 light, 5/5 dark, settings 4/4 (blush brand: the titles came out blush, not coral).

## 2026-12-16 — P3-4 Step 1 (Claude's calls; all can change)
- `ProductFormLayout` uses the SAME "is this built-in on?" rule as `FieldService.IsOn` (never downloaded = SKU / description /
  photo / patterns on), so a first start offline shows the form as today.
- DATA-5 doesn't ask when the product moves into / out of / between subcategories: only a new price inside the same one.
- `PriceOnlyRequest` sends empty description / pattern notes as "" (what Edit Product sends), never null.
- Edit keeps picking / removing a photo at once (today's behaviour), not on Save.

## 2026-12-16 — P3-4 mockups round 4: page title (user: "seems off")
- "Add product" title in coral-brown (`--color-accent-text`, same as the headings and tabs) with the old page's short muted line
  under it ("Add a new product, or manage your categories"). Size unchanged (28 px). Other pages' titles (Home "Inventory",
  Settings) are still dark: ask the user if they should match.

## 2026-12-16 — P3-4 mockups round 3 polish (user)
- The mockup IS the design the pages copy, so polish is done now, not later. Category pills: soft brown text off, coral when
  ticked (no plain black). Tab strip + File / Link / Notes: the old pink strip, coral text, the old icons back (plus, grid, list,
  file, link, notes; upload on Choose file). Saved pattern rows get their coloured icon.

## 2026-12-16 — P3-4 mockups round 2 (user)
- Categories / Subcategories tabs: perfect as they are.
- Add / Edit go back to the old page's look (tinted card, coral capital headings, capital labels, max 2 boxes a row; SKU next
  to Name). Add order: details → more fields → photo & description → patterns. Edit: like the old page, photo + description on
  top. No photo buttons: click the photo; Windows shows Change / remove on hover, phones a camera badge. Categories / subcategories
  switched off = their tab and box disappear. Plan "Round 2" section.
- Claude's calls: categories = the old tick pills (the user liked the old look) rather than a dropdown; phones keep the sticky Save.

## 2026-12-16 — P3-4 plan + Step 0 mockups
- Plan `app-v2/features/P3-4-add-edit-product-plan.md` written. You said "continue", taken as OK with **all my picks
  Q-P1…Q-P7** (CSV tab out; fixed top block then Settings order; Save sticks to the bottom on phones; category delete asks
  first; DATA-5 = a prompt when a product's new price is saved inside a subcategory; two pages sharing one form; 3.3 Minor items
  stay for later). Any of these can still change at the mockup review.
- DATA-5 reading: a subcategory has no price of its own (the server works it out as the cheapest product), so "editing a
  subcategory's price" = saving a new price on a product in one. "Change all" = normal product updates through the outbox.
- Step 0 mockup: `app-v2/design/product-form-mockups.html` (button "Q-P2 option B" shows the photo-at-top choice).

## 2026-12-16 — P3-3 branch review fixes (Claude's calls; all can change)
- Server list limit 30 → 60 (not a per-key limit): simplest, one number, covers 14 built-ins + 30 own fields with room.
- Columns of DELETED fields are dropped on every Home save; columns of fields that are only OFF stay (plan §3 C). No fields read
  (empty list) = drop nothing, so a failed read can't wipe every own column.
- A group's products follow the sort; the flat search list is sorted as one list before the page size cuts.
- The 9 Minor findings wait (listed in the flow doc "Branch review"); none breaks data.

## 2026-12-16 — P3-3 Step 6: clean-up (Claude's calls; all can change)
- An old `app.css` rule is deleted only when **every** class in its selector is used nowhere (whole-name search over
  `.razor` / `.cs` / `.js` / `.html`). Rules still used by Add / Edit Product + Market Detail stay until those pages move.
- Both of `app.css`'s copies are cleaned the same way (the second copy wins, so leaving dead rules there would mislead).
- uicheck `--dark` / `--reduce-motion` on pages without Look controls go through `/settings` (the real controls, put back
  afterwards) instead of faking `data-mode` (which doesn't apply the dark palette, see P3-2 Step 3).

## 2026-12-15 — P3-3 Step 5b (user)
- **No limit on stat cards** (Q-H6 dropped: "idc if it seems overwhelming as the user chooses"). Rows kept even: up to 5 in
  one row, more = fewest rows of at most 5, shared evenly. **Same rule on phones** (user's pick over "phone max 3").
- Stat cards button = **pencil beside the title** (picked over: pencil in the bar, Settings only, pencil on the cards).
- **⋯ on the table** (header's top-right corner), not above it.
- **Name moves like any column, always shown** (picked over "can be turned off"). The first column is the stuck one.
- Claude's calls: phone cards with 4+ in a row get smaller words (scale sizes only: 13 px label on two lines, 15 px number);
  the ⋯ has a solid background so headers scrolling under it don't show through.

## 2026-12-15 — P3-3 Step 5: picker sheets + HOME-8 (Claude's calls; all can change)
- **↑ / ↓ buttons, not drag** to reorder: drag is fiddly on a phone and needs a library; buttons work with a screen reader.
- Shown ones first (saved order), then a **"Not shown"** heading and the rest in the fixed order. A newly switched-on one
  goes to the **end**. Arrows only on shown ones.
- A move swaps with the nearest **visible** neighbour; keys whose field is off stay put in the saved list (so they come back
  in place). Nothing moves above Name.
- Sheets save **on every tap** (like the Show switches), so the only button is **Done**.
- HOME-8 switch lives at the bottom of the Table columns sheet: "Colour low and out-of-stock numbers", on by default. Off =
  only the colours go (filters, cards and "Low at" unchanged).
- "Edit" sits under the cards on the right (phone and Windows, not beside them on Windows as §3 A said: simpler, one place);
  "⋯" sits on its own line above the table, on the right.
- Server: the one planned line (`mark_stock` in `SECTIONS["home"]`); its test rows went into the existing `data-4/t_api.py`.

## 2026-12-15 — P3-3 Step 4b: tidy Windows filters + price slider (user)
- The Windows filter bar was "a mess": it becomes **one row of buttons** (Categories ▾, Stock ▾, Price ▾, Show ▾ + Clear
  filters), each opening a small panel, each saying what's on. (User picked this over "same as phone".)
- **Price = a slider with two handles**, $0 to the dearest product, ends = no limit, slider only (no boxes). This changes the
  plan's earlier pick (number boxes, §3 B). Phone sheet gets the same slider.
- Then (user): "the search bar feels too long, the options feel plain and out of place". Three mockups; **A picked to try**:
  search in the same row at a set width, filter buttons as soft filled pills with an icon. (B = search grows on click, C = row
  inside the table's card: kept in the mockup file in case A doesn't feel right.) Search + buttons 48 px so the row lines up.
- Then (user): the search fills the bar (it's a filter bar, as wide as the table); Stock goes back inside Categories at the
  top under a line (like the old Home); Show = two switches in the bar; slider end = dearest price rounded up to a whole
  dollar. That last one means $1 steps always (a $10 step couldn't land on $1,235); arrow keys still move $1, PgUp/PgDn more.
- Then (user): handles push each other instead of passing (replaces "may pass"). Subcategory sort removed: every top-level
  row compared "" (a group IS a subcategory, a single product has none), so it was always name order. Price icon -> round $.
  Sort header pills fill their header cell (short titles like SKU were hard to hit).
- Then (user): "on the old website every header was the same size and centred". So instead of filling the cell: every sort
  pill is at least 96 px with its words centred (old site: the same padding round every word). Long titles grow. Every table.

## 2026-12-15 — P3-3 Home, Step 4 (Claude's calls while building; all can change)
- **Phone cards: big money shortened.** Whole dollars under $10,000 ("$9,999"), then "$67.1K" / "$1.2M". Whole dollars alone
  ("$67,116") still didn't fit a third of a phone row (B-52). Windows shows the full amount with cents.
- **The table always scrolls inside its own box** (phone and Windows), using the `Table`'s `ScrollSideways`. That box is at most
  70 % of the screen tall and scrolls down by itself (a box that scrolls sideways can't have a header that sticks to the page).
  Working out "do the columns fit?" in C# isn't possible (C# doesn't know the screen width); the fade only shows when there's more.
- **Phone default columns (name, SKU, price, stock) are 530 px wide**, so on a 390 px phone price and stock sit past the right
  edge until you scroll. That's the plan's widths + your default; Step 5's column sheet lets you pick fewer.
- **"Clear all" in the sheet clears the filters, not the two Show switches** (those are this device's settings, not filters).
- **The filter count** counts each "only" chip, each picked category, and a price range once. Not the search, not the Show switches.
- **Categories switched off = category picks ignored** (they can't be seen, so they mustn't hide products).
- **Stock taps:** each tap shows at once; the saves go one at a time (a quick second tap waits for the first save, never lost).
  A save that fails puts that one step back with a toast.
- **Page size counts a subcategory group as 1 row**; the products under an open group don't count. While searching (flat), each
  match counts. A new search / filter starts from the first page again.
- **Discontinued names are muted grey** in the table (no "discontinued" pill any more: the design rule says no words under the
  name; the Discontinued column says it in words when you want it).
- **Small pieces added that weren't in the plan's file list:** `HomeRows` + `HomeFilterText` (Services/Home, so homecheck can test
  the row building, price reading and filter count), `Chip` (Components/UI, on `/design`), `HomeOnlyChips` + `HomePriceRange`
  (Components/Home, used by both the sheet and the Windows bar), two Lucide icons (`search`, `sliders-horizontal`).
- `t_home_same.mjs` (Steps 2-3: old page vs new page) is retired: the old page is gone, so it can't find its table any more.

## 2026-12-15 — P3-1 polish (user)
- **No logo on the sign-in card** (Q-A5 changed): today's PNG isn't the app's real logo and didn't look good there.
- Two eyes in password boxes: Edge's own reveal button hidden (`::-ms-reveal`), ours stays.

## 2026-12-15 — P3-1 auth pages: plan approved + built (user: "good with your choices")
- Picks taken: Q-A1 the code is sent on the 6th digit (Verify only); Q-A2 the app's own checks show under their box with a
  shake, the server's answers in the card's error line; Q-A3 "a code", not "a 6-digit code"; Q-A4 no "© … Vividly Hooked" line;
  Q-A5 today's PNG logo on the card, no business name.
- Claude's calls while building: the Terms / Privacy links moved out of the tick's sentence into their own row (every link must
  be 44 px tall, and a tap on a link can never tick the box), so `Checkbox` holds plain text only; Enter now signs in on Login too;
  the tick messages ("Please accept…", "18 or older") stay in the card's error line (a tick isn't a box); `PasswordRules` counts
  digits like "²" as numbers to match the server's Python `isdigit`; the page titles keep Blazor's focus (screen readers) but lose
  the outline (B-32); the auth CSS helpers live in `AuthCard.razor.css`; `form-*` stays in `app.css` until the other pages are rebuilt.
- Not changed on purpose: the server's "Invalid credentials" sentence (B-33): the plan said no sign-in logic changes. Your call.

## 2026-12-13 — DATA-2 merged (user)
- User tested the app: "it seemed to work". **Low stock / cost / colour / size stay "last save wins"** across devices, like name /
  price / description (user: "leave it as is"). Merged `v2/data-2-fields` into main (fast-forward), not pushed.
- Still owed: push + migrations 0043 + 0044 + 0045 to Neon together, after a backup, only with the user's OK.

## 2026-12-13 — DATA-2 built (product fields; Claude's calls during Tasks 1–7)
- As planned (D1–D17). Calls made on the way (all in the ledger, summarised in `flows/DATA-2-fields-explained.md`):
  the built-in list copied into migration 0045 (a migration must not import code that can change); `read_product_created_at` as its
  own reader; `seed_demo` fills sale-line costs; `ProductCustomValues` + `ProductFormFields` helpers on the phone (testable);
  `IsOn` before the first download = SKU / description / photo / patterns on; moving a field swaps two positions; Low stock / Cost
  on the product form use their own limits; Home sorts by name when SKUs are off but the layout says SKU.
- Accepted gaps: an orphan key if an update races a field delete (harmless); switches are read when a page opens.
- **Review (one reviewer, branch diff):** no Critical. Fixed: an Edit with a value of a kind this app doesn't know couldn't be saved
  (`CheckBox`: unchanged values are never a problem; formcheck 25/25); a new account creating "Cost" before its first field list
  blocked the built-in Cost forever (`field_create` now calls `ensure_builtins`; `t_review_fixes` 4/4).
  **Corrected ruling:** low stock / cost / colour / size are always sent, so between two up-to-date devices the last save wins (not
  only for edits queued by the old app, as first written). Same as name / price / description today. **Asked the user** whether
  to make all product fields "send only what changed" later.
  Deferred minors: no row lock on the custom-values merge (ms-simultaneous syncs), a field delete re-saving a row read earlier,
  duplicate export column names, half-finished move, stale cached names in the phone's label check.
- Terms bumped to 2026-12-13 (Privacy Policy EN + FR: cost, low stock, colour, size, date added, your own fields and their values).

## 2026-12-13 — DATA-2 step plan approved (user)
- `app-v2/features/DATA-2-step-plan.md` approved as written: Q-F1…Q-F9 with Claude's picks, D1–D17 as listed (custom values as
  text, edits send only changed custom values + server merge, stale values ignored, plain form with a "More fields" section, no cache
  bump). The user asked for a plain explanation of how custom fields work on the server; it was given in the chat and goes into
  `flows/DATA-2-fields-explained.md` in Task 8.

## 2026-12-12 — DATA-4 built (settings, business profile, layout profiles; Claude's calls)
- Plan approved with D1–D10 (`app-v2/features/DATA-4-step-plan.md`); the two that changed the design: **D3** making / renaming /
  deleting a layout profile needs the internet (only a profile's settings change offline: no negative ids, no id swap), **D6** only
  Home's sort / show out of stock / show discontinued use the profile for now, the rest is stored for the 3.x rewrites.
- Migration **0044** (three new tables only, reversible). Logo through the K1/K2 photo steps (512 px WebP), counts in the 1 GB.
- `layout_settings.py`: unknown keys dropped, wrong types refused naming the key, list items any short text (new columns need no
  server change), ≤ 20 KB.
- `get_or_create_one`: two devices reading settings for the first time at once don't crash (savepoint + re-read).
- **No cache version bump** (new tables only; a bump would drop unsent changes for nothing). `DeviceState` (which profile this device
  uses) isn't in the rebuild list: a rebuild doesn't make the id wrong.
- Sync: a queued layout change that gets 404 (profile deleted elsewhere) counts as done, not a Sync Issue; the device moves to the
  first profile left (D5). Success only removes the row (the cache already shows it).
- `LayoutSettings.FromJson` reads key by key: one odd value never throws the whole layout away.
- `AppSettings.json` copied into the device's first profile once, then deleted (also when the device links to an existing profile).
  `AppSettingsService` removed; nothing is read from disk at start-up any more.
- KI-1: one `ForgetLastPersonInMemory` on sign-out, account deleted, and a sign-in by a different user; the start-page guard reads
  the running market from the current user's cache. T-5 in the bug log already was this test (no new row).
- Top bar shows the display name; reloads only when the person changes (that event fires on every page change).
- Privacy Policy EN + FR updated; `TERMS_VERSION` 2026-12-12 (everyone accepts once more).

## 2026-12-12 — DATA-1 built (Claude's calls)
- High–Low sort keeps products with no SKU at the bottom. Equal SKUs are sorted by name.
- B-23 uses a new `OutboxEntry.UnreadableReplyCount`, and every queued-payload read goes through `ReadPayloadOrNull`.
- The old web pages (`forms.py`, `views.py`) still assume number SKUs. They were left alone (rule 6b).
- The CSV upload endpoint can overwrite a product with no SKU. The app doesn't use it, so it's logged in B-6 (IO-2).
- Tested on the dev DB instead of a copy. The flow doc doubles as the snippets file.
- Merged into `main` locally after the review (working-rules §6c). **Not pushed** until the app test and the prod backup.

## 2026-12-12 — Full code review, fixes, merged into `main`
- **User:** merge everything into `main` once agents have reviewed it and it compiles. Unfinished branches stay open. One branch at a
  time (working-rules §6c). Then: the 5-agent review cost over 2M tokens, so from now on **one reviewer on the branch diff only**,
  and a full sweep about monthly (memory `feedback-review-cost`).
- **User:** item 7 of `audit/04-change-plan.md` stands. An ended market takes sales for 24 h (B-14b).
- **Fixed:** B-9…B-22 and B-24 (`app-v2/05-bug-and-test-log.md`), with mini tests in `app-v2/minitests/review-fixes/` plus the P1-prep
  ones. The audit's t_api and t_race_strong give the same results as Stage 12.
- **Claude's calls:**
  - B-23 (SyncEngine stall on an unreadable reply) moves into DATA-1, the feature that would trigger it. *If wrong:* a stalled
    queue before DATA-1, which is unlikely because nothing changes the types until then.
  - B-16: refuse a second Google account with a clear message instead of replacing the first one. *If wrong:* the user has to
    disconnect in Settings first.
  - B-20: no thousands separators in the money boxes.
  - Minors are logged and not fixed.
  - Migration 0042 is now the decoy purpose, so DATA-1's SKU migration becomes 0043.

## 2026-12-11 — P1-prep built (Claude's calls while building)
- **Seed dates:** markets counted back from the last Saturday at least a week ago, 2–3 weeks apart (the plan's "2–4 weeks forward from
  10 months ago" could put markets in the future); names without seasons (they'd mismatch the moving dates).
- **Mini tests are kept as scripts** (`t_seed.py`, `t_app_version.py`, `t_device_name.py`) that exit with an error on a FAIL, so they
  can become TEST-1 tests.
- **Claude ran the Windows app itself** (start, wait, close, read the log) for the cache-version cases, using a dummy outbox row on the
  dev cache (allowed: local data may be wiped), and put the file back to version 1 afterwards so DATA-1's bump still rebuilds it.
- **The version header** goes on every request to our server, in its own check (the plan put it inside the token branch, which skips
  signed-out requests like sign-in).
- **B-2** values are read at the top of `create_device_token`: the old crash happened after the token was made (orphan token).
- **Final review = self-review**: the user's setup says not to start helper agents unless asked; the user can ask for a fresh review.
- Deferred minors: a brand-new cache file logs the "rebuilding" warning once; `t_seed.py` has the local demo password written in;
  the update panel has no store button yet (planned).

## 2026-12-11 — App v2 plan approved, with one correction (user)
- The user read the plan; only concern: **extra backend endpoints**. "The backend should truly just give us the data we need to
  create the tables for the cache… only serializers and view checks should change, the main thing is the model changing."
- Fixed the same day: DATA-1 deletes `suggested-sku` (the app suggests from its cache; the server's "taken" message loses its
  "Next available" part, the app adds it); no server-side SKU rules or app = server cross-check. DATA-4: one GET per model, nothing
  added to `/me/`. DATA-2: no bulk reorder endpoint (PATCH position). AD-8: Excel import / export built in the app; only a bulk
  product save on the server. Rule written into `working-rules.md` §4 ("applies to plans too").
- With that, the user said to continue → **P1-prep starts** on branch `v2/p1-prep` (off `baseline/security-audit-done`, which isn't
  merged into `main` yet). Execution: Claude builds each task in the session, sends the snippets, the user reviews / tests.

## 2026-12-11 — App v2 promotions (user, P4)
- No general early access. **Lifetime market mode for local businesses the owner contacts** (Claude: as an admin grant to their
  email, applied at sign-up, so no code is typed inside the iPhone app) + **a 3-month free trial for every new user** (Claude's pick:
  run by our server, no card; confirmed or replaced in the PAY research step). Payments are needed for the first release.

## 2026-12-11 — App v2 planning, round 3 answers (user)
- **Local data can be wiped**; Claude builds a seed command for a realistic dev account. Production Neon has ONE real account,
  migrated together at production time with a backup (Claude has no access until then).
- **Everything on the wishlist ships in the first release**; 6–12 months of building before the Apple release, no rush.
- Paid = market mode (+ Square, advanced market stats). Nav hides the running-market shortcuts once the subscription ends.
- App name / logo undecided (a designer is working on the logo); "unnamed app" is fine for now. English only for now.
- Mac in ~2–3 weeks.
- Risky features on their own git branch until proven; Claude may commit + branch freely. Baseline committed: branch
  `baseline/security-audit-done`, commit `6aebf23` (+ root `.gitignore`, `.vs/` untracked).
- "Please update" screen (ACC-5) must ship in the first published version.
- User will later write their own short summary per file (Claude never writes them).

## 2026-12-11 — App v2 planning, round 2 answers (user)
- Themes: one brand colour → generated light + dark palette (Claude's proposal accepted).
- Subscription: 7-day offline grace; market data never lost; after it ends past markets are view-only.
- Admin page: Windows build only, authenticator-app unlock, narrow "app admin" switch (not superuser).
- Coupons: one code = one person = one use; can be pre-assigned to an email and applied at sign-up.
- Top-left: business name + logo, else display name. No team accounts planned (one account = one business).
- Reinstall = new device; linked devices stay matched via shared layout profiles.

## 2026-12-11 — App v2 planning, round 1 answers (user)
- **`app-v2/` is the main plan now**; the old roadmap's open steps, questions and concerns are kept in `app-v2/04-carried-over.md`.
- **Apple is published first** (waits on a MacBook + Apple developer membership). Apple features come before the Appium suite and
  the website. Sign in with Apple becomes required (Apple asks for it when Google sign-in is offered).
- **Product fields:** default + suggested + user-created custom fields, hooked into import. Planned as a big feature.
- **SKU:** plain text, optional; only rules: unique + max length (Claude: 50, trimmed, exact-text unique). Suggestions: all numbers →
  max + 1; text → split off the trailing number, keep prefix + zero padding.
- **Settings:** account settings (about the data) on the server, applied at sign-in; device settings (theme, columns, layouts) also on
  the server so a new device can link to an existing one.
- **Tests after the main changes**; every bug is logged the same day in `app-v2/05-bug-and-test-log.md`.
- No fake-length code box (six digit boxes / neutral placeholder instead); no hand-made "last letter visible" password (eye button).
- Design skills: written down only, installed when the UI refactor starts.

## 2026-11-22 — Google callback: "state" belongs to WinUIEx, the app's value is now "app_state" (debugging session)
- Symptom (Windows): pick a Google account → the app opens a NEW window → never signs in.
- Cause: WinUIEx adds its own `state={"appInstanceId":…,"signinId":…}` to the start URL and needs it back unchanged. That's how
  the browser-opened second copy of the app finds the waiting copy. Django was overwriting `state` with the app's `app_state`,
  so `CheckOAuthRedirectionActivation()` didn't recognise it, returned false, and the second copy opened as a normal window.
- Fix: `google_start` stores WinUIEx's `state` in new field `OAuthAttempt.windows_state` (migration 0027). `redirect_to_app(attempt, params)`
  now always adds `app_state`, plus `state` = windows_state when there is one. The app's Step 3 checks `app_state`.
- Phones: MAUI's WebAuthenticator doesn't send a `state`, so `windows_state` is just empty. Same flow otherwise.

## 2026-11-22 — WinUIEx pinned to 2.7.0 (debugging session)
- Windows Google sign-in failed around `WinUIEx.WebAuthenticator.CheckOAuthRedirectionActivation()` in `Platforms/Windows/App.xaml.cs`.
  Cause: **WinUIEx 2.9.3 needs Windows App SDK 1.8, but MAUI 10.0.x uses 1.7.** NuGet installed both, and the Windows build broke
  with an MSIX `CustomBeforeMicrosoftCommonTargets` error.
- Fix: `WinUIEx` 2.7.0 in the .csproj (newest version built on Windows App SDK 1.7). No code changes needed for it.
  *Rule:* only upgrade WinUIEx when MAUI moves to Windows App SDK 1.8. Check with: WinUIEx 2.8+ = 1.8.
- Also fixed a leftover `result.Properties` → `answer` in `AuthService.GoogleSignInAsync` (Step 4) from the Windows refactor.

## 2026-11-22 — Android build/launch fixes (debugging session)
Windows worked but Android didn't. Three separate causes, each hidden behind the one before:
1. **Folder path too long.** `aapt2` (Android resource tool) breaks past ~260 characters even with Windows long paths on.
   Error: `APT2098 failed to open file`. Fix: move the repo to a short folder (e.g. `C:\dev\inventory\`). *Not code.*
2. **Icon name mismatch.** `AndroidManifest.xml` said `@mipmap/appicon`; the .csproj icon is `anotherlogo.png` → `@mipmap/anotherlogo`.
   Error: `APT2260 resource mipmap/appicon not found`. Fixed in the manifest (comment added there).
3. **Startup deadlock (ANR).** `MauiProgram` blocks the UI thread on `settingsService.LoadAsync()`. On a fresh install
   `LoadAsync` ran `await SaveAsync()` without `ConfigureAwait(false)`, which waits for the blocked UI thread → frozen purple
   screen, Android kills the app after 10s. Windows never hit it because the settings file already existed. Fixed by adding
   `ConfigureAwait(false)`. *Rule:* any `await` inside code that MauiProgram waits on with `.GetResult()` needs `ConfigureAwait(false)`.
- Also: `LogService` now logs to `FileSystem.AppDataDirectory/app.log` on phones (the `C:\` path only exists on Windows).
- Also: `Blazor_Maui_Inventory_webapp-1.csproj` is a leftover duplicate and should be deleted (not in the .slnx).

## 2026-11-22 — A8 built + A9 shape (user)
- **Linking:** "confirm" ticket (409 from exchange → password → connected + signed in, no email code: Google proof + password = two proofs);
  "connect" ticket from Settings (password re-check → browser carries the ticket). Disconnect refused if Google is the only way in.
- **Download my data = data only** (JSON + CSV, no photo/pattern files), placed AFTER the store-required parts of A9 (devices, passwords,
  delete account). *Why:* covers PIPEDA access requests without huge zips; files can come later if wanted.
- **A9 code lives in a new `AccountService`** (not AuthService), so AuthService stays about signing in/out.
- **Claude may write code on the device now** (user, 2026-11-22), still showing every snippet.

## 2026-11-22 — Google sign-in on Windows too (user)
- The app is meant to be a Windows alternative too: an account made on the phone must work on the PC. A Google-only account has no
  password, so without Google on Windows it would be locked out there. Plan changed from "Windows: password only" to **A7e: WinUIEx's
  WebAuthenticator** (supports unpackaged apps; the app is `WindowsPackageType=None`).
- Same Django flow and the same `vividlyhooked://auth/callback` address. Windows-only parts: register the `vividlyhooked` protocol for
  the exe during sign-in (unregister after), and `CheckOAuthRedirectionActivation()` at the top of `Platforms/Windows/App.xaml.cs`
  (the browser opens a second copy of the exe; WinUIEx hands the address to the first copy and the second one exits).
- Windows can't tell when the browser tab is closed, so the Windows sign-in gives up after 3 minutes (treated as cancelled).

## 2026-11-22 — Email delivery stays on the console for now (user)
- Activation + code emails keep printing in the terminal during development. Real sending (provider + domain DNS) is a
  pre-launch task, tracked at the bottom of `project-status.md`. *Why:* the user prefers to keep building; delivery is config only.

## 2026-11-22 — A4 + A5 built (activation + sign-in code)
- **Activation link** = hashed one-time secret, 24 h; the activate page never gives a login token.
- **Resend endpoints always give the same reply** (never reveal whether an account exists); 1 email/minute.
- **Sign-in code** = challenge secret (proves password step on this device) + 6-digit code (proves email), both hashed; code hashed with
  SECRET_KEY; 10 min, 5 tries, resend 1/min max 5. The app keeps the challenge in memory only.
- **One "pending" pattern in AuthService** (PendingActivationUsername, IsWaitingForCode) instead of URL query strings, so the route guard stays simple.
- **Google URLs stay flat like the rest of the API:** `/api/google/start/`, `/api/google/callback/`, `/api/google/exchange/` (plan said `/api/auth/google/...`).

## 2026-11-22 — A1 + A3 built (tokens)
- **A3c:** 401 handling lives in `AuthHeaderHandler` + a tiny `SessionEvents` class (not AppStateService: that would be a DI circle).
  A 401 clears only the token; cache + outbox stay.
- **A3d:** `DeviceSession` is a OneToOne to knox's `AuthToken` with CASCADE, so every way a token dies cleans its row with no extra code.
  "Last used" isn't stored separately: the token's sliding `expiry` already shows it.
- **Auth code stays in the `inventory` app for now** (plan said a new `accounts` app). *Why:* fewer new concepts at once; moving it is a later tidy-up.
- **Gotcha:** `KNOX_TOKEN_MODEL = 'knox.AuthToken'` is needed in settings once a model references knox's token.
- **A4 user setup:** the existing real account gets `activated` ticked in admin by hand (plan §7).

## 2026-11-22 — Auth plan answers (user)
- **Activation button** in an email for new accounts; **6-digit code on every password sign-in**. Steps reordered: A4 activation, A5 sign-in code,
  A6 account fix-up, A7 Google, A8 linking, A9 account page.
- **Staying signed in:** token refreshes on any activity, expires after 30 days of complete inactivity (Knox sliding expiry). No separate
  "trust device" switch: the code is only asked at sign-in. *Why:* the user doesn't want people signed out daily.
- **Own `UserSecurity.activated` flag, not `User.is_active`.** *Why:* `is_active=False` makes `authenticate()` fail, so "wrong password" and
  "not activated" would look the same; checking the password first leaks nothing to someone without it.
- **Minimum age 18** (Square requires 18+, app handles sales/money). Signup has an "I'm 18 or older" checkbox.
- **Domain:** any, chosen at S1. **Email provider:** explained; chosen before deploying A4 (dev uses console email).
- **A2 (retire web pages): later.**
- **Working mode:** Claude edits only its own notes on the device; all code as snippets the user adds; small steps with mini tests;
  simplest possible logic (working-rules §8).

## 2026-11-21 — Auth plan (user's requirements: Google sign-in, Apple explained but later, email-code 2FA,
optional Google linking, everything needed to publish legally, security first, login limits)
- **Django is the middleman for Google** (browser → Django → Google → Django → one-time code → app + PKCE verifier → token).
  *Why:* no Google secret in the APK; Google blocks custom-scheme redirects for new Android clients; one flow for every platform and for Apple later.
- **Knox tokens** (per device, hashed, 30 days since last use) replace DRF `authtoken` (one forever token, stored readable).
- **A 401 is not a logout:** token cleared, cache + outbox kept for the same user. *Why:* don't lose offline work when a token expires.
- **Verified email before any token** (user asked 2026-11-21), via code (main) or email button. *Why:* makes 2FA, password reset and safe linking possible.
- **Linking matches Google's `sub`, never the email**; connecting needs a password re-check. *Why:* stops pre-registered-email takeovers.
- **No extra email code on Google sign-ins** (same inbox, adds nothing).
- **Web app retired → no website auth work**; legal pages go on a small static site instead (Google/Play/Apple need public pages).
- **Never `@idempotent` on auth endpoints** (it would save tokens in `ProcessedRequest`).
- **Only one real user** → manual fix-up, no migration system.
- **Found in code, flagged for A1:** `api_login` prints passwords; `SECRET_KEY` hardcoded in tracked `settings.py`; DEBUG defaults True;
  `ALLOWED_HOSTS=["*"]`; Android `allowBackup=true`; release `BaseUrl` placeholder; no 401 handling; `/media/` public.

## 2026-11-21 — M9 offline writes (the user's requirements: same as the product cache, products block market
adds, real 404s block until resolved, discarding warns that the product's market activity is deleted)
- **Same machinery, no second system:** market rows go in the same `OutboxEntry` table, drained by the same
  `SyncEngine`, shown on the same Sync Issues page.
- **`MarketSyncSteps` as its own class** instead of growing `SyncEngine.cs` to ~1000 lines.
- **404 on a non-delete = Failed + `IsGoneOnServer`** (was: silently dropped, products only). *Why:* the user wants a
  real 404 to stop and need fixing; dropping silently loses the change and lets dependent sales fail later.
- **"A product with ANY Failed/Blocked row blocks the sales that sell it"** — simplest reading of "products should
  block market adds". Stricter than strictly needed for a failed edit; documented in 06 §8.
- ~~Discarding a gone/rejected product deletes the WHOLE unsent sales that include it.~~ **Changed same day (user):**
  discarding takes **only that product's lines** out of each unsent sale (discount capped at the new subtotal, stock
  back); the rest of the sale stays and can be edited. A sale is deleted only if that product was its only line.
  *Why:* a wrong tap shouldn't cost the whole sale record. `OutboxService.RemoveProductFromQueuedSaleAsync`.
- **SQLite advisory judged low risk** (needs attacker SQL or a crafted DB file; app uses its own parameterised SQL on a
  private file, nothing internet-facing). Upgrade when convenient.
- **EndMarket waits for earlier unsent sales of that market; StartMarket waits for an earlier unsent EndMarket.**
  *Why:* the server refuses sales on ended markets and allows one running market — sending out of order would fail.
- **Blocked rows are re-checked every pass (`UnblockAllAsync`)**. *Why:* some blockers (a failed product) clear by a
  Retry, not an id swap, so nothing else would ever un-block the sale.
- **Local stock snapshot at offline market start**, replaced by the server's when the start syncs.
- **Product stock is not copied from the server while sale rows are queued** (would undo offline sales' stock change).
- **Deleting a product that's in an unsent sale is refused** with a message, instead of breaking that sale.
- **Tested** with a throwaway harness running the real `OutboxService` on SQLite (34 checks), not a test project in the repo.
- **Flagged, not changed:** `sqlite-net-pcl` 1.9.172 → `SQLitePCLRaw.lib.e_sqlite3` 2.1.2 has a high-severity advisory.

## 2026-11-21 — M7 online writes
- **Cart in SQLite, sent as one request**, emptied only after the server saved the sale (offline / error = cart kept).
- **Stock in the product cache is fixed from the server's reply** (sold items), not from the cart, so it matches exactly.
  Update / delete / remove-item work out the change from the cached quantities before the call.
- **No Idempotency-Key header on online writes yet.** *Why:* the user taps again by hand on a failure, which would
  make a new key anyway; the outbox (M9) is what retries automatically, so the key comes with it.
- **End Market confirm popup is shown by C#** (`_showEndModal`), not Bootstrap's JS. Smaller confirms use the
  browser `confirm()` like `MainLayout` already does.
- **Shared `MessageBar` component** instead of copying Home.razor's 20 message lines into 5 pages. Uses `@ref`
  (explained at the top of the file).
- **Product search on the sale page reads the product cache**, so ringing up works offline up to the final send.
  No product photos in the results yet (placeholder icon) — photos live in the image cache; can add later.
- **Removing a line on Edit Sale reloads the form** from the server's answer, so unsaved edits on that page are reset.
- **Known gap:** if a background refresh started *before* a write finished, it can save the older list right after
  the write and hide the new row until the next refresh (seconds later). Rare, self-heals. Handled properly in M9.

## 2026-11-21 — M5 pages
- **Chart.js bundled in the app** (`wwwroot/js/vendor/`, not `wwwroot/lib/` which is git-ignored, and not a CDN).
  *Why:* market pages are meant to work offline. **Flag for the user:** Bootstrap and Google Fonts are still loaded
  from CDNs in `index.html` (pre-existing), so a phone that has never been online may show unstyled pages.
- **Chart settings live in JS, C# only sends numbers** (`marketCharts.hourly(...)` etc.). *Why:* the Chart.js config
  is long and was already written in JS in the templates; building it in C# would be harder to read.
- **3 shared components** for the panels both pages show (selling list, customer mix, category + colour), so the
  markup isn't copied twice. Everything else stays in the page file.
- **Old JS/page-reload behaviour is now C#:** tabs, expand/collapse, sale sort + search (live), inventory search.
- **On a refresh event the page re-reads all lists** (which also starts more background refreshes). On a first-ever
  open this means a handful of extra GETs; after that the refreshes find no changes and stop. Accepted for simplicity.
- **`/` still redirects to `/market` (dashboard) when a market is running** (Routes.razor, unchanged). The dashboard
  shows a big button to the running market. Django went straight to the market's detail page — could change later.

## 2026-11-21 — M4 stats
- **Only port stats a page actually shows.** Checked both templates; 6 Python results were never displayed → not ported.
- **Group sold products by product id** (SKU fallback for deleted products) instead of name+SKU(+price). *Why:* ids never
  change; a rename or price change no longer splits one product into two rows. Same results on today's data.
- **Detail page hours in clock order.** *Why:* the old page showed them backwards by accident.
- **Shared maths lives once** in `MarketStatsBuilder` (public methods); the dashboard calls them. Python had it twice.
- **Verified by a throwaway harness**, not a test project: kept out of the repo to avoid adding a project the user didn't ask for.

## 2026-11-21 — M3 services
- **No outbox check in market/sale background refreshes (yet).** *Why:* the outbox only holds product/category
  changes until M9; blocking market refreshes on those would show stale market data for no reason. Add it in M9.
- **Don't save a refresh when no user is known.** *Why:* the reply would land in the shared "none" cache file.
- **`CacheCompare` helper.** *Why:* SQLite stores `decimal` as a floating point number, so 23.0 (server) comes back
  as 23 (cache) and a plain JSON-text compare says "different" every single load. Writing decimals as doubles
  while comparing fixes it. **Same issue very likely exists in `ProductService.IsSameAsCache` /
  `CategoryService`** (products send prices) — not changed, flagged for the user.
- **Events carry no data** (`Action`): market pages need 5 lists at once, so "something changed → ask again".
- **MainLayout loads markets at startup** so the "live market" pill works everywhere.

## 2026-11-21 — Backend market API rebuilt (M1 + M6 + M8 together)
- User asked for the whole market backend at once and to delete all old market endpoints + dead code.
- **URL style:** `<model-plural>/` GET, `<model-plural>/create/` POST, `<model-plural>/<id>/update/` PUT,
  `<model-plural>/<id>/delete/` DELETE — same style as `products/create/`, `products/<id>/update/`.
  Expenses and sale items got their own top-level URLs (`market-expenses/...`, `sale-items/...`) instead of
  being nested under a market/sale, so every model is addressed the same way. `markets/<id>/end/` stays as an action.
- **Old "answer key" endpoints deleted early** (plan said keep them until M4). For the M4 number check, call
  `services.compute_market_stats(market, user)` / `compute_dashboard_stats(user)` directly in `manage.py shell`
  instead — `services.py` still exists for the web app.
- **New validation (stricter than before):** discount can't be bigger than the subtotal (a sale can't go negative);
  quantity 0 is an error instead of quietly becoming 1; money uses `Decimal`, not float.
- **Not changed:** selling more than is in stock is still allowed (stock stops at 0) — same as before, so a real-world
  sale is never blocked by a wrong count.
- **Update endpoints only change what's sent** (like `update_product`), so the app can send just the changed field.

## 2026-11-21 — User answers to the planning questions
- **Cart is phone only.** Cached locally in SQLite until "Add sale" is pressed, then one request with the whole sale.
- **Claude may edit Django directly**, but **only the API side**: `api_views.py`, `api_url.py` (and `serializers.py` /
  models if ever needed). **Never touch `views.py` / `urls.py`** — the Django web app must keep working.
  `services.py` is shared by both; the new API code mostly won't need it.
- **API view style stays manual:** `@api_view` function views where every GET builds its JSON dict by hand and
  every POST/PUT reads and validates each field by hand. The user wants full control of each step, even if it's
  a few more lines. → New market GETs build dicts manually (small `market_to_json(...)`-style helpers), **no new
  DRF serializers**.
- **Services: two** (`MarketService`, `SaleService`) + the static stats builders. User prefers fewer files but
  not 1000-line files — keep each file clean and focused.
- **Notes folder:** `claude-notes/` confirmed.

## 2026-11-21 — Market mode planning
- **API = one GET per model, model fields only.** 5 GETs for Market, Sale, SaleItem, StockSnapshot,
  MarketExpense. *Why:* the user's rule. The cache stores raw rows, and C# does every stat.
- **All market stats move to C#** (`MarketStatsBuilder`, `DashboardStatsBuilder`), copying the
  `ProductListBuilder` idea. *Why:* user's rule; also makes stats work offline.
- **Keep old stats endpoints until C# numbers match them**, then delete. *Why:* they're a free answer key.
- **Write replies use the same JSON shape as the GETs.** *Why:* C# can drop a reply straight into the cache.
- **`@idempotent` on every market write now.** *Why:* cheap now, and the offline phase requires it.
- **% sold matches snapshots by `product_id` (SKU only as fallback).** *Why:* SKUs can change, ids can't.
  Small improvement over the Python, which matched by SKU.
- **Hour buckets sorted by clock time on both pages.** *Why:* the detail page used first-seen order, which
  is the same thing in practice but less obvious; clock order is clearer.
- **Read cache + online writes first, offline writes (M9) later**, with the design kept ready for it
  (pages only talk to services, server id as primary key, parent ids stored, same return shapes).

## 2026-11-22 — A9e Download my data
- **Data only: one zip with `account.json` + CSV files + README.txt.** No photos or pattern files (their file names are listed). *Why:* agreed with the user; CSV opens in Excel/Sheets, keeps the zip small, and covers the "right to a copy of your data" part of privacy rules.
- **Never exported:** password hash, tokens, email codes, link tickets, OAuth attempts. *Why:* internal security data, not "your data", and dangerous if the zip leaks.
- **POST, not GET, and 3 per day per user (DRF `UserRateThrottle`, scope `account_export`).** *Why:* building the zip is heavy; POST stops browsers/proxies from caching or prefetching it. First use of DRF throttles — A10 adds the rest in the same `DEFAULT_THROTTLE_RATES` block.
- **Built in memory (`io.BytesIO`)**, no temp file on the server. *Why:* simplest, nothing to clean up; fine for one user's data.
- **App: Windows saves straight to Downloads; Android uses the share sheet** (Save to Files / Drive / email). *Why:* phones have no simple "Downloads" folder an app can write to without extra permissions.

## 2026-11-22 — A9f Terms re-accept
- **How a change is announced: bump `settings.TERMS_VERSION`.** `/me/` then says `terms_ok: false` for everyone whose stored `terms_version` differs, and the app shows `/accept-terms`. *Why:* one setting to change, no migration, and we keep the exact version + time each user agreed to.
- **Your account made before A3 has a blank terms_version, so it gets the screen too** (and re-confirms 18+). *Why:* that account never agreed to anything; this fixes that.
- **The server only accepts the version that's current right now (409 otherwise).** *Why:* if the terms change while the screen is open, the user must not "agree" to a version they never saw.
- **`/account` stays reachable before agreeing.** *Why:* someone who doesn't agree must still be able to download their data and delete their account (privacy rules + Play policy).
- **The gate is in the app only for now; the API doesn't block other calls yet.** *Why:* every view sets its own `@permission_classes`, so a global permission wouldn't apply; enforcing on the server is noted for the A10 sweep.
- **`NeedsTerms` lives in memory and is checked in two places** (the route guard and MainLayout's ProfileChanged). *Why:* the profile loads in the background after the guard has already run, so the guard alone would miss it on app start.

## 2026-11-24 — A10 answers + A10a rate limits
- **Admin lockdown deferred.** A custom admin dashboard (A13: stats, user counts, notices) will replace Django admin, which then gets turned off. *Why:* the user's call; no point hardening a page that's going away.
- **Server-side terms check: yes** (A10g).
- **Passwords: 12+ characters, a capital, a special character** (+ one rule still to confirm). Only new passwords; old ones keep working.
- **No new alert emails.** Admin-worthy events are stored as `AuthEvent` rows with `needs_attention` for the future dashboard. Existing user emails stay. Claude's note: a "new sign-in" email to the owner is worth adding once real email sending exists.
- **Rate limits use a database cache**, not memory. *Why:* Render runs several gunicorn workers; in-memory counts would be per worker and reset on every deploy.
- **Signed-out screens are limited per IP (`AnonRateThrottle`), signed-in actions per user (`UserRateThrottle`).** *Why:* `AnonRateThrottle` ignores signed-in users completely.
- **One exception handler rewords throttle errors into `{"error", "resend_in"}`.** *Why:* the app already shows `error` and counts down `resend_in`, so no app change was needed.
- **`TRUSTED_PROXY_HOPS` in `.env` (DRF `NUM_PROXIES`)**: 0 on your PC, 1 on Render. *Why:* wrong values either merge everyone into one IP or let IPs be faked.
- **requirements.txt is fine** (UTF-16, but complete; pip reads it). The plan's earlier note was wrong.

## 2026-11-24 — A10b lockouts (django-axes 9.1.0)
- **5 wrong passwords for the same username + IP → 15-minute lockout; the right password clears the count.** *Why username + IP:* by username alone, anyone could lock the real owner out on purpose.
- **One helper, `check_password`, for all 6 password checks** (sign-in, link confirm, connect/disconnect Google, change password, delete account). *Why:* one place that checks the lockout first, and the same reply everywhere.
- **axes gets `request._request` (Django's own request), not DRF's wrapper.** *Why:* axes' middleware marks the Django request when it locks someone out; tested: with the wrapper the lockout reply never appeared.
- **axes uses DRF's IP logic (`get_client_ip` → `BaseThrottle().get_ident`).** *Why:* lockouts and rate limits must agree on who someone is, and `TRUSTED_PROXY_HOPS` stays the one setting for it. (No django-ipware needed.)
- **requirements.txt kept as UTF-16** with `django-axes==9.1.0` added, sorted like the rest.

## 2026-11-24 — A10c audit log
- **`AuthEvent` keeps a plain `username` column next to the user link (`SET_NULL`).** *Why:* after an account is deleted, or when someone types a username that doesn't exist, the row still says who it was about.
- **Logging lives in the two shared helpers where possible** (`check_password`, `create_device_token`), so every sign-in and every wrong password is logged without touching each view.
- **`log_auth_event` never raises.** *Why:* a broken log must never stop someone signing in.
- **needs_attention = signup, lockout, 20 wrong passwords on one username in 24 h, account deleted.** These feed the future dashboard's notification box. Everything else is just history.
- **Admin page for it is read-only** (no add/change/delete). *Why:* a log you can edit proves nothing.
- **`cleanup_auth_rows` command** deletes events older than 90 days and one-time rows that expired over a day ago. Run daily on Render later (cron job).
- **`last_login` is now set at every sign-in** (knox doesn't). *Why:* "active users" for the dashboard without a new table.

## 2026-11-24 — A10e passwords
- **New passwords: 12+ characters with a capital, a lowercase letter, a number and a special character** (user confirmed). Plus Django's existing checks: not like the username/email, not a common password, not all numbers.
- **One small custom validator (`inventory/password_rules.py`) instead of a package.** *Why:* ~30 readable lines; plugs into `AUTH_PASSWORD_VALIDATORS`, so signup, change, set, reset, admin and the old web pages all follow it.
- **Signup switched to `check_new_password`.** *Why:* found while building: signup had its own 8-character checks and never ran Django's validators.
- **Argon2 first, PBKDF2 kept.** *Why:* old passwords still work and Django upgrades each one to Argon2 at its owner's next sign-in. Existing passwords are never forced to meet the new rules.

## 2026-11-24 — A10f background emails
- **Only forgot-password and resend-activation send email in the background.** *Why:* those two give the same reply whether or not the account exists, so the reply time must match too. Everywhere else the user is already identified, and a failed email should show as an error.
- **A plain `threading.Thread` instead of a task queue (Celery etc.).** *Why:* one small helper, nothing new to run on Render. Trade-off: if the server restarts in the second it takes to send, that email is lost; the user just presses resend. Revisit if email volume grows.
- **The database row is still written before replying.** A tiny timing difference remains (a couple of database writes vs none): far smaller than talking to an email server, and the per-IP rate limit (5/hour) makes measuring it impractical.

## 2026-11-24 — A10g server-side terms check
- **`HasAcceptedTerms` goes on the 36 inventory + market views only.** Account views stay open (me, terms/accept, logout, devices, password, Google, export, delete). *Why:* someone who doesn't agree must still be able to leave with their data.
- **The 403 body says `status: "terms_required"`** so the app can tell it apart from any other 403.
- **Offline changes wait (Pending), they don't fail.** *Why:* nothing is wrong with the change; it sends as soon as the terms are accepted.
- **Found + fixed: a 429 from A10a's rate limits would have marked outbox rows Failed.** SyncEngine now treats 429 like a server hiccup (Pending, stop this round, retry next tick).
- **One extra small database read per inventory/market request** (the UserSecurity row). Fine at this size; could be cached later if it ever matters.

## 2026-11-24 — A10i HTTPS settings
- **Switched on by `HTTPS_ONLY=True` (Render env), not by `DEBUG=False`.** *Why:* you can run locally with DEBUG off to test error pages without every request redirecting to an https:// address that doesn't exist on your PC.
- **HSTS starts at 1 hour (`HSTS_SECONDS`), raise to a year once https is confirmed working.** No subdomains/preload: `*.onrender.com` isn't ours.
- **`SECURE_PROXY_SSL_HEADER` trusts Render's `X-Forwarded-Proto`.** Only safe because Render always sets it; matches `TRUSTED_PROXY_HOPS=1`.
- **Noted for deploy: `STATICFILES_STORAGE` is ignored in Django 5.2** (replaced by `STORAGES`), so whitenoise compression isn't on.

## 2026-11-24 — A10j logging + dependency audit
- **One logging filter blanks the VALUES of secret-named fields** (password, code, token, challenge_token, link_ticket, code_verifier, state, nonce, secret) in every log line. *Why:* protects against a future careless `logger.warning(request.data)`, not just today's lines.
- **`print()` → `logger`.** *Why:* logs get a time, level and source, go through the filter, and show in Render's log tab.
- **Package bumps from `pip-audit`:** Django 5.2.0→5.2.19 (patch releases of the same LTS: safe), DRF 3.17.1→3.18.3, pillow 12.2.0→13.0.0, python-dotenv 1.2.1→1.2.4, sqlparse 0.5.5→0.6.1. Smoke-tested 22/22 on the new versions. Re-run `pip-audit` before each deploy.
- **Smoke-test note:** building the database from scratch on SQLite needs `migrate knox` before `migrate` (a SQLite foreign-key quirk with knox's token table). Not an issue on Postgres / the existing database.

## 2026-11-24 — SQLite advisory fixed (replaces the earlier "low risk, flagged" note)
- **`sqlite-net-pcl` 1.9.172 → 1.11.285.** *Why:* `dotnet list package --vulnerable` flagged SQLitePCLRaw 2.1.2 (bundles SQLite before 3.50.2, CVE-2025-6965). There's no fixed 2.x release; sqlite-net-pcl 1.11 moves to SQLitePCLRaw 3.0.3 + SourceGear.sqlite3 3.53.x, which has the fix. The `SQLiteAsyncConnection` API the app uses is unchanged. Risk was low anyway (needs attacker-controlled SQL), but a clean audit is better before publishing.

## 2026-11-24 — Consent IP on UserSecurity
- **`terms_accepted_ip` stored next to `terms_version` / `terms_accepted_at`, kept as long as the account.** *Why:* the consent record the legal plan asks for. The audit log has it too, but only for 90 days.
- **Old accounts have it empty** until they next accept terms (your account will fill in when you accept on the A9f screen). No back-filling from guesses.

## 2026-11-28 — A10k answers + master roadmap
- **Storage: Cloudflare R2** (user). Private bucket, Django serves files after an ownership check.
- **Pattern file types: PDF, JPEG, PNG, WebP** (Claude's choice, user delegated). Other formats → save as a link.
- **Compress everything (user requirement).** Photos: shrunk on the device before upload (MAUI Graphics, ~1600 px JPEG) *and* always on the server (Pillow: rotate upright, strip EXIF/GPS, 1600 px WebP q80 + 400 px WebP thumbnail). Pattern images: 2400 px WebP q85. PDFs: lossless tidy (pikepdf) only if smaller. *Why both sides:* the device shrink saves mobile data at markets; the server step is the one that can be trusted.
- **Limits:** photo/pattern image 15 MB upload, PDF 25 MB, **1 GB storage quota per user** (sizes stored on the rows, shown on the Account page). *Why a quota:* abuse protection, not cost.
- **Old account:** only the pattern files matter; a one-time `import_old_media` command (K5) runs them through the same pipeline. Photos optional.
- **Master roadmap written** (`roadmap-to-launch.md`): P0 test backlog → P1 media (K1–K6) → P2 production (Render Starter, own domain, email API, backups) → P3 legal/publishing → P4 retire web → P5 in-app admin dashboard → P6 Apple/iOS/Square. Suggestions marked ⭐, waiting on the user's OK + 4 open questions.

## 2026-11-28 — Roadmap trimmed (user)
- **Only two parts are planned: file compression (+ private R2 storage, K1–K5) and legal & publishing (L1–L8).** Removed: the testing-backlog phase, production-setup phase, retiring the web pages, the admin dashboard, Apple/iOS/Square. *Why:* the user's call. Don't plan or build those unless asked.
- **Kept inside Part 2 as prerequisites only:** own domain, real email sending, production settings. *Why:* Google verification needs an owned domain, and nobody (including Play reviewers) can activate an account or get a sign-in code while email only prints in the terminal.
- **K6 (stop serving /media/) dropped** with the web-page retirement it depended on.

## 2026-11-28 — Legal + security audit plan (`legal/01-legal-security-audit-plan.md`)
- **Scope: Canada only, only what the app does today** (user). Square left out; §11 lists what to redo when it's added. *If the app ever leaves Canada on Play, redo the laws table first* (GDPR, US states).
- **Laws covered:** PIPEDA, Alberta PIPA (adds: named responsible person, disclosure of providers outside Canada, breach reports to Alberta's OIPC), Quebec Law 25 + French-language rules (open: D-1), CASL, copyright clause, age of majority (19 in 7 provinces/territories: D-3).
- **Order: audit fixes before writing the Privacy Policy.** *Why:* the policy has to describe the fixed app, not today's.
- **Audit found 24 gaps**, biggest: fonts/Bootstrap loaded from Google/jsDelivr on every open (sends IPs), LogService network target + log never deleted, test media committed to git with no root .gitignore, ProcessedRequest kept forever, clean-up job not scheduled in production, Google `profile` scope maybe unneeded, server regions unknown.
- **CASL rule:** only transactional emails. No marketing without a separate opt-in.
- **Rule: no analytics, crash reporting, ads or new permissions** without updating the Privacy Policy + Play Data safety form first.
- **Open decisions D-1–D-7** (Quebec/French, privacy officer, age wording, device cache encryption, how the clean-up runs, legal name/trade name, repo visibility).

## 2026-11-28 — Audit plan: user's answers
- **Deployment = keep in mind, not now** (release is a couple of months away). P-1–P-3, L4–L8 wait. Now: Stage A tests, G-steps, K1–K4, drafting L2/L3.
- **French versions of every public legal document** (user: "doesn't hurt"). Quebec stays in. Whether the app screens need French = lawyer question, not planned.
- **Placeholders instead of names** (`{INSERT_LEGAL_NAME_HERE}`, `{INSERT_APP_NAME_HERE}`, `{INSERT_DOMAIN_HERE}`, …): the name matters to the user and won't be rushed.
- **GitHub hygiene (G3, G24, D-7) moves to the new 2.0-only repo audit** the user plans before that repo is made.
- **D-2–D-5: Claude's suggestions as defaults** (no objection given).
- **G25 found:** new Google accounts are saved as having agreed to the terms + 18+ without ticking anything. Fix (G-g): create them with no terms version so the existing Accept Terms page (A9f) asks them. *Why reuse A9f:* both signup paths then record consent the same way, with no new page.

## 2026-11-28 — G-g built (Google signup consent)
- **New Google accounts start with `terms_version=""`, `confirmed_18_plus=False`**, no consent time/IP. The existing Accept Terms page collects the real ticks.
- **New `/me/` field `terms_never_accepted`** (true when `terms_version` is empty) only picks the page's wording ("One last step" vs "We've updated our terms"). *Why a field and not a guess in the app:* the server is the one that knows; one line each side.
- **Existing Google accounts are left as they are.** They'll tick the boxes properly when the real Terms bump `TERMS_VERSION` (L2).
- **Login page hint changed** from "By continuing… you agree" to "You'll be asked to accept… before you start" (the old text claimed consent the server no longer records).
- *Later thought (not planned):* a Google account that never accepts keeps its email + Google id on the server. If that ever matters, a clean-up of never-accepted accounts after N days can join `cleanup_auth_rows`.

## 2026-11-28 — G-a built (fonts + Bootstrap stored in the app)
- **Only Poppins is bundled.** Montagu Slab and Open Sans were requested in `index.html` but never used in any CSS, so they're dropped.
- **Weights 400, 500, 600, 700, 800, normal + italic (10 files, ~80 KB total).** *Why:* those are the weights the CSS uses, and `app.css` makes the whole app italic 500 by default. Weights 100–300/900 were never used; the browser would use the closest one anyway.
- **Latin subset only** (Fontsource `@fontsource/poppins@5.3.0`, same files Google Fonts serves). Covers English + French accents. Rarer letters fall back to the system sans-serif. Add `latin-ext` files later if users ever need them.
- **Bootstrap 5.3.8 copied as-is.** Its SHA-384 fingerprints matched the `integrity` values that were in `index.html`, so it's the exact same file. The `integrity` attributes were removed: they only protect files fetched from someone else's server.
- **Layout follows Chart.js:** JS in `js/vendor/`, CSS in `css/vendor/`, fonts in `fonts/poppins/` with the OFL licence (the licence requires shipping it with the fonts).

## 2026-11-28 — G-b built (app log file)
- **One log location on every platform: `FileSystem.AppDataDirectory/logs/app.log`.** *Why:* Windows wrote to a hard-coded folder on the developer's C:\ drive (it would have created `C:\StufForViv\...` on users' PCs). Debug builds log the path on startup so it's easy to find.
- **Own `logs` folder** so `ClearLog` removes the log and NLog's backup copy (made when it passes 2 MB) by deleting one folder.
- **Logazmic (network target) only in Debug.** A released app never sends its log anywhere.
- **Log content kept as is:** it has usernames and product/category/market names, but no passwords, codes, tokens, emails or reply bodies (checked every log call). *Why keep:* it's local only, and it's deleted at sign out + account deletion, so it can't pass to the next person on the device. It's disclosed in the data map (§3.2).
- **Cleared on sign out and account delete, not on a 401.** *Why:* a 401 isn't the user leaving (same person signs back in), and the log is most useful exactly then.
- **`ClearLog` never throws** (try/catch). Clearing the log must never stop a sign out.
- *Found, not fixed (unused today):* `CopyLogToClipboardAsync` reads the file with `File.ReadAllTextAsync`, which fails while NLog holds it open (`KeepFileOpen = true`). If that button is ever added, open the file with `FileShare.ReadWrite`.

## 2026-11-28 — G-d built (tokens only + admin address)
- **`SessionAuthentication` removed from the API.** *Why:* the app only sends knox tokens; the session option only let a browser signed in to admin / the old web pages use the API through its cookie, which also opens the door to cookie (CSRF) attacks. Checked first: the old web pages' JavaScript calls ordinary Django views, not `/api/`, so they're unaffected. (Originally part of A2, which was dropped from the plan; this small piece stands on its own.)
- **`ADMIN_URL` setting**, default `admin/` so nothing changes on your PC; on the server it's set to a long random path. A missing trailing `/` is added automatically. *Why:* bots scan `/admin/` constantly; hiding it cuts that noise. It's not a lock: the strong password + axes lockout are the lock.
- Not done (optional, later): limiting the API to JSON replies only (turning off DRF's browsable HTML pages). Harmless now that sessions can't sign in to them.

## 2026-11-28 — G-e built (daily clean-up)
- **The clean-up runs itself once a day from inside the server** (D-5 default), not a Render cron job. `DailyCleanupMiddleware` → `start_daily_cleanup_if_due()`: (1) a per-process "next check" time in memory, so almost every request costs nothing; (2) `cache.add("daily_cleanup_ran", 24 h)` in the shared database cache, so only ONE process runs it per day even with several workers; (3) the work runs in a background thread, so no user waits. *Why:* free, nothing to set up, and the "kept 90 days" promises in the Privacy Policy become true automatically.
- **Logic lives in `inventory/cleanup.py`**, with the keep-by numbers as named constants at the top (they must match the Privacy Policy). The `cleanup_auth_rows` command just calls it and prints the counts.
- **New sweeps:** saved replies (ProcessedRequest) after **90 days** (longer than any phone should stay offline with unsent changes; a phone offline longer than that could, in theory, save a change twice); axes wrong-password counters after **1 day** (they only matter for 15 minutes).
- **`AXES_DISABLE_ACCESS_LOG = True`.** axes was saving every successful sign-in (IP + browser) **forever**, a second copy of what AuthEvent already keeps for 90 days. Collecting less is better (data minimisation). Lockouts don't need it.
- **Slip, disclosed:** while testing, Claude ran the real command once on the dev database (not rolled back): 36 rows that had expired over a day ago were deleted. No accounts, user data or live codes. Next time: dry-run counts only, or ask first.

## 2026-11-28 — G-f built (Google scope)
- **Scope `openid email`, `profile` dropped.** *Why:* the server only reads `sub`, `email`, `email_verified` and `nonce` from Google's ID token; the name/photo were requested but never used or stored. Collect only what's needed (PIPEDA/PIPA principle), and Google's consent screen gets shorter.
- `email_verified` still comes with the `email` scope, so the "Google must vouch for the email" check is unchanged.
- The Google Cloud console's scope list can drop `userinfo.profile` too (optional; the request is what decides what's asked).

## 2026-11-28 — L2 drafts written (EN + FR)
- **Markdown drafts in `legal/drafts/`, not web pages yet.** *Why:* no domain yet (deployment parked); Markdown is easy to review and turns into the L1 pages later.
- **Written from the fixed app** (after G-a…G-g), each claim traced to code in `drafts/README.md` §3, so the policy describes what the code does.
- **Sentences that need Part 1 (files) are marked `needs K1/K2/K4`** instead of left out, so the drafts are complete and the gaps are visible. Don't publish until they're true.
- **New placeholders:** `{EMAIL_PROVIDER}`, `{LIABILITY_CAP}`, `{GOOGLE_PLAY_LINK}`, `{WINDOWS_DOWNLOAD_LINK}`, `{YEAR}`.
- **Terms choices (all marked ⚖️ for the lawyer):** Alberta law with a consumer carve-out (Quebec); liability cap placeholder; "both language versions equal"; 30 days' notice before shutting the app down; we suspend only for serious/repeated breaches and give a chance to export first.
- **Privacy Policy choices:** a plain "short version" up front; the security log's 90 days after deletion stated openly; complaints routes to the federal OPC, Alberta OIPC and Quebec CAI; answer requests within 30 days.
- **G26 found:** after account deletion, other devices keep that account's offline cache (A3c keeps cache on 401). Fix later.

## 2026-11-28 — L3 internal documents drafted
- **Folder `legal/internal/`, one file per job** (privacy management, breach plan, breach register, request procedures, request log, service providers, Quebec assessment). *Why:* when something happens you open one file and follow it; the two logs are separate so they're easy to keep as records.
- **Breach records kept 5 years** (Quebec's register rule) so PIPEDA's 24 months is covered too. ⚖️ confirm.
- **Requests answered within 30 days** (the shortest of PIPEDA 30 / PIPA 45 / Quebec 30). Identity checked by "writes from the account's email" or one account detail; never ID documents.
- **Deletion by email uses the app's own delete path** (temporary password → sign in as them → Account → Delete), so files and rows go exactly as in the app. A proper admin action can be built if requests ever come in.
- **Breach plan includes ready commands:** sign everyone out = delete all knox tokens (DeviceSession rows cascade). Rotating `SECRET_KEY` alone does NOT sign anyone out (knox tokens don't depend on it), it only voids outstanding email codes.
- **Quebec assessment kept short** for a small free app; conclusion "adequate protection, proceed"; redo when providers, regions or data change.
- **Facts from Claude's knowledge, not looked up today:** commissioner form details, Quebec retention period, PIPEDA extension rule. Flagged in `internal/README.md` to verify when needed / at L8.

## 2026-11-28 — Quebec stays in (user)
- After discussing excluding Quebec: **kept in, as planned.** *Why:* Play can't block one province, a Terms line doesn't stop sign-ups, enforcing it would mean collecting everyone's province, and the Quebec work is already drafted. English-only app screens are probably fine when no French version exists (⚖️ lawyer). Don't market in Quebec; the lawyer can say at L8 whether the French documents can wait.

## 2026-11-28 — G26 built (option A, user's pick)
- **The server tells a deleted account's other devices "account_deleted"** via a note table (`DeletedAccountToken`: knox token_key + time, no personal info, not linked to a user, swept after 31 days because tokens die after 30 days unused anyway).
- **Subclass of knox's check** (`TokenAuthWithDeletedCheck`): the extra lookup only happens when knox already said no, so normal requests cost nothing extra.
- **App: one flag on the existing SessionExpired event** (`AccountWasDeleted`) instead of a second event: MainLayout already listens to it; one `if` decides "wipe first" vs "keep cache".
- **One shared wipe method** (`WipeDeletedAccountFromDeviceAsync`) for "deleted here" and "deleted elsewhere", so they can never drift apart.
- **A3c is unchanged** for expiry / sign-out-elsewhere / password reset (cache kept).
- Migration 0031 was applied to the dev DB by Claude *before* the settings switch, so failed logins couldn't hit a missing table while the user was testing.

## 2026-11-28 — K1 built (private files)
- **Addresses end in the real extension, fingerprint in the path** (`/api/files/product-image/12/3f9a1c2b7d4e.png`), not `?v=` as the A10k plan said. *Why:* the app's photo cache takes the image type from the address's extension; this way the app needed no change. The fingerprint (12 hex of sha256 of the stored name) changes with every new photo, so the cache refreshes.
- **File type decided by the content** (Pillow for images, `%PDF` for PDFs), and the stored name's extension comes from that, never from the phone's file name. Names are `uuid4` (unguessable). Old files keep their old names (private now anyway).
- **Unknown stored types are sent as a plain download** (`application/octet-stream`, attachment), so an old odd file can never be shown as a web page.
- **Downloads get their own rate limit (5000/hour per user)** so a first load of hundreds of photos doesn't eat the normal 1000/hour.
- **Found + fixed:** `delete_product` deleted the row but left the photo and pattern files in storage forever (contradicting the Privacy Policy). Shared helper `delete_product_files` now runs first (account delete uses it too).
- **Multi-file pattern upload checks every file first**, so one bad file saves nothing.
- `add_pattern` reply now uses the serializer's shape (`file` = address, `url` = links only); the app reads `File ?? Url`, so no change needed.
- Thumbnail view moved to K2 (thumbnails don't exist yet). Old web pages still use `/media/` on the dev PC; production doesn't serve `/media/` at all (DEBUG off).

## 2026-11-28 — K2 built (compression, thumbnails, quota)
- **Compression always on the server** (`media_processing.py`), with the agreed numbers: photo 1600 px WebP q80 + 400 px thumbnail q75; pattern image 2400 px WebP q85; PDFs lossless pikepdf tidy, kept only if smaller, original kept on any error. Images saved without EXIF → **GPS and camera data removed**; turned upright first.
- **Transparency kept** (RGBA) for PNG charts; everything else → RGB.
- **60-megapixel cap** checked from the image header before decoding, so a tiny file claiming huge dimensions can't exhaust server memory (Render has little RAM).
- **Quota = sum of sizes stored on the rows** (image_bytes, thumbnail_bytes, file_bytes); replacing a photo counts the freed space; multi-upload must fit as a whole. Message shows MB used.
- **Thumbnail** is its own field + private view (`/api/files/product-thumb/...`); JSON `thumbnail` is null for old photos until processed (app falls back to `image` in K3).
- **New package pikepdf** (+ lxml). Imported inside `tidy_pdf` so uploads still work if it's ever missing on a server.
- **`process_existing_media` command** for files from before K2 (skips what's done, `--dry-run`). Not run on the user's real files by Claude: replacing originals is the user's call (back up `media/` first if wanted).
- Account page shows "X of 1 GB used" with a bar (from `/me/`).

## 2026-11-28 — K3 built (app side of files)
- **Device shrink uses each platform's own photo decoder, not MAUI Graphics** (which the plan named). *Why:* re-saving a photo drops its EXIF "rotate me" note; MAUI Graphics ignores that note, so photos taken in portrait would reach the server sideways and stay that way (the server's exif_transpose has nothing left to read). Windows `BitmapDecoder` (RespectExifOrientation) and Android `ImageDecoder` (API 28+) apply it while decoding. More code than planned, but there was no simple correct way.
- **Only when worth it:** photos ≤ 500 KB are uploaded as they are; the shrunk version is used only if it's smaller; any failure → original. The server always does the real work (K2), so this is purely a data saving.
- **Android 7–8 and iOS:** no device shrink (original uploaded, server shrinks).
- **Limits match the server:** photo 15 MB (was 5), pattern 25 MB (was 10).
- **Pattern files open via "download with token → default app"**, cached in the same per-user folder as photos, so sign-out/delete clears them and they open offline after the first time.
- **Thumbnails: nothing changed in the app.** No list shows product photos today; adding them would be a design change (working rules §6). The server's `thumbnail` field is ready.
- **Found by compiling the Android code alone:** `ImageDecoder.AllocatorSoftware` is obsolete-as-error → `ImageDecoderAllocator.Software`. The full Android app build fails on this PC at aapt2 on a MAUI-generated `obj` file (environment, not code): user builds Android in VS.

## 2026-11-28 — K3b: more pattern types, and the app checks files before queueing (user)
- **User's rule: never show Sync Issues for things the app could have caught** (only for real conflicts, e.g. editing the same thing on phone and desktop at once). So **every upload rule the server has is also checked in the app before the file is queued** (`Services/Products/UploadRules.cs`), with the same messages. A refused file is refused on the spot.
- **Pattern types widened (user: "anything text is stored in, no zips"):** PDF, JPEG/PNG/WebP, .docx/.xlsx/.pptx, .odt/.ods/.odp, .rtf, .txt/.md/.csv. Claude's calls: **no** old .doc/.xls/.ppt or .docm/.xlsm/.pptm (can hide macros; old binary formats can't be checked for them simply), **no** HTML/SVG (scripts), **no** archives. Office/OpenDocument files are zips inside, so the check reads the list of names (not the contents: no zip bomb) and requires the real main part, refusing renamed zips and macro parts.
- **Documents are stored exactly as uploaded** (re-saving could change how they look); only PDFs are tidied and images converted.
- **The two rule sets must stay identical**: proven with 26 sample files (same verdict + message on all 26). Both files say "change both together".
- **App storage check uses the Account page numbers** (stricter than the server, since the server shrinks photos), so it can't let through something the server would refuse for space, except if the account fills up from another device in between.
- `PhotoShrinker` converts small HEIC/GIF/BMP photos to JPEG too (previously only big photos were touched), so those don't get refused.
- `process_existing_media`: old pattern images named `.jpeg` now get their real type's extension (would otherwise have been stored unprocessed after this change).
- Terms + Privacy Policy drafts (EN/FR) list the new types.

## 2026-11-28 — Legal pages visible, Terms check by default, "What's changed" (user: "build all three")
- **The server holds the documents** (`Inventory_management_django_backend/legal_documents/`, moved from `claude-notes/legal/drafts/`) and serves them as public pages. *Why:* text and `TERMS_VERSION` live in one place, so the version people read always matches the one they accept; a copy inside the app could lag after a policy change. The same pages become the public website at L1 (only the domain changes).
- **Rendered from Markdown** (`markdown` package, tables extension). `{EFFECTIVE_DATE}` = `TERMS_VERSION`; other placeholders shown highlighted; "Draft" banner until `LEGAL_DOCUMENTS_FINAL = True` (after the lawyer). No cookies/scripts/outside fonts.
- **App opens them in the system browser sheet** (`Browser.OpenAsync SystemPreferred`), French pages on French devices. Links inside the checkbox labels use `preventDefault` so opening a document doesn't tick the box.
- **HasAcceptedTerms is now the default permission for every API view**; account views keep explicit exemptions. **Safety net `inventory.W001`** (Django system check) names any API view that skips the Terms and isn't on the written exempt list (23 sign-in/account views). Runs on every runserver/check.
- **"What's changed"**: `TERMS_CHANGES` next to `TERMS_VERSION`, shown only on re-accept (not first-time accept).
- **Publishing a change** = edit both languages → new `TERMS_VERSION` date → `TERMS_CHANGES` sentence. Typos/contact changes: just edit.
- Home page (`/`) not served yet: `/` is still the old web app on the dev PC; comes at L1.

## 2026-11-28 — Old web app is off-limits; first real Terms version published (user)
- **Never change, plan, test or reason around the old Django web app** (HTML pages). Only the MAUI app + API. Written in CLAUDE.md (rule 5), working-rules §6b and Claude's memory. The legal pages / activation / Google sign-in pages belong to the app's backend, not the old web app.
- **`TERMS_VERSION` "2026-12-01" → "2026-11-28"** with a `TERMS_CHANGES` sentence. *Why:* the full draft documents were published without a version change, so nobody (the user included) was asked to accept them. The check is an equality test, so the date going "backwards" doesn't matter; "2026-11-28" is the day the full text went up. Every account must now accept once.

## 2026-11-28 — Legal documents shown inside the app (user)
- **The app shows the documents itself** (full-screen panel, `LegalDocumentPanel`) instead of opening a browser. Text from `GET /api/legal/<page>/?lang=`, built by the same function as the public web pages, so there's still one copy of the text and it always matches `TERMS_VERSION`.
- **A panel over the current page, not a separate page**: tapping "Terms" mid-sign-up must not lose what was typed.
- **Offline copy** saved per document + language in the app data folder; not personal, so it survives sign-out (needed on the sign-up screen).
- **Public web pages stay** only because Google sign-in verification and Google Play require a public policy URL on the app's domain. Normal practice: apps show the policy in-app in some form AND host it publicly.
- Links between documents become bold text in the app version (they'd point at web addresses).

## 2026-11-28 — Android build fixed: path too long for aapt2
- **Symptom:** `xml_microsoft_maui_essentials_fileprovider_file_paths.xml.flat: error: failed to open file` (APT2098/APT2261). Deleting obj/bin didn't help.
- **Root cause (reproduced by hand):** aapt2.exe doesn't support long Windows paths (ignores LongPathsEnabled). The build calls it with `-o ...\obj\Debug\net10.0-android\lp\167\jl\res\..\flat\`; for MAUI's longest-named resource the output path was **252 characters → fails**; the same command with a 245-character path → works. The project folder alone is 132 characters deep, so only the longest file name tipped it over. Not related to our code.
- **Fix:** in the `.csproj`, Android only: `IntermediateOutputPath = $(LocalAppData)\bmi\obj\$(Configuration)\` (the build appends `net10.0-android\` itself). That file's path is now 136 characters. Android build: 0 errors; Windows build: unchanged, 0 errors.
- **Side notes:** Android's temporary build files now live in `%LocalAppData%\bmi\obj\` (safe to delete any time, like obj\). If the repo ever moves to a much shorter folder (e.g. the new 2.0 repo at `C:\src\...`), this setting can stay or go.
- Lesson: don't build from the command line into the project while Visual Studio is open and reloading it (one test run collided with VS's own background build: "file being used by another process").

## 2026-11-30 — Security & architecture audit (Phases 1–3) (user + Claude)
- **Audit is testing + planning only: no code changes, no unit tests yet, git/repo hygiene later** (user). Test scripts and a
  throwaway database (`inventory_audit`, fake users) live outside the repo; the dev database was only read (counts).
- **Q10 changed by the user: NO absolute session limit.** Knox's 30-day sliding expiry stays. *Why:* forced re-sign-in is a real
  hassle; the risk it covers (a stolen token used forever) is already limited by server-side revocation, the device list,
  logout-all, password change signing out other devices, and password re-checks on every sensitive action. Claude agreed.
- **All other audit questions use Claude's defaults** (`audit/02-audit-plan.md` §7): email codes stay the only 2FA; fix signup
  email enumeration; accept email at sign-in; keep current password rules (no breach check); admin not exposed in production +
  separate staff account; Terms acceptance history table; email verification by code instead of link; local cache stays
  unencrypted (documented); "last write wins" across devices but stock must be atomic; forced-update/request ids/crash reporting
  are deploy-time recommendations; release-build tests at deploy time.
- **Old web app**: still not reviewed or changed; one deploy gate item added: its URLs must not be mounted in production
  (a password alone opens an account there, bypassing the email code).
- Results: `audit/03-findings-log.md`. Change plan (no code): `audit/04-change-plan.md`. Test ideas: `audit/05-suggested-tests.md`.

## 2026-11-30 — Fix plan approved (user)
- `audit/06-fix-plan.md` approved with every default (D1–D12) **except D9: CSV is skipped entirely.** The user will completely rework
  CSV import + export as its own feature; B-7 (slow export) and B-11 (fragile import) move into that future plan. The endpoints stay
  live and untouched until then.
- Token saving: the plan now has a model/effort per task and "start a new chat at every stage boundary" (whole F6 in one chat).

## 2026-11-30 — Audit fix F1: dev exposure closed (user + Claude)
- **Error-page filter always on** (user chose it). Django's `@sensitive_variables` only hides values when `DEBUG` is off (`is_active()`
  returns `settings.DEBUG is False`), so the plan's Step 2 test still showed the signup password 4 times with DEBUG on. New
  `inventory/error_page_filter.py` (Django's filter, `is_active` always `True`) + `DEFAULT_EXCEPTION_REPORTER_FILTER`. *Why:* the dev
  server is reachable through the ngrok tunnel, so "DEBUG on = only you see it" isn't true here. The rest of the debug page still shows.
- **Markers go on helpers too**, not just views, and also cover locals the plan didn't list by name but that hold the same secret:
  `challenge` (the raw challenge returned to the app), `raw_secret` / `secret` / `link` / email bodies (activation link), `subject`
  (sign-in code in the email subject), `state` / `nonce` / `google_verifier` / `raw_link_ticket` (Google). *Why:* a hidden `code` is no use if
  `subject` next to it shows the same code. Calls into Django (e.g. `create_user(password=...)`) are covered automatically: the filter
  looks up the caller chain for a marked function.
- **`/media/` off by default** (`SERVE_MEDIA_LOCALLY`). The app uses `/api/files/...` since K1.
- **Old DRF token app removed**: `migrate authtoken zero` on audit DB → devcopy → dev, then removed from `INSTALLED_APPS`.
  Retest T-TOK-7 now checks "app not installed + old-shaped token refused" instead of creating an old token.
- **F0 leftovers**: `inventory_devcopy` made during F1; the full `t_api.py` baseline is still not run (F3a will need it).

## 2026-11-30 — Audit fix F2 (Steps 1–3): codes are claimed by the database before they're compared
- New `inventory/one_time.py`: `use_attempt` (one conditional UPDATE `attempts + 1` where tries left + unused + not expired) and
  `use_once` (one conditional UPDATE `used_at = now` where still empty). *Why:* read → decide in Python → `save()` let parallel
  requests all read the same old row (T-2FA-6b: 11 guesses checked, 5 saved). Also, `row.save()` writes EVERY column, so a late save
  could overwrite another request's count.
- The 4 code views (`login_verify`, `password_set`, `password_reset`, `account_delete` code path) now: find row → `use_attempt` →
  compare → wrong: `refresh_from_db(fields=["attempts"])` for `attempts_left` → right: `use_once`. Messages/statuses unchanged.
- **The right code also uses a try now** (it's claimed before it's compared). Effect: the right code as a 6th parallel request is
  refused (the spec's intended edge case). A single user never notices: the row is used up anyway.
- **A lost claim replies with the view's "This code has expired…" start_again message** (same as an unknown/dead challenge), since
  between the lookup and the claim the code was used up or ran out of tries.
- **`password_set` / `password_reset` still check the new password BEFORE claiming a try**, so a password typo costs no try (tested).
- **Under load a wrong guess can answer "Too many wrong codes"** even when it wasn't itself the 5th, because it reads the count back
  after other requests added theirs. True at that moment; the app treats both as start_again/error already.
- Retest `t_race_strong.py` changed to count every reply that really compared a code ("isn't right" + "Too many wrong codes" + 200),
  not just "isn't right" (that undercounted after F2: one round showed 0 while the DB said 5). Stricter, not looser.
- **(Steps 4–5)** Also `google_start`'s "connect" ticket uses `use_once`. The plan's list didn't name it, but it's the same
  read-then-save pattern, and the task is "every one-time secret". F6c will probably rework this path anyway.
- `google_link_confirm`: the ticket try is claimed BEFORE `check_password`. So a request refused by the axes lockout still uses one
  of the ticket's 5 tries. That's stricter, never looser. The final `use_once` sits inside the existing `transaction.atomic()`, before
  the Google link is created: if creating the link fails, the claim is undone too.
- `activate_account`: a lost claim (same link opened twice at once) shows the existing "Already used" page.
- Retest `t_google.py`: new T-GOOG-6c / 6d (parallel confirm). T-GOOG-6 / 6c / 6d now use a new Google id each run: T-GOOG-6 failed
  on the non-rebuilt audit DB because its fixed id was already linked by the audit's own run.

## 2026-11-30 — Audit fix F3a: stock changes done by the database
- New `inventory/stock.py`: `remove_stock(product_id, quantity) -> (new_stock, was_clamped)`, `add_stock(product_id, quantity) -> new_stock`,
  `add_to_snapshot(market_id, product, quantity)`. *Why:* read stock → change in Python → `product.save()` lost updates with parallel
  sales/taps (T-RACE-5: 20 → 13 instead of 10; T-RACE-9: 10 instead of 20), and `save()` writes every column, so a sale undid a
  name/price edit made at the same moment (T-RACE-5b: 3 of 8).
- `remove_stock` locks the one product row (`select_for_update`) only to know "was the stock lower than the quantity" for the
  clamp notice; the change itself is the database's `greatest(stock − q, 0)`. `add_stock` needs no lock (adding can't clamp).
- **Every stock loop runs in product-id order** (not in the plan): with row locks, two sales touching products A and B in opposite
  orders could wait for each other (Postgres would then kill one with a 500). Tested: 10 parallel A+B / B+A sales → all 201.
- `change_stock` "minus" reuses `remove_stock(…, 1)`: clamped means the stock was already 0, nothing changed → the same
  400 "Cannot go below 0" as before. Unknown actions still change nothing and reply 200 (F5b makes them 400).
- `sale_update` now loads the sale's lines in product-id order (the reply still lists them by id, it reads them again).
- `sale_create` / `sale_update` replies gain `stock_clamped_product_ids` (empty list normally). The app ignores unknown keys
  until F3b reads it.
- Noticed, not changed (pre-existing): an idempotent replay returns `created_at` with 3 decimals instead of 6 (JSON column vs
  DRF renderer). Same moment, the app doesn't compare those strings. Could go into F10a if the user wants.
- **Open question for the user:** the app's product edit always sends `stock_quantity` (the whole form). An edit queued on phone A
  therefore *sets* stock to what A last saw, wiping a sale from phone B in between. Not a server race (the edit asks for that number),
  and not in the plan. Options: (a) leave it (one person, one phone at a time is the normal case); (b) the app only sends
  `stock_quantity` when the user actually changed the stock field; (c) the edit sends the stock it started from and the server
  applies the difference. Claude's pick: (b), small and in the app only.

## 2026-11-30 — F3a-2: product edits only send the stock when it was changed (user picked option b)
- `CreateProductRequest.StockQuantity` → `int?` with `[JsonIgnore(Condition = WhenWritingNull)]`: "not changed" leaves the key out.
  *Why left out and not null:* `update_product` answers 400 to `"stock_quantity": null`, and already skips stock when the key is missing.
- `EditProduct.razor`: `_stockWhenLoaded`; save sends `_stock` only if it differs. `ProductService.UpdateProductAsync`: no number →
  keep the cached row's stock (read at save time, so a sale made on this phone while the page was open is kept too).
- Edits queued by the old app version still carry a number and still set it (tested: the old payload reads back with 5).
- If the user DOES type a stock number, it still *sets* the stock (they counted). That's intended.
- Left as is: the server's `update_product` still saves the whole row, so an edit and a sale landing in the same few milliseconds
  could still lose the sale's stock change. Much smaller than before (the stale number used to come from the phone, minutes or hours
  old). Fix if wanted: `save(update_fields=[...])` without `stock_quantity` when it wasn't sent. Not done: outside what was agreed.

## 2026-11-30 — F3b needs a new design (waiting on the user)
- The plan's F3b (read `stock_clamped_product_ids` and show it on SaleNew / SaleEdit) was written as if the page waits for the
  server. Since M9 a sale is saved on the phone + queued; the server reply is read later by `MarketSyncSteps` in the background,
  when the page has already moved on (and maybe hours later, offline).
- The phone already stops its own cached stock at 0 (`AdjustCachedStockAsync`), so it knows at once if its stock was too low.
- **Decided (user, same day): "phone check + log".** The phone checks its own cached stock when the sale is saved; the server's
  list is only logged when the sale syncs. Not chosen: an app-wide banner for the server's list (catches the two-device case, but
  needs a new event + banner for a rare case).

## 2026-11-30 — Audit fix F3b: "stock was lower than the amount sold" notice (phone check)
- `SaleService.BuildStockNoticeAsync(stockChanges)`: for each product whose stock goes DOWN, cached stock < amount taken off →
  name goes into the sentence. Called before `AdjustCachedStockAsync` (which would already have stopped the stock at 0).
- `CreateSaleAsync` / `UpdateSaleAsync` return `(Success, Sale, Error, StockNotice)`: a 4th value instead of a new class. It's the
  smallest change to the existing tuple shape, and only the two sale pages call these.
- **Wording changed from the plan's "was already 0"** to "Stock for X was lower than the amount sold — check your count." *Why:*
  stock 1 and 3 sold also triggers it, and then the stock wasn't 0 before the sale. The sentence has to be true in both cases.
- Only sales that take stock off are checked. Delete sale / remove line put stock back and can't run short.
- `MarketSyncSteps.LogStockClamped`: the server's `stock_clamped_product_ids` → one Info log line (CreateSale + UpdateSale replies).
  If the phone and the server disagree (another device sold the item), the log is where to look.

## 2026-11-30 — Audit fix F3c: database rules for markets, money and quantities
- `models.py`: `Market` partial unique `one_running_market_per_user` (user unique among `is_active=True` rows); `Sale` 4 CHECKs
  (subtotal, discount, tip, total ≥ 0); `SaleItem` quantity ≥ 1, unit price + line total ≥ 0; `MarketExpense` amount ≥ 0.
  *Why:* the views check all of this already, but only the database can stop two parallel requests (one running market), and the
  CHECKs are a safety net if a view ever forgets (the old web app did: see Sale 20).
- Migration `0033_market_and_money_rules`: first operation `check_existing_rows` (RunPython, backwards = noop) lists every breaking
  row with ids and values and raises. Postgres runs a migration in one transaction, so a stop leaves nothing half-applied (Review Focus 2).
- `market_create`: `try` around the whole `transaction.atomic()` (so the refused save is rolled back first); only an IntegrityError
  that names `one_running_market_per_user` becomes the existing 400 text, anything else is re-raised (a real bug must not be hidden).
  Works inside `@idempotent`'s own transaction: the inner atomic block is a savepoint.
- **Found on the dev data copy: Sale 20** (2026-06-06, $6 subtotal, $34 discount, total −$26), made before the API checked discounts.
  Not fixed by Claude: it's the user's real sales history and the right value is the user's call. Dev DB stays on 0032 until then.
- No app change: if the server refuses an offline "start market", the outbox handles the 400 like before (Sync Issue).
- **Later same day (user): "all data in the db is just test data, idc about any of it"** → Claude fixed Sale 20 itself: discount
  34.00 → 0.00, total → 8.00 (subtotal 6.00 + tip 2.00), one conditional UPDATE on devcopy and on dev. Then 0033 applied
  devcopy → dev (OK, rules confirmed in `pg_constraint` / `pg_indexes`). *Standing permission:* dev DB rows are test data; Claude may
  fix them when a migration's pre-check needs it (still: report what was changed).

## 2026-11-30 — Audit fix F3d: sale time (and market start) from the phone
- **D2 changed with the user (picked "market sends its start too"):** the plan's "≥ market start − 5 min" would have clamped every
  sale of an offline-started market to the sync time (the server stamped `started_at` at sync). So `markets/create/` takes the
  phone's `started_at` too. `Market.started_at` went from `auto_now_add=True` (always "now", ignores a given value) to `default=timezone.now`.
- Market start window: now − 7 days … now + 5 min; outside → **server time** (not the nearest edge: a phone in 2019 shouldn't make a
  market "7 days old"). Sale window (D2): market start − 5 min … now + 5 min (… ended_at + 24 h if ended); outside → **nearest edge** + log.
  Missing / not a date / not text → now. Never an error reply. Every time is converted to UTC (a "+02:00" time came back with
  its offset otherwise; the app's cache assumes UTC).
- `Sale.sold_at` ends as `default=timezone.now` (required, but any code that makes a Sale without it still works). Two migrations
  (0034 add + fill, 0035 required) as planned. Postgres can refuse a column change in the same transaction that just updated its rows.
- App: `StartedAt` / `SoldAt` on the requests are `DateTime?` left out of the JSON when null, so starts/sales queued by the OLD app
  version send nothing → server time (Review Focus 1, tested with the app's own JSON). One `soldAt` value goes into the cache AND
  the outbox payload, so a retry sends the same time.
- `SaleModel.SaleTime => SoldAt ?? CreatedAt` with `[JsonIgnore]` (not sent, not part of the cache compare). Used in 8 places:
  `MarketStatsBuilder` (sale order, hourly), `DashboardStatsBuilder` (hourly), MarketDetail (time column, search, default sort),
  SaleEdit (header). Expenses keep `CreatedAt`.
- Not done (noted): a market ENDED offline still gets the sync time as `ended_at`. Same fix would apply if wanted.

## 2026-12-01 — F4 (sync engine resilience) + the giant-category incident
- **F4 plan revised before coding** (user approved): a row waiting after a server error now counts as "stuck" for the blocking rules,
  and an earlier waiting row about the same thing holds later rows back. Without this, rows overtake the waiting one: products sent
  with a phone-only category id, sales/expenses of an unsent market marked "gone" (Discard would delete the market), an old rename
  winning over a newer one.
- **3 different rows in a row with a 5xx = server down**: their errors are taken back (`UndoServerErrorAsync`, re-reads the row fresh
  so a user edit made meanwhile isn't overwritten) and the whole queue pauses (same waits). Known limit: with 1–2 rows queued an outage
  can't be told from a bad change, so those still turn Failed after 5 (user taps Retry).
- How DrainAsync learns what happened without changing every `return true/false`: compare `AttemptCount` (sent?) and
  `ServerErrorCount` (5xx?) before/after `SendEntryAsync`. A row that stopped the round (mostly "unreachable") doesn't reset the run.
- **Incident (user's own extra test):** a category name of 6.7 million characters (plus 2 more huge ones) was accepted by the form,
  saved in the cache + outbox + product 1320's categories → 42 MB database, app hung at ~4 GB. Two were 500 (Failed after 5 = F4
  worked), one got 400 (body too big). Claude cleaned the cache like a Discard would (backup in the scratchpad first; server checked:
  product 1320 has no categories there, so the 3 unblocked edits change nothing but the pattern notes).
- **F5e expanded (user asked):** full form validation on every field of every form, three layers (box `maxlength`/`min`/`max`, Save
  check, service check before the cache/outbox). New limits: search ≤ 100, username ≤ 30, email ≤ 254, password ≤ 128 (server gets
  the same cap in F5a), codes 6 digits.

## 2026-12-01 — F5e Step 1: `FieldLimits.cs` + `audit/limits-table.md`
- One `const` per field + 4 checkers (`CheckText`, `CheckWholeNumber`, `CheckMoney`, `CheckWebLink`) + `IsWebLink`, each returning
  null or the sentence. `audit/limits-table.md` is the master copy of the numbers AND the sentences; F5a's readers copy both.
- `CheckText` trims first (the server trims), so an untrimmed value from a page can't pass the app and fail the server.
- Required one-character fields (market name, expense, pattern name) say "`X can't be empty.`" instead of "at least 1 characters".
- Numbers in sentences are written the same on every phone language (`1,000,000`, `9,999.99`): they must match the server's words.
- `CheckWebLink` treats an empty link as fine: whether a link is needed is the caller's choice (pattern link vs. file).
- `IsWebLink` is public so EditProduct can use the same test to decide whether a stored link is clickable (Step 3).
- `NameRules.MinLength` removed (nothing else used it); `Validate` now uses `CheckText` with 3–100, so the too-short sentence is the
  same as before and the new too-long one is "`Category name must be 100 characters or fewer.`"
- Not in the app: the category id list (≤ 100) and the `change-stock` action are server-only. Control characters: left for F5a
  (noted in the limits table, line breaks must stay allowed in notes).

## 2026-12-01 — F5e Step 2: services check sizes before the cache / outbox
- Checks go at the very top of each write method, before any cache read, so a refused value never touches the database.
- `CheckText` now counts the **maximum on the raw text** (spaces included). Why: `ProductService` saves the name as typed, so
  "abc" + a million spaces would have passed a trimmed check and still gone into the cache. Matches the box's `maxlength`.
  The minimum still uses the trimmed text (the server trims).
- **New: `ProductCategoriesMax = 100` is checked in the app too** (Step 1 had it as server-only). A user with 101+ categories could
  tick them all; without the check that edit would bounce later as a Sync Issue.
- **New: `FieldLimits.ShortForLog`.** The first log line of each write method printed the typed text before any check, so the
  6.7-million-character name also went into the log file. Now: first 50 characters + "(N characters)". Applied in Product, Market,
  Category and SubCategory services.
- Patterns: `AddPatternFilesAsync` checks every pattern first, then queues, so one bad pattern can't leave half of them queued.
  A link pattern with no link says "Link can't be empty." (server today: "URL is required").
- Sales: discount/tip ranges moved after the subtotal loop into `CheckSaleMoney` (discount, tip, subtotal, total each fit 999,999.99,
  since subtotal and total are separate columns). The old "Discount and tip must be 0 or more." is replaced by the `FieldLimits`
  sentences. SaleEdit can't add lines, so the 200-line check is only in `CreateSaleAsync`. The kept "Each quantity must be 1 or
  more. To remove a line, delete the item." stays (more helpful than the generic sentence), the 10,000 check comes after it.
- Text sentences print the max without a comma ("5000 characters"), money/whole numbers with commas. Kept as the table says.
- Seen but not touched (Step 3): the product price box may allow 3 decimals; the server's serializer refuses > 2 decimals.

## 2026-12-01 — F5e Step 3: product pages + "never save spaces before/after" (user)
- **User rule: only spaces in the middle of a text are ever saved, never before or after.** Done in the services (so every page is
  covered): categories, subcategories, market name/notes and expenses already trimmed; `ProductService` didn't → new
  `CleanProductRequest` (name, description, pattern notes) + `AddPatternAsync` trims pattern name and link. Passwords are never trimmed.
- Because every service now trims before saving, `CheckText` counts the **maximum on the trimmed text** again (undoes the Step 2
  "count the spaces" change: the case it guarded, an untrimmed value being saved, can't happen any more). Same as the server.
- Price rounded to cents in `CleanProductRequest` (`Math.Round` = round-half-to-even, same as Django's save). The server never
  refused 3 decimals, it rounded silently, so the phone's cache showed 1.234 until the next refresh.
- Number boxes get `min` / `max` (only affects the arrows + the browser's own hint, typing isn't blocked), so the Save check is what
  enforces them. AddProduct's SKU box is `type="text"` (kept, no spinner): `inputmode="numeric" maxlength="10"`.
- Save messages now use the `FieldLimits` sentences ("Price must be from 0.00 to 9,999.99." instead of "Price cannot exceed
  $9,999.99."); "required" cases kept short ("SKU is required."). Description / pattern notes problems go in the page's red message
  (those boxes have no error line; `maxlength` makes it a safety net only).
- Pattern add keeps the friendly "Please enter a file name / URL." for empty boxes, then the `FieldLimits` name + link checks.
- EditProduct: a stored link that isn't http(s) shows as plain text "(… is not a web link, so it can't be opened)".
- Categories ticked on a product (≤ 100): no page check, the service's message shows in the red message if it ever happens.

## 2026-12-01 — F5e Step 4: market pages + search boxes
- Money is typed into TEXT boxes (`inputmode="decimal"`), so they get `maxlength` = new `FieldLimits.MoneyTextMax = 12`
  ("$999,999.99" is 11). App-only, the server never sees typed text.
- SaleNew: **Add to cart** refuses a 201st different product and a 10,001st of one product, so the cart can't build a sale that
  `CreateSaleAsync` would refuse (the cart is phone-only, so no service check is needed there; Create still checks).
- Discount / tip ranges checked on the page; the subtotal / total fit (999,999.99) is left to `CheckSaleMoney` in the service (its
  message shows in the same red bar). SaleEdit checks every quantity on Save (the number box's `max` doesn't stop typing).
- SaleEdit's `SetQuantity` unchanged: a number too big to be an `int` still becomes 1 (old behaviour); between 10,001 and
  2,147,483,647 it's kept so Save can name the problem.
- MarketStart: notes problem shows in the message bar (the notes box has no error line). Old "Market name is required." → "Market
  name can't be empty." (FieldLimits wording).

## 2026-12-01 — F5e Step 5: sign-in pages
- Two new checkers: `CheckPasswordLength` (counts the password exactly as typed: passwords are never trimmed) and `CheckCode`
  (exactly 6 characters 0–9 after trimming; same sentence as before, "The code is 6 digits."; refuses non-Latin digits).
- Username / email on Login, Signup, ForgotPassword: only the MAXIMUM is added (min 0); being empty is still handled as before
  (the server's own message), so no sign-in message changes for normal input.
- Login check runs before `_busy = true` (otherwise a refused value would leave the button disabled).
- AccountSettings delete / set-password: the password check OR the code check, whichever the account uses (`AppState.HasPassword`).
- Risk noted: an existing password longer than 128 characters could no longer be typed in the app. Dev DB is test data; F5a adds the
  same cap on the server. **F8c to-do:** the Login box is capped at 30; raise it to `EmailMax` when sign-in by email arrives.

## 2026-12-01 — F5a: the server's readers + limits (plan: `audit/06-fix-plan.md` "F5a REVISED", approved with all defaults)
- **F5a only writes the tools.** New `inventory/limits.py` (one constant per server-checked row of `audit/limits-table.md`, same
  names as `FieldLimits.cs`; money as `Decimal`; + server-only `ID_MIN` / `ID_MAX`, because ids are BigAutoField) and
  `inventory/readers.py`. No view reads its body through them yet: products switch in F5b, markets in F5c.
- **R1:** a value of the wrong kind gets the same sentence as "out of range" for money / whole numbers (`"price": "free"` → "Price
  must be from 0.00 to 9,999.99."); text that isn't text → "{Label} must be text." One sentence per field; only someone going
  around the app can send the wrong kind.
- **R2:** only the NUL character is refused in text (Postgres can't store it: it was a 500). Server `read_text` AND app
  `FieldLimits.CheckText`, same sentence, same place (after trimming, before the lengths). Tabs and line breaks stay allowed.
- **R3:** password cap = Django validator `PasswordMaxLength`, FIRST in `AUTH_PASSWORD_VALIDATORS` (its sentence leads when several
  rules fail). New passwords only; sign-in unchanged (a long password there is just a wrong password).
- **R4:** views call `readers.read_xxx(...)` (`from . import readers`), because `api_views.py` still has the old `read_money(value)`
  / `read_whole_number(value)` with the same names until F5c deletes them.
- The 3 F3d time readers moved unchanged to the bottom of `readers.py` (log name now `inventory.readers`).
- Readers match the app on purpose: trim before counting, money rounded to cents half-to-even (`Math.Round`) and THEN checked,
  numbers in sentences written `1,000,000` / `9,999.99`. Python counts an emoji as 1 character, C# as 2, so the app is slightly
  stricter, never looser: nothing the app accepts can bounce off the server.
- Noticed, left alone: `"-0.001"` as money rounds to `-0.00`, which isn't below 0, so it's accepted (Postgres stores it as 0.00).
  Harmless; the app can't send it.

## 2026-12-01 — F5b P1: no title-casing of category / subcategory names (user's decision)
- The user doesn't want names changed: someone may want `iPhone cases` or a lowercase acronym. Names are now stored **exactly as typed
  (trimmed only)**. Server: the 4 `.title()` calls in `create_category`, `edit_category`, `create_subcategory`, `edit_subcategory` are
  gone. App: `NameRules.ToServerTitleCase` deleted (it only existed to show the name the server would save), `CategoryService` and
  `SubCategoryService` use the trimmed name. Both sides changed together, otherwise the phone and the server would show different
  capitals after a sync.
- Names saved before this keep the capitals they have. The duplicate check is still case-insensitive (`iexact` / `OrdinalIgnoreCase`).
- Side effect: `.title()` could make a name longer (`"ß"` → `"Ss"`, 100 × ß = 101 characters → 500). That bug is gone with it.
- Left alone on purpose: the CSV import's `.title()` calls (D9: CSV gets its own rework) and the market stats' colour names.
- Same step: `change_stock` now answers 400 for an unknown action (audit B-8); new sentence in `limits-table.md`.

## 2026-12-01 — F5b Step 2: `create_product` through the readers
- All fields are read and checked BEFORE `Product.objects.create`, so a refused request saves nothing (tested: product count unchanged).
- The first problem wins, in this order: name, sku (+ taken), price, stock, description, pattern notes, discontinued, categories,
  sub_category. The sentences are the app's (`limits-table.md`).
- Same tolerance as before: a field left out or `null` for `categories` / `sub_category` / `description` / `patternDescription` is
  fine (empty / none); `discontinued` left out = false. New: `discontinued: null` or `1` or `"banana"` is a 400 (it used to crash with
  a 500 when null, because the column can't be empty).
- P3 in practice: `sub_category: 0` is now refused (it used to mean "none"); `null` / left out is "none". An id that doesn't exist, or
  belongs to someone else, still gives a product with no subcategory (unchanged).
- Money arrives as `Decimal` now (rounded to cents like the app). Numbers sent as text (`"12.5"`, `"7"`) still work.

## 2026-12-01 — F5b Step 3: `update_product` through the readers
- Two-phase: every sent field is read first (values only put on the product in memory), `product.save()` comes after. A refused
  request therefore changes nothing (tested: good name + price + description together with a bad `categories` → nothing changed).
  Before, the product was saved and THEN `categories` could crash with a 500, leaving a half-applied edit.
- P2 in practice: `{"name": ""}` and `{"name": null}` are now 400 (they used to be silently ignored). A body without `name` is fine.
- `categories: null` is refused (a deliberate difference from `create_product`, where null has always meant "none"): in an UPDATE
  it would wipe the product's categories, and before this step it crashed with a 500 anyway, so no old behaviour is lost.
- `sub_category`: null still takes the subcategory off; `0` is refused (P3); an id that isn't the user's still gives "none".
- Noticed, NOT changed (outside F5b): `update_product` still ends in `product.save()`, which writes every column, including
  `stock_quantity` as loaded at the start of the request. A sale that lands between the load and the save could be overwritten for
  that one product. The window is milliseconds and F3a-2 means the app rarely sends the stock, but a fix (`save(update_fields=...)`
  or re-reading the stock) would belong with the F3a stock work. Not tested. Raise it if you want it handled.

## 2026-12-01 — F5b Step 4: pattern views through the readers
- `add_pattern`: check order = body object, name, type, then link (or the file checks that were already there). A link is now
  `http://` / `https://` only and at most 500 characters (the model's `URLField` column size): the T-IN-6 hole (`javascript:` links
  saved and shown as clickable) is closed on the server as well as in the app (F5e).
- P5: `type` must be exactly `"link"` or `"file"` (left out = `"file"`). Capitals (`"LINK"`) are refused, since the app only sends
  the two lowercase words.
- Old sentences replaced: `Name is required` → `Pattern name can't be empty.`, `URL is required` → `Link can't be empty.`. `File is
  required` is unchanged (not a field limit).
- P4 (batch `patterns/`): rows are checked in the same order `create_pattern_files` walks them. A row the service would skip (empty
  name; a link row with an empty link) is NOT checked and stays skipped, so an old form that sends empty rows still works. A bad
  name or link on any real row = 400 and nothing is saved, files included (the check runs before the K1 / K2 file handling).
- The link saved is the trimmed text with its capitals unchanged (`HTTPS://Example.com/Pattern` stays as typed).
- Not changed: the number of rows in one batch (no limit; files are bounded by K1 per-file limits and the 1 GB quota, links are tiny).

## 2026-12-01 — F5b Step 5: whole-suite run + a flaky idempotency race found (not caused by F5b)
- `t_api.py` after F5b: T-IN-1 now fails only on the 4 market rows (F5c's job), T-IN-6 (`javascript:` pattern link) is PASS.
- **T-RACE-6 failed once.** It passed in the earlier runs, and `create_category` was one of the views I had just changed, so I
  measured instead of assuming: the same probe (6 parallel `categories/create/` with ONE Idempotency-Key, 100 rounds) on the
  pre-F5b `api_views.py` gave **17 non-2xx rounds**, on the F5b file **12**. Same race, so the readers didn't cause it. (My first
  small sample, 0 of 16 on the old code, was luck: about a 6 % chance at this rate. It is worth saying that I nearly drew the
  wrong conclusion from it.)
- What happens: in `idempotency.py` a request first looks for the key, then does the work, and only stores the key at the end. A
  request that looked just BEFORE the winner committed runs its duplicate check just AFTER, answers 400 "already exists" (a 400 is
  never stored), and never reaches the replay branch. The category is still made once. Real-world effect: only truly parallel
  same-key retries; the app's sync engine sends one change at a time. It belongs to F10a, where the fix (claim the key first) is
  now written into the task.
- To compare old and new code I swapped the pre-F5b file in twice and restored the current one, checking each time with `cmp`.
  The dev server on port 8000 reloaded itself during those swaps and is on the current code again.

## 2026-12-01 — F5c (user approved all defaults S1–S5) + Step 1: market create / update / expense through the readers
- S1: a sale holds at most 200 entries. S2: a `market_id` / `product_id` that isn't an id is a 400; a real-looking id that isn't the
  user's keeps its old answer (404 for a market, `Product N doesn't exist.` for a product), because to the app a 404 means "gone on
  the server" and must not be used for a malformed value. S3: sentences = the app's words (list in the plan). S4: "Discount can't be
  more than the subtotal." is checked before the total range. S5: item keys echoed back are cut at 30 characters.
- Step 1 in practice: `market_create` order = body, name, notes, "already running", `started_at` (never refused). Old sentences
  `Market name is required.` / `… must be under 255 characters.` / `Description is required.` /
  `Amount must be a number, 0 or more.` are replaced by the app's wording (`Market name can't be empty.`, `… 255 characters or
  fewer.`, `Description can't be empty.`, `Amount must be from 0.00 to 999,999.99.`).
- `market_update` and `market_expense_create` keep their old order of 404 before field checks (a stranger's market id never reveals
  which fields were wrong).
- An expense can still be added to an ENDED market (unchanged, tested).

## 2026-12-01 — F5c Step 2: `sale_create` through the readers (+ an open finding about `total_value`)
- Order: body, market (400 if not an id, 404 if not the user's, 400 if ended), payment, customer, discount, tip, items, products (exist,
  not discontinued, merged quantity ≤ 10,000), money (subtotal fits, discount ≤ subtotal, total fits), `sold_at`, then save. Nothing
  is created or changed before every check passed (tested: 0 new sales, stock unchanged after ~80 refused requests).
- A product sent twice is still merged; the SUM must stay ≤ 10,000, with the app's own sentence `Quantity of '<name>' must be a whole
  number from 1 to 10,000.`
- Discount and tip are 0 when LEFT OUT (as before); an explicit `null` is now refused (it was already refused, with another sentence).
- D1 (selling more than the stock is allowed, stock stops at 0, the product id is reported) and F3d (`sold_at` clamped, never refused)
  are unchanged and re-tested.
- **Open finding, not fixed:** `total_value` in the serializers holds at most 99,999,999.99, but the limits allow a product worth ~10
  billion (price 9,999.99 × stock 1,000,000). One such product makes `GET products/` answer 500 for that account, and the create
  itself saves and then crashes. Own account only, and possible before F5 (stock had no maximum). I worked around it in my test
  (expensive product with stock 10,000) and did NOT touch `serializers.py` without asking. Proposed: raise `max_digits` of both
  `total_value` fields to 20.
- A test-helper slip worth remembering: my first run showed 4 failures that came from `sale(items=None)` silently meaning "default
  items" in MY helper (so a "null items" case sent a valid sale). The server was right; the helper now uses a real sentinel.

## 2026-12-01 — `total_value` overflow: found in F5c Step 2, fixed (user: "use your proposed fix")
- Fix: `max_digits=20` on `ProductDetailSerializer.total_value` and `SubCategorySerializer.total_value` (`serializers.py`). It only
  changes what the field can show; nothing stored changes, no migration, no app change. `COERCE_DECIMAL_TO_STRING` is False, so
  values go out as JSON numbers, and the app reads `TotalValue` as a C# `decimal`.
- **A correction to what I first wrote:** I said a subcategory's total (a SUM) could also reach the limit and break a list. That was
  wrong for the API as it is: `GET subcategories/` lists only id + name, `change_stock` builds its subcategory total as a plain
  float, and `SubCategorySerializer` is only used by `create_subcategory` (always 0). Only the PRODUCT serializer ever crashed.
  The subcategory field was widened anyway, for consistency, and its comment says so.
- Why the limits table is unchanged: price 9,999.99 and stock 1,000,000 are now both safe to store AND to show. The alternative (cap
  price × stock) would have needed a new rule in the app and the server for a case nobody can reach by accident.
- Tests: `t_total_value_fix.py` 11/11 on the audit server; throwaway console with the app's real `ProductDetailResponse`: parses
  9,999,990,000 and a 19-digit decimal.

## 2026-12-01 — F5c Step 3: `sale_update` through the readers
- Same two-phase idea as `update_product`: every sent field is read and the money checked on the NEW subtotal first; the save block
  (stock changes, lines, totals) is untouched. Tested: a refused update next to good fields changes no sale, line or stock.
- Item keys must be whole numbers AND one of this sale's own lines: another sale's line id (even my own) gives `Item <id> isn't part
  of this sale.` (tested). The key is echoed back cut at 30 characters + `...` (a 1,000,000-character key gives a short reply).
- `Each quantity must be 1 or more. To remove a line, delete the item.` is gone: every bad quantity (0, negative, over 10,000, text,
  decimal, true) now gets `Quantity must be a whole number from 1 to 10,000.`, the app's own sentence.
- Noticed, NOT changed: `readers.read_whole_number` accepts text that Python's `int()` accepts, which includes `"1_0"` (underscores)
  and non-Latin digits (`"٣"`). So an id or number sent as `"1_0"` is read as 10. Harmless (still checked against the limits and
  the user's own rows) and the app never sends it, but it is looser than "digits only". A one-line regex in `readers.py` would
  close it; say if you want it (it would also have to match what the app's `int.TryParse` accepts).

## 2026-12-01 — F5c Step 4: old helpers deleted; whole suite; T-RACE-10 (a pre-existing 500) written up
- `read_money(value)` and `read_whole_number(value)` are gone from `api_views.py`. Before deleting I searched the whole package for a
  name not preceded by `readers.` (only the two definitions and my own comment matched) and for any import of them (none).
- `t_api.py`: T-IN-1 PASS (0 of 25 crash, down from 22 at the start of F5). The "2 MB notes accepted" part of T-IN-3 now answers 400
  (the new notes limit); the T-IN-3 FAIL left is the script POSTing to `markets/<id>/update/` (a PUT-only URL → 405), a script
  problem that F5d (the 3 MB body check) will sort out.
- **T-RACE-10 FAILED** (`[500, 201, 400, 400]`), it had passed in my 3 previous runs. Cause (server log): the database's unique
  constraint on `(user_id, sku)` refuses the second of two simultaneous creates, and `create_product` doesn't catch that. Not new:
  a known FAIL at F0, and my F3a note said it belonged to F5. I didn't plan it in F5b, and my earlier PASSes were luck. The same race
  exists (measured) in `create_subcategory` and `update_product`.
- **Trap to avoid:** catching the refusal in each view and answering 400 would break the same-key replay that `idempotency.py` does
  today (it replays the winner's saved answer when an `IntegrityError` reaches it). So the proposal fixes both together: the wrapper
  re-checks the key after a non-2xx answer (which also removes the T-RACE-6 flake), then the views turn the refusal into the same
  400 sentence as their existing check. See "F5x PROPOSED" in the fix plan. Not started: it needs the user's OK.
- Measurement note: my 6-view probe made ~900 requests and the last section failed (most likely the per-user rate limit, not
  confirmed), so `edit_subcategory` was not measured.

## 2026-12-01 — F5x (user: "yes do F5x"): unique-value races answer 400, idempotency replays the winner
- Baseline first (current code, 100 / 50 rounds, 6 parallel requests): every one of the six views gave a 500 in 1–6 % of rounds, and
  19–29 % of same-key rounds gave one request a 400 instead of the replay (not only categories, also subcategories and products).
  After: 0 of 800 racing rounds had a 500 and 0 of 300 same-key rounds had a non-2xx reply. Total bad rounds 88 → 0.
- The fix is two parts that must stay together: (1) `idempotency.py` looks the key up AGAIN when the view answered non-2xx, and replays
  the stored answer if the winner has saved it (the winner saves the thing and the key in ONE transaction, so a loser that saw the
  thing can always find the key); (2) the six views turn the database's refusal into the same 400 as their normal check. Doing only
  (2) would have made same-key retries WORSE (400 instead of the replay).
- Each handler re-checks that the value really exists before answering 400 and otherwise RE-RAISES, so a different database refusal
  (a CHECK constraint, a bug) is never disguised as "already exists". The `try` sits outside `transaction.atomic()` so the refused
  save is undone cleanly (the pattern `market_create` has used since F3c).
- One SKU sentence in one place: `sku_taken_response(user, sku)`, used by the pre-check and the handler in both product views.
- A real 400 under an Idempotency-Key is still never stored: the same key works again once the request is fixed (tested).
- F10a no longer has to fix the T-RACE-6 flake; it keeps only "same key on a different endpoint" and the key-format check.
- Test honesty: my first run of the sentences test used ONE user for ~1,300 requests and hit the 1000 / hour rate limit (a test
  design mistake, fixed with a fresh user per section). In the regression loop `t_f5b3_update_product.py` printed a traceback once
  that I did not capture; run alone it passed 9 times in a row (73/73). Cause not found. The only similar thing I saw was one
  connection reset right after a server restart earlier in this chat, so a dev-server hiccup is my guess, but it is a guess.

## 2026-12-01 — F5d (user approved all defaults E1–E6): Steps 0 + 1, one error shape through a renderer
- Baseline first (after rebuilding the throwaway audit DB): `t_auth` 31 results / 8 known FAILs, `t_google` 12 / 4, `t_api` 21 / 3,
  plus a fingerprint of 29 real replies. **Rebuilding the audit DB also needs `manage.py createcachetable --settings=audit_settings`**
  (the rate limits live in a database cache since A10a); without it every signup answers 500. My first baseline run failed on that.
- E1 in practice: `ErrorCodeJSONRenderer` (inventory/renderers.py). For a status >= 400 reply with an `error` key and no `code`, it adds
  `code` = the reply's own `status` word (not_activated, terms_required, account_deleted, locked_out, start_again...) or, without one,
  the default for the HTTP status number (400 bad_request, 401 not_authenticated, 403 forbidden, 404 not_found, 405 method_not_allowed,
  409 conflict, 415 unsupported_media_type, 429 throttled, 5xx server_error). It makes a COPY of the body, never changes an existing
  key, and never touches a 2xx reply.
- E2 in practice: DRF's `{"detail"}` becomes `{"error", "code"}`; the model name in "No Product matches the given query." no longer
  reaches the person. Unknown shapes (a list / dict of field errors) are wrapped as `{"error": "That request wasn't valid.",
  "code": "invalid", "details": <original>}` instead of being sent raw; nothing in the app raises one today.
- A 401 from a hand-written reply (`Invalid credentials`) gets the default code `not_authenticated`; that is the word for the status,
  not a claim about why. The app reacts to the status number only.
- Proof: `t_f5d_compare.py` 65/65 on the real before / after replies (every own error body == old body + `code`).

## 2026-12-01 — F5d Steps 2 + 3: Django-level errors answer JSON under /api/; the app reads them
- E3 in practice: `handler400` / `handler404` / `handler500` (strings in `urls.py`) point at `inventory/error_views.py`. Each one
  checks `request.path.startswith("/api/")`: yes → JSON `{"error", "code"}`, no → Django's own default view (so the admin, the legal
  pages and a crash on a non-API page look exactly as before; tested). They only run with DEBUG off.
- `RequestDataTooBig` / `TooManyFieldsSent` → `That request is too big.` (`request_too_big`); every other 400 Django raises before a
  view runs (a bad Host header, other suspicious requests) → `That request couldn't be understood.` (`bad_request`).
- E4 in practice: the 500 handler writes `error_id=<8 hex> <METHOD> <path> <ExceptionType>` to the log (logger `inventory.error_views`)
  right after Django's own traceback. The exception TEXT is not logged here and never replied (it can contain data, e.g. a database
  error naming a key); the traceback Django already logs has it.
- E5 in practice: `audit_urls.py` (tooling) adds `/api/_boom/` (a crash inside a DRF view), `/api/_boom_plain/` and `/_boom_outside/`.
  `audit_settings.py` sets `ROOT_URLCONF = "audit_urls"`. The real `urls.py` has no crash route.
- E6: `T-IN-3` now PUTs (the URL's real method) and requires a JSON `{error, code}` for the 3 MB body and for broken JSON.
- Review Focus 1 (an old app calling a removed endpoint, e.g. `google/link-ticket/` in F6d) now gets a clean JSON 404 `not_found`
  (tested with an unknown `/api/google/link-ticket/old/`).
- Step 3 proof (throwaway console, app's real `HttpClientJsonExtensions.ReadJsonAsync` + `AuthStatusResponse`, NLog 6.2.0 like the app):
  119/119 on the 29 raw bodies the server sent. The check that matters most is the NEGATIVE one: the text search in
  `AuthHeaderHandler` runs on every 401 that carried a token, so a reply that merely contained `"account_deleted"` would sign the
  user out as "account deleted". Only the real reply contains it.

## 2026-12-01 — F5d Step 4: whole regression
- The audit DB was rebuilt again so the comparison with the Step 0 baseline is fair. Result: the verdict lists of `t_auth` (31),
  `t_google` (12) and `t_api` (21) are identical to the baseline, except T-IN-3 (FAIL → PASS: the 3 MB body now gets a JSON 400 and the
  script finally tests the right method). Known FAILs left: t_auth 8 (A-series audit bugs), t_google 4 (F6), T-RACE-7 (F10a), T-RL-2.
- Every scratch test from F5b / F5c / F5x / total_value passes at its expected count with 0 tracebacks (the one unexplained traceback
  from the F5x regression did not come back), and the F5x race probe still shows 0 bad rounds.
- Added §16 to `auth/03-auth-flow-explained.md` (plain English: the two-part reply, where `code` comes from, the old vs new shapes,
  what the app still does by status number, how to find a crash from its `error_id`).

## 2026-12-01 — F6 (Stage 6, Google: decide after the proof), F6a + F6b + F6c done in one chat
- **How it was run:** the user said "refactor according to the plan, give good feedback and concerns, but please continue", so
  Claude wrote "F6 REVISED" in `audit/06-fix-plan.md` (7 findings from reading the code, rulings G1–G12) and carried on without
  waiting for approval. The rulings are Claude's, each with what it costs if wrong; the user can overturn any of them.
- **F6a:** the callback only learns (`AppLoginCode` carries Google's sub + email, no `result`, no `user`); `OAuthAttempt.link_user`
  gone; database rule "one Google account per user" (`one_identity_per_provider_per_user`). Migration 0036 stops with a list if a
  user already has 2 identities (proved on a planted row) and can go backwards even with code rows in the table (G8).
- **F6b:** `decide_google_account` runs in the exchange after PKCE: known sub → that user; activated owner of the email →
  `link_required` (unchanged); empty never-activated "squatter" → deleted (`squatter_replaced`, needs attention) → new account.
  Squatter rule = D8 + never staff, never without a security row, never with a Google link (G4). Races never answer 500 (G5); the
  same new Google account on 2 devices at once now signs both in (G11, found by the race test: 5 of 120 replies were a wrong 409).
- **F6c:** Settings → Connect Google sends `intent: "connect"` + password to `google/exchange/` with the app's own token; the account
  Google is linked to is `request.user`. `google/link-ticket/`, the `connect` ticket kind and `LinkTicket.user` (migration 0037) are
  gone. Wrong password = 400 (a 401 would sign the app out); connect has its own 20/hour per-user limit because `GoogleThrottle`
  skips signed-in requests. Accepted cost: the password is checked after the Google trip (G9).
- **Not in the plan, decided along the way:** `lib.py` reads `AUDIT_PORT` (the old audit server on 8001 couldn't be stopped from this
  chat, so a second one ran on 8002); `t_google.py` uses unique Google ids so it works without rebuilding the DB.
- **Open, for the user:** F6y PROPOSED (the database cache's 300-row limit wipes every rate-limit count; axes not affected);
  custom-scheme interception is a residual risk for deployment (claimed https redirect, W13); `create_device_token` 500 on a
  non-text `device_name` (pre-existing, tiny).

## 2026-12-01 — After F6: cache race fixed + F6y done (user: "yes do both")
- **Cache race (user's report):** first Google sign-in after signing out (empty cache, running market) → Home "Failed to load:
  savePoint is not valid…". Root cause proven: `new SQLiteAsyncConnection(path)` uses sqlite-net's default `FullMutex`, and then
  sqlite-net switches off its own lock, so plain saves (`InsertAllAsync`, `InsertAsync`…) ran inside another service's
  `RunInTransactionAsync`. Throwaway test, same package version, the app's pattern: 247 errors (54 × the user's message) and 56/200
  rounds with wrong rows → with `ReadWrite | Create`: 0 and 0. Fix: those two flags in `LocalDatabaseService` (one line + comment).
  Not caused by F6 (there since the cache was built). Checked first: no transaction body uses the async connection or blocks, so
  the lock can't deadlock. New rule in `cache-flow-complete.md` §1: inside `RunInTransactionAsync(db => …)` only use `db`.
- **F6y:** `MAX_ENTRIES` 1,000,000 on the database cache + `cleanup.py` step 6 deletes expired cache rows daily. Proof: a count
  survives 5,000 other-IP rows (was wiped after 150); T-GOOG-15 i passes without emptying the cache.
- **Answered (no code):** with no cache and no internet, Home says "Couldn't load products." (honest, but no automatic retry and
  it doesn't say "offline"); the market dashboard shows "No markets completed yet" (misleading: it thinks you have no data).
  User's idea of one full cache fill on first sign-in: Claude recommends it; plan not written yet (waits for the user).

## 2026-12-01 — F7 plan approved (all of U1–U13) + F7a done
- **Plan:** `audit/06-fix-plan.md` → "F7 REVISED". The user approved every decision as written, including the three that change
  D4: **U2** separate daily email budgets (account codes 10, reset codes 5: a stranger who knows only your email can't use up
  your sign-in emails), **U3** only wrong SIGN-IN codes count towards the warning (3) and pause (10) (a stranger can make wrong
  reset codes), **U5** a password change lifts the pause too. Also U4 (counts restart at a reset), U8 (lock the user's row so
  counts are exact), U11 (Google sign-in notice on every Google sign-in, not for a brand-new account).
- **F7a done:** `login_resend` no longer sets `attempts = 0` and saves only `code_hash`, `send_count`, `last_sent_at`,
  `expires_at`. Why the second part: a plain `save()` writes back the `attempts` number it read, so a wrong guess counted at
  the same instant would be undone (proven with a script). Tests 5/5 incl. a challenge made by the old code verifying on the new
  code (Review Focus 5). No app change, no migration, same replies.
- Claude started its own audit server on **port 8002** (new code); the old one on 8001 (old code) is still running.

## 2026-12-01 — F7b done: per-account code limits
- New `inventory/user_limits.py`; 8 views call it (list in `project-status.md`). Everything counted from `AuthEvent` rows, no
  migration. New event names: `code_sent`, `reset_code_sent`, `wrong_code_warning_sent`, `code_sign_in_paused` (needs_attention),
  `code_sign_in_resumed`.
- **Why `user_limits` imports `log_auth_event` / the email helpers inside its functions:** `api_views` imports `user_limits`, so
  importing `api_views` at the top of `user_limits` would be a circular import. Moving `log_auth_event` into its own file was the
  other option; rejected for now (axes' settings point at `inventory.api_views.get_client_ip`, more files touched).
- **Why the lock earns its place:** proven, without it 20 sign-ins at once let 11–20 emails through; with it, exactly 10.
- Accepted: forgot-password now does a few more database steps for a real account than for an unknown email (lock + count +
  one row, a few milliseconds). The email itself is still sent in the background, which was the big timing difference (A10f);
  network jitter is far larger than this. T-AUTH-8: 97 ms vs 78 ms, same as runs before F7b.
- Test tooling: `lib.clear_code_limits(username)`, called by `full_login`, `t_auth.new_challenge`, `t_race_strong.run_round`
  and once before T-2FA-9. T-2FA-8 now also counts the "Too many wrong codes" reply (the guess that used the last try).
- Privacy Policy §3.2 (EN + FR, drafts): the security-log list gains "codes sent, wrong codes, sign-in paused" (U12).

## 2026-12-01 — F7c done: "New sign-in" email after a Google sign-in → Stage 7 code complete
- `decide_google_account` now answers `"created"` for a brand-new account (was `"signed_in"` for both); its only caller,
  `google_exchange`, treats both as signed in and emails only for `"signed_in"` (new helper `send_google_sign_in_notice`).
- Device + platform are read back from the `DeviceSession` row `create_device_token` just saved (already cut to 100 / 30
  characters), not from the request a second time.
- Wording: the emails name the app's real screen, "Account & security → Signed-in devices" (the plan said "Settings → Devices",
  which doesn't exist); F7b's pause email changed the same way.
- Accepted: two taps at the same moment on a brand-new Google account → the second one answers "signed_in" (F6's "look again")
  and sends one notice. Harmless, and it IS a second device signing in.
- Tests: `t_f7c.py` 5/5, `t_google.py` 16/16. Next: the user's short Stage 7 app test.

## 2026-12-02 — Stage 8 (F8) plan approved, all defaults (V1–V13)
- Plan: `audit/06-fix-plan.md` → "F8 REVISED". Username rule 3–30, `a–z A–Z 0–9 . _ -`, starts with a letter or number (V1);
  unique ignoring capitals in the database (V2, migration 0038); sign-in ignores username capitals (V3); one email finder (V9);
  lockouts use the real username when signing in by email (V10); F8d moved to Stage 9 after F9a (V11); never-activated empty
  accounts deleted after 7 days (V12).
- **The user deleted every dev user except `Jayden` (id 1)** before the work started: they were old test accounts. Their rule
  for the future: old test users that get in a migration's way are simply deleted; production will only have new accounts made
  under the new rules. Because of this, the email-clash command and the backfill migration (F8b Steps 1–2, V7) were dropped:
  nothing left to backfill, and `get_user_security` (V8) still makes a missing row safely.

## 2026-12-02 — F8a done: username rules + unique ignoring capitals
- New `inventory/account_rules.py` (`check_username`, `username_from_email`); the old `make_username_from_email` is deleted.
  `check_username` returns `(username, error)` like the readers, so it also trims and refuses non-text (the plan's signature
  said `-> str | None`; the readers' shape was copied instead, so every checker in the backend reads the same).
- **Signup's `IntegrityError`:** after the database refuses a save, it looks again: username taken → "That username is already
  taken."; email taken → the current email sentence; anything else is re-raised (not a "taken" case, so not hidden).
- **Migration 0038 found real leftovers:** 3 username pairs on the audit DB that differed only in capitals, left by earlier
  T-AUTH-6 runs (the bug this fixes). It stopped and listed them, as designed. The newer account of each pair was deleted (fake users),
  following the user's rule for old test data.
- Accepted: a 26-character email name gives a 25-character Google username (`level.spendingtracker.hel`): V4's cut leaves room
  for "2", "3"… on the end. Existing Google usernames aren't renamed.
- Dev note: Jayden (id 1) is still both superuser and the everyday app account (F1 Step 5 is still open; it's the user's choice).

## 2026-12-02 — F8b done (code): one email finder; get_user_security never crashes
- `account_rules.find_user_by_email` is the only way to find an account by email (`UserSecurity.email_key`). `User.email` is never
  searched (it isn't unique in Django; that's how old accounts came to share one). Emails are still SENT to `User.email`.
- `get_user_security`: the old pre-check-free `get_or_create` crashed when the email belonged to another account. Now: try, and on
  the database's refusal make the row without an email + log `email_clash` (needs_attention). Simpler than a pre-check, and it also
  catches the parallel case.
- `password_forgot` reads the email through the finder, so a non-text email (list / number / object) gets the decoy instead of a 500.
- **Found by T-GOOG-9b:** an account with NO security row is invisible to the finder, so a Google sign-up with its email makes a new
  account (old one untouched) where it used to ask for the old account's password. Only admin / `createsuperuser` accounts can lack
  a row now. Waiting for the user: accept (update the test) or auto-create rows for every new user.
- User asked (same day): sign in with username OR email on the main Login → that's F8c (already planned). And: new Google accounts
  should choose their username before the account is ready → new sub-plan **F8f** (decisions C1–C7), waiting for the OK.

## 2026-12-02 — T-GOOG-9b: user chose "a"; F8f approved; F8c done (sign in with username or email)
- **T-GOOG-9b (user: "go with a"):** an account with no security row is invisible to the email finder, so Google makes a new account
  and leaves the old one alone. The test's "no security row" case now expects 200 + old account kept. No code change.
- **F8f approved as written** (C1–C7): new Google accounts choose their username on "One last step".
- **F8c:** `account_rules.username_for_sign_in(typed)` → the account's real username (email with `@`, else username ignoring
  capitals; not found → the typed text, so the normal fake password check runs and timing stays the same). The password check, the
  axes lockout and the security log all use that one name (V10).
- Also fixed in `api_login` (found while testing, same kind of bug as F5): a non-text password (list / number) crashed with a 500;
  it now counts as empty → the normal 401.
- The JSON key stays `"username"` (old apps keep working). App: Login box "Username or email" with the email's limit (254).

## 2026-12-02 — F8f done (code): new Google accounts choose their username on "One last step"
- Server: `terms_accept` reads an optional `username` only while `terms_version` is empty (the first acceptance = a brand-new Google
  account). Order: boxes → version → username checks (rules, then "taken by someone else, ignoring capitals") → save username + terms
  in ONE transaction. A bad name saves nothing, so the person stays on the page and just fixes it. Race → `IntegrityError` → 400
  taken. New security-log event `username_chosen` (metadata from → to), only when the name actually changed.
- App: the box shows only when `AppState.TermsNeverAccepted`, prefilled with `AppState.Username` (the server's suggestion). The
  name is checked with `FieldLimits.CheckUsername` before the two boxes. After success the profile is fetched again so the top-left
  name updates.
- Accepted: if a background profile refresh is already running at that moment, AppState skips the second one and the new name shows
  at the next page change (a second or two later).

## 2026-12-02 — F8e done: daily clean-up of never-activated accounts → all Stage 8 code done
- `can_replace_squatter` (api_views) → `account_rules.is_unused_unactivated_account` (renamed because it now has two users: Google
  sign-in and the clean-up; same rules, word for word). `delete_user_account` moved next to it unchanged. Why move instead of
  importing from `api_views`: `cleanup.py` runs in a background thread and shouldn't pull in the whole views module; one small
  file both can import is simpler.
- `cleanup.py` step 7: candidates = `security.activated=False`, joined 7+ days ago, never signed in; each one checked with the
  shared rule, then deleted with the shared helper. Count only (like every other clean-up row). No security row → left alone.
- Privacy Policy §7 (EN + FR, drafts): "An account whose email was never confirmed — deleted 7 days after it was created".
- Dev data: 5 categories with no owner (ids 27, 28, 29, 30, 33) were used by 0 products → deleted on devcopy and dev (memory rule:
  dev DB is test data). B-16 is now fully cleared (the shared email + users without rows went with the user's own clean-up).

## 2026-12-02 — Stage 8 finished (re-test + notes)
- User: "go, stop 8001, delete the files, fix signup in F9a; for tests just write out tests that could be written later".
- Audit DB rebuilt from scratch, every suite run: `t_auth` 29 / 2 FAIL (T-AUTH-5, T-AUTH-11: Stage 9), `t_race_strong` PASS, `t_api`
  only T-RACE-7 + T-RL-2, `t_google` 16/16.
- **T-AUTH-7 tooling fix:** it failed with 429 `too_many_codes` on the first full run because T-2FA-9 uses up the test user's daily
  budget right before it (F7b finding 8: every other test that signs alice in already resets her counts). Now it resets them too.
  The 429 itself proved email sign-in passed the password check (the budget comes after it).
- **Signup non-text 500** (email / password as a list or number) is NOT fixed now: F9a rewrites signup, so it's written into the
  top of Stage 9 with its mini test.
- **Test ideas, not test code:** `05-suggested-tests.md` gains B18 (UN-1…UN-28) and F8 (UA-1…UA-8). New prefixes on purpose:
  `ID-` (idempotency) and `FI-` (files) were already taken and the file promises stable ids.
- Dev media: 3 files no database row pointed at were deleted (2 old pattern PDFs on product 52 from before K1 deleted files with
  their rows; 1 photo left by the deleted JayTest account: Django admin deletes rows, not files).
- Noticed: the dev server on 8000 had stopped by the finish (not by Claude). Restart it before app testing.

## 2026-12-02 — Stage 9 plan approved (all defaults) + F9a done
- Plan: `audit/06-fix-plan.md` → "F9 REVISED", decisions X1–X19. User: "go with all the defaults, start F9a". Model: Opus.
- Biggest new idea (X11/X12): a decoy challenge that ACTS like a real code (counts down tries, same resend waits). A decoy that
  matches nothing answers the first code with "expired" while a real one says "isn't right, 4 tries left", which would undo F8d;
  forgot-password has the same hole, so it gets the same fix. New table `DecoyChallenge` = migration 0039 (F8d); removing
  `ActivationLink` = 0040 (F9b); F10a's = 0041. This settles the old 0039/0040 mismatch in the notes.
- F9a: `api_signup` sends the verify code **in the background** (so F8d's no-email decoy can't be told apart by timing) and checks
  "email already has an account" **last** (so an existing email can't be told apart by which error comes first).
- F9a: `api_login` picks the code's kind from `activated` (one `purpose` variable, the rest of the path unchanged); its reply
  gains `verify_email` (false for normal sign-ins; the app ignores unknown keys).
- F9a: wrong verify codes still log `code_failed` (purpose `verify_email`) and use the 5 tries, but only `login` codes call
  `user_limits.after_wrong_sign_in_code` (X7).
- F9a: `reserve_code_email` at signup always has room (new account) but is still called, so the email is counted like every other.
- Tooling: `lib.activate` (opened the link) → `lib.verify_signup` (reads the code); new `t_verify.py`. T-AUTH-11 now passes for the
  wrong reason (no link in the email → it opens `activate/None/`); F9b rewrites it.

## 2026-12-02 — F8d done: signup never reveals an existing email; decoys act like real codes
- User: "yes" (go on to F8d after F9a).
- `DecoyChallenge` has a `used_at` that is never set, only so `one_time.use_attempt` (which filters `used_at__isnull`) works on it
  unchanged. Simpler than a second copy of the helper.
- The decoy sentences live in two small helpers (`decoy_wrong_code_reply`, `decoy_resend_reply`) and must stay word for word the same
  as the real ones; the start-again ending is passed in ("Please sign in again." / "Please ask for a new one."). T-VER-6 / T-VER-7
  compare whole replies (status + body) real vs decoy, so any drift fails the test.
- Equal timing (X13): `make_password(password)` on the decoy path; the real path's code email and the owner's notice are both sent
  in the background. Measured 254 vs 245 ms average over 10 + 10.
- The owner's notice is its own plain email (not `send_account_notice_email`): that helper always adds "If this wasn't you, change
  your password straight away", which is wrong here (nothing happened to the account).
- Accepted: on the reset page a decoy checks the new password against an empty `User()`, so only the "too similar to your
  username/email" rule can differ from a real account (written in the flow doc).
- Migration 0039 applied audit → devcopy → dev (empty new table, nothing to check first). The `DATABASE_URL` environment variable
  picks devcopy (settings' `load_dotenv` doesn't override a variable that's already set).

## 2026-12-02 — F9b done: the activation link is removed
- User: "yes, start F9b".
- Also removed (not listed in X15, found while removing): the `PUBLIC_API_BASE` setting (only the activation link built a URL from
  it; not in `.env`; roadmap P-3 and the launch checklist updated) and `from django.utils.html import escape` in `api_views.py`
  (only the activation email's HTML used it; `legal_views.py` has its own import).
- The old link page has no rate limit any more: it's a fixed page that reads nothing, so there's nothing to guess or slow down.
- `activate/resend/` now matches `activate/<str:secret>/`: a POST gets Django's CSRF 403 (plain Django view). Only the pre-F9c app
  calls it, and only from the Check Email page F9c deletes. Accepted.
- Review Focus 5 tested with a REAL old link: a one-off script made an unactivated account + an `inventory_activationlink` row (raw
  SQL) on the audit DB before 0040, then 0040 ran, then T-VER-13 (HEAD + GET the old link → page, still unactivated; sign in →
  verify code → activated). Not kept in a suite: the setup needs the table that 0040 deletes. T-AUTH-11 (kept) uses a made-up secret.
- Privacy Policy EN + FR §3.2 "One-time codes" (no links), §4 emails "confirming your email", §8 email provider "(codes, security
  notices)". The retention row "One-time codes, links, sign-in attempts" stays: Google link tickets are still links of a kind.

## 2026-12-02 — F9c done (app): signup ends on the code page
- User: "yes" (go on to F9c).
- `KeepPendingCode(info)` is the "one small shared private method" of X17: signup and login replies are the same shape, so both
  keep the code attempt the same way; `ClearPendingCode()` also resets the new `IsVerifyingEmail`.
- `SignupAsync` now clears any half-finished code / Google-link attempt first (like `LoginAsync`), because signup also ends on the
  code page now.
- A 2xx signup reply WITHOUT a challenge can't happen with this server (even the F8d decoy has one); if it ever does, the app says
  "Something went wrong. Please try signing in." instead of opening an empty code page.
- When a verify attempt dies ("start again"), `IsVerifyingEmail` is cleared with it, so the expired page shows the normal
  "Enter your code / This sign-in has expired" words. Signing in again brings "Verify your email" back.
- Built for Windows only (0 errors): the pages + services are shared C#, nothing Android-specific changed.

## 2026-12-02 — Stage 9 finished (re-test + notes)
- User: "do the Stage 9 finish now" (before their own app tests of F9c, which stay open in `project-status.md`).
- Audit DB dropped (only `inventory_audit`, name written into the script) and rebuilt from all 40 migrations + `createcachetable`.
  Every suite: `t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` 16 PASS / 3 INFO / T-RACE-7 + T-RL-2
  FAIL (both known: F10a, and the per-IP limit letting a burst through). Audit findings A-5 + A-8 are closed.
- Not run: `t_volume.py` (performance only; Stage 9 changed no list / sync code). Same as the Stage 8 finish.
- Results copied to Claude's scratchpad, then `results.jsonl`, `emails/`, `media/` cleared (as at the Stage 8 finish). Audit server
  stopped, so nothing is left running.
- Flow doc §11 (sign-in code) and §17 (limits per account) needed no edits: verify codes reuse both unchanged, and §10 says so.

## 2026-12-02 — Stage 10 plan approved; F10a done (server): a request id replays only for its own endpoint
- User: "ok" to "F10 REVISED" (all defaults Y1–Y7).
- Y1 in practice: no `method` column, no migration. Every `@idempotent` view takes one method and DRF answers a wrong method with
  405 before the decorator runs, so the saved `path` alone tells endpoints apart. The *why* + "save the method if a view ever takes
  two" is written in `answer_from_saved`'s docstring. F11 keeps migration **0041**.
- One helper `answer_from_saved(previous, request)` used by all three lookups (first check, parallel IntegrityError branch, F5x
  "look again after a no"), so a race between two DIFFERENT endpoints using one key also ends in 422 for the loser (its work is
  rolled back by the same `transaction.atomic()`).
- Key check uses Python's `uuid.UUID(key)`: it also accepts the brace / `urn:uuid:` / no-dash forms. All ≤ 64 characters, all are
  real UUIDs, so accepted on purpose (simpler than a regex).
- Tests (audit server 8001): probe 6/6 (bad key 400, 65 chars 400, no key 201, same key same endpoint replayed, same key other
  endpoint 422 + nothing made, 6 parallel same key → 1 made, all 201). `t_api.py`: **T-RACE-7 PASS**, T-RACE-6 PASS, only the known
  T-RL-2 FAIL. `manage.py check` clean. No app change (a 422 becomes a Sync Issue, which is right).

## 2026-12-02 — F10c done (server): upload limit 200 an hour
- User: "next".
- `@throttle_classes([UserRateThrottle, UploadThrottle])` placed between `@permission_classes` and `@idempotent` (same spot DRF reads
  `permission_classes` from). Both classes, because a view's list REPLACES the default one: uploads still count towards 1000/hour.
- A pattern **link** (no file) also goes through `add_pattern`, so it counts as an upload. Accepted: links are cheap, and 200/hour
  is far above what one person types; splitting the view just for this isn't worth the code.
- Tested on a scratch second server (port 8002, scratchpad `f10c_settings.py` = audit settings with `file_upload` = 3/hour), so the
  real setting never had to be changed and put back. Git Bash mangled a two-folder `PYTHONPATH`; PowerShell started it fine.
- No app change: only the outbox uploads, and its 429 branch already keeps + retries the change.

## 2026-12-02 — F10d done (app): the token only goes to our server; image addresses must be relative
- User: "next".
- Two locks on purpose: `ToFullUrl` stops the download before it starts, and `AuthHeaderHandler` keeps the token back even if some
  future code sends a request elsewhere. Either one alone would have closed A-19 for today's code.
- `sentToken` replaces `token` in the 401 check: a 401 from a site we didn't send the token to says nothing about our login, so it
  must not clear the token or open the login page.
- `ToFullUrl` is an allow-rule ("starts with exactly one `/`") rather than a deny-rule ("not http(s)://"): it also refuses
  `//host/x`, `ftp:`, `@host/x` (which, glued after our base address, would have meant "user 127.0.0.1:8000 at host").
- The throwaway check copies the two private functions' lines into a console app (same approach as F5e's `limitcheck`): it proves
  the rules, the Windows build proves the real files compile. `ApiConfig.BaseUrl` is a property in Debug (emulator vs device), so
  `IsOurServer` reads it each call: a `new Uri` per request, negligible.

## 2026-12-02 — F10e done (app): NLog network package pinned to 6.0.0 (NOT Debug-only, changed from Y7)
- User: "next".
- **Changed from the approved Y7:** the plan said to also load the package in Debug builds only (`Condition="'$(Configuration)' ==
  'Debug'"`). While writing it: NuGet's docs say package conditions only support `TargetFramework`, and Visual Studio restores ONCE
  for the active configuration. So after a Release build/restore, switching back to Debug could leave the Debug build without the
  package ("NetworkTarget could not be found") until the next restore. The CLI restores per build, so the test here couldn't show it.
  Not worth a confusing build break for a dll the Release app never uses.
- What a Release build gets: the package dll is shipped but unused. The only `new NetworkTarget` is inside `#if DEBUG`, so the log
  never leaves the device (Privacy Policy holds). Proved: Release `Blazor_Maui_Inventory_webapp.dll` has 0 `NetworkTarget`
  references, the Debug one has 1.
- If you still want it Debug-only: add the Condition back to that one line, and run a restore after every Debug ↔ Release switch.
- `Blazor_Maui_Inventory_webapp-1.csproj` (an old copy from 2025-09, not in the `.slnx`) still says 5.3.5: not touched, nothing
  builds it.
- Tests: `dotnet list package` → NLog.Targets.Network 6.0.0 requested + resolved; Debug and Release Windows builds 0 errors, 0 NU1603.

## 2026-12-02 — Stage 10 finished (re-test + notes)
- User: "next" (the Stage 10 finish).
- Audit DB dropped (scratchpad `drop_audit_db.py`, the name `inventory_audit` written in) and rebuilt from all 40 migrations +
  `createcachetable`. Every suite as expected: only T-RL-2 fails (B-6, accepted). `t_api` went from 16 to 17 PASS (T-RACE-7).
- One traceback in the server log = Django's `django.security.RequestDataTooBig` log line for T-IN-3's 3 MB body. Django logs that
  at ERROR with a traceback even though the reply is a clean 400. Not a bug; written into the retest README so it isn't chased later.
- Findings marked in `03-findings-log.md` (the plan for this stage said so; F12 still does the full pass over all findings).
- Not run: `t_volume.py` (performance only).

## 2026-12-02 — Stage 11 (F11) planned, approved, done: Terms acceptance history
- User: "go ahead with stage 11, all defaults". Plan: `audit/06-fix-plan.md` → "F11 REVISED" (findings 1–10, Z1–Z7).
- **Z1:** accepting a version you ALREADY accepted changes nothing (reply "accepted", no row, time + IP not moved). *Why:* the first
  acceptance is the proof; double taps / lost-reply retries shouldn't add rows or move it. Checked before the F8f username step.
- **Z2:** `how` = `signup` / `first_time` / `re_accept` / `before_history` (not `google_first_time`). *Why:* an empty version also
  means "made in admin", the server can't tell it from Google cheaply; backfilled rows honestly can't say which kind they were.
- **Z3:** `accepted_at` set by code (same moment as `UserSecurity`), no user-agent / device column (collect only what's needed).
- **Z4:** backfill stops with a list on "version but no time" instead of inventing a time. It caught a real case on the audit DB
  (`t_google.py`'s ORM shortcut on `gonly`); dev had none.
- **Z5:** admin read-only but delete NOT switched off. *Why (proved):* with delete off, Django admin refuses to delete the USER
  ("permission to delete"), because history rows are deleted with the user (CASCADE). AuthEvent can lock delete only because its
  rows are kept (SET_NULL). Bulk "Delete selected" removed.
- **Z6:** export keeps its 4 old keys, adds `terms_history` (oldest first).
- **Z7:** Privacy Policy §3.1 EN + FR "each version … the earlier one is kept too", no `TERMS_VERSION` bump (drafts, not launched);
  added as lawyer question 10.
- Found while testing: with the new code running and the table missing, deleting any user fails. → deploy order: migrate first.
  Written in flow doc §19.6.
- Migration 0041 applied audit → devcopy → dev. No app change.

## 2026-12-02 — Stage 12 (F12) done: docs + final re-test; Phase 4 handed to the user as a checklist
- User: "go ahead with stage 12". Plan "F12 REVISED" (Q1–Q6) written first. Claude went straight through Steps 1–3 because the
  stage changes no app or server code (notes + test tooling only), with the rule "stop if the re-test needs a code fix". It didn't.
- **Q1:** findings keep their rows; each gets its outcome in the Evidence cell + a §1b before/after scoreboard. A-11 marked
  "waiting on you": F1 Step 5 was never done (dev: `Jayden` superuser + staff + an app token, checked 2026-12-02).
- **Q2:** one "rules in one place" section (auth flow §20) that links to §10–§19 instead of repeating them. Every number names its file.
- **Q3:** `cache-flow-complete.md` gained the 429 / 403 `terms_required` / 422 branches (in the code since A10a / A10g / F10a but
  missing from the diagram) and the server-side fixes that make sync safe.
- **Q4:** T-OPS-2 is now a script (`t_logscan.py`), with a self-check (5 / 5 planted secrets found). Google's callback address
  (OAuth `state` + one-time `code` in the URL) is reported as INFO, not a failure: unavoidable, one-time, minutes long. The scan
  found 0 such lines this run (the Google tests call the callback in-process).
- **Q5:** T-OPS-3 is now a script (`t_ops3.py`). Lesson: Django's debug page prints SOURCE lines around each frame, so a test must
  never write the password it checks for in its own source next to the crash. The first version did and "failed"; the app was fine.
- **Q6:** Phase 4 = `audit/08-phase4-checklist.md`, also holding every app test still open from Stages 3–11 (22), so there's one list.
  T-GOOG-2 / T-GOOG-3 marked "not needed by design": the server never accepts a Google ID token from outside (it fetches it from
  Google itself in `google_exchange`).
- Volume: `products/` 1.7 s for 20,000 products (was 4.3 s on 2026-11-30); the CSV export is still 15 s / 8,941 queries (B-7, D9).

## 2026-12-13 — Phase 2 started: plan approved, DS-tools done, skills picked, Q20 answered
- User approved `app-v2/features/P2-design-system-plan.md` ("approved, start task 1").
- **DS-tools:** WebView2 debug port 9222 only in Debug builds on Windows (`#if DEBUG && WINDOWS`), listening on 127.0.0.1 only.
  `uicheck` (Node + pinned `playwright-core`) checks tap size, sideways scroll, emoji, spinners; today's Home 2/4 = the "before".
  Playwright MCP added by the user; needs a Claude Code restart to load (it did; screenshot taken).
- **Skills:** Claude read every file of the 7 skills in `03` §1 before anything was installed. Install only
  **design-motion-principles** (text only, CSS-first, restraint). Skipped 6: thin, repeat it, contradict it (looping "ambient"
  pulses, plain ease-in-out), or (Icons8) an online service + big downloads. User installed it in `~/.claude/skills/` (user scope,
  not in git); Claude checked it's identical to the vetted copy.
- **Q20 (taste):** follow Apple's guidance; nothing fancy (no glass, glossy backgrounds, loud gradients); "feel alive"; the small
  details matter most. No app name yet. Logo = today's PNG as a polished SVG. Claude suggests the default theme.

## 2026-12-13 — Phase 2 direction, round 2: a major polish, not a redesign
- Round 1 mockups (3 new themes, bottom tab bar, side rail) "strayed too far from the original". The user likes today's app: the
  table, the nav menu, the coral. Wanted: the motion (liked), steadier colours, better shadows and display cards, room for the new
  buttons (Settings, the table's dots), a smaller filter bar on phones, the iPhone camera not covering the top bar, cleaner text
  boxes with errors, nicer toasts, better empty states, a new consistent font with more life, and a cleaner CSS setup.
- **P2-D2 revised:** keep today's top bar + slide-in menu (phone) / links in the bar (Windows). Tab bar and side rail dropped.
- Found while designing: today's buttons are white on coral = **2.38:1** (fails 4.5:1); grey labels 3.3–4.1:1. Round 2 keeps the
  exact coral `#E8927C` but uses dark text on it (7.0:1) and darker greys (`#7F5646`). Safe area: `index.html` already has
  `viewport-fit=cover`, but nothing pads for `env(safe-area-inset-top)`, which is why the camera can cover the bar.
- Round 2 page: `claude-notes/app-v2/design/direction-mockups.html` ("Today's app, polished"), `check-mockups.mjs` 11/11.

## 2026-12-13 — Phase 2 direction, round 3: the user's notes on round 2
- **No ⋯ on product rows.** Tapping anywhere on a row opens the product page, except the − / + buttons. Those get a big invisible
  hit area (48 × 52 px around a 30 px circle) so a tap meant for them never opens the product. Checked by `check-mockups.mjs`
  (it taps + near the edge of its hit area and expects the stock to change and no page to open).
- **Sort headers are plain buttons again** (not today's dropdowns): one click sorts, the same header again flips it. They keep
  today's hover pill (that's what shows they can be clicked); the sorted one has a coral edge and an arrow.
- **Subcategories keep their own colour, softer than today:** group row `#FFF1EE` (today `#FFEBEB`), its products `#FFF9F7`.
  Indent the name, not the row, so the price and stock columns stay in line.
- **Rounder dropdowns, round ticks:** menus radius 18, rows radius 12, round checkboxes that fill coral and draw a tick
  (Categories, the filter sheet, the column picker).
- **Text boxes move a little:** the label and ring warm to coral on focus, an error slides in under the box, Save while wrong
  gives one small shake.
- **Lighter type:** only four weights (400 / 500 / 600 / 700). Headings 700, buttons 600, names 500; SKU badge 400.
- **Low / out of stock = a tinted number** (amber / red pill behind the count) instead of extra words under the name.
- **Account & security merged into your name:** the name box in the menu is the button that opens it; the separate menu item is gone.
- **Category pills and the SKU badge look like today's** (same pale pink + peach edge), the SKU just lighter.
- **Top-left = business name** (+ logo). With no business name it shows the **app's name** and icon (changes ACC-1, which said
  "the display name").
- **Notifications (for later, NOTIF-8):** colour-coded by kind (sync problems red, low stock amber), and an option to vibrate /
  pulse the bell for major problems like sync.
- Found for Tasks 5–6: today's `wwwroot/app.css` (6246 lines) **contains a second copy of itself** (`:root` at lines 10 and
  4497, `.sku-badge` at 910 and 5246, `.category-tag` at 977 and 5313). The token rewrite must delete the copy, not edit both.
- `check-mockups.mjs` now 35 colour pairs (adds the subcategory and pill colours) and taps through sort, row open, + / −, folding,
  menus, the price box and the Windows row. Proved it can fail: with + also opening the product it reports
  "tapping + opened the product page".

## 2026-12-13 — Phase 2 direction, round 4: the pick
- **Font: Nunito (headings) + Nunito Sans (everything else)**, upright, four weights. P2-D4 decided.
- **Stock buttons back to round 2's plain − / +** (no round badge). They keep the big invisible tap area (48 × 52 px) so a tap
  meant for them never opens the row. **Low / out of stock = only the number's colour** (amber / red), no pill behind it.
  Amber made brighter so it reads as amber, not brown: light `#9A6000` (was `#855300`), still ≥ 4.5:1 on every row colour
  (lowest 4.59:1 on the amber tint).
- **A row goes straight to Edit product.** No separate "details" page first: Edit already shows every detail.
- **Reminder from the user:** every page made later keeps everything written in the original plan (wishlist, Q answers, master
  plan); the mockups only settled the look. Added to the P2 plan's global constraints and to what Task 4's design skill must say.
- Task 3 done. Next: Task 4 (our own design skill), one reviewer, merge `v2/ds-direction`.

## 2026-12-13 — Phase 2 Task 4: our own design skill
- Written: `.claude/skills/app-design-system/` = `SKILL.md` (the feel, the pick, the short rules, how to check, "read what the user
  wrote for the page first") + `reference/tokens.md` (every colour with light / dark value and where it may be used, shadows, type,
  spacing, corners, motion), `reference/components.md` (top bar, bell, buttons, the table, filters, dropdowns, text boxes, toasts,
  empty states, loading, stat cards, sheets, motion moments), `reference/never-again.md` (the 16 rules).
- All 60 colour values in `tokens.md` match the checked mockup table (one-off comparison script). A fresh Claude Code session finds
  the skill.
- **Plan changes (rulings):** Task 5's palette grows from 17 to **31 colours** (top bar, subcategory rows, tags, stat cards, toast,
  soft dividers, coral text): the picked look needs them. For the coral default, `Build` returns the mockup's checked table
  exactly; other brand colours go through the maths. `DefaultBrand` = `#E8927C`. The 8 one-tap brand swatches weren't part of the
  pick; Claude suggests them in Task 5. Task 13's top-left = business name, else the app's name (was "display name").
- Type scale fixed at 13 / 15 / 16 / 18 / 20 / 28 / 44 px; the mockup's odd 10 / 14 / 18 px gaps round to the spacing scale.

## 2026-12-13 — `v2/ds-direction` review (one reviewer): no Critical, 5 Important fixed
- Plan now says 31 colours everywhere (Task 5 Step 1, Task 6) and lists `--font-*`, `--weight-*`, `--radius-xl`, `--glow-*`.
- **Open question for the user:** the picked look's outlines are soft: text-box outline 1.38:1, coral fills 2.38:1 against white
  (the usual rule for "shapes you must see" is 3:1). The skill now says so and tells Claude not to darken them without asking.
- "Sync problems" may be used as the page / menu name (the user's own); sentences stay plain ("is sent when you're back online").
- Mockup: search with Bunnies folded showed a blank table (now matches show flat); a product couldn't be opened by keyboard (the
  name is now a real button). Both have checks in `check-mockups.mjs` that failed first (11/11 after).
- 15 minor points deferred (ledger), e.g. the stock number between − and + opens Edit, a group's total goes stale after + / −,
  Escape closes a menu and the Edit page together, `inert` on the closed Edit panel. They matter when the real components are
  built (Tasks 7-11), and the skill will get them then.

## 2026-12-13 — Phase 2 Task 5: the palette engine
- `ThemePalette.Build(brand, dark)` → 31 colours. Coral = the user's mockup table exactly; other brands use a simple rule:
  tints / shades of the hue for backgrounds, and anything read is nudged 0.01 lightness at a time until ≥ 4.5:1 on every
  background it can sit on (not only `surface`, as the plan's minimum asked). The button's start lightness is kept between
  0.35-0.80 (light) / 0.60-0.85 (dark) so a near-white or near-black brand still gives a visible button.
- Swatches suggested (user to OK): coral, rose, lavender (the old placeholder), sky, teal, sage, butter, clay.
- `ThemeLayout.Brand` default changed `#B9A5E8` → `#E8927C`. Open for Task 6: profiles already saved with `#B9A5E8`.
- `themecheck` 75/75, lowest text pair 4.50:1 (pure green brand, coral-style text on a stat card). Windows build 0 errors.

## 2026-12-13 — User: keep the soft outlines; swatches OK
- **Soft outlines stay** (text-box outline 1.38:1, coral fills 2.38:1 against white): the user's pick. The skill now says don't
  darken them or add a stronger outline.
- **The 8 brand swatches are OK'd:** coral, rose, lavender, sky, teal, sage, butter, clay.

## 2026-12-13 — Phase 2 Task 6: tokens, theme switching, dark mode, reduce motion
- **The old placeholder lavender `#B9A5E8` = "never chosen" → coral.** No brand picker existed before Phase 2, yet every Home
  save stored the whole theme, so a saved `#B9A5E8` was never a real pick. The lavender swatch moved one step to `#B8A4E8`
  (looks the same) so a real lavender pick is kept. Checked by layoutcheck + themecheck.
- **app.css's duplicate is NOT deleted yet** (the plan said delete it here). The two copies are only ~56% the same and the
  second one wins where they differ, so deleting either changes today's pages. Notes at the top and at the second copy say
  which one to edit; each page drops its old styles when it moves to the new look (Phase 3, compared with screenshots).
- **`/design` buttons only preview** (nothing is saved). It's a page for checking the look, not a settings screen; the real
  theme setting comes with the settings page.
- **`ThemeService` is Scoped** (not Singleton like the other services) because it needs `IJSRuntime`, which belongs to the
  web view. One window = one ThemeService anyway.
- **MainLayout doesn't wait for the theme** while starting (a new device may need the server to pick its profile).
- **Fonts stored in the app:** Nunito 600 + 700, Nunito Sans 400-700, latin only, upright only (fontsource 5.3.1, OFL).
- **New-look pages next to the old CSS:** `font-style: normal` on their root (app.css makes everything italic); no focus
  ring on a title Blazor focuses after a page change.
- **`uicheck /design`** "fails" only on today's top bar (42 × 38 menu button etc., the same on `/home`); the `/design`
  content is all ≥ 44 px. Task 13 replaces the top bar.

## 2026-12-13 — `v2/ds-tokens` review (one reviewer): no Critical, 1 Important fixed
- **Fixed:** with a strong brand (pure blue, or the sky swatch) the amber "low stock" text could fall just under 4.5:1 on the
  top bar or a stat card (4.37:1). Each tinted background now moves a little lighter (dark: darker) until green / amber / red
  all read. `themecheck` now checks the status colours on every background and sweeps 3,000 random brands (599 failures
  before the fix, 0 after). Coral is unchanged.
- Deferred (small, mostly matter in Phase 3): a very pale brand gives a near-invisible button against white; a `/design`
  preview stays until the next profile change; every profile change also asks the server once more; `#ABC` short colours
  must be saved as `#AABBCC`; a profile saved as Dark shows light for a moment at start-up.

## 2026-12-13 — Phase 2 Task 7: Icon, Button, IconButton, haptics
- **Icons are CSS masks** of the Lucide SVG files (1.91.0, only the 7 used), so an icon takes its text colour and a wrong name
  is just an empty box. Names are cleaned to letters, digits and "-" before going into the CSS.
- **Button ignores taps while its OnClick runs** (not only while `Loading`), so a double tap can't save twice before the page
  has switched Loading on. IconButton doesn't (fast − / + taps must all count).
- **IconButton also has `Disabled` and `Haptic`** (the brief listed Icon, Label, Variant, OnClick): the stock stepper needs both.
  Defaults: Button = Secondary / Medium, IconButton = Ghost.
- **Haptics follow the app's reduce motion switch only.** The phone's own "remove animations" setting isn't readable from C#
  here; it still stops every animation (CSS), just not the buzz.
- **Android VIBRATE permission added** (normal permission, no prompt; the Play Store lists it).
- **Loading = a softly pulsing bar**, not a moving gradient sweep (the look has no gradients); still under reduce motion.
- **`uicheck --within <selector>`** checks tap sizes inside one part of the page, so `/design` can pass while today's top bar
  (Task 13) still fails.

## 2026-12-13 — Phase 2 Task 8: Card, StatCard, Badge, EmptyState, Skeleton, ui-stagger
- **Stagger is 45 ms, not the plan's 30 ms:** the skill (from the picked mockups) says stat cards arrive 45 ms apart. Capped
  at the 8th item so a long list never waits.
- **StatCard has a `Tint` (1-3)** for the card-1/2/3 backgrounds (the skill: each card a different tint). On phones it hides
  the hint **and the icon**: with the icon, labels were cut to "Stock …".
- **A clickable Card is a real `<button>`** (Tab, Enter, Space for free); it must not hold other buttons.
- **Skeleton = a soft pulse** (`--color-border-soft`), not a moving gradient (the look has no gradients). Sizes are cleaned
  before going into the style (`CssLength`).
- **EmptyState's button is Primary** (it is the one thing to do on that screen); no ActionText = no button.
- **`wwwroot/css/ui.css`** holds helpers that style the children of any element (`ui-stagger`).
- **`/design` has less padding on phones:** inside today's layout it was ~70 px narrower than a real phone's Home, too
  tight to judge the stat cards fairly (a real Home row is ~358 px; three labels fit there with room to spare).
- **Live checks now report a Blazor crash as its own failure**, after a duplicate `@key` silently froze `/design`.

## 2026-12-13 — User: the brand swatches should be softer
- The user found the first 8 swatches "not coral enough", the pink "a bit too vibrant", and wants them closer to the old app's
  light pinks. They ARE the future one-tap choices (with a colour wheel / "from my logo" later, wishlist DS-1), so they were
  changed now: coral, blush `#EFA9B3`, peach `#F0B497`, honey `#E9C48E`, sage `#B5C9A5`, mint `#9FCAC0`, powder blue
  `#A9C2E2`, lilac `#C4B3E3`. A starting point to tune together.
- `themecheck` now holds them to "soft": as light as coral (HSL lightness ≥ 0.69) and a button fill no stronger than coral's
  (between 1.6:1 and 2.4:1 against white, so a button still shows). Every text pair still reads at 4.5:1 for each of them.

## 2026-12-13 — Phase 2 Task 9: TextField and CodeInput
- **TextField** as the plan says, plus `Prefix` ("$" for money), `OnBlur` (the page starts checking as you type once you've left
  the box, per the skill) and `FocusAndShakeAsync()` (the skill's "Save while wrong" shake + focus). Number / Decimal are text
  boxes with the number keyboard (`inputmode`): a real number box changes when a mouse wheel scrolls over it and lets "e" in.
- **CodeInput** is ONE real input on top of 6 drawn boxes (not 6 inputs): typing, Backspace, paste and the phone's code auto-fill
  then work without any JavaScript. A paste on top of digits already typed replaces them. It got a `Label` (screen readers need one).
- **Typing goes through `@bind`.** Found while testing: with `value=` + `@oninput`, typing fast lost letters ("Tulip" -> "Tuip",
  3 runs in 5). `@bind:get` / `@bind:set` fixed it (6 runs in a row clean) and also removed a two-render workaround CodeInput
  needed to drop typed letters. Made a rule in the skill's components.md for every text box from now on.
- **Today's pages have the same risk:** 26 text boxes (Login, Signup, VerifyCode, ForgotPassword, AccountSettings, AddProduct,
  AcceptTerms, LinkGoogle, Products/FieldEditor) use `value=` + `@oninput`. Not changed now (outside Task 9); each page gets
  TextField when Phase 3+ rebuilds it, which fixes it. If a user reports lost letters before then, this is why.

## 2026-12-13 — Phase 2 Task 10: Dropdown, Select, MultiSelect
- **Grow + shrink is a CSS transition** (with `@starting-style` for the first frame), not keyframes: a transition turns round
  from wherever it is, which is what "can be reopened mid-close" needs, with no timers fighting.
- **Tap outside = an invisible full-screen layer** under the panel while it's open (no JavaScript). The open menu's own button
  sits above the layer so tapping it again closes it like a toggle; any other button underneath only closes the menu first.
- **Added `DropdownItem`** (not in the plan): a menu row that closes its menu by itself (via a CascadingValue), so no page
  can forget never-again 8.
- **Select / MultiSelect use Dropdown's "box" look** (`BoxText`), so the text-box style lives in one place.
- **MultiSelect picks count only on Apply**; any other close throws them away (a filter shouldn't change until you say so).
- **First JS helper for components, `wwwroot/js/ui.js`:** Blazor can't scroll an element fully into view. Without it a
  MultiSelect near the bottom opened with Apply 14 px below the screen (found by the test). The panel also has a 24 px
  bottom scroll margin, because it's still at 96% size when it measures itself.
- **Not yet (written in Dropdown.razor):** arrow keys between items (Tab works) and opening upwards near the bottom.

## 2026-12-13 — Phase 2 Task 11: Table, Tabs, Steps, Toast, Modal
- **Table rows are the page's own markup** (`<TableRow>` inside `<Table>`), not `Rows` + `RowTemplate`: a template needs
  generics (or casting every row), which the working rules keep out. The table shows the sort; the page sorts.
- **The row's name button has no click handler**: its click reaches the row's OnClick, so a tap or Enter opens the row once
  (with its own handler it would open twice). Buttons inside rows stop the click with `@onclick:stopPropagation`.
- **Modal is a normal overlay, not the browser's `<dialog>`**: a modal `<dialog>` makes everything outside it untouchable,
  toasts included, and an "Undo" toast must stay tappable while a sheet is open. Keeping the keyboard inside and giving
  the focus back are two small helpers in `wwwroot/js/ui.js`.
- **Toasts:** a Scoped `IToastService` (like ThemeService) + `<ToastHost />` in MainLayout. Each toast counts its own 4 s in
  100 ms steps, skipping steps while paused (pointer or keyboard on a toast). At most 3. On phones they move up above an
  open sheet's buttons (they covered Save; found in a screenshot).
- **Numbers in tables never wrap** (prices broke as "$18." / "00" at 390 px; found in a screenshot, now checked).
- **Sort headers are 44 px tall** (were 32; `uicheck` caught it) and the demo name buttons fill their cell.

## 2026-12-13 — Phase 2: review of `v2/ds-components` (Tasks 7–11), fixed and merged
- One reviewer on the whole branch: no Critical, 6 Important. Re-graded one Minor to Important (a paused toast pushed out
  left later toasts on screen forever). All 7 fixed, each with a check that failed first (listed in the flow doc).
- `--glow-accent` is now `color-mix(...)` of the accent, so it follows the brand without ThemePalette needing a new key.
- Deferred (written down, not fixed): Tabs with no matching `Active` get no Tab stop; Home / End also scroll the page; a menu on
  the right half of a phone needs `AlignEnd`; a row menu's tap-outside also opens the row; Windows High Contrast hides some
  focus rings; a very long sheet title can push the X off; `-webkit-mask-image` for older WebViews; Select's value may not be
  read out with its label; ToastHost isn't in the sign-in layout yet; Badge padding 2 px is off the scale; Skeleton takes
  outside attributes last; a second shake within 0.4 s is skipped; MultiSelect says "dialog" without a dialog role.

## 2026-12-14 — Table fix (user: "no spacing on the right, feels clipped, stock is missing its +")
- Outer table columns get 16 px from the rounded sides (were 12 px, which read as cut off next to an 18 px corner).
- New `StockStepper` component now, not with the Home page: the design always had - and +, and the demo only showed a -.
  It follows the skill: plain coral icons, 48 x 52 tap areas, amber when low, red at 0, never opens the row.
- The "scroll for more" fade on sideways tables only shows while there's more to scroll (a scroll-linked CSS animation);
  a fade that was always on cut off the rounded edge of a table that fits (seen on Windows).
- Review (one reviewer, no Critical): fixed the sideways fade hiding the card's shadow (the fade now sits on an inner
  scrolling box), a stale roll after a sync / re-sort (only our own tap rolls now; rows get @key), one lasting screen-reader
  live region round the number, and documented that ChangeStock sets the stock before any await. t_overlays_live 38/38.
  Deferred minors: keyboard focus can drop when - turns off at 0; the Stock header sits ~2 px off-centre.

## 2026-12-14 — Task 12: Feature 4 closed
- `uicheck.mjs --dark / --reduce-motion` press `/design`'s own switches instead of faking the browser's settings, so the
  check sees the app's real dark mode and reduce motion. They refuse other pages (no switches there) rather than check the
  wrong thing. Your look at `/design` was the table note, now fixed; Feature 4 merged.
- Review: uicheck now finishes with the page's own "Back to my theme" (inside try/finally), instead of pressing Light: a
  profile that follows the computer was left on Light. New check `t_uicheck_restore.mjs` (0/3 on the old uicheck, 3/3 now).

## 2026-12-14 — Task 13: the new top bar (DS-shell)
- `NavBar.razor` holds the top bar and the phone menu, with its own data (name, logo, bell, live market, sign-out).
  MainLayout keeps only its own jobs (sync start, theme, terms redirect, market load): 430 lines down to ~110.
- Links in the bar from 900 px up (Windows), the slide-in menu below. The live market pill / menu rows stay (original plan).
- The bell: a red dot and "N changes couldn't be sent" (→ Sync problems) when the outbox has failed changes, otherwise
  "Nothing needs you right now". Real notifications are Phase 3.8. No online / syncing icon yet: the sync engine has no state
  to show (NOTIF).
- No business name set: "Vividly Hooked" + its logo, what today's bar shows, since the app has no name of its own yet
  (one constant in NavBar to rename it).
- Page change: the new page fades in (P2-D9's own fallback; Blazor swaps pages itself, so the View Transitions API doesn't
  wrap it simply). Windows back: WebView2 already does the mouse back button (checked live); Alt+← is left to your app test,
  because a script of ours could go back twice.
- Elastic scrolling on Windows only (iPhone and Android have their own): at most 24 px, springs back, off with reduce motion,
  off inside sheets / menus / anything that scrolls by itself.
- Found while testing: a screenshot strip above the bar came from a theme fade (View Transitions) frozen while the app window
  was covered (WebView stops painting). Not a bug in the app; restart the app before screenshots after theme switching.

## 2026-12-14 — Task 13: your app test + review
- You: "Sync problems should not be a nav menu option": it now shows in the menu ONLY while a change couldn't be sent, and
  the bell pulses (rocks a little, its red dot rings) until it's sorted. With reduce motion: just the still red dot.
- Review fixes (each with a failing check first): a page keyed by its kind (`market/#`), so a market made offline that gets
  its real number keeps what you were typing; links in the bar from 1100 px (at 1000 px with a market running the bar
  overflowed); the Windows stretch leaves floating boxes (dialogs, menus) alone. Also: the stretch starts once, follows the
  computer's reduce motion and ignores sideways scrolls; an older logo load can't overwrite a newer one; "haven't been sent".
- Deferred: the confirm box opens with the Windows name menu still open; a business name without a logo shows the app's
  logo (a first-letter circle may be nicer); 2 px / 9 px sizes off the spacing scale; iPhone landscape side safe areas;
  the old navbar rules in app.css are now unused (remove with Bootstrap in Phase 3).

## 2026-12-14 — Task 14 Step 1: the messages table (Q17) approved
- You approved `app-v2/messages-table.md` as written. The app picks a sentence by the API's `code` first, then the API's
  own sentence (only if it has no banned word), then by the kind of answer (400 / 401 / 403 / 404 / 409 / 413 / 426 / 429 /
  5xx / other). The API's wait-time sentences (`throttled`, `locked_out`) are kept because they say how long to wait.
- No internet everywhere: "Couldn't connect. Check your internet and try again."
- Sync problems page reasons lose "server" ("This product was deleted on another device.", "Couldn't send this yet. It
  will try again by itself."). The page name "Sync problems" stays (your exception).
- The log file keeps the numbers ("status 500") because they help find bugs and you never see them in the app.

## 2026-12-14 — Task 14 Steps 2 to 4: FriendlyMessages built
- **Ruling (Claude): `bad_request` keeps the API's own sentence.** The API adds the code `bad_request` to EVERY 400 reply
  that has no code (backend `inventory/renderers.py`), including the useful ones like "A category with this name already
  exists." Following the table word for word would have turned all of those into "That didn't work. Check what you entered".
  So: for `bad_request` the API's sentence wins (table step 2); our sentence only shows when the API sent none, or sent one
  of its catch-alls ("That request couldn't be understood.", "That request wasn't valid.", "Not found."). This is what the
  table's own section 4 example shows. If you'd rather have the table exactly, it's one `if` in FriendlyMessages.ForReply.
- The "Couldn't load your devices." style lines now read the reply and add the reason: "Couldn't load your devices.
  Something went wrong on our side. Please try again in a moment."
- The Sync problems page heading said "Sync issues"; it now says "Sync problems" (your name for it).
- "This product is in 2 sale(s)..." keeps "sale(s)" (the number changes).
- Push to main: you said any time (2026-12-14). Neon migrations: not until we go to production (you, 2026-12-14).
- Review fixes (one reviewer): `not_found` also keeps the API's own sentence (the API stamps it on every 404, so "No Google
  account is connected." was turning into "We couldn't find that"); a number only counts as a status number after "error" or
  "status" (so "must be 100 characters or fewer" is shown); the stock +/- error now goes through FriendlyMessages too.
  messagecheck 66/66 -> 3 new rows failed -> 69/69.
- **You decided (2026-12-14): the API's sentence wins for `server_error` too.** So "Couldn't send your sign-in code. Please
  try again." shows. The API's own 500 catch-all ("Something went wrong on our side. Please try again.") still becomes the
  table's sentence. messagecheck 70/70.
- Left as is: Sync problems rows saved before this change keep their old text until they're retried (dev data only).

## 2026-12-15: P3-1 branch review + merge
- One reviewer on the `v2/p3-1-auth-pages` diff: no Critical or Important findings. Sign-in logic is the same as main; there is no double send from the 6th digit / Enter / button;
  none of the removed `login-*` CSS was still used.
- Fixed (failing check first): B-35 emoji length tick (`passwordrulecheck` 48/50 → 50/50), B-36 the subtitle's bold email styling.
- Left as known: B-37 odd Unicode letters (ticks only; the server decides).
- You checked the pages ("it's fine"). Windows + Android 0 errors, then merged into main.

## 2026-12-15: P3-2 Settings page plan approved
- You took every pick: Q-S1 save as you go (no Save buttons), Q-S2 one page with 5 groups, Q-S3 swatches + the device's
  colour picker (taking the colour from the logo waits for 3.7), Q-S4 Move up / down in the field sheet, Q-S5 Home's sort / filters / page size stay
  on Settings until 3.3, Q-S6 no /design link, Q-S7 delete asks in a Modal.
- You said you may change things once you see how it looks: fine, the plan gets updated when you do.

## 2026-12-15: P3-2 Step 1 (Switch, SettingsGroup / SettingsRow, Segmented, SwatchPicker)
- **Switch knob in dark mode = `--color-text`** (near-white). `--color-surface-raised` (white in light) is dark brown in dark
  mode and the knob vanished on the off track. Both are tokens; no new token needed (the palette stays at 31 colours).
- **Segmented in dark mode sits on `--color-bg`.** `--color-bar` and `--color-surface-raised` are the same brown in dark, so
  the chosen pill was invisible. (`Tabs` has the same look; left alone, not part of this step.)
- **Segmented is a radio group, not tabs** (as the plan said): role=radiogroup / radio, arrows pick at once.
- **Swatch names live in `ThemePalette.SwatchName`**, next to the swatch list, so tuning the colours later keeps the names
  in one place.
- **"Your own colour" only reports when the picker closes** (`onchange`, not `oninput`): one save per pick in Step 4, not
  dozens while dragging.
- **SettingsRow lets a wide control go under its label** instead of shrinking the label (B-38); the label keeps 120 px.
- Found by looking at screenshots, fixed, each with a new check: B-38, B-39.


## 2026-12-15: P3-2 Step 2 (SettingsText)
- **`KindChoices` moved too**, not just the three helpers the plan named: `KindName` reads it, and the add-field list needs
  the same names, so the list and the names stay together in one place.
- **Moved without changing what they do.** `OptionsFromText` still keeps repeated options: refusing them stays with
  `FieldValueRules.CleanOptions` (one job per method). It now accepts `null` on purpose (was already handled by `?? ""`).
- **The class lives in `Services/offline/`** like `PasswordRules` (the plan's place), so the check can link it without the app.
- Build note: the app's project is `Blazor_Maui_Inventory_webapp.csproj`; the `-1.csproj` next to it is an old copy that fails
  with "WinUIEx not found". When the app is open, the Windows build compiles but can't replace the `.exe`, so build into
  another folder (`-p:OutDir=...`) to check it.

## 2026-12-15: P3-2 Step 3 (Settings.razor: Business + Inventory)
- **The old page moved to `/settings-temp`** (not deleted yet): Look, layout and product fields still live there until
  Steps 4-5. A temporary "More settings" row on the new page opens it; Step 6 removes both. *Why:* plan section 1 says every
  item of the old page must keep working, and two pages can't share `/settings`.
- **A second change waits for the first instead of being ignored** (`RunOneAtATimeAsync`, a one-place `SemaphoreSlim`). The
  old page ignored taps while saving; with switches that save at once, an ignored tap would show "on" but never be saved.
- **Each save sends the other values as SAVED, not as shown**, so a half-typed box never goes out with another box's save.
- **Offline vs refused:** offline (the AD-2 sentence) puts the value back + a toast; a refusal keeps the typed text and shows
  the reason under the box (switches / the type pick have no box, so they go back + toast either way).
- **`SettingsText.ReadLowStock` / `LowStockText` / `LowStockProblem`** (new, checked): the low stock sentence now lives once;
  `AccountSettingsService` uses it too. Only digits are accepted ("1,000" and "2.5" are refused with the same sentence).
- **"Saved" tick** sits on the label's line (absolute), so nothing moves; the status line is always there for screen readers.
  It's written in the page, not a new component (the plan lists no such piece; it can become one if Steps 4-5 need it).
- **Logo row is stacked** (picture + buttons under the "Logo" label): beside the label they were pushed to the right edge on a phone.
- **Remove logo doesn't ask first** (a logo can be picked again; the plan's Q-S7 Modal is only for profiles and fields).
- **Hint "Shown top-left with your logo."** under Business name: checked against `NavBar` (business name + logo, else the app's name).

## 2026-12-15: P3-2 Step 4 (Look + This device's layout, B-29)
- **Step 4 details written first and OK'd by you** (plan section "Step 4 in detail"): sheets for pick / rename / new / delete,
  and the "no layout yet" (id 0) rule: changes still show, with a "Not kept yet..." note, nothing is queued.
- **B-29: one UPDATE of one column** (`LayoutCacheWrites.SaveSettingsJson`) instead of a transaction around read + write.
  *Why:* with no old copy of the row in hand, there's nothing stale to write back; and a tiny static class lets
  `layoutcheck` run it on a real SQLite file (it gained the `sqlite-net-pcl` package, same version as the app).
- **The page puts the theme on first, then saves** (`SaveThemeAsync`); a failed save puts the old theme back. MainLayout also
  re-applies it after the save (`ProfilesChanged`); doing it in the page first is what makes it instant (and it's the only
  way it shows on a device with no profile yet).
- **Each Look / layout change copies what's saved, changes one thing and saves the whole settings** (the same idea as Step 3's
  "send the others as saved"). One small method per item rather than one shared method taking a lambda: easier to read.
- **`SettingsText.SortChoices`** moved out of the old page so both pages use one list until Step 6 deletes the old one.
  New `ReadPageSize` / `PageSizeText` / `PageSizeProblem` (same words as `layout_settings.py`), `FieldLimits.PageSizeMin/Max`.
- **Make / rename offline: the sheet stays open** with the toast, so what you typed isn't lost. A refused name stays in the
  box with the reason under it (like Step 3's boxes).
- **The old page's read-only column list is not on the new page**: the plan gives table columns to Home (3.3).
- **"Theme survives a restart" is checked by reloading the app's page** (MainLayout reads it from the cache again), not by
  closing the app: the live check can't restart the app. A real restart is part of your app test.
- **"A matched device changes it" is checked by changing the profile straight in the dev database** (`manage.py shell`,
  test data only), then opening Settings: the refresh brings it in.

## 2026-12-15: P3-2 Step 5 (Product fields group + field sheet)
- **You OK'd Step 5 as written, with all picks**: Q-F1 own file `Components/Settings/ProductFieldsGroup.razor`; Q-F2 the
  switch stays on each row (new `Switch` `AriaLabel` mode, words-less); Q-F3 Move up / down save at once, the sheet stays open.
- **The delete question is the same sheet changing its words and buttons, not a second sheet.** *Why:* closing one sheet and
  opening another in the same tap is where B-42 (a page left dimmed) was seen; one sheet has no such moment. It is still a
  sheet with a red Delete, as Q-S7 says. (Small change from the Step 5 text, which said "swaps the sheet".)
- **New `TextFieldType.LongText`** (a several-line `<textarea>` with the same label, hint, error and look) for the options
  box. *Why:* the plan needed a one-per-line box and Phase 2 had none; a new type on the existing `TextField` keeps one look
  and one set of rules instead of a second box piece. Not in the Step 5 text; shown on `/design` ("Several lines").
- **`FieldService.CheckLabel` / `CheckOptions` are now `public static`** (unchanged otherwise), so the sheet runs them first
  and puts each reason under its own box, rather than guessing the box from the sentence.
- **B-43 (a toast over the lowest box of an open sheet on a phone) is logged, not fixed here.** *Why:* it's how Phase 2's
  `ToastHost` places toasts over sheets (so Undo stays tappable); moving it is a choice for you, outside Step 5.
- **Rate limit during live checks (B-44):** on the LOCAL dev server only, the throttle counts can be reset with
  `cache.clear()`; never on Neon.

## 2026-12-15: P3-2 Step 6 (clean-up + dark / reduce motion)
- **You said "continue" to Step 6 as written = all picks**: Q-C1 the ~95 old unused `app.css` classes stay until the
  Bootstrap removal later in Phase 3 (they aren't Settings', and some only look unused because the page builds the name);
  Q-C2 `/design` has no link anywhere.
- **`SettingsTemp.razor` deleted.** Searched first: nothing opened it, and no C# became unused. No `app.css` rule was freed
  (it only used Bootstrap).
- **`uicheck --dark / --reduce-motion` now also work on `/settings`**, pressing its real Look controls and putting both back
  afterwards. *Why:* the plan's dark / reduce motion checks on `/settings` were impossible before (only `/design` had
  preview switches); using the real controls checks the real code.
- **B-45 fixed with a new global rule, `body:has(.ui-screen)` in `ui.css`** (not in the plan; found by the dark checks).
  *Why:* Bootstrap keeps `<body>` white, so a new-look page in dark mode had light headings on white. Painting `body`
  for every page would make today's old pages unreadable in dark mode, so only pages marked `ui-screen` get it. **Every page
  rebuilt in Phase 3 puts `ui-screen` on its outer box** (Settings and Design have it now). Side effect you'll see: in light
  mode `/settings` is now on the theme's soft cream instead of pure white, like the sign-in pages.
- **uicheck gained a 5th check, only with `--dark`**: the screen behind the page must be the theme's page colour.
- **B-41 (logo not shown within 20 s) seen a 2nd time**; still open, look again in your app test.

## 2026-12-15: P3-2 Step 7a (your app test, round 1)
- **You OK'd all picks** (plan section "Step 7a"): Q-R1 page size stays in Settings (Home can't change it); Q-R2 one
  "Layout" group with the theme inside, Matches first; Q-R3 select lists open in place inside sheets (CSS only).
- **Home's sort / show out of stock / show discontinued are changed on Home only.** *Why (you):* Home already has them;
  two places for one choice is confusing. Same saved values, nothing migrates.
- **The theme stays saved in the layout profile** (it already was); only the page now shows it as part of the layout.
  *Why (you):* the theme should follow the layout across the account's devices.
- **Inside a sheet, a dropdown is part of the sheet's scroll, never a second scroll box** (B-46). Applies to every
  `Select` / `MultiSelect` / `Dropdown` inside a `Modal` from now on.

## 2026-12-15: P3-2 branch review + merge
- **One reviewer on the branch diff** (your rule): no Critical; Important #1 (B-48) and #2 (B-49) fixed; Minor #1 fixed
  (a save that throws is caught, so busy buttons always stop). The other 8 Minor are written in the flow doc ("Known and
  left"); none changes what you see in normal use.
- **A reload shows what it read only if no save started while it was reading** (`_savesStarted`). *Why:* simpler to follow
  than making reloads wait for the save lock, and it can't leave a switch showing a value the reload overwrote.
- **The fields group keeps its own copies of the field list.** *Why:* the service's list is what `IsOn` answers from for the
  product forms; the page must never change it before a save is confirmed.
- **B-48 has no failing-first check**: the overlap is a few milliseconds between cache reads and can't be triggered on
  purpose from a live test. Fixed by reading the code; all live parts green.
- **Merged into main** after Windows + Android 0 errors and every check green (not pushed).

## 2026-12-15: P3-3 Home plan + Step 1
- **Home plan approved, all picks** (Q-H1…Q-H7): the filter sheet goes in (HOME-6, "your best judgment"); low = `0 < stock ≤
  level`; totals follow search + filters, status counts count everything; tapping a status card turns on its filter; sort only
  from the headers; sideways scroll on phones too with Name stuck on the left; at most 6 stat cards; default cards unchanged.
- **The wishlist beats the design notes on phone columns:** HOME-3 says you choose, so phones start with name, SKU, price,
  stock (the layout's existing default), not the design notes' "Name, Price, Stock only".
- **One server line for HOME-8:** `layout_settings.py` drops keys it doesn't know, so `home.mark_stock` must be added there
  (Step 5). Column / card names need nothing (any short text).
- **Home's logic moves into plain C# classes** (`Services/Home/`), like `SettingsText` in 3.2. *Why:* a console check can test
  every rule; inside the page only a live test could.
- **A subcategory group row is never low or out.** *Why:* its stock is a sum, so a colour on it would point at no product.

## 2026-12-15: P3-3 Step 2
- **"Only low stock" + "Only out of stock" together = low OR out** ("needs restocking"). *Why:* a product is never both, so
  AND would always show an empty list.
- **Price range: Min more than Max shows nothing** (not swapped). *Why:* the filter sheet (Step 4) tells you; quietly swapping
  hides a typo.
- **Sort ties go in name order** (A to Z whichever way the column goes). *Why:* the old sort kept whatever order the rows
  happened to be in, so a refresh could reshuffle equal prices.
- **Products inside a subcategory group are still not sorted** (same as before); revisit with the new table in Step 4.

## 2026-12-15: P3-3 Step 3
- **Step 3 design OK'd with my picks Q-H8…Q-H11:** "Low at" shows the product's own level only; cost / profit cards show "—"
  when no shown product has a cost; short header titles ("Value", "Low at", "Added"); dates in the device's short format.
- **`HomeSort` takes the offered columns instead of `skuOn`.** *Why:* "SKU off" and "Cost off" and "own field deleted" become
  one rule (a column that isn't offered sorts by name), instead of a special case per field.
- **Sort uses offered columns, not shown ones.** *Why:* hiding a column shouldn't quietly change the order you saved.
- **Empty values go last both ways for every column** (like no-SKU already did). *Why:* sorting by cost the dearest way
  shouldn't put every product with no cost at the top.
- **The plan's "cost of stock column" on group rows was dropped**: there is no such column; group rows fill name, price,
  stock and value only.

