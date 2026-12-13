# DATA-4: how settings, the business profile and layout profiles work

Built 2026-12-12 on branch `v2/data-4-settings`. Design: `features/DATA-4-settings-and-profiles.md`. Step plan:
`features/DATA-4-step-plan.md` (decisions D1–D10). Fixes KI-1 / B-4.

## The three kinds of settings

| Kind | What's in it | Server table | Phone | Changes offline? |
|---|---|---|---|---|
| **Account settings** | categories on/off, subcategories on/off, low-stock level | `AccountSettings` (1 per account) | `AccountSettingsCache` (1 row) | **No** (AD-2) |
| **Business profile** | display name, business name, business type, logo | `BusinessProfile` (1 per account) + the logo file | `BusinessProfileCache` (1 row) | **No** (AD-2) |
| **Layout profile** | theme, Home columns / stat cards / sort / page size / show out of stock / show discontinued, market stat cards | `LayoutProfile` (up to 10 per account) | `LayoutProfileCache` (1 row each) | **Settings yes**; make / rename / delete no (D3) |
| Which profile this device uses | one profile id | nothing (phone only) | `DeviceState` (1 row) | yes |
| Search + filters | search text, category ticks | nothing | memory only (`TemporaryFilterService`) | n/a |

Offline message for the "No" rows, word for word: *"Connect to the internet to change this. It changes it on all your devices."*

**What uses them today (D6):** only Home's sort, show out of stock and show discontinued, plus the display name top-left. The rest is
stored, synced and editable on the temporary `/settings` page; the 3.x page rewrites and DATA-2 start using it.

## Server (Django)

- **Models** (`models.py`, migration **0044**, three new tables only, so it can be undone with `migrate inventory 0043`):
  `AccountSettings`, `BusinessProfile`, `LayoutProfile`. The first two are made the first time they're read
  (`for_user` → `get_or_create_one`: if two devices ask at the same moment, the second one reads the row the first one made).
  `LayoutProfile` names are unique per account **ignoring capitals** (`layout_profile_name_unique_per_user`).
- **Endpoints** (`api_views.py`, bottom; one GET per model, backend rule):

  | URL | Method | Does |
  |---|---|---|
  | `account/settings/` · `account/settings/update/` | GET · PUT (partial) | read / change account settings |
  | `account/profile/` · `account/profile/update/` | GET · PUT (partial) | read / change display name, business name, type |
  | `account/profile/logo/` · `account/profile/logo/remove/` | POST (multipart `image`) · DELETE | upload / remove the logo |
  | `files/logo/<name>.webp` | GET | download **your own** logo (no account id in the address) |
  | `layout-profiles/` · `layout-profiles/create/` | GET · POST | list (by id) / make one (max 10) |
  | `layout-profiles/<id>/update/` · `layout-profiles/<id>/delete/` | PUT · DELETE | rename and/or replace settings / delete (not the last one) |

  Create, update and delete **lock the user row** (`user_limits.lock_user_row`), so two devices can't pass the 10-profile limit,
  race a rename into the same name, or delete the last two profiles at once.
- **`layout_settings.py`** checks the settings JSON: only known keys are kept (unknown ones dropped quietly), a known key with the
  wrong type is refused with a message naming it (`home.sort must be text.`), lists hold any short text (≤ 40 characters, ≤ 30
  items) so a new column name needs no server change, and the whole thing is ≤ 20 KB.
- **Logo:** the same steps as a product photo (`check_image_upload` → `process_logo` = a 512 px WebP with hidden data removed →
  `quota_error` → old file deleted → `save(update_fields=...)`). `logo_bytes` counts in `storage_used_bytes`;
  `delete_user_account` deletes the logo file.

## Phone (C#)

- **`LayoutSettings.cs`**: the JSON as C# classes with defaults. `FromJson` reads **one key at a time** on purpose: a missing or
  wrong value keeps its default and the rest is still used (the normal JSON reader would throw the whole profile away). Also
  `DefaultsFor(platform)` (Windows = every column, phones = name, SKU, price, stock), `ProfileNameFor(platform)` ("WinUI" →
  "Windows", "iOS" → "iPhone") and `WithOldAppSettings(...)`.
