# 05 · Bug and test log (running)

*Started 2026-12-11 (user, P2: "tests after the main changes, but every bug along the way gets tracked so tests can be written
later").*

**Rule:** every bug found during v2 work (by the user or Claude, fixed or not) gets a row here, the same day. When tests start
(TEST-1 / TEST-2), every row becomes at least one test that would have caught it. A fixed bug keeps its row: the test is still owed.

**Columns:** Id · Found (date, by whom) · Where (feature id / file) · What happened · Status (open / fixed + date) · Test to write

---

## Bugs

| Id | Found | Where | What happened | Status | Test to write |
|---|---|---|---|---|---|
| B-1 | 2026-12-11, user | FIX-12, market charts | Chart times in the wrong order (1 AM / 1 PM, 12 PM). **Cause confirmed by reading (P1-prep):** `MarketStatsBuilder.BuildHourly` and `DashboardStatsBuilder.BuildAverageHourly` sort the hours 0–23 ("clock order"), so a market running 6 PM → 1 AM lists 12 AM first. The seeded "Night Market" (DemoShop) reproduces it. | Open → fixed in 3.6 (market pages) | A market 6 PM → 1 AM: hourly chart and table read 6 PM … 12 AM; the dashboard's average-by-hour still makes sense |
| B-2 | 2026-12-01 (KI-2) | Server `create_device_token` | A sign-in with a number as `device_name` answers 500 on every sign-in path, and the crash came AFTER the token was made (an orphan token with no device row). | **Fixed 2026-12-11** (P1-prep Task 4: both values read as text before anything is written). Mini test `minitests/p1-prep/t_device_name.py`: old code 6/7, new 7/7 | Every sign-in path with `device_name` / `platform` = number / list / null / 300 chars → never 500, no orphan token |
| B-3 | 2026-12-01 (KI-3) | App `CategoryService`, `SubCategoryService` | Cache table replaced with delete-all + insert-all outside one transaction: a crash between them leaves the table empty. | **Fixed 2026-12-11** (P1-prep Task 4: one `RunInTransactionAsync`). Checked: emptied tables refill (8 + 21 rows) | Fail between the two steps → old rows still there |
| B-4 | 2026-12-01 (KI-1) | App sign-out | Account B lands on account A's running market; A's filters and settings carry over. | **Fixed 2026-12-12 (DATA-4 Task 6)**, app test owed (T-5) | Sign out A (running market) → sign in B → `/home`, default filters; back to A → A's market + settings |
| B-5 | Audit B-7 | Server CSV export | 20,000 products → 45 s, 9,000+ queries. | Open → IO-1 | Export of 20,000 products under N seconds and a fixed number of queries |
| B-6 | Audit B-11 | Server `upload_csv` | No size limit, whole file in memory, non-UTF-8 → 500, (DATA-1 review) a row with an empty SKU overwrites the one product without a SKU, or 500s when several have none, raw DB errors shown, not atomic. | Open → IO-2 | Huge file / wrong encoding / bad row in the middle → clear 400, nothing saved |
| B-7 | 2026-12-11, user | FIX-8, Sale History (phone) | Opening a sale row's mini table stretches the card and breaks the layout. | Open → DS | UI test (TEST-4) at phone width |
| B-8 | 2026-12-11, user | FIX-5, burger menu | Picking a page leaves the menu open. | Open → DS | UI test (TEST-4) |
| B-9 | 2026-12-12, review | Server `app_version.py` | "1.2" counted older than "1.2.0" (Windows sends 1.0.0.1): up-to-date phones could be locked out. "²" in the header → 500. A typo in MIN_APP_VERSION silently turned the check off. | **Fixed 2026-12-12** (review fixes): pad with zeros, ascii digits, start-up warning. `t_app_version.py` 12/12 | Versions of different lengths; non-ASCII digits |
| B-10 | 2026-12-12, review | Server `create_device_token` | NUL in device_name / platform → 500 + orphan token (B-2 leftover). | **Fixed 2026-12-12** (review fixes). `t_device_name.py` 8/8 | NUL case |
| B-11 | 2026-12-12, review | Server product / market saves, `process_existing_media` | Full-row `save()` after slow work wrote back old stock (a sale in between was undone); market_update could restart an ended market. | **Fixed 2026-12-12** (review fixes): `update_fields`. `t_backend_review.py` | Concurrent sale during edit / upload / media command |
| B-12 | 2026-12-12, review | Server `delete_subcategory` | Products deleted by CASCADE kept their photo / pattern files forever (and freed quota). | **Fixed 2026-12-12** (review fixes). `t_backend_review.py` | Files gone after subcategory delete |
| B-13 | 2026-12-12, review | Server sale update / delete / item delete | No row lock on the sale: two devices at once could put stock back twice or revive a deleted line. | **Fixed 2026-12-12** (review fixes): `select_for_update(of=("self",))`. Race not reproducible on the old code by the test (timing), new code passes | Two parallel deletes → stock once, 204 + 404 |
| B-14b | 2026-12-12, review | Server `sale_create` | Ended market refused offline sales from a second device forever (approved plan said "up to ended_at + 24 h"). | **Fixed 2026-12-12** (review fixes) (user confirmed the plan, 2026-12-12) | Ended < 24 h → 201, > 24 h → 400 |
| B-15 | 2026-12-12, review | Server decoys (F8d) | Decoys matched on every code screen; real codes only on their own → 2 requests told whether an email has an account. | **Fixed 2026-12-12** (review fixes): `DecoyChallenge.purpose`, migration 0042. `t_auth_review.py` | Reset decoy on the sign-in page → start_again |
| B-16 | 2026-12-12, review | Server `google_link_confirm` | Account already linked to a different Google account → 500 on every try. | **Fixed 2026-12-12** (review fixes): clear 400 + IntegrityError caught. `t_auth_review.py` | Second Google account |
| B-17 | 2026-12-12, review | App `/accept-terms` | Session-expired / account-deleted ignored there (only MainLayout listened): deleted account's data stayed on the device. | **Fixed 2026-12-12** (review fixes): `SessionWatcher` in Routes.razor. Needs the user's app test | Delete account on device 2 while device 1 is on /accept-terms |
| B-18b | 2026-12-12, review | App delete sale / product | Deleting while its create was being sent (InFlight) → it came back from the server. | **Fixed 2026-12-12** (review fixes): refuse with "being sent, try again in a moment" | Delete during a slow send |
| B-19 | 2026-12-12, review | App SaleNew / MarketStart / Add expense | Fast double tap could make two; a failure after queueing said "try again" (→ a second sale). | **Fixed 2026-12-12** (review fixes): busy guard + "saved, don't ring it up again" | Double tap; failure after enqueue |
| B-20 | 2026-12-12, review | App `MarketFormat.ReadMoney` | "2,50" (French keyboard) read as $250. | **Fixed 2026-12-12** (review fixes): a lone comma is the decimal point, no thousands separators | "2,50" → 2.50; "1,250.00" → error |
| B-21 | 2026-12-12, review | App sale + product background refresh | A change made during the download was hidden by the table replace. | **Fixed 2026-12-12** (review fixes): outbox checked again just before saving | Sale rung up during a slow refresh |
| B-22 | 2026-12-12, review | App `SaleService._replacedIds` | Reused phone ids kept old mappings → Edit Sale could jump to an old sale. | **Fixed 2026-12-12** (review fixes): mapping forgotten when the id is handed out again | Reused -3 |
| B-23 | 2026-12-12, review | App SyncEngine | A 2xx reply the app can't read, or a payload it can't build, sets the row back to Pending forever ("Couldn't reach the server"), stalling the queue. | **Fixed 2026-12-12 in DATA-1** (Task 4): unreadable reply → wait + Failed after 5 (`UnreadableReplyCount`); unbuildable payload → Failed at once. App test owed | Old payload with `"Sku": 9` after DATA-1 |
| B-24 | 2026-12-12, review | NuGet | Microsoft.Extensions.Validation 10.0.0 (CVE-2026-136568, transitive). | **Fixed 2026-12-12** (review fixes): pinned 10.0.16 | Build has no NU1903 |
| B-25 | 2026-12-12, review | DATA-4 AccountSettingsService | Cached `UpdatedAt` lost its UTC mark, so the profile never "matched" the server's: every refresh fired `Changed`, which started another refresh (endless GETs, could hit the rate limit). | **Fixed** (da9823d, `SpecifyKind`) | scratch utccheck RED → GREEN |
| B-26 | 2026-12-12, review | DATA-4 layout sync | A slow refresh answered before a layout PUT, but read after it, could put the old settings back (Home flips back). | **Fixed** (da9823d, `LayoutCacheRules` + sync writes the PUT reply) | layoutcheck 25/25 |
| B-27 | 2026-12-12, review | DATA-4 logo upload | Two logo uploads at the same moment can leave an untracked WebP on disk (not counted, not deleted with the account); the old file is deleted before the save. | Open (minor) | lock the profile row; delete the old file after saving |
| B-28 | 2026-12-12, review | DATA-4 + CategoryService pattern | A background refresh started for account A that finishes after switching to B writes into B's cache (for layouts: B's device can point at A's profile id, then moves to B's first profile). Narrow window. | Open (minor) | remember the user id before the request; skip the write if it changed |
| B-29 | 2026-12-12, review | DATA-4 LayoutProfileService.SaveSettingsAsync | Writes the whole cached row back, so a refresh landing in between can have its new name / time overwritten (fixes itself at the next refresh). | **Fixed** 2026-12-15, P3-2 Step 4: only the settings column is written (`LayoutCacheWrites.SaveSettingsJson`) | `layoutcheck` 38/38 (failed first: no class); one row replays the old whole-row write and shows it put the old name back |
| B-30 | 2026-12-12, review | DATA-4 first start | Two devices of the same platform starting for the first time at once: the second gets "name taken" and uses unsaved defaults for that session (Home's toggles aren't kept). Fixes itself at the next start. | Open (minor) | on "name taken", refresh and link to that profile |
| B-31 | 2026-12-13, DATA-2 Task 3 | mini tests that use DemoShop (`t_sku_api`) | After DATA-4 bumped `TERMS_VERSION` to 2026-12-12, DemoShop still had 2026-11-28, so every request got 403 and `t_sku_api` crashed with `KeyError: 'id'`. Test data only, not an app bug. | Fixed on dev (DemoShop's `terms_version` set to the current one; 16/16 again) | after every terms bump, re-run `seed_demo` or update DemoShop's terms version before the mini tests |
| B-32 | 2026-12-15, P3-1 Step 5 | the new sign-in card | Each page's title showed a black box round it: after every page change Blazor puts the focus on the page's `h1` (Routes.razor, FocusOnNavigate, so screen readers read the title), and the browser drew its focus outline. | Fixed (`AuthCard.razor.css`: no outline on the title; the focus move stays) | every rebuilt page's `h1` needs the same rule (Phase 3 pages) |
| B-33 | 2026-12-15, P3-1 live check | Login with a wrong password | The card says the server's own sentence "Invalid credentials", which isn't plain words (FIX-1 keeps the server's sentence for `bad_request`). Not changed: the plan said no sign-in logic changes. | Open (wording) | a plain sentence like "That username or password isn't right." on the server (or a FriendlyMessages row), your call |
| B-34 | 2026-12-15, P3-1 live check | live checks (`t_auth_live`) | With the Debug app's window minimised, WebView2 draws no frames, so every Playwright click waits forever ("visible, enabled and stable") and screenshots time out. Not an app bug. | Noted in the check's header | keep the app window open (not minimised) while a live check runs |
| B-35 | 2026-12-15, P3-1 review | `PasswordRules` length tick | An emoji counted as 2 characters (C# `string.Length`) but 1 on the server (Python `len`), so "Abcdefgh1!😀" got a green "12 characters" tick and the server refused it. | **Fixed** (count with `EnumerateRunes`). `passwordrulecheck` 48/50 → 50/50 | 3 emoji samples in the check |
| B-36 | 2026-12-15, P3-1 review | `AuthCard` subtitle | The bold email under the title (Verify, Forgot, Link Google) was never styled: the `<strong>` comes from the page, so the card's scoped CSS didn't reach it. A long email didn't wrap. | **Fixed** (`::deep strong`, wraps anywhere) | Forgot step 2 with a 254-character email at 390 px: no sideways scroll |
| B-37 | 2026-12-15, P3-1 review | `PasswordRules` letters | Python counts a few odd characters (ª º Ⅰ, maths letters like 𝐀) as capital / lowercase; C# doesn't, so the app may tick "special" where the server sees a letter. Only the ticks differ; the server still decides. | Known, not fixed (very rare) | — |
| B-38 | 2026-12-15, P3-2 Step 1 (seen in a screenshot) | `SettingsRow` + `Segmented` | At 390 px the Automatic / Light / Dark pill squeezed its row's label to "Appea / rance" (the label could shrink to nothing and break anywhere). | **Fixed** (label keeps 120 px and only breaks a too-long word; a wide control goes under the label) | `t_settings_live design`: label one line at 390 px (new check) |
| B-39 | 2026-12-15, P3-2 Step 1 (seen in a screenshot) | `SwatchPicker` | "Your own colour" (+) dropped onto a line of its own instead of following Lilac (the 8 swatches wrapped inside their own box). | **Fixed** (the radio group adds no box: `display: contents`) | `t_settings_live design`: + on Lilac's line (new check) |
| B-40 | 2026-12-15, P3-2 Step 3 (uicheck + `t_settings_live account`) | `Settings.razor.css` (logo picker) | The invisible file input behind "Add a logo" was 1 x 1 px (first try), then 41 px tall: lying "inset: 0" inside the label stops inside its 1.5 px border. | **Fixed** (the input lies over the whole button, `inset: -1.5px`) | uicheck `settings` 4/4 at 390 + 1280; `t_settings_live account` 44 px check |
| B-41 | 2026-12-15, P3-2 Step 3 (`t_settings_live account`, first run only) | Settings logo upload | Once, the uploaded logo didn't show within 20 s (it was there after a reload, so it had saved). Not seen again: a half-second probe showed it within 0.5 s, and the next 3 full runs passed (2 on a freshly started app). | **Open, watching** (not reproduced; no change made). **Seen a 2nd time 2026-12-15, Step 6** (1 of 2 `account` runs; the next run passed; still saved, shown after a reload) | `t_settings_live account` B9; look again in the user's app test |
| B-42 | 2026-12-15, P3-2 Step 4 (Claude's own screenshot after the live checks) | the app window, after the Matches sheet closed | Once, the page stayed dimmed after the sheet closed. The sheet was gone, but a theme cross-fade (view transition) was running with its clock at 0, so the screen showed its frozen picture of the page (taken while the sheet's shade was up). Each screenshot moved it on a bit, then it finished. Looks like B-34 (the window drew no frames for a while). What started the cross-fade is not known. Repeating the same steps while logging every theme change: no cross-fade, page fine. | **Open, watching** (not reproduced; no change made) | look again in the user's app test: open / close the sheets, change the brand colour |
| B-43 | 2026-12-15, P3-2 Step 5 (`t_settings_live fields`, phone width) | `ToastHost` over an open sheet (phone) | While a sheet is open on a phone, a toast floats up to sit just above the sheet's buttons, so for its few seconds it covers the sheet's LOWEST box. Seen when you add a field and at once open "Add a field" again: "Added ..." sits over the Kind box, and a tap there hits the toast. (A toast under the mouse also waits until the mouse leaves, on purpose, so on Windows it can stay until you move.) Not new in Step 5: it's how Phase 2 placed toasts so Undo stays tappable. | **Open** (not fixed in Step 5: it's a ToastHost change and needs your say on where a toast goes when a sheet is open; the test waits for the toast to fade, as a person would) | screenshot `.playwright-mcp/toast-over-sheet-390.png`; look again in the app test |
| B-44 | 2026-12-15, P3-2 Step 5 (4th run of `t_settings_live fields` in an hour) | dev server's rate limit (not an app bug) | The live checks reload `/settings` ~40 times per run, and each reload asks the server for settings, layouts, fields and products. After ~4 runs in an hour the test account hit the server's 1,000 requests / hour limit ("Too many attempts. Please wait 24 minutes"). The app handled it right (toast, the sheet stayed open). | **Not a bug; noted for tests**: on the LOCAL dev server, `manage.py shell -c "from django.core.cache import cache; cache.clear()"` resets the counts (test data only, never Neon) | `t_settings_live fields` 33/33 twice after the reset |
| B-45 | 2026-12-15, P3-2 Step 6 (Claude's dark screenshots of `/settings`) | the screen behind the new-look pages (`<body>`) | In dark mode `/settings` and `/design` were dark only inside their own boxes: Bootstrap keeps `<body>` white, so the page's light headings ("Settings", "Business", "Look" ...) sat almost invisible on white, and white showed at the sides at 1280. The dark tokens were set; nothing painted `<body>` with them. | **Fixed** (`ui.css`: `body:has(.ui-screen)` takes `--color-bg`; `Settings.razor` and `Design.razor` put `ui-screen` on their outer box. Old pages unchanged until Phase 3 rebuilds them) | uicheck's new dark-only check "the screen behind the page is the theme's page colour": failed first on `/settings` and `/design` (white vs `rgb(26, 19, 17)`), now 5/5 on both at 390 + 1280 |
| B-46 | 2026-12-15, P3-2 Step 7 (your app test) | `Select` / `MultiSelect` / `Dropdown` inside a sheet (`Modal`) | Some select lists in a sheet can't be scrolled to the end and cut off options (seen on the new field's Kind). Measured at 390 px: the Add a field sheet's scrolling middle is 213 px tall; the Kind list opens inside it, 336 px tall, with its own scroll, so its last options sit under Cancel / Add, and scrolling the list (it keeps the scroll to itself) never moves the sheet. | **Fixed in Step 7a**: inside a sheet the dropdown panel opens in place (`Dropdown.razor.css`, `position: relative`) and the Select / MultiSelect list has no scroll of its own (`Select.razor.css`, `MultiSelect.razor.css`), so the sheet is the only scroll box | screenshot `uicheck/shots/_select-in-sheet-390.png`; `t_settings_live fields` new rows: failed first at 390 + 1280 (list scrolls itself, last option under the bar), now 39/39 |
| B-47 | 2026-12-15, P3-2 Step 7a (`t_settings_live device`) | the test itself (not the app) | "After the app reloads" compared the page's accent colour measured in LIGHT mode with the one after the reload in DARK mode. The accent is worked out per mode, and dark mode gets its own shade of coral (not of blush). Earlier runs started on coral and switched to blush, so they passed; this run started on blush (your app test left it there) and switched to coral. | **Fixed** (the test compares the page just before the reload with the page after it, both in the new mode) | `t_settings_live device` 26/26 twice |

**Minor review findings (2026-12-12), open, each fixed when its area is next touched:**
- Server:
  - corrupt or truncated JPEG → 500 (wrap in try → 400); 60 MP decode memory
  - market_end ignores the phone's end time; the app sends `{}`
  - account export has no `sold_at` column
  - snapshot default 0 for products made mid-market
  - unused `add_pattern_files` endpoint (100 files per request)
  - category/subcategory names unique ignoring case only in Python
  - auth views `.strip()` / password on non-text values → 500
  - limits fail open if the AuthEvent insert fails (bad X-Forwarded-For)
  - open sign-in challenges survive a password reset or change
  - `account_delete` not atomic
  - domain-shaped usernames in emails
  - squatter's terms acceptance kept after a reset claim
  - Google sign-in to an inactive user issues a token
  - prod `authtoken_token` table cleanup step (deploy checklist)
  - warn when the console email backend is used in production
  - seed `--replace` not atomic
  - seed local-DB check looks at the host only
- App:
  - SyncEngine sends a request every 10 s while the update panel is up
  - the update panel has no focus trap
  - a failed legal document load never retries
  - VerifyCode / LinkGoogle Resend and Enter have no busy guard
  - device sign-out errors are wiped by the reload
  - the export zip is left in the cache folder
  - the typed username is logged on sign-in
  - HttpClient has a 100 s timeout on auth calls
  - a Windows Google timeout looks like a cancel
  - AppState fields survive sign-out (→ B-4 / DATA-4)
  - Android `dataExtractionRules`
  - a late `me/` reply after sign-out
  - other items' rows overtake a waiting row (unique names / SKUs)
  - emoji count as 2 for minimum lengths
  - the PNG shrinker turns transparency black
  - photos over 15 MB are refused before shrinking
  - UploadRules is missing the 60 MP / complete-image checks; queued files aren't added up
  - the end time isn't sent
  - SaleNew keeps stale product ids after a sync
  - an account switch mid-request writes into the other account's DB (→ B-4 / DATA-4)
  - duplicate usings (CS0105)

## Test ideas that came up while planning (not bugs)

| Id | Feature | Idea |
|---|---|---|
| T-1 | DATA-1a | Suggested SKU: `9` → `10`; `0009` → `0010`; `sku00001` → `sku00002`; `sku9` → `sku10`; `A-99` → `A-100`; numbers compared as numbers (`10` > `2`); a suggestion that's already taken is skipped; mixed styles follow the newest product; no number at all (`HAT`) → a sensible fallback — **mini-tested 2026-12-12** (skucheck 20/20, t_sku_api 16/16), real tests owed |
| T-2 | DATA-1 | SKU uniqueness: same text refused; 50 characters OK, 51 refused; spaces trimmed; SKU off → hidden but kept; old sales still show the SKU they were sold under — **mini-tested 2026-12-12** (skucheck 20/20, t_sku_api 16/16), real tests owed |
| T-3 | DATA-1 | Every place that used the SKU to find a product still finds the right product by id (sales, cart, snapshots, sync id swaps, K5) — **mini-tested 2026-12-12** (skucheck 20/20, t_sku_api 16/16), real tests owed |
| T-4 | PAY-7 | Subscription ends while offline at a market → selling still works for 7 days; the sales sync and are accepted; a sale past the grace → kept in Sync Issues, never deleted |
| T-5 | DATA-4 | Two accounts on one device never see each other's settings, filters, layout or running market Also (added in Task 6): A's session expires and B signs in without a sign-out in between → same result. App test owed (Task 8 case f). |
| T-6 | DATA-2-custom | Creating, renaming and deleting a custom field while products using it are queued offline — **mini-tested 2026-12-13**: server ignores values for deleted fields (`t_product_values_api` 29/29), phone drops them before queuing, only changed values are sent (`formcheck` 21/21); user's app test 2026-12-13: worked |
| T-7 | IO-2 | Import of 2,000 rows: column matching, duplicates (update / skip), new categories, a leftover column turned into a custom field, undo |
