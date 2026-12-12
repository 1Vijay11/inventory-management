# 06 · The master plan (Stage 4)

*Written 2026-12-11 from `01-wishlist.md` + every answer in `02-gaps-and-questions.md`. **Waiting for the user's OK.***

This file is the **order of work** and the **big decisions that cut across features**. It is not the step-by-step detail: each
feature gets its own plan file in `features/` **when its turn comes**, written after reading the code as it is *then* (a detailed
plan written today for something built in five months would be stale by then). The first features are planned in detail now.

---

## 1. How every feature gets built (the loop)

1. **Plan file** in `features/` (what, why, files, steps, mini tests, decisions with Claude's pick) → **the user's OK**. No code before.
2. **Branch** `v2/<id>-<short-name>` off `main` (risky ones always; small ones too, it costs nothing).
3. **Small steps**, each with a **mini test** (a script or a short app check) and a commit. Claude sends what changed, where and
   why; for big rewrites the new structure is explained in the flow doc instead of every line (working rules §6d).
4. **Bugs** found on the way → `05-bug-and-test-log.md` the same day.
5. **The user's app test** (a short "you should see" list) → merge into `main`.
6. **Notes:** `project-status.md`, `decisions-log.md`, the feature's flow doc in `app-v2/flows/`, and the Privacy Policy (EN + FR)
   if the feature stores new data.

**Mini tests are kept**, in `app-v2/minitests/<feature>/` (not Claude's scratchpad, which gets wiped: the audit's phone-side checks
were lost that way). They become real tests when TEST-1 / TEST-2 start.

**Sizes** (rough building time with Claude, not counting your testing): **S** ≤ 2 days · **M** ≤ 1 week · **L** 1–3 weeks ·
**XL** 3+ weeks. All together this lands inside your 6–12 month estimate, with room for the ideas we haven't had yet.

---

## 2. The phases at a glance

| Phase | What | Features | Size | Why this order |
|---|---|---|---|---|
| **0** | **Before v2 coding** (you) | Phase 4 app tests (`audit/08-phase4-checklist.md`), A-11 admin account, merge the baseline branch into `main` | — | v2 builds on that code; test it first |
| **1** | **Data foundations** (backend + phone cache + only the UI needed to test) | P1-prep (seed data, cache versions, update check, 2 small bugs) → **DATA-1** optional text SKU → **DATA-4** settings, business profile, layout profiles → **DATA-2** product fields (default + suggested + custom) | XL | The riskiest changes, done first while nothing is built on top. Pages rebuilt later already know about them |
| **2** | **Design system** | Tools (see the app, skills), design direction (mockups → you pick), tokens + theme engine, shared components, app shell (nav, transitions, no footer), friendly messages | L–XL | Every page after this is built once, in the new design |
| **3** | **Rebuild every page + build the new ones** | Auth pages → Settings page → Home → Add/Edit Product → Account → Sync Issues → market pages → setup wizard + device setup → notification bell → Excel import / export → cache freshness | XL | Uses Phases 1 + 2. Each page fixes its FIX items |
| **4** | **Apple** | iPhone build fixes, Sign in with Apple, Universal Links, App Store basics | L | Needs the Mac. ⚡ A first iPhone **smoke test** happens as soon as the Mac arrives (parallel track) |
| **5** | **Business** | PAY research → subscription access + 3-month trial + locks → Windows-only admin page (stats, alerts) → grants + coupons → store purchases (Apple, Google, web checkout for Windows) → Square | XL | Needs accounts, settings and the design. Square sits on the paid side |
| **6** | **Tests** | TEST-1 backend suite, TEST-2 xUnit suite, load tests, TEST-3 GitHub checks (with the new repo + G-c) | L–XL | Your call (P2): after the main changes. Every bug-log row becomes a test |
| **7** | **Publishing** | Domain, real email, production settings, K4 (R2), K5 (old pattern files), real-account migration with backup, legal L1–L8 + App Store listing, final videos, **TEST-4 Appium (you lead)**, **WEB website** | L–XL | The very end. Appium and the website come after the Apple features (Q2) |

**Parallel tracks (any time):**
- ⚡ **iPhone smoke test** the week the Mac arrives: build the app as it is on the iOS simulator, write down every difference in the
  bug log. Early warning for Phase 2/3 (animations, file picking, Google sign-in, safe areas).
- 🎨 **Design homework (you):** 2–3 apps whose look you like (Q20); the designer's logo + SVGs when ready (Q31). The design system is
  built to take the brand colour + logo later without rework, with a placeholder until then.
- 📝 Unanswered questions in `02` get raised when their feature comes up (your answer, round 3).

---

## 3. Phase details

### Phase 1 · Data foundations

| Feature | What's in it | Size | Plan file |
|---|---|---|---|
| **P1-prep** | (1) `seed_demo` command: a realistic dev account (~150 products, categories, subcategories, 14 markets with sales, one past midnight to reproduce B-1); (2) **cache versions** on the phone (`PRAGMA user_version`: the cache rebuilds itself when its shape changes; DATA-1 needs it first); (3) **ACC-5** "please update" check; (4) bug-log B-2 + B-3 | M | `features/P1-prep.md` ✅ detailed |
| **DATA-1** | SKU becomes optional text (≤ 50 characters, unique when filled in), next-SKU suggestion that understands `sku00001`, "natural" sorting (2 before 10), everything that leaned on SKU uses the product id. Server migration 0042 (written carefully: the real account migrates later) | L | `features/DATA-1-optional-sku.md` ✅ detailed |
| **DATA-4** (+ ACC-1/ACC-2 data, DATA-3 flags) | Account settings on the server (categories on/off, subcategories on/off, low-stock default), business profile (display name, business name, type, logo), **layout profiles** (theme + columns + cards + sort per device, linkable), per-user phone state, the KI-1 "reset on sign-out" step. Retires the shared `AppSettings.json` | L | `features/DATA-4-settings-and-profiles.md` (design ready, steps written before coding) |
| **DATA-2** | Product fields: field settings per account; built-in suggested fields as real columns (low stock level, cost, colour, size, created at); custom fields (text, number, money, yes/no, date, pick-from-list) stored with each product; SKU / description / photo / patterns become switchable; Add/Edit Product show only enabled fields (plain version) | XL | `features/DATA-2-product-fields.md` (design + open questions; **more planning before coding**, as you said) |

### Phase 2 · Design system

| Feature | What's in it | Size |
|---|---|---|
| **DS-tools** | WebView2 remote debugging + Playwright so Claude can see the app (`03` §2b); ⏰ **install the design skills** (Claude reads each first) | S |
| **DS-direction** | Mockups in the browser: 2–3 default theme candidates, fonts, a sample card / table / button set, motion examples. You pick. Then Claude writes **our own design skill** (`.claude/skills/app-design-system/`) | M |
| **DS-1 tokens + themes** | Colour tokens (brand → full light/dark palette, fixed success/warning/danger, contrast check), type scale, spacing (4/8/12/16/24/32/48), radius, shadow levels, motion durations + easings, reduce-motion; theme switch fades (DS-9); stored in the layout profile | L |
| **DS-components** | Shared Blazor components replacing Bootstrap bit by bit: Button, IconButton, Card, StatCard, TextField (+ password eye, live rules), CodeInput (6 boxes), Select / MultiSelect / Dropdown (sticky Apply, fade, whole-row targets), configurable Table (sticky header, sideways scroll), Skeleton, EmptyState, Toast / MessageBar, BottomSheet / Modal, Steps (progress), Tabs, Badge, SVG icon set | XL |
| **DS-shell** | New MainLayout: sticky nav, burger closes on tap, **no footer**, top-left business name + logo, bell placeholder, page transitions, edge-swipe back, elastic overscroll per platform, haptics | M |
| **FIX-1 messages** | One place that turns every server `code` and app problem into a plain sentence; list approved by you (Q17) | S–M |

### Phase 3 · Pages (each one: new design + its FIX items + its new features)

| Order | Page / feature | Wishlist ids | Size |
|---|---|---|---|
| 3.1 | Auth pages (Login, Signup, Verify, Forgot, Link Google, Accept Terms) | DS-14, DS-15 (eye), FIX-2 (6 boxes) | M |
| 3.2 | **Settings page (new)**: fields, categories on/off, low stock default, business profile + logo, theme picker, layout profiles + "link this device" | DATA-2/3/4 UI, DS-1/3, ACC-1/2 | L |
| 3.3 | **Home**: stat cards (smaller, pick your own), per-device table columns with sideways scroll, many more columns, low stock marker + filter, filter rework experiment | HOME-1…8, FIX-15/16 | L |
| 3.4 | Add / Edit Product: dynamic fields, tab strip, 1-column edit lists on phones, subcategory price prompt | FIX-6/7/11, DATA-5 | L |
| 3.5 | Account & security page, Sync Issues page | FIX-1 | M |
| 3.6 | **Market pages**: dashboard redo, detail (Sale History phone table, chart times, best sellers), start, new sale (+/− cart, inline +), edit sale; pick your stats; more stats; profit | MKT-1…5, FIX-8/9/10/12/13/14 | XL |
| 3.7 | **Setup wizard + device setup** (progress, skippable, video placeholders) | ACC-3, ACC-4, DS-10, DS-16 | L |
| 3.8 | **Notification bell** (in-app): sync problems flash red, setup nudges, low stock, announcements later | NOTIF-1…7 | M–L |
| 3.9 | **Excel export + import**, built in the app (AD-8): column matching, preview, problems list, duplicates, new categories, leftover column → custom field, undo. The old CSV endpoints (B-5, B-6) are deleted, not rewritten | IO-1, IO-2 (IO-3 AI later) | XL |
| 3.10 | Cache freshness + first full download + "not downloaded yet" offline states | DATA-6, KI-5 | M |

### Phase 4 · Apple
IOS-1 iPhone/iPad build + fixes · IOS-2 Sign in with Apple (backend + app) · IOS-6 safe areas / iOS swipe-back checks ·
Universal Links (also fixes C1 / KI-4) · IOS-4 App Store basics (privacy label, reviewer sign-in). **Apple Developer membership:
buy at the start of this phase** (Sign in with Apple, TestFlight and StoreKit need it; the yearly fee starts when you buy).

### Phase 5 · Business
| Order | Feature | Notes |
|---|---|---|
| 5.1 | **PAY research** (no code) | Current Apple + Google rules for: a server-run 3-month trial without a card, admin lifetime grants, our coupons vs Apple offer codes, cross-platform access (3.1.3(b)), Canadian sales tax, merchant of record for Windows. Result: a short decision doc |
| 5.2 | **Market mode access** | Server "market mode until" per account (trial / grant / coupon / Apple / Google / web), `/me/` carries it, server checks every market write (with the 7-day grace on sale time), app locks: start market + new sale, past markets view-only, nav rule PAY-9, offline grace PAY-7, refused sales kept |
| 5.3 | **Admin page (Windows only)** | "app admin" switch, authenticator unlock (15 min), stats, suspicious-activity alerts + email, announcements → bell |
| 5.4 | **Grants + coupons** | Lifetime grant to an email (applies at sign-up), one-use coupons (N months / lifetime), on iPhone the claim button opens Apple's code sheet |
| 5.5 | **Store purchases** | Apple StoreKit, Google Play Billing, web checkout for Windows; store notifications → our server; "managed through Apple" on other devices; easy cancel |
| 5.6 | **Square** (SQ-1…3) | Connect, incoming sales matched to products + running market, confirm / auto-accept confident matches |
| 5.7 | MKT-4 extra stats that need more data (venues, restock hints, dead stock) if not done in 3.6 | |

### Phase 6 · Tests
TEST-1 backend (pytest + pytest-django, real Postgres, every field at max / max + 1, rounding, auth attacks, every bug-log row;
Locust load tests on a local / test server, never the real one) · TEST-2 xUnit (the app's plain logic moved into a class library the
tests can load: services, stats builders, `FieldLimits`, `SkuRules`, `ProductListBuilder`, theme palette maths) · TEST-3 GitHub
checks (pull request can't merge until all pass) when the new repo exists, with G-c.

### Phase 7 · Publishing
P-1 domain · P-2 real email · P-3 production settings · K4 R2 storage · K5 old pattern files (matched by product, not SKU) ·
**real-account migration** (backup → dry run on a copy → migrate → check, together) · legal L1–L8 + App Store listing + lawyer
(payments, coupons, admin stats, Square questions added) · final feature videos (DS-16) · **TEST-4 Appium (you plan it)** ·
**WEB website** (videos from the finished app, help guides, Windows download).

---

## 4. Architecture decisions (cross-feature) — ⭐ = Claude's pick, waiting for your OK

**The backend rule above all of them (working rules §4, repeated by the user 2026-12-11):** the server hands out model data (one GET
per model, only its fields) and checks writes. Anything the app can work out from its cache (suggestions, sorting, stats, totals,
grouping, exports) is done in C#. New endpoints only for new models or writes that can't be done otherwise. The only server-side
calculations in the whole plan are the ones the app **can't** have the data for: the admin page's numbers across all users (5.3) and
the market mode access check (a security check, it must be on the server).

| # | Decision | ⭐ Pick | Why / the other option |
|---|---|---|---|
| **AD-1** | Where account settings live | New server tables: `AccountSettings` (data rules) + `BusinessProfile` (who you are + logo), one row each per account, cached on the phone like products | Putting them in `/me/` mixes sign-in with settings; one JSON blob is harder to validate |
| **AD-2** | Changing ACCOUNT settings offline | **Needs internet** ("Connect to the internet to change this. It changes it on all your devices."). Product edits stay offline-friendly as today | Rare, setup-time changes; queuing them offline creates hard conflicts (e.g. a field deleted while products using it are queued) |
| **AD-3** | Device settings | **Layout profiles** on the server (`LayoutProfile`: name + settings as JSON), linked devices share one; the phone remembers which profile it uses in its per-user cache file; changes save on the phone first and sync through the outbox (last change wins) | JSON here on purpose: new layout options never need a migration; they're preferences, not business data |
| **AD-4** | Product fields storage | **Built-in suggested fields = real columns** on Product (typed, fast, they have special powers: low stock, cost → profit). **Custom fields = one JSON column** `custom_values` on Product + a `FieldDefinition` table describing every field. Phone cache stores them as JSON text, like `CategoriesJson` today | Other option: a separate value table (one row per product per field): more joins, more code, harder offline. Details + open questions in `features/DATA-2-product-fields.md` |
| **AD-5** | Phone cache shape changes | `PRAGMA user_version` (a number SQLite keeps inside each cache file). Older → rebuild the cache from the server. **Before release** the rebuild may drop unsent changes (you allowed wiping local data); **from the first release on** every upgrade must keep the outbox | Needed now: SQLite would silently turn the text SKU `0009` into the number `9` in the old column |
| **AD-6** | Theme engine | Palette worked out in C# from one brand colour (simple HSL maths + the WCAG contrast formula), written as CSS variables on the page; saved in the layout profile | A CSS-only approach can't check contrast; a library would be code you can't read line by line |
| **AD-7** | Styling + components | Own Blazor components with their own CSS files (Blazor's per-component CSS) + one global `tokens.css`; Bootstrap removed page by page as each is rebuilt, gone by the end of Phase 3. Chart.js stays, coloured from the tokens | Keeping Bootstrap means fighting its styles forever; the 6,246-line `app.css` is replaced, not patched |
| **AD-8** | Excel | **Changed 2026-12-11 (backend rule):** built **in the app**. Export is made from the cache (works offline too); import is read and matched on the device. The server only gets what it truly can't avoid: saving many products in one request (a model write), because 2,000 single requests through the outbox would take ages. Library and the undo design get decided when 3.9 is planned | Was: built on the server with `openpyxl`. That's a calculation endpoint, against the rule |
| **AD-9** | Market mode access | One server table per account (`MarketModeAccess`: source, until (empty = lifetime), store ids); one decorator on every market write view; the app caches it with the 7-day grace | Each platform checking its own store would clash (P4 answer) |
| **AD-10** | Admin page | Compiled only into the Windows build (`#if WINDOWS`); `UserSecurity.is_app_admin`; authenticator codes with `pyotp`; a 15-minute admin unlock token; `/api/admin/...` endpoints | Decided with you (Q11) |
| **AD-11** | Notifications | Server `Notification` table (one user or everyone) + "read" marks; sync problems are made on the phone; **in-app only first**, push later if wanted (Q12, asked at 3.8) | Push needs Firebase + Apple + Windows services: big, and not needed for most messages |
| **AD-12** | Free trial | Run by our server: 90 days from account creation, no card, once per account. Confirmed or replaced in 5.1 | Store trials need a store subscription first (payment method on the store account) and give one trial per platform |
| **AD-13** | "Please update" | The app sends `X-App-Version` on every request; the server compares with `MIN_APP_VERSION` (empty = off) and answers 426 `app_update_required`; the app shows a full-screen update message and keeps the outbox | Built in P1-prep, so even the first published version has it |
| **AD-14** | Git | `main` = known-good; one branch per feature (`v2/...`); merge after your app test; Claude commits each step; asks before pushing / merging (working rules §6c) | Decided with you |

---

## 5. Where every wishlist item lands (coverage check)

| Wishlist ids | Phase / feature |
|---|---|
| FIX-1, FIX-3 | Phase 2 FIX-1 messages (+ every page in Phase 3) |
| FIX-2 | 3.1 (CodeInput) |
| FIX-4 | Done (F8c); your Phase 4 test |
| FIX-5, FIX-17, FIX-18 | DS-shell |
| FIX-6, FIX-7, FIX-11 | 3.4 (and DS-components for selects) |
| FIX-8, FIX-9, FIX-10, FIX-12, FIX-13, FIX-14 | 3.6 (FIX-12 reproduced by the seed data in P1-prep) |
| FIX-15, FIX-16 | DS-components (Dropdown) |
| DS-1…DS-21 | Phase 2 (DS-10 / DS-16 used in 3.7; final videos in Phase 7) |
| HOME-1…HOME-8 | 3.3 (data from DATA-2 / DATA-4) |
| MKT-1…MKT-5 | 3.6 (MKT-5 needs DATA-2 cost + a cost snapshot on sale lines); leftovers 5.7 |
| DATA-1 | Phase 1 |
| DATA-2 (all) | Phase 1 (data) + 3.2 / 3.4 (UI) |
| DATA-3 | DATA-4 (flags) + Phase 3 pages hide categories / subcategories |
| DATA-4 | Phase 1 (+ fixes KI-1 / B-4) |
| DATA-5 | 3.4 |
| DATA-6 | 3.10 |
| ACC-1, ACC-2 | DATA-4 (data) + 3.2 (UI) + DS-shell (top-left) |
| ACC-3, ACC-4 | 3.7 |
| ACC-5 | P1-prep |
| ACC-6 | P1-prep |
| IO-1, IO-2 | 3.9 · IO-3 AI: after launch, if ever |
| NOTIF-1…7 | 3.8 (NOTIF-3 / NOTIF-5 content arrives with 5.2 / 5.3) |
| ADMIN-1…5 | 5.3, 5.4 |
| PAY-1…10 | 5.1, 5.2, 5.4, 5.5 |
| SQ-1…3 | 5.6 |
| IOS-1, IOS-2, IOS-4, IOS-6 | Phase 4 (+ the smoke test track) |
| IOS-3 | 5.5 (Apple purchases) |
| IOS-5 | Only if notifications get push (AD-11, asked at 3.8) |
| TEST-1…3 | Phase 6 · TEST-4 Phase 7 |
| WEB-1…3 | Phase 7 |
| `04-carried-over.md` items | Phase 0 (Phase 4 tests, A-11) · P1-prep (B-2, B-3) · DATA-4 (KI-1) · 3.9 (B-5, B-6) · 3.10 (KI-5) · Phase 4 (C1) · Phase 7 (K4, K5, P-1…3, L1–L8, C7, C8) |
| Part D ideas (barcode scanning, quick sale grid, stock history, bulk edit, duplicate, undo toast, demo inventory, text size, value chart, sales tax, receipts) | **Not scheduled yet.** Each one, if you want it, gets an id and a spot (most fit 3.3 / 3.4 / 3.6) |

---

## 6. Biggest risks and how the plan handles them

| Risk | Handling |
|---|---|
| Custom fields touch everything (C-new-1) | Planned right after SKU, on its own branch, with extra planning before code; pages rebuilt afterwards |
| Rebuilding pages breaks things that work today | One page per branch, your app test before merge; the old page stays until the new one passes |
| iPhone surprises found late | Smoke test the week the Mac arrives; every iOS difference goes in the bug log; DS rules include iOS safe areas |
| Store rules on trials / grants / coupons | 5.1 research before any payment code; server-side access model works whatever the answer |
| Real account migration (production) | Every migration written properly even though dev data can be wiped; dry run on a copy of production first, backup, together |
| Design drifting into "AI look" | Mockups you pick, our own design skill, the "never again" rules, Claude seeing the real app while building |
| Scope keeps growing | New ideas go into the wishlist with an id and land in a phase; the loop above never skips the plan step |

---

## 7. What happens next

1. **You:** read this file + `features/P1-prep.md` + `features/DATA-1-optional-sku.md`; OK them or change them. Also look at the
   AD-1…AD-14 picks (especially AD-2, AD-3, AD-4).
2. **You (Phase 0):** the Phase 4 checklist tests, whenever convenient; and OK to merge `baseline/security-audit-done` into `main`.
3. **Claude:** P1-prep on branch `v2/p1-prep`, step by step.
