# Known issues — written down to fix later

Things found while testing that are **not fixed yet** and not part of a current plan. Each one says what was seen, what causes it
(found by reading the code, no code changed), and what "fixed" should mean. When one gets fixed: plan it (working rules), fix it,
then move its line to `decisions-log.md` and delete it here.

---

## KI-1 · Switching accounts keeps the previous account's state (reported by the user, 2026-12-01)

**Fixed 2026-12-12 in DATA-4** (`AuthService.ForgetLastPersonInMemory`, start-page guard reads the current user's cache, layout
profiles per account). How: `app-v2/flows/DATA-4-settings-explained.md`. App test owed (bug log T-5).

**What the user saw:** signed in to an account with a running market → signed out → signed in to an account with NO market → the app
sent them to the OLD account's market (`/market/<old id>`) and showed "no market found… connect to wifi". That id can never load for
the new account.

**Steps:** account A with a running market → Sign out → sign in as account B (no market) → lands on A's market id.

**Cause (checked in the code):**
- The running market lives only in memory: `AppStateService.ActiveMarketId` / `ActiveMarketName` (a singleton, so it survives a
  sign-out). `AuthService.LogoutAsync()` clears the token, the cache file, photos, `UserSession`, then `RefreshAuthAsync()`, but
  never calls `_appState.SetActiveMarket(null, "")`. `ForgetDeletedAccountAsync()` (account deleted on another device) has the same gap.
- `Routes.razor` (the route guard, ~line 70) sends a signed-in user to `/market/{AppState.ActiveMarketId}` if one is set. Right after
  B signs in, that is still A's id: B's markets haven't loaded yet (`MarketService.UpdateActiveMarket` would set it to null once
  B's market list is read).
- The nav bar's "live market" links (`MainLayout.razor` lines ~68 and ~173) use the same value, so they point at A's market too.

**Other per-person state that is NOT reset on sign-out (found by reading, not tested yet):**
- `TemporaryFilterService` (singleton, memory): search text, selected categories (by name), "only out of stock", "only
  discontinued". Lasts until the app is closed, so B starts with A's search and category filters.
- `AppSettingsService` → ONE file for the whole device (`AppDataDirectory/AppSettings.json`): inventory sort, show out of stock,
  show discontinued, page size, use categories / subcategories. Every account on the phone shares and overwrites them.
- `PendingPageMessage` (singleton): a green "saved" message waiting for the next page could show to the next account (minor).
- Worth checking at the same time: anything else a singleton service keeps in memory (e.g. `AppStateService` profile fields), and
  the "session expired" path (401: token cleared, then someone else may sign in).

**What "fixed" means (user, 2026-12-01):** "all of this should be reset until an account relogins and sets them." So:
1. On sign-out (and account deleted, and session expired → different person signs in): the running market, temporary filters and
   pending messages are cleared. The route guard never uses a market id that wasn't read from THIS user's cache.
2. Settings (sort, filters, page size…) belong to an account: back to defaults for a new account; the account's own choices come
   back when it signs in again (e.g. one settings file per user, like the cache file `local_cache_u{id}.db3`).

**Fix idea (to be planned, not decided):** one "reset everything that belongs to the signed-out person" step that `LogoutAsync`,
`ForgetDeletedAccountAsync` and a user change all call (clears `AppState` market + profile, `TemporaryFilterService`,
`PendingPageMessage`), plus per-user settings in `AppSettingsService` keyed by `UserSession`. Test: the steps above → B lands on
`/home` with default filters; sign back in as A → A's market and A's settings return.

---

## Smaller items (from F6, 2026-12-01)

- ~~**KI-2**~~ (fixed 2026-12-11 as app-v2 bug B-2) `create_device_token` (server) does `(request.data.get('device_name') or '')[:100]`: a hand-made sign-in with a number as
  `device_name` answers 500, on every sign-in path. The app always sends text. Fix: `str(...)` around it.
- ~~**KI-3**~~ (fixed 2026-12-11 as app-v2 bug B-3) `CategoryService` / `SubCategoryService` replace their cache table with `DeleteAllAsync` + `InsertAllAsync`, not one
  transaction like every other list. A crash exactly between the two leaves that table empty until the next refresh.
- **KI-4** (deployment) Custom-scheme interception: if something on a phone can read the `vividlyhooked://…?code=` address from a
  sign-in an attacker started, they can use that code. Real fix: a claimed https redirect (Android App Links), with W13.
- **KI-5** (user's idea, recommended, not planned yet) Download the WHOLE cache once on a first sign-in, and show "not downloaded
  yet / you're offline" instead of "Couldn't load products." (Home, no automatic retry) or "No markets completed yet" (market
  dashboard, wrong) when there's no cache and no internet. Plan goes in `claude-notes/` first when the user says go.

## KI-F9b · Remove the old activation link page (around 2027-03)

`activate_account` (`api_views.py`) + its URL `activate/<str:secret>/` only exist so people holding an activation email from before
F9b (2026-12-02) get a clear page instead of a 404. Links expired after 24 hours anyway, so once a few months have passed, delete the
view, the URL and `api_activate_account` in `t_api.py`'s `public_ok`, and T-AUTH-11 in `t_auth.py`.
