# DATA-4 Implementation Plan: settings, business profile, layout profiles

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Status:** written 2026-12-12 from the code on `main` (after DATA-1). **Waiting for the user's OK.** Branch: `v2/data-4-settings`.

**Goal:** Settings stop living in one device-wide file (`AppSettings.json`, KI-1). Account settings and the business profile live on
the server (changed online only). Layout profiles live on the server, are shared by linked devices, and can be changed offline.
Signing out forgets everything the last person left in memory.

**Architecture:** Server = 3 small models + plain GET / write endpoints (one GET per model, backend rule). Phone = 3 cache tables + 1
local-only table, two services that copy the categories pattern (cache first, refresh in the background), one new outbox operation for
layout changes, and one "forget the last person" method in `AuthService`.

**Tech Stack:** Django 5.2 + DRF, PostgreSQL, Pillow (existing `make_webp`), .NET MAUI Blazor Hybrid, sqlite-net-pcl, System.Text.Json.

**Spec:** `features/DATA-4-settings-and-profiles.md` (the design, approved 2026-12-11), `02-gaps-and-questions.md` Q5 / Q23 / Q27,
`06-master-plan.md` AD-2 / AD-5, `working-rules.md` §4 + §6d, `05-bug-and-test-log.md` KI-1 / B-4.

## Decisions for you to check (my picks, from design §5 and from reading the code)

| # | Question | My pick | Why |
|---|---|---|---|
| D1 | Migration number | **0044** (0043 = DATA-1 SKU) | next free number |
| D2 | Limits | max **10** layout profiles; profile name 1–40; display name 1–50; business name 0–100; logo **512 px** WebP | design §5 |
| D3 | **Making / renaming / deleting a layout profile offline** | **Needs internet** (like account settings). Only *changing a profile's settings* works offline. | Changes from the design: no negative ids, no id swap for profiles. Saves a whole sync step that would only matter on the rare offline "new profile". The first-time profile (Task 5) is made right after sign-in, which is online anyway. |
| D4 | Business type list | `""`, `handmade`, `clothing`, `food`, `art`, `resale`, `other` | Q23. Stored only: it pre-ticks fields in the 3.7 setup screen later. |
| D5 | A device's profile was deleted on another device | at the next refresh it moves to the **first profile left** (lowest id) | design §5 |
| D6 | What uses the settings **in this feature** | Home: sort, show out of stock, show discontinued (as today). Everything else (theme, columns, stat cards, page size, categories on/off, low stock) is **stored, synced and shown on the temporary screen**, but the pages start using it in the 3.x page rewrites / DATA-2. | Keeps DATA-4 to the data side (DATA-3 = the data side only). Today no page reads columns or page size either. |
| D7 | Layout JSON checking on the server | unknown keys **dropped**; a known key with the **wrong type** → 400 naming the key (`"home.sort must be text."`); list items are any short text (≤ 40 characters, ≤ 30 items), **not** a fixed list | a new column name in a later app version needs no server change |
| D8 | URLs | copy the products style: `.../update/` (PUT, partial), `.../delete/` | same as the rest of the API |
| D9 | Top-left name | MainLayout shows the cached **display name**, falling back to the username | design §2 ("the top-left reads the cached profile") |
| D10 | Terms | bump `TERMS_VERSION` + `TERMS_CHANGES` (the Privacy Policy gains new data) | working rules §6d |

## Global Constraints

- Backend rule: only model + migration, plain to-JSON helpers, view checks. No combined start-up call, nothing added to `me/`.
- Every write: signed in + `HasAcceptedTerms`, body read through `readers`, `@idempotent`, `save(update_fields=...)`.
- Account settings + business profile: **online only** (AD-2). Offline message, exactly: *"Connect to the internet to change this. It
  changes it on all your devices."* Nothing queued.
- Layout settings: phone first, outbox second, **last change wins** on the server.
- Plain code, comments say why, copy existing patterns (`CategoryService`, `MarketSyncSteps`, `upload_product_image`).
- Never touch the old web app. Mini tests in `claude-notes/app-v2/minitests/data-4/`. Bugs → bug log the same day.
- Done means: `manage.py check` + `makemigrations --check` clean, Windows Debug 0 errors, Android compiles.

## Review Focus

1. **Two accounts on one device** (KI-1): A with a running market → sign out → sign in as B → B sees no market pill, default
   filters, B's layout. Task 6 Step 3 + app test case f.
