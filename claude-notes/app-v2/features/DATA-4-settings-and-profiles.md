# DATA-4 · Settings, business profile and layout profiles (design)

*Written 2026-12-11. **Design level**: the decisions and shapes, for the user's OK. The step-by-step tasks (files, mini tests) get
written right before coding, after DATA-1 is merged, from the code as it is then.*
Branch when it starts: `v2/data-4-settings`. Covers wishlist **DATA-4**, the data side of **DATA-3**, **ACC-1**, **ACC-2**, and fixes
**KI-1 / B-4**.

## 1. What it's for

Today one file (`AppSettings.json`) holds settings for the whole device, shared by every account that signs in on it (KI-1), and
only Home reads it. v2 needs three kinds of settings (decided in Q5 + Q27):

| Kind | Examples | Lives | Changes offline? |
|---|---|---|---|
| **Account settings** (about the data) | categories on/off, subcategories on/off, low-stock default | server table `AccountSettings`, cached on the phone | **No** (AD-2): "Connect to the internet to change this. It changes it on all your devices." |
| **Business profile** (who you are) | display name, business name, business type, logo | server table `BusinessProfile` + the logo file | **No** (same reason) |
| **Layout profile** (how this device looks) | theme, Home columns, stat cards, sort, page size, show out of stock / discontinued, market stat cards | server table `LayoutProfile`, **shared by linked devices**, cached on the phone | **Yes**: saved on the phone at once, synced through the outbox, last change wins |
| Memory only | search text, category filter | `TemporaryFilterService` (as today) | n/a, reset on sign-out |

Field on/off switches (SKU, description, patterns, custom fields) are **DATA-2**, not here.

## 2. Server

**`AccountSettings`** (one per account, created on first read):
`use_categories` (bool, true) · `use_subcategories` (bool, true) · `low_stock_default` (whole number 0–100,000, empty = no low-stock
warnings until DATA-2's field is on) · `updated_at`.

**`BusinessProfile`** (one per account, created on first read):
`display_name` (1–50 characters; filled from the username when first created) · `business_name` (0–100) · `business_type` (one of a
short list or empty: Q23, asked when 3.2 is planned) · `logo` (image, through the same pipeline as product photos: `check_image_upload`
→ a WebP of max 512 px, private download address, counts towards the 1 GB quota) · `logo_bytes` · `updated_at`.

**`LayoutProfile`** (many per account, max 10):
`name` (1–40 characters, unique per account ignoring capitals, e.g. "Desktop", "Phone") · `settings` (JSON, ≤ 20 KB) · `created_at` ·
`updated_at`.

`settings` JSON, version 1 (the server keeps only keys it knows and checks their types; unknown keys are dropped, so an old app
can't break it):
```json
{
  "version": 1,
  "theme": { "brand": "#B9A5E8", "mode": "system" },
  "home": { "columns": ["name", "sku", "price", "stock_quantity"], "stat_cards": ["total_value", "out_of_stock", "low_stock"],
            "sort": "name", "page_size": 100, "show_out_of_stock": true, "show_discontinued": false },
  "market": { "stat_cards": ["revenue", "sales", "average_sale"] }
}
```
(JSON on purpose: new layout options never need a database change. These are preferences, not business data.)

**Endpoints** (backend rule, working rules §4: **one GET per model, only that model's fields**, plus the writes; all signed in +
current terms, bodies read through `readers`):
| Method + URL | Does |
|---|---|
| `GET account/settings/` · `PATCH account/settings/` | the `AccountSettings` row / change it (partial) |
| `GET account/profile/` · `PATCH account/profile/` | the `BusinessProfile` row / change display name, business name, type |
| `POST account/profile/logo/` · `DELETE account/profile/logo/` | upload (upload throttle + quota) / remove the logo |
| `GET layout-profiles/` · `POST` · `PATCH layout-profiles/<id>/` · `DELETE layout-profiles/<id>/` | list / create / change (idempotent, like products) / delete (refused for the last one) |

No combined "everything at start-up" call and nothing added to `/me/`: the app reads each table into its cache, and the top-left
reads the cached profile.

## 3. Phone

- **Cache tables** (per-user file, cache version bumped): `AccountSettingsCacheEntry` (1 row), `BusinessProfileCacheEntry` (1 row, logo
  through the existing image cache), `LayoutProfileCacheEntry` (one per profile). Read cache-first with a background refresh, the same
  pattern as categories.
- **Which profile this device uses:** a local-only table `DeviceStateEntry` (1 row: `LayoutProfileId`) in the same per-user file. The
  file is already per user per device, so two accounts on one phone never share it.
- **Account settings / profile changes:** a direct call; on success the cache row is replaced; offline → the friendly "connect"
  message, nothing queued.
- **Layout changes:** the cache row changes at once (the page redraws), then an outbox row (`OutboxEntityKind.LayoutProfile`,
  operation Update, the whole `settings` JSON) syncs it. A profile made offline gets a negative id + id swap, exactly like a product.
- **First time on a device (until the 3.7 device-setup screen exists):** no `DeviceStateEntry` → link to the first profile whose name
  matches the platform ("Windows" / "Android" / "iPhone"), else create one with platform defaults: Windows = every column, phones =
  name, SKU, price, stock. The current `AppSettings.json` values (sort, page size, show out of stock / discontinued) are copied into
  that first profile once, then the file is deleted.
- **Linked devices** (Q27): two devices pointing at the same profile id. A change on one reaches the other at its next refresh
  (start-up, coming back to the app, or the regular sync).

**KI-1 fix: one "forget the signed-out person" step.** `AuthService` gets one method that every way out calls (`LogoutAsync`,
`ForgetDeletedAccountAsync`, and a sign-in by a **different** user id than last time): clears `AppStateService` (running market id and
name, profile fields), `TemporaryFilterService`, `PendingPageMessage`. The route guard only uses a market id read from the current
user's cache. Test: account A with a running market → sign out → sign in as B → `/home`, default filters, B's layout; sign back in as A
→ A's market and layout.

## 4. Steps (outline; detailed in `DATA-4-step-plan.md`, 2026-12-12) — **all 8 built 2026-12-12**, see `flows/DATA-4-settings-explained.md`

1. Server models + migration 0043 + admin (read-only).
2. Server endpoints + readers + limits (+ `limits-table.md` rows) + mini test script.
3. Logo upload / remove / download (reuses the K1/K2 pipeline) + mini test.
4. Phone cache tables + services (`AccountSettingsService`, `LayoutProfileService`) + outbox kind + sync step.
5. First-time-on-device logic + moving `AppSettings.json` into the first profile; Home reads the layout profile instead.
6. The KI-1 reset step + route guard.
7. A **temporary** plain settings screen (just enough to test; the real Settings page is 3.2).
8. Finish: flow doc `flows/DATA-4-settings-explained.md`, **Privacy Policy EN + FR** (business profile, logo, layout preferences),
   terms version bump, bug log, audit scripts, the user's app test, merge.

## 5. Questions to settle when the steps are written (Claude's pick in brackets)

- Max layout profiles per account (10) · display name rules (1–50 characters, any letters, trimmed) · logo max size on screen (512 px).
- Business type list (Q23: handmade / crafts, clothing, food, art, resale, other).
- Should deleting a layout profile that another device uses move that device to another profile automatically? (yes, the first one left).
