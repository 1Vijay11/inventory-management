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
| B-4 | 2026-12-01 (KI-1) | App sign-out | Account B lands on account A's running market; A's filters and settings carry over. | Open → DATA-4 | Sign out A (running market) → sign in B → `/home`, default filters; back to A → A's market + settings |
| B-5 | Audit B-7 | Server CSV export | 20,000 products → 45 s, 9,000+ queries. | Open → IO-1 | Export of 20,000 products under N seconds and a fixed number of queries |
| B-6 | Audit B-11 | Server `upload_csv` | No size limit, whole file in memory, non-UTF-8 → 500, raw DB errors shown, not atomic. | Open → IO-2 | Huge file / wrong encoding / bad row in the middle → clear 400, nothing saved |
| B-7 | 2026-12-11, user | FIX-8, Sale History (phone) | Opening a sale row's mini table stretches the card and breaks the layout. | Open → DS | UI test (TEST-4) at phone width |
| B-8 | 2026-12-11, user | FIX-5, burger menu | Picking a page leaves the menu open. | Open → DS | UI test (TEST-4) |

## Test ideas that came up while planning (not bugs)

| Id | Feature | Idea |
|---|---|---|
| T-1 | DATA-1a | Suggested SKU: `9` → `10`; `0009` → `0010`; `sku00001` → `sku00002`; `sku9` → `sku10`; `A-99` → `A-100`; numbers compared as numbers (`10` > `2`); a suggestion that's already taken is skipped; mixed styles follow the newest product; no number at all (`HAT`) → a sensible fallback |
| T-2 | DATA-1 | SKU uniqueness: same text refused; 50 characters OK, 51 refused; spaces trimmed; SKU off → hidden but kept; old sales still show the SKU they were sold under |
| T-3 | DATA-1 | Every place that used the SKU to find a product still finds the right product by id (sales, cart, snapshots, sync id swaps, K5) |
| T-4 | PAY-7 | Subscription ends while offline at a market → selling still works for 7 days; the sales sync and are accepted; a sale past the grace → kept in Sync Issues, never deleted |
| T-5 | DATA-4 | Two accounts on one device never see each other's settings, filters, layout or running market |
| T-6 | DATA-2-custom | Creating, renaming and deleting a custom field while products using it are queued offline |
| T-7 | IO-2 | Import of 2,000 rows: column matching, duplicates (update / skip), new categories, a leftover column turned into a custom field, undo |