2. **A layout change made offline while a refresh lands**: the refresh must not put the old settings back (same guard as products:
   skip a cached row that still has a queued change). Task 4 Step 4.
3. **Bad layout JSON** (old app, hand-made request, 1 MB body): never stored, never crashes the GET. Task 2 Step 1.
4. **Logo counts towards the 1 GB** and is deleted with the account. Task 3 Step 1.
5. **The last layout profile** can't be deleted, and an 11th can't be made. Task 2 Step 1.

---

### Task 1: Server models (migration 0044)

**Files:** Modify `inventory/models.py`, `inventory/limits.py`, `inventory/admin.py`. Create `migrations/0044_settings_profiles.py`
(generated, then read). Test: `minitests/data-4/t_models.py`.

**Produces:**
- `AccountSettings(user OneToOne, use_categories=True, use_subcategories=True, low_stock_default=PositiveIntegerField(null=True),
  updated_at auto_now)`
- `BusinessProfile(user OneToOne, display_name Char(50), business_name Char(100, blank, ""), business_type Char(20, blank, ""),
  logo ImageField(null, blank), logo_bytes PositiveBigIntegerField(0), updated_at auto_now)`
- `LayoutProfile(user FK, name Char(40), settings JSONField(default=dict), created_at, updated_at)` +
  `UniqueConstraint(Lower("name"), "user", name="layout_profile_name_unique_per_user")`
- helpers `AccountSettings.for_user(user)` / `BusinessProfile.for_user(user)`: `get_or_create`; the profile's display name starts as
  the username (cut to 50).
- limits: `LOW_STOCK_MAX = 100_000`, `DISPLAY_NAME_MAX = 50`, `BUSINESS_NAME_MAX = 100`, `LAYOUT_NAME_MAX = 40`,
  `LAYOUT_PROFILES_MAX = 10`, `LAYOUT_SETTINGS_MAX_BYTES = 20_000`, `LOGO_MAX_SIDE = 512`, `BUSINESS_TYPES = [...]` (D4).

- [ ] Step 1: write `t_models.py`: `for_user` twice → one row each; display name = username; two layout profiles "Phone" and
      "phone" → IntegrityError; deleting the user deletes all three kinds. Run → fails (models missing).