- **`AccountSettingsService`**: cache first + background refresh (like `CategoryService`). Every save is a direct call
  (`SendAndCacheAsync`): the server's reply replaces the cache row and `Changed` fires; can't reach the server → the AD-2 message.
- **`LayoutProfileService`**:
  - `SaveSettingsAsync`: queue an `UpdateLayoutProfile` outbox row with the **whole** settings, then change the cache row, then
    `ProfilesChanged` (the page redraws at once). Last change wins on the server.
  - `RefreshAsync`: replaces the cached profiles with the server's list, **except** the settings of a profile that still has a
    queued change or is newer than the server's answer (checked inside the same database transaction, see the refresh rule below).
  - `CreateAsync` / `RenameAsync` / `DeleteAsync`: online only (D3), name checked first like the server does.
  - `GetCurrentAsync`: which profile this device uses (next section). One at a time (`_pickLock`), so two pages on a new device
    can't make two profiles.
- **Sync engine:** `UpdateLayoutProfile` = one PUT of the settings. On success the row is removed and the server's reply (with its
  **new `updated_at`**) is written into the cache (`ApplyServerReplyAsync`, skipped if a newer change is queued). A 404 (profile
  deleted on another device) counts as **done**, not a Sync Issue: the device moves on at its next refresh (D5).
- **Refresh rule (`LayoutCacheRules.KeepCachedSettings`, review fix B-26):** keep our settings when a change is still queued **or**
  our copy is newer than the server's answer (a slow GET answered before our PUT was saved). Otherwise the server's copy wins.
- **Dates from the cache are marked UTC again** (`SpecifyKind`, review fix B-25): SQLite forgets it, and without it the profile
  never "matched" the server's copy, so refreshes never stopped.

### Which profile this device uses (`LayoutProfilePicker.Pick`)
1. The profile this device used before (`DeviceState`), if it still exists.
2. It was deleted elsewhere → the **first one left** (lowest id).
3. First time on this device → the profile named like the platform ("Windows", "Android", "iPhone"; capitals ignored).
4. None → **make one** with the platform defaults **plus the old `AppSettings.json` values** (sort, show out of stock, show
   discontinued, page size), copied once; then the file is deleted. Already 10 profiles → share the first one.
5. Offline on a brand-new device → the platform defaults with Id 0 (not saved anywhere); it tries again at the next start.

`AppSettingsService`, `IAppSettingsService` and `AppSettings.cs` are gone. The app no longer reads a settings file while starting up.

## KI-1 fix: forgetting the last person (`AuthService.ForgetLastPersonInMemory`)

Files on disk were already per user; the problem was memory. One method clears it:
`AppState.ClearForSignOut()` (running market id + name, account details) · `TemporaryFilters.Reset()` (clears the same object
pages hold) · `PendingPageMessage.Message = null`.
Called from **every way out**: `LogoutAsync`, `WipeDeletedAccountFromDeviceAsync` (deleted here or elsewhere), and a sign-in by a
**different** user id than last time (`ReadAuthResponse`, e.g. after a session expired without a sign-out).
The **start-page guard** (`Routes.razor`, for `/` and `/login`-type paths) now reads the running market from the current user's cache
(`MarketService.GetMarketsAsync`) before choosing between that market and `/home`.
The **top bar** shows the display name (falling back to the username) and reloads it only when the person changes.

## Temporary settings page (`/settings`, Task 7)
A plain page linked from Account & security: account settings, profile + logo, which layout profile this device uses, its Home
settings and theme, make / rename / delete profiles. One save at a time (double-tap guard). The real Settings page (3.2) replaces it.

## Privacy Policy
EN + FR now mention the business profile, the logo (private, counts towards storage), settings and layout profiles, and that the
device's chosen profile stays on the device. `TERMS_VERSION` = `2026-12-12`, so everyone accepts again once.

## Production (Neon)
Migration 0044 goes to production **together with DATA-1's 0043**, after a backup, when you say so (only additive here).

## Review (one reviewer on the branch diff, 2026-12-12): "ready with fixes"
Fixed: B-25 (critical, endless profile refresh) and B-26 (important, slow refresh restoring an old layout). Deferred minors, in the
bug log: B-27 (two logo uploads at once), B-28 (late refresh after switching accounts), B-29 (stale name written back), B-30 (two
same-platform devices first-starting at once).
