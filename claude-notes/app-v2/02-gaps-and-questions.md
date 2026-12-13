# 02 · Gaps, questions and suggestions

*Written 2026-12-11 after reading the wishlist (`01-wishlist.md`) against the code and the older notes. No code was changed.*

**How to answer:** reply with the question number and your answer, in any order ("Q3: fixed list", "Q9: your pick").
Every question has **Claude's pick**, so "your pick" is always a valid answer. The ⭐ **Top 8** block the full plan the most.

---

## Answers so far (2026-12-11, round 1)

| Q | Answer (user's words, tidied) | What it means for the plan |
|---|---|---|
| Q1 | Yes, this is the main plan now. Keep every concern and test idea the old roadmap raised. | Collected in `04-carried-over.md` |
| Q2 | **Apple is the main platform and gets published FIRST.** Development waits on a MacBook + the Apple developer membership. Plan for Apple now; Apple features come before the Appium suite and the website. | New group **IOS** in the wishlist. "Sign in with Apple" becomes required (Apple asks for it when Google sign-in is offered) |
| Q3 | **People create their own fields,** plus default fields and a set of suggested ones. Must hook into import. A great marketing point ("fits any business") but a big job (full create / edit / delete): plan it properly, not quickly. | DATA-2 rewritten: default + suggested + custom fields. Import can turn a leftover column into a new custom field |
| Q4 | **SKU = a plain text value.** Only rules: unique, and a max length. All-number SKUs suggest max + 1 like today; text SKUs like `sku00001` suggest `sku00002` (break the text apart) if we can. | Claude's calls: max 50 characters, trimmed (app-wide rule), "unique" = the exact same text. Suggest: see DATA-1a |
| Q5 | **Account settings = things about the data** (SKU on/off, subcategories, which extra fields), saved on the server, applied at every sign-in. **Device settings** = theme, table headers, page layouts. Also saved on the server so a new machine can "link to this device" and match it. User likes more fields on Windows than on the phone. | Device settings become **layout profiles** on the server. Follow-up → Q27 |
| Q8 | "Give me what you suggest." Each business usually has a main brand colour, and setting the account up in that colour always looks good, so maybe a colour wheel. | Claude's proposal below (Q8 answer) |
| Q9 | Confused by the question: the cache keeps auth + subscription, pages are blocked, the server refuses requests without the right credentials, so how could anyone get past the lock? | Re-asked more clearly below (Q9 again) |
| Q11 | Likes the convenience of an admin page in the app; asked what Claude really thinks. | Claude's answer below (Q11 answer) |
| P2 | **Tests come after the main changes**, once backend + app are in place. **Every bug found along the way gets written down** so a test can be written for it later. | New running log `05-bug-and-test-log.md` |
| P4 | Wants free promotions for new users first, charging later without it feeling mean; worried that three platforms' subscriptions will clash. | Claude's answer below (P4 answer) |
| P1, P3, P5 | Agreed with Claude. | FIX-2 → six digit boxes / neutral placeholder; DS-15 → eye button; motion budget kept |
| Skills | Write them down; remind the user to install them when the UI refactor starts. | Reminder in `README.md` + `03` |

**Still open:** Q6 (mostly answered by Q5), Q7, Q9 (again, below), Q10, Q27 (new). Q12–Q26 only affect single features: they can be
answered now or when that feature gets planned. None of them block the overall plan.

## Answers, round 2 (2026-12-11)

| Q | Answer | What it means |
|---|---|---|
| Q6 | Agreed: a reinstall counts as a new device. | ACC-4 |
| Q7 | Agreed: top-left = business name + logo when set, else display name. More than one person per business: "potentially", but at most markets people share one device. | **No team accounts planned.** One account = one business; a helper uses the same device. The data model stays "one owner" but nothing should make teams impossible later |
| Q10 | Coupons last any number of months or lifetime. **One code = one person = one use, never shared.** A coupon given to an email with no account applies automatically at sign-up (when the owner ticks that). | ADMIN-4. No multi-use codes |
| Q8 | Agreed with Claude's theme proposal. | DS-1 |
| Q9 | Agreed: 7-day offline grace; **market data is never lost**, they just have to renew. After it ends, **past markets are viewable but not editable** (that nudges people to renew). | PAY-7 decided |
| Q11 | Agreed: admin page **only in the Windows build**, unlocked with an authenticator app (+ the narrow "app admin" switch). | ADMIN-1 decided |
| Q27 | Agreed: linked devices stay matched through shared layout profiles. | DATA-4 |

### Q8 answer: Claude's theme proposal
- **"Your brand colour" is the main control.** The person picks ONE colour: from a colour wheel, from 8 ready-made swatches (one tap),
  or ⭐ **pulled from their uploaded logo** (ACC-2). The app builds the whole palette from that one colour.
- **How the palette is built:** the picked colour is the accent (darkened just enough to be readable on buttons). Backgrounds, cards
  and borders are very light tints of the same colour (that's what makes it look pastel and cosy). Text is a dark neutral with a
  hint of the same colour. **Success / warning / danger stay fixed** (soft green / amber / red tuned to sit nicely with pastels), so
  red always means "problem" whatever the theme. Colours that would be unreadable are nudged automatically (contrast check).
- **Light and dark** versions come from the same colour, so dark mode is free once this works.
- **The default theme** (what everyone sees at sign-up) is one hand-tuned swatch. Claude will mock up 2–3 candidates (e.g. a dusty
  periwinkle, a muted sage, a refined version of today's coral) side by side in the DS stage for you to pick.
- Why not a free colour wheel alone: without the rules above, free-picked palettes come out clashing or unreadable. With them, any
  pick still looks designed.

### Q9 again: the subscription question, asked more clearly
You're right that **nobody can get past the lock**: the server refuses market requests without a subscription and the app hides
the pages. My question is about **honest people at a market with no signal**:

> Your subscription renews on the 15th. On the 15th you're at a market with no internet. The app only knows "active until the 15th".
> You keep selling. On the 16th you get signal and the sales sync. **Does the server accept them?**

If it refuses, a real person loses a day of sales. *Claude's pick:*
- The app keeps market mode working offline for **up to 7 days past the end date it last saw** ("grace"), with a gentle banner.
- The server accepts any sale whose sale time is inside the subscription **+ 7 days**. Sale times already can't be set more than 7
  days back (F3d), so this can't be stretched further.
- If a sale is ever refused, it is **never deleted**: it waits in Sync Issues with "Renew market mode to save these sales".

And the other half (not answered yet): **when market mode ends, can people still LOOK at their past markets and stats?**
*Claude's pick:* yes, read-only. Only starting markets and recording sales is locked.

### Q11 answer: the admin page
I don't completely disagree. An admin page inside the app can be safe. What made me nervous was two things:
1. **The account on your phone having full superuser power** (audit A-11). If the phone is lost or its sign-in leaks, whoever has it
   can do anything to any user.
2. **Apple review:** Apple's rules say an app can't contain hidden features (guideline 2.3.1). An admin screen only you can see
   could be read that way, and Apple is the platform you publish first.

**What I suggest instead (keeps the convenience):**
- The admin page lives in the app, but **only in the Windows build** (the code is left out of the Apple and Android builds). You'd
  mostly use it on your PC anyway, and the Windows version comes from your own website, so no store reviews it.
- Your account gets a **narrow "app admin" switch** (not Django superuser). It opens only the admin endpoints: stats, coupons,
  announcements, alerts. Nothing that edits or deletes people's data. Heavy database work stays in Django admin with the separate
  staff account.
- Opening the admin page asks for a **6-digit code from an authenticator app** (Google Authenticator, Authy, …) and unlocks admin for
  15 minutes on that device. This replaces the `.env` password: same effort for you, but a typed password never changes and can be
  watched or logged, while the code changes every 30 seconds and its secret never leaves your authenticator.
- Every admin action is logged; wrong codes email you.
- Later, if you want stats on your phone: a read-only web page, not the store app.

### P4 answer: promotions, and how 3 platforms share one subscription
**They don't clash, because our server keeps the one answer.**

```
Apple in-app purchase ─┐
Google Play billing ───┤──►  our server: "market mode until 2027-06-01 (bought through Apple)"  ──►  every device asks the server
Web checkout (Windows) ┤
Our coupons / grants ──┘
```

Each store tells our server when someone pays, renews or cancels (they all send automatic notifications). A person pays in ONE place;
every other device just sees "market mode on". If they're already subscribed through Apple, the Android / Windows app shows "You
have market mode through Apple" instead of a Buy button, and says to manage or cancel it there.

**Promotions without it feeling mean later. Claude's pick:**
1. **At launch, market mode is free for everyone as "early access", and the app says so from day one** (setup, market dashboard):
   "Market mode is free during early access. When paid plans start we'll give you at least 30 days' notice, and early access members
   get [e.g. 12 months free]." Nobody feels tricked because they were told upfront, and they get rewarded for being early. Nothing is
   sold yet, so no store rules apply and no payments need building before you have users.
2. **When payments start:** each store's own subscription, with the store's own **free trial** for new users (Apple and Google both
   have this built in). Early access members get their free months **granted by our server automatically**: no codes, works on every
   platform. (To double-check against Apple's rules in the PAY research step: this kind of grandfathering is common.)
3. **Coupons:** our own codes (made on the admin page) work on Android, Windows and the website. **On iPhone, the "claim coupon"
   button opens Apple's own code sheet**, using Apple offer codes that you create in Apple's dashboard (the admin page can store
   them and send one to an email). Either way the person never types a card into our app; Apple and Google may ask for a payment
   method on the store account for trials.

---

## Part A · What I found in the project that changes the plan

**A1. The old roadmap says "nothing else is planned".** On 2026-11-28 you trimmed `roadmap-to-launch.md` to files + legal only and
removed the admin dashboard, Square, Apple/iOS and the testing phase on purpose. This wishlist brings all of those back. → Q1.

**A2. SKU is wired in deep, but products already have ids.** Quick count: SKU appears ~220 times in the app and ~80 times in the API
views and serializers. In the database `Product.sku` is a whole number, **required**, ≥ 0 and **unique per account**. Two history
tables also store it as a whole number: `SaleItem.product_sku_snapshot` and `StockSnapshot.product_sku_snapshot` (the SKU at the
time of the sale / market start). The good news: sales, cart lines and snapshots already link to the product by **id**, so most of
the work is display, search, the "next SKU" suggestion, uniqueness, and those two snapshot columns. The old K5 plan (import old
pattern files "by SKU") would need to match by something else.

**A3. Themes have half a foundation already.** `app.css` is one 6,246-line file with ~88 different colour values, but it also has
about 700 uses of colour variables (`var(--accent)` etc.) defined at the top. So themes = shrink to a small set of colour "tokens",
replace every hard-coded colour with a token, then a theme is just a different set of token values. It's still a full rewrite of
the stylesheet, which fits the "refactor everything" plan. Big pages to redo: Add Product (1,185 lines), Market Detail (1,073),
Edit Product (931), Account (733), Home (694).

**A4. Settings live on the phone, shared by every account.** `AppSettings.json` is one file per device (that's KI-1). The new
features need settings in **three places**: the account (on the server, the same on every device), the device (this phone only), and
"this person on this device". There's no server table for account settings yet, and **no Settings page in the app** at all (the
`UseCategories` / `UseSubcategories` flags exist but nothing reads them). → Q5.

**A5. Some wishlist items are already done.**
- FIX-4 (username capitals): done in F8c, sign-in also accepts the email. Waiting on your test.
- FIX-1/FIX-3 (friendly errors) has its groundwork: since F5d every API error carries a short `code` (`not_found`, `throttled`,
  `server_error`…), so the app can turn codes into friendly sentences in ONE place instead of showing "HTTP 404".
- ADMIN-3 (suspicious activity) has its groundwork: the `AuthEvent` log already flags `needs_attention` events.
- The 6-digit code box shows `123456`, not `000000` (FIX-2 still stands, see P1).

**A6. The chart time bug (FIX-12): I couldn't find it by reading.** Both hourly charts sort by the hour as a **number** (0–23), and
Sale History sorts by the real time. My best guess: a market that runs **past midnight** (6 PM → 1 AM) shows 12 AM and 1 AM *first*,
because 0 and 1 come before 18. → Q16.

**A7. Your current admin idea clashes with a security decision.** In the audit (finding A-11) we decided the account you use in the
app must **not** be a superuser; admin work uses a separate staff-only account. The wishlist's "superuser on my account + an extra
password" undoes that. → Q11.

**A8. Prices max out at $9,999.99.** `Product.price` has 6 digits (`max_digits=6`). Imports with a bigger price would fail. Fine
for markets, but "cost to make" and import need to know. Sale totals go up to $999,999.99.

**A9. "Patterns" are crochet-specific.** Pattern notes and pattern files are built into every product. If the app is for any small
business (business type, ACC-2), patterns, description and photo should probably become optional fields too (DATA-2). → Q3.

**A10. Offline is the hidden question in almost every feature.** Today everything works offline (cache + outbox). Each new feature
must say what happens offline. The biggest one: **the subscription check must never lock someone out mid-market with no Wi-Fi.**
Import is probably online-only (thousands of rows through the outbox would be slow). Settings changed offline need to sync later.

**A11. Tests: there's a head start.** `audit/retest/` has 12 Python scripts (auth, Google, races, volume, logs…) and
`audit/05-suggested-tests.md` lists hundreds of test ideas. They aren't a proper test suite yet (scripts against a live server,
not `manage.py test` / pytest), but they convert well.

---

## Part B · Questions

### ⭐ Top 8 (these shape the whole plan)

**Q1. Does this replace the old "only files + legal" roadmap, and where do the old open items go?**
Still open: your Phase 4 app tests, K4 (R2 storage, deploy time), K5 (old pattern files), legal L1–L8, KI-1…KI-5.
*Claude's pick:* yes, this folder becomes the main plan. Phase 4 tests first (they test code that the v2 work will build on),
K4 + legal stay at the end (they're publish-time steps), KI-1 merges into DATA-4, KI-5 into DATA-6.

**Q2. Which platforms at launch: Windows + Android only, or Apple too?**
Apple changes a lot: Apple payments (PAY-2), "Sign in with Apple" (Apple requires it when Google sign-in is offered), a Mac to build
on (A12 is parked for that reason), and Appium on iOS.
*Claude's pick:* launch on Windows + Android, plan the data and payments so Apple can be added without rework.

**Q3. Optional fields: a fixed list we build, or fields people create themselves?**
- **(a) Fixed list** (low stock, cost, created at, colour, size, maybe barcode, weight, materials…): each field has a real type, so
  stats, sorting, filters and profit work properly. Simple to build and test.
- **(b) Custom fields** (people name their own, pick text / number / yes-no): far more flexible, and import could keep the extra
  columns instead of throwing them away. Harder: stats can't understand them, and the table / filters / export must cope with fields
  we don't know in advance.
- **(c) Both:** the fixed list now, plus a few custom text fields later.
*Claude's pick:* (c). Build the fixed list first and design the settings so custom fields can be added later. Also: should
description, photo and patterns become optional fields in the same list (A9)? Claude's pick: yes.

**Q4. The rules for the new SKU.**
- (a) Still unique per account when filled in? *Pick: yes.*
- (b) Do capitals matter (`SK001` and `sk001` the same SKU)? *Pick: they're the same (no near-duplicates), but saved as typed.*
- (c) Max length? *Pick: 50 characters, letters / numbers / `-` / `_` / `.` / spaces inside.*
- (d) Leading zeros: `0001` and `1` are different SKUs (they're text now). *Pick: different, and the suggestion keeps the zeros:
  `0009` → `0010`.*
- (e) Mixed styles (`SK-0012`, `HAT-3`, `77`): what does "suggest next" use? *Pick: the style of the most recently added product
  (its prefix and zero padding), then the highest number with that prefix + 1.*
- (f) Turning SKUs off: hide them but keep them, so turning them back on brings them back? *Pick: yes, keep.*

**Q5. Where does each setting live?** *Claude's pick (correct anything):*

| Setting | Lives on | Why |
|---|---|---|
| Fields on/off, SKU on/off, categories / subcategories on/off, low stock default, business name / logo / type, display name | **Account** (server) | They describe the business's data, so every device must agree |
| Table columns, stat cards shown, sort, page size, show out of stock / discontinued | **This person on this device** | You said phone and tablet differ |
| Theme | **This person on this device**, with "copy from another device" | You described picking it in device setup. → Q8 asks if you'd rather have one theme everywhere |
| Search text, category filter | Memory only (as today) | Reset when the app closes |

To make "copy from another device" (ACC-4) work, device settings also have to be saved on the server, tied to the account + a device
id. Signing out never mixes two people's settings (fixes KI-1).

**Q8. Themes: presets, a colour wheel, or both? Dark mode?**
*Claude's pick:* 6–8 hand-made pastel presets (the professional default first), each with a light and a dark version, plus "make my
own" from one picked colour, where the app builds the rest of the palette and blocks colours with unreadable contrast. Pure colour
wheels tend to produce ugly or unreadable themes, and hand-made presets are what make it look designed.

**Q9. The subscription: what exactly is locked, and what happens when it ends?**
- (a) Locked: starting a market and recording sales. Viewing past markets and stats after it ends? *Pick: past markets stay
  viewable (read-only). Taking someone's history away feels hostile.*
- (b) Offline at a market: *Pick: the app trusts the last known subscription for up to 7 days offline. Never block a sale mid-market.*
- (c) Monthly only, or also yearly (cheaper per month)? *Pick: both.*
- (d) A free trial for everyone, separate from coupons? *Pick: your call. Coupons may cover it.*

**Q11. The admin page: where does it live, and how is it locked?**
- **(a) In the app,** on your normal account + `.env` password (your idea). Problem: it undoes the A-11 decision, and the admin
  screens ship inside the public app.
- **(b) Web pages on the Django backend** at the secret `ADMIN_URL`, signed in with your separate staff-only account plus an
  **authenticator-app code** (TOTP: the 6-digit code from Google Authenticator / Authy) instead of a shared password. It's only you,
  on a computer, so it doesn't need to be in the phone app.
*Claude's pick:* (b). A password in `.env` is one more secret that can leak; an authenticator code changes every 30 seconds. This is
**new** backend pages for the API project, not the old web app (that rule stays).

### Account, device, setup

**Q6. What counts as a "new device"?** *Pick:* a device where this account has never finished device setup. A reinstall counts as
new (phones wipe app data on uninstall). "Copy from another device" copies theme + table columns + stat cards.

**Q7. Display name vs business name: what shows top-left?** Is the display name the *person* ("Jayden") and the business name the
*shop* ("Vividly Hooked")? *Pick:* top-left shows the business name + logo when set, otherwise the display name. Follow-up: will a
business ever have **more than one person** (a helper running the till at a market, each with their own sign-in)? Not for now, but
if "ever", the data model should leave room for it.

**Q23. Business type: what would it do?** *Pick:* a short list (handmade / crafts, clothing, food, art, resale, other) used only to
pre-tick sensible fields in setup (crafts → patterns on, clothing → size + colour on). Not shown anywhere else.

**Q18. Who makes the feature videos, and where do they live?** Videos make the app download bigger, and online-only videos break
offline. *Pick:* short silent looping clips (3–8 s, a few hundred KB each), recorded from the finished app, shipped inside the app.
They're made near the end, once screens stop changing; placeholders until then.

### Inventory page

**Q19. Swipe gestures vs the sideways-scrolling table.** If swiping left/right changes page, it fights with scrolling a wide table
sideways. *Pick:* only "swipe from the very edge of the screen to go back" (like iPhone; Android already has its own back gesture),
no swiping between tabs. Want swipe-between-tabs anyway?

**Q25. Low stock: one number for everything, or per product?** *Pick:* one account default (e.g. 3) that each product can override.

**HOME-6 filter ideas (Claude, free rein):** one row on phones: a search box + a single "Filters" button with a count badge, opening a
bottom sheet with: category chips, a price range slider (min–max), stock status chips (in stock / low / out), discontinued yes/no,
sort. Desktop keeps them inline. Tell me if you want to try it, or leave filters as they are for now.

### Market mode

**Q26. Profit history: snapshot the cost?** If someone changes "cost to make" later, should old markets' profit change too?
*Pick:* no. Each sale line stores the cost at the time of the sale (like it already does with the price). The catch: sales made
before the cost field was turned on have no cost, so profit is only shown for sales that have one (marked clearly).

**MKT-4 stat ideas (pick any; ⭐ = Claude's favourites):**
- ⭐ **Sell-through:** % of the stock you brought that sold, per product and per market.
- ⭐ **Restock hints:** "You sold out of Bunny at 3 of your last 4 markets: bring more."
- ⭐ **Dead stock:** products that didn't sell in your last N markets.
- ⭐ **Venues:** a "venue" field on a market, so you can compare the same market over time and venues against each other.
- ⭐ **Versus last time:** every headline number with a small up / down vs your previous market.
- Average basket: items per sale and money per sale.
- Revenue per hour open; best hour; best day of the week.
- Bought together: products that often appear in the same sale.
- Customer type per product (who buys what).
- Discount and tip totals, and how often discounts are given.
- Expenses as a % of revenue; profit after expenses (+ cost to make).
- Per product: average sold per market, average revenue per market, best market for it (MKT-3).
- Revenue goal for a market with a progress bar.

### Import and export

**Q13. Import details.**
- (a) Online only? *Pick: yes. The sheet is checked and saved on the server in one go.*
- (b) A row matches an existing product (same SKU, or same name if no SKU): update it, skip it, or add a duplicate? *Pick: the
  person chooses once per import, default "update".*
- (c) A "Category" column with text: create the missing categories automatically? *Pick: yes, shown in the preview first.*
- (d) Files: .xlsx and .csv; Google Sheets via "download as .xlsx". Several sheets in one file: pick one. *Pick: yes.*
- (e) **Undo an import** (removes everything that import added)? *Pick: yes, within 24 hours. A bad import of 2,000 rows is
  otherwise a nightmare.*

**IO-3 AI import, Claude's view:** "smart matching" first: a list of known names for each field (`ProductName`, `Item`, `Title` →
Name; `id`, `Item #`, `Code` → SKU; `Qty`, `On hand` → Stock…) plus spelling-tolerant matching. That covers most sheets, for free,
offline, and private. AI later as an optional "suggest matches" button that sends only the header names and ~5 sample rows. Sending
whole customer sheets to an AI company costs money per import and has to be in the Privacy Policy, with consent.

**Q14. Export details.** Products only, or also categories / markets / sales as extra sheets? *Pick:* products sheet + a categories
sheet; market and sales history as an optional second export. Keep CSV as an option too.

### Notifications, admin, coupons

**Q12. Notifications: inside the app only, or real push notifications to the phone?** Push (shows on the lock screen) needs Firebase
for Android, Apple's service for iOS, Windows' own service. *Pick:* in-app bell first; push later, only for things worth
interrupting someone for (subscription ending, planned downtime).

**Q10. Coupons.**
- (a) Types: 1 month, 1 year, lifetime, "N months". *Pick: any number of months + lifetime.*
- (b) One code for one person, or one code for many people (e.g. `MARKET2027` for the first 100)? *Pick: both kinds, with a max uses
  count and an expiry date.*
- (c) Giving a coupon to an email that has **no account yet**: it waits and applies when that email signs up? *Pick: yes.*
- ⚠️ See P4: Apple and Google limit what our own coupons can do inside their apps.

**Q24. What "suspicious" means for alerts (ADMIN-3)?** *Pick:* many failed sign-ins on one account or from one place, many accounts
from one place in a short time, rate limits being hit a lot, any server crash (500), someone poking admin URLs. Alerts go to the
admin dashboard + an email to you.

### Square

**Q15. Square details.**
- (a) Do Square sales only go into a **running market** (matched by time), or can they arrive with no market running? *Pick: matched
  to the market that was running at that time; otherwise they wait in an "unassigned sales" list.*
- (b) Should connecting Square also offer to **import the Square item list** as products (another way in, like IO-2)? *Pick: yes,
  later.*
- (c) Confirm every sale, or only the ones where the product guess isn't confident? *Pick: confident matches go in automatically
  (undo-able); unsure ones wait for a tap.*

### Smaller ones

**Q16. The chart time bug:** which screen, and did that market run past midnight? A screenshot helps (see A6).

**Q17. Friendly error wording:** should I write the full list of sentences (every error code → a sentence) for you to approve, the
way `limits-table.md` works? *Pick:* yes.

**Q20. Design taste:** name 2–3 apps (any kind) whose look you like, and any you dislike. And the app's name: is it decided (the
RandomThoughts list: Vennitity, Kinetic Stock, MetricPulse, DewTrack)? The name and logo shape the default theme.
> **Answered 2026-12-13:** no single favourite app, but follow **Apple's design guidance** (Human Interface Guidelines). **Nothing
> fancy:** no glass / frosted blur, no glossy backgrounds, no loud gradients anywhere. The goal is an app that **feels alive**, and
> the **small details** matter most. **No name yet** (ignore it for now). **Logo:** today's PNG, redrawn as a real, polished SVG,
> plus a better app icon. **Default theme:** Claude suggests one, the user takes it; expect lots of back and forth.

**Q21. French in the app?** The legal documents already exist in French (Quebec law). Selling in Quebec usually means the app
itself in French too. *Pick:* plan for it (all text in one place so it can be translated), build English first.

**Q22. Test tools:** you said free rein except xUnit for the app. Claude's call: **pytest + pytest-django** for the backend, a real
Postgres in the tests (same as production), **Locust** for the "1,000 requests at once" load tests, run against a local or test
server, never the real one. For xUnit, the app's plain logic (services, stats builders, FieldLimits, ProductListBuilder) moves into a
separate class library the tests can load, because a MAUI app project is awkward to test directly. OK?

---

## Part C · Push-back (things I'd do differently)

**P1. The fake-length code box (FIX-2) wouldn't stop bots.** Bots never look at the screen; they call the API directly, and the API
answers the same way whatever the box shows. What actually protects the code already exists: 5 tries per code, 10 codes a day per
account, a pause after 10 wrong codes, warning emails. A bot gets roughly 50 guesses a day out of 1,000,000 combinations. A box that
hints at 7 characters would mostly confuse real people. *Suggestion:* six separate digit boxes (the modern standard, supports paste
and auto-fill from email/SMS), or a neutral "Enter code" placeholder. If you want stronger codes, make them 8 characters; that's a
real change on the server.

**P2. Tests before the SKU change, not after.** You want DATA-1 first because it's risky. The safest version of that: write the
backend tests for products, sales and stock **first** (TEST-1, products part), then change SKU, then run them. That's the safety net
that catches what the SKU change breaks.

**P3. Showing the last typed password letter (DS-15).** Doing it ourselves means keeping the password in a normal text box and hiding
it by hand, which breaks password managers, auto-fill and screen readers. Android already does this on its own when the person turns
on "Show passwords" in system settings. *Suggestion:* an eye button to show / hide, plus the live rules (DS-14).

**P4. Subscriptions and coupons: the store rules (needs real research in its own step).**
- **Good news on PAY-4:** Apple and Google already work the way you want. Cancelling stops the *next* payment and you keep access
  until the end of the period you paid for.
- **Coupons inside the Apple app:** Apple's rules say iOS apps can't unlock features with their own codes; developer forum reports
  show product-key style unlocks being rejected. The "multiplatform" rule (3.1.3(b)) lets an app honour a subscription bought
  elsewhere **only if it's also sold through Apple in-app purchases**. Apple and Google each have their own offer/promo codes. Our
  own coupons are safest on Windows and Android, and may need Apple's offer codes on iOS.
- **Windows:** no store in our setup, so payment goes through a web checkout (Stripe, or a "merchant of record" like Paddle that also
  handles Canadian sales tax for you).
- **One source of truth:** our server keeps an "entitlement" per account (market mode on until date X, or lifetime), fed by Apple,
  Google, the web checkout and coupons. A service like RevenueCat does this bookkeeping for a fee once revenue grows; doing it
  ourselves is possible but a big job.
- The lawyer review (L8) was planned "before taking payments".

**P5. Video and motion: a budget.** "Every button animates" + page transitions + skeletons + theme fades can make the app feel
slow if each one takes 400 ms. Rule of thumb in `03`: taps answer in under 100 ms, most motion 150–250 ms, only big moments
(finishing setup, completing a sale) get a longer, bigger animation.

---

## Part D · New feature ideas (💡, take or leave)

| Idea | Why |
|---|---|
| **Barcode / QR scanning** with the camera: find a product, add to cart, fill the SKU | Huge speed-up at a busy market table |
| **Quick sale grid:** big tiles of your top products, one tap = into the cart | Faster than searching mid-rush |
| **Stock history:** every stock change with when and why (sale, edit, import) | Answers "where did my stock go?" |
| **Bulk edit:** select rows → change price / category / discontinue together | Needed once imports bring hundreds of products |
| **Duplicate product** button | Variants (sizes, colours) are made by copying |
| **Undo toast** after deleting something | Kinder than "are you sure?" popups, and fits the motion goals |
| **Demo inventory** in setup ("try it with sample products") | People see the app working before typing anything |
| **Text size / accessibility setting** | Pastel themes are easy to get low-contrast; some users need bigger text |
| **Inventory value over time** chart | A nice home-page stat card |
| **Sales tax at checkout** (GST/HST) | Some sellers need it on receipts / totals |
| **Email or QR receipt** for a customer | Common request at markets; later |

---

## Part E · New questions added later

**Q27. "Link to this device": stay matched, or copy once?** (from your Q5 answer)
- **(a) Stay matched:** devices share one **layout profile** (e.g. "Desktop", "Phone"). Change the columns on your PC and your
  laptop follows. "Unlink" makes a separate copy.
- **(b) Copy once:** the new device starts as a copy and changes separately from then on.
*Claude's pick:* (a). It's what "link" sounds like, and profiles make it easy: a new phone picks "Phone" and is done. Each profile
is saved on the server and cached on the device, so it works offline.

### Round 3 (2026-12-11): the last big ones before the plan

**Q28. Is there REAL data anywhere that must survive v2?** (Your own shop's products / sales on the old Render + Neon database, or
anything else that isn't test data.) If everything is test data, v2 can change the database freely and every phone just rebuilds its
cache. If real data exists, every change (SKU → text, custom fields, settings) needs a careful migration with a backup and a dry run.
*Claude's pick:* treat the old account's data as real (K5 already plans to bring its pattern files over), so migrations are written
properly either way.

**Q29. What has to be in the FIRST public release, and what can come after?** This decides the order more than anything.
*Claude's pick:*
- **Launch (Apple first):** DATA-1 SKU, DATA-4 settings, DATA-2 fields (incl. custom), the full UI revamp + themes, setup wizard +
  device setup, Excel export + import (no AI), notification bell (in-app), Sign in with Apple, a force-update screen (C-new-2 below),
  market mode free as early access, the admin page (stats + alerts; coupons can wait), publishing steps (domain, email, legal, store).
- **After launch:** payments + coupons (PAY, ADMIN-4), more market stats (MKT-4), Square (SQ), push notifications, AI import.
- **Before publishing, at the very end:** the test suites, GitHub checks, then Appium; website alongside.

**Q30. Is everything except market mode free forever?** Some new features could fit either side: Square (it's about sales, so it
could sit with market mode), custom fields, import, themes, advanced stats. *Claude's pick:* market mode + Square + advanced market
stats are the paid side; everything about inventory (fields, import / export, themes, setup) stays free, because that's what makes
people move in.

**Q31. The app's name, before any Apple work.** Today the server says `UNNAMEDAPP`, the Windows title says
`Blazor_Maui_Inventory_webapp`, and the app id is `com.companyname.blazor_maui_inventory_webapp`. The **app id (bundle id) can never
change** once it's on the App Store or Google Play, and the name feeds the logo, the default theme, the domain (R3) and the sign-in
link scheme (`vividlyhooked://`). It doesn't need deciding today, but before the DS stage and before any store setup.

**Q32. French: plan for translation during the UI refactor?** (was Q21) The refactor touches every sentence in the app anyway. If the
app will ever be in French, putting all text in one place (resource files) **during** the refactor costs little; doing it afterwards
means going through every page a second time. *Claude's pick:* yes, English only for now, but every sentence goes through one place.

**Q33. When do you expect the Mac?** Apple is first, but iPhone has its own quirks (its web view differs from Windows / Android in
animations, file picking, downloads, Google sign-in). The longer we build without testing on iPhone, the more surprises at the end.
*Claude's pick:* get it before the UI revamp is finished. A rented cloud Mac is an option for early checks.

**Q34. Working mode for v2.** The rules today: Claude applies changes directly but still sends every snippet with what / where / why,
in small steps with mini tests. v2 touches nearly every file (the UI refactor alone rewrites ~13,000 lines of pages and a 6,000-line
stylesheet). *Claude's pick:* same small steps and mini tests, but for big rewrites (whole pages, the stylesheet) Claude explains the
new structure in the flow doc and walks through the important parts, instead of pasting every line as a snippet. Your call: this
is your learning, and the "be able to rewrite every line" rule stays.

*(Add new questions here as they come up.)*

### Round 3 answers (2026-12-11)

| Q | Answer | What it means |
|---|---|---|
| Q28 | ONE real account lives on the production Neon database (Claude has no access yet). **Everything on the local machine can be wiped.** Claude makes a new dev account full of realistic data so every page and stat can be seen working. Migrating the real account happens at production time, together, with a backup first. | Dev migrations can be simple (wipe + reseed). A **seed command** (realistic products, categories, markets, sales) is an early task. A real-data migration + dry run belongs to the publishing steps |
| Q29 | **Everything on the wishlist ships in the first release.** No rush: 6 months to a year of building before the Apple release. Competition is tough and a half-built app won't get chosen. | No "launch subset". Order is only about dependencies and risk |
| Q30 | Agreed: only market mode (+ Square, advanced market stats) is paid; once it ends, only *changes* to markets are blocked. **Plus a nav rule:** if the subscription ended with a market still running, the "current market" and "new sale" shortcuts disappear from the nav; only "Market" stays. | PAY-9 |
| Q31 | Not decided: "unnamed app" is fine. A designer is making the logo and SVGs; name chosen later. No rush to publish. | The design system must take a brand colour + logo later without rework. Default theme picked once the logo exists (or a placeholder until then) |
| Q32 | English for now. | |
| Q33 | Mac in about 2–3 weeks. Asked when to buy the Apple membership, and about Mac-free workarounds. | Answered in chat; summary: wait for the Mac, buy the membership when Apple-only features start (IOS) |
| Q34 | Agreed. No big personal documentation; later, the user writes a **short summary per file, entirely in their own words**, to prove understanding. Not soon: once features are done. | Claude never writes those summaries |
| C-new-1 | Agreed, plus: **risky features are built on a separate git branch** until they're proven to work, so going back is easy. Expect lots more planning for custom fields. | Working rule |
| C-new-2 | Agreed: add the "please update" screen. | New item ACC-5 |
| C-new-3 | OK with the order. | Backbone of Stage 4 |
| C-new-4 | Claude may **commit and make branches whenever**. | Done 2026-12-11: branch `baseline/security-audit-done`, commit `6aebf23` |
| C-new-5 | "Please do this": each feature's plan includes its Privacy Policy update. | |
| — | The user will answer the rest of this doc slowly; Claude brings up any unanswered question when a feature needs it. | |

### P4 answered (2026-12-11): promotions
- **No general "early access".** Instead:
  1. **Lifetime market mode for businesses the user contacts** (Instagram messages to hundreds of local businesses they've vended
     with). Claude's note: give these as an **admin grant to their email** (ADMIN-4 "assign to email", applied at sign-up). Nobody
     types a code inside the app, so it works the same on iPhone without Apple's code rules getting involved.
  2. **A 3-month free trial for every new user**, so they can try everything. Claude's pick (to confirm in the PAY research step): a
     trial run by our server (starts when the account is created, no card, one trial per account across all platforms). Fallback if
     Apple objects: Apple's own 3-month introductory offer (Apple allows 3-month free trials).
- Charging starts when the trial ends, so **payments (PAY) are needed for the first release**. That matches Q29.
- Concern: someone could make a new account for a new trial. Accepted for now (one per verified email); revisit if it happens.

## Part F · Big concerns before planning (2026-12-11)

**C-new-1. Custom fields are riskier than the SKU change.** They touch the database, the phone cache, the outbox and sync, the
grouping (`ProductListBuilder`), Add / Edit Product, the table columns, filters, stats, import and export. Everything else (table
columns, setup wizard, import) depends on them. *So:* plan them right after DATA-1 and before the UI rebuild of those pages, so pages
are built once, already knowing about custom fields.

**C-new-2. A "please update" screen must ship in the very first published version.** Once the app is on the App Store, people keep
old versions for months, and the server has to keep working for them. The app has no version check today. The first version needs:
the app sends its version with every request; the server can answer "too old" → the app shows "Please update to keep going" (with
offline work kept safe). Without it, any breaking server change later strands old phones. It's small to build, but impossible to add
afterwards for people who already installed.

**C-new-3. Build pages once.** If new features (setup wizard, Settings page, import screens) get built before the design system exists,
they get built twice. *Proposed order:* data foundations (SKU, settings, fields: backend + cache, plain UI) → design system (tokens,
shared components, our design skill) → rebuild every page and build the new ones in the new design → Apple → the rest. This is the
backbone of the Stage 4 plan; tell me if you see it differently.

**C-new-4. Save a clean starting point.** Git shows a lot of uncommitted changes (Stage 1–12 work). Before v2 starts, commit (or make
the new GitHub repo) so there's a known-good version to compare with or go back to. You said "git later" before; this is the point
where it starts to matter.

**C-new-5. Privacy Policy grows with the features.** Business profile + logo, custom fields, layout profiles, admin activity stats,
subscriptions, Square: each one is new data. Each feature's plan includes its Privacy Policy update (EN + FR) and the terms version
bump (`04-carried-over.md` C10).
