# Decisions Log

Newest at the top. Each entry: what was decided, and why.

## Open — waiting on the user
(none right now)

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