- [ ] Step 2: add the models, `makemigrations`, read the migration, `migrate`. Admin: the three read-only (like Product's admin).
- [ ] Step 3: run → all PASS. `check` + `makemigrations --check` clean. Commit `feat(settings): server models (0044)`.

### Task 2: Server endpoints (settings, profile, layout profiles)

**Files:** Modify `api_views.py`, `api_url.py`. Create `inventory/layout_settings.py`. Test: `minitests/data-4/t_api.py`.

**Produces (all under `/api/`):**
| URL | Method | Reply |
|---|---|---|
| `account/settings/` | GET | `{use_categories, use_subcategories, low_stock_default, updated_at}` |
| `account/settings/update/` | PUT (partial) | same shape |
| `account/profile/` | GET | `{display_name, business_name, business_type, logo_url, thumbnail_url: null, updated_at}` (`logo_url` null when none) |
| `account/profile/update/` | PUT (partial) | same shape |
| `layout-profiles/` | GET | list ordered by id, each `{id, name, settings, updated_at}` |
| `layout-profiles/create/` | POST `{name, settings?}` | one profile, 201 |
| `layout-profiles/<id>/update/` | PUT `{name?, settings?}` | one profile (`settings` replaces the whole JSON) |
| `layout-profiles/<id>/delete/` | DELETE | `{success: true}`; 400 *"You need at least one layout profile."* for the last one |

- `layout_settings.clean_layout_settings(raw) -> (dict | None, problem | None)`: keeps only the known keys (design §2), checks types
  (D7), refuses over 20 KB. Messages name the key: `"home.page_size must be a whole number from 10 to 500."`
- One `xxx_to_json` helper per model (the market pattern), used by GET and writes.

- [ ] Step 1: write `t_api.py` (in-process `APIClient(SERVER_NAME="localhost")`, cleans up after itself). Cases: GET settings on a
      new account → defaults; PUT `low_stock_default` 100001 → 400, `"5"` (text) → 400, `null` → 200; profile PUT display name `""`
      → 400, 51 chars → 400, `"  Jay  "` → `"Jay"`; business type `"cars"` → 400; layout create ×10 ok, 11th → 400; name "PHONE"
      when "Phone" exists → 400 *"A layout profile called Phone already exists."*; settings with an unknown key → saved without it;
      `home.sort = 5` → 400; 25 KB settings → 400; settings `"text"` → 400; delete the last one → 400; another user's id → 404;
      no terms → 403. Run → fails.
- [ ] Step 2: write `layout_settings.py`, the views, the URLs.
- [ ] Step 3: run → all PASS; DATA-1's `t_sku_api.py` still 16/16. Commit `feat(settings): settings, profile and layout endpoints`.

### Task 3: Logo upload / remove / download

**Files:** Modify `api_views.py`, `api_url.py`, `media_processing.py`, `files.py`, `account_rules.py`. Test: `minitests/data-4/t_logo.py`.

**Produces:** `POST account/profile/logo/` (multipart `image`, upload throttle, `@idempotent`) → the profile JSON; `DELETE
account/profile/logo/remove/` → the profile JSON; `GET files/logo/<file_label>` (the signed-in user's own logo, download throttle).
`process_logo(file)` = `make_webp(file, LOGO_MAX_SIDE, quality)`; `stored_logo_name(user_id, filename)`; `logo_address(profile)`.
`storage_used_bytes` adds `BusinessProfile.logo_bytes`; `delete_user_account` deletes the logo file.

- [ ] Step 1: write `t_logo.py`: upload a 2000×1000 PNG → 200, stored file is WebP, longest side 512; `logo_bytes` > 0 and
      `storage_used_bytes` grew by it; upload a second one → old file gone from storage; a `.txt` renamed `.png` → 400; download as
      owner → 200, the address with another user's token → 404; remove → file gone, `logo_bytes` 0; delete account → no logo file left.
      Run → fails.
- [ ] Step 2: implement, copying `upload_product_image` / `remove_product_image` / `download_product_image` step for step.
- [ ] Step 3: run → PASS. Commit `feat(settings): business logo through the photo pipeline`.

### Task 4: Phone cache + services + layout sync

**Files:** Create `Models/Settings/AccountSettingsModel.cs`, `BusinessProfileModel.cs`, `LayoutProfileModel.cs`,
`LayoutSettings.cs` (the JSON as C# classes, with defaults), the 4 cache entries in `Models/Offline/` (or next to the other cache
entries), `Services/Settings/IAccountSettingsService.cs` + `AccountSettingsService.cs`, `ILayoutProfileService.cs` +
`LayoutProfileService.cs`. Modify `LocalDatabaseService` (4 `CreateTableAsync`), `CacheSchema.CurrentVersion = 3`,
`OutboxEntityKind.LayoutProfile = 6`, `OutboxOperation.UpdateLayoutProfile = 23`, `SyncEngine` (build + success + the "no longer
exists" message), `MauiProgram.cs` (register both). Test: `minitests/data-4/layoutcheck/` (console project linking `LayoutSettings.cs`).

**Produces:**
- `IAccountSettingsService`: `GetSettingsAsync()`, `GetProfileAsync()` (cache first, background refresh; `Changed` event),
  `SaveSettingsAsync(...)` / `SaveProfileAsync(...)` / `UploadLogoAsync(...)` / `RemoveLogoAsync()` → `(bool Success, string? Error)`;
  offline → the AD-2 message.
- `ILayoutProfileService`: `GetProfilesAsync()`, `GetCurrentAsync()` (this device's profile, Task 5 fills the "first time" part),
  `SaveCurrentSettingsAsync(LayoutSettings)` (cache row now + outbox row), `CreateAsync / RenameAsync / DeleteAsync` (online only, D3),
  `UseProfileAsync(int id)`, `RefreshAsync()`, event `CurrentChanged`.
- `LayoutSettings.FromJson(string?)`: missing or broken keys → defaults (an unreadable cache row never crashes a page).

- [ ] Step 1: `layoutcheck`: `FromJson(null)` → defaults; a JSON with an unknown key and one wrong type → the rest kept; round trip
      `ToJson` → `FromJson` equal. Run → fails (class missing).
- [ ] Step 2: write the models, `LayoutSettings`, cache entries; run `layoutcheck` → PASS.
- [ ] Step 3: the two services, copying `CategoryService`'s cache-first + refresh shape. `SaveCurrentSettingsAsync` adds one outbox
      row per change (payload = the whole settings JSON; last one wins on the server).
- [ ] Step 4: refresh guard: `RefreshAsync` keeps a cached profile that still has a queued `UpdateLayoutProfile` row (copy the product
      refresh's outbox recheck). SyncEngine: build the PUT from `ReadPayloadOrNull`, on success replace the cache row only if no newer
      row for it is queued; 404 → the existing "no longer exists" path (D5 moves the device on the next refresh).
- [ ] Step 5: Windows build 0 errors, Android compiles. Commit `feat(settings): phone cache, services and layout sync`.

### Task 5: First time on a device + Home reads the layout profile

**Files:** Create `Models/Offline/DeviceStateEntry.cs` (1 row: `LayoutProfileId`). Modify `LayoutProfileService`, `Home.razor`.
Delete `AppSettingsService`, `IAppSettingsService`, `AppSettings.cs` once nothing uses them. Test: `layoutcheck` cases.

**Produces:** `LayoutSettings.DefaultsFor(string platform)` (Windows = every column, phones = name, SKU, price, stock) and
`LayoutSettings.WithOldAppSettings(LayoutSettings, sort, showOutOfStock, showDiscontinued, pageSize)`.
`GetCurrentAsync` when there's no `DeviceStateEntry` (or its profile is gone, D5): use the profile named like the platform
("Windows" / "Android" / "iPhone"), else the first one, else create one online with `DefaultsFor` + the old `AppSettings.json`
values, then delete that file. Offline with nothing cached → `DefaultsFor` in memory, try again next start.

- [ ] Step 1: `layoutcheck`: Windows defaults have every column, Android 4; old values copied in; a profile named "android" matches
      "Android" (capitals ignored). Run → fails.
- [ ] Step 2: implement; Home reads sort / show out of stock / show discontinued from `GetCurrentAsync()` and saves through
      `SaveCurrentSettingsAsync`; Home redraws on `CurrentChanged`.
- [ ] Step 3: `layoutcheck` PASS; builds clean; no `AppSettings` left (`grep`). Commit `feat(settings): device picks a layout profile; Home uses it`.

### Task 6: KI-1, forget the last person + route guard

**Files:** Modify `AuthService.cs`, `AppStateService.cs` (+ interface), `TemporaryFilterService.cs` (+ interface),
`PendingPageMessage.cs`, `Routes.razor`, `MainLayout.razor` (D9).

**Produces:** `AuthService.ForgetLastPersonInMemory()` (private): `_appState.ClearForSignOut()` (market id + name, profile fields),
`_filters.Reset()`, `_pageMessage.Message = null`. Called from `LogoutAsync`, `WipeDeletedAccountFromDeviceAsync`, and the sign-in
path when the new user id differs from the last one (`AuthService.cs:253`). The route guard reads the running market from the current
user's cache only.

- [ ] Step 1: check the bug log's T-5 covers it (it does; one line added) (the KI-1 test, design §3) before coding.
- [ ] Step 2: implement. Step 3: builds clean. Commit `fix(auth): forget the last person's in-memory state on every way out (KI-1)`.

### Task 7: Temporary settings screen

**Files:** Create `Components/Pages/SettingsTemp.razor` (`/settings`), link from `AccountSettings.razor`.
Plain form: the 3 account settings, display name / business name / type, logo pick + remove, the layout profile in use (dropdown +
new / rename / delete), its show / sort values. Online-only parts show the AD-2 message when offline. No styling work (3.2 replaces it).

- [ ] Step 1: build; open it on Windows: change each value, reopen the page → kept. Commit `feat(settings): temporary settings screen`.

### Task 8: Finish

- [ ] Flow doc `flows/DATA-4-settings-explained.md`; `limits-table.md` rows; design doc §4 marked done; bug log (T-4, KI-1 / B-4 fixed).
- [ ] Privacy Policy EN + FR: display name, business name / type, logo (stored privately, counts towards storage, deleted with the
      account), layout preferences. `TERMS_VERSION` + `TERMS_CHANGES` (D10).
- [ ] One reviewer on the branch diff (review-cost rule), fix Important findings with a test that failed first.
- [ ] **Your app test** (sent in the chat): (a) Windows and phone get their own profile; (b) link the phone to "Windows" → sort change
      on one reaches the other after a refresh; (c) change sort offline → sync → server has it; (d) settings / profile offline → the
      connect message; (e) logo upload shows top-left / settings, storage on Account grows; (f) the KI-1 two-account case; (g) delete
      the profile the other device uses → it moves to the first one left; (h) old `AppSettings.json` sort carried over once.
- [ ] Merge to main after it passes. Push only with your OK (migration 0044 + 0043 go to Neon together, after a backup).
