# 01 · The wishlist (cleaned up)

*Source: the user's notes, pasted 2026-12-11, plus the older `IdeasExplanied/RandomThoughts.md`. Tidied and grouped by Claude.
Nothing here is in build order yet; that comes in Stage 4.*

**How to read this**
- Each item has an id: the group, then a number (`UI-3`). Plans and questions refer to these ids.
- Plain text = what the user asked for. ⭐ = Claude's suggestion (not agreed yet). 💡 = new, not discussed yet.
- "Must" = the user called it mandatory or a main feature. "Maybe" = the user wasn't sure ("could ignore this").
- Questions about an item are in `02-gaps-and-questions.md` (e.g. "→ Q8").

## Groups

| Group | What it covers |
|---|---|
| **FIX** | Small polish fixes and bugs the user has noticed |
| **DS** | The design system: themes, colours, fonts, spacing, motion, loading, empty states |
| **HOME** | The inventory page: stat cards, table columns, filters |
| **MKT** | Market mode: dashboard redo, more stats, customisation |
| **DATA** | Product data: optional SKU, optional fields, settings that belong to an account |
| **ACC** | Account + device: display name, business profile, setup wizard, device setup |
| **IO** | Excel export and import |
| **NOTIF** | The notification bell |
| **ADMIN** | The owner's admin dashboard + coupons |
| **PAY** | The market mode subscription |
| **SQ** | Square integration |
| **IOS** | Apple: iPhone build, Sign in with Apple, Apple subscriptions, App Store (published first) |
| **TEST** | Backend tests, app tests, GitHub checks, Appium |
| **WEB** | The public website |

---

## FIX · Polish fixes and bugs

These are things that look or feel wrong today. Many will disappear on their own in the DS revamp; the rule is **the same mistake
must not come back** (they also become the design rules in `03-design-and-skills.md`).

| Id | What | Notes |
|---|---|---|
| FIX-1 | **Error messages in plain words.** No "server", "HTTP 404", "cache", "sync". Say what the person should do: "Couldn't connect. Please try again in a moment." / "Connect to the internet to save your changes on all your devices." | Applies to almost every message in the app. → Q17 |
| FIX-2 | **The 6-digit code box shouldn't give away "6 digits".** User's idea: show a fake length (5 or 7 zeros) or letters in the placeholder. | **Decided (P1):** no fake length (it wouldn't stop bots). Six separate digit boxes with paste / auto-fill, or a neutral "Enter code" placeholder |
| FIX-3 | "Something went wrong (HTTP 404)" must never be shown. | Part of FIX-1 |
| FIX-4 | Sign-in shouldn't care about username capitals (`jayden` = `Jayden`). Only the password must match exactly. | **Already built (F8c, 2026-12-02)**, waiting on the user's test. Email works too. |
| FIX-5 | Burger menu: tapping a page closes the menu. | |
| FIX-6 | Add Product, medium screens: the Product / Category / Subcategory tab strip isn't centred and doesn't stretch to the width of the box below. | |
| FIX-7 | Category and subcategory edit lists on phones: 3 per row is squashed. 1 (maybe 2) per row. | |
| FIX-8 | Sale History on phones: make it a real table with no sideways scroll. Opening a row (the mini table) currently stretches and breaks the whole card. | |
| FIX-9 | The small **+** button often lands on its own line (market mode especially). Keep it on the same line as its input. | |
| FIX-10 | Cart: replace the × (which takes one off) with **− and +** buttons. Must fit on a phone. | |
| FIX-11 | Many dropdowns / multi-selects have no styling (customer type, category on Add Product…). Style every one. | |
| FIX-12 | Chart times are in the wrong order (1 AM / 1 PM mixed, 12 PM wrong). | Claude couldn't find a text sort in the code → Q16 |
| FIX-13 | Best sellers shows only 10. Show all products (infinite scroll) or at least many more. | |
| FIX-14 | Market stat cards: the little stat icons, the orange line, and the arrow emoji look odd or cheap; other cards have nothing special. | Part of MKT-1 |
| FIX-15 | Filter dropdowns: the main button (e.g. **Apply**) always visible; only the options scroll, with a soft fade at the edge so you can tell there's more. | |
| FIX-16 | Filter dropdowns: the whole row is the click target, not just the tiny checkbox. Constant mis-taps close the dropdown today. | |
| FIX-17 | **No footer.** Drop the copyright line; a released app doesn't need it. | |
| FIX-18 | The nav bar follows you as you scroll (sticky). | From RandomThoughts |

## DS · Design system and the full UI revamp

**The goal in the user's words:** keep the friendly pastel feel, but make the whole app feel clean, polished, modern and alive.
Today it "feels a bit old and plain". The user wants to work on this together, with design skills installed for Claude so it doesn't
turn into generic "AI design".

| Id | What | Notes |
|---|---|---|
| DS-1 | **Themes (Must).** The whole app's look is customisable, mostly cute pastel colours. Businesses usually have one brand colour, and the app looks best set up in it. ⭐ Claude's proposal: pick ONE brand colour (colour wheel, 8 swatches, or pulled from the logo) → the app builds the full light + dark palette from it, with fixed success / warning / danger colours and a contrast check. | `02` → "Q8 answer" |
| DS-2 | **The default theme:** formal and professional but still pastel. "Professional but still cute and cozy." This is what people see when they sign up. | → Q20 (examples of apps you like) |
| DS-3 | Every person picks a theme during account setup (and device setup). | Fits ACC-3 / ACC-4 |
| DS-4 | **Few colours, used the same way everywhere.** Today there are dozens of colours and pages don't match (market looks more yellow than Home). A small, strong palette with clear rules for where each colour goes. | Claude counted ~88 different colour values in the CSS today |
| DS-5 | New fonts, shadows, layout, icons (SVGs). One spacing scale, used consistently (find a proper guide). | → `03` design rules |
| DS-6 | **Motion everywhere, without overwhelming.** Every button press has a clean animation; confirm buttons feel especially responsive; hover effects where possible; nav items animate slightly when tapped. | Motion rules in `03` |
| DS-7 | **Page transitions:** pages move smoothly into each other instead of a plain reload. | |
| DS-8 | **Skeleton loading on every screen**, never a plain spinner. Even with the cache there's a short wait. | |
| DS-9 | **Theme change animates:** the page slowly blends into the new colours. | |
| DS-10 | **Progress indicators** on multi-step things (setup pages show how far along you are). | |
| DS-11 | **Smooth empty states:** e.g. remove the last cart item → it fades out and "Your cart is empty" fades in. Everything feels connected. | |
| DS-12 | **Elastic overscroll:** anything that scrolls stretches a little at the end instead of stopping dead. | Platform notes in `02` |
| DS-13 | **Swipe to go back** (and maybe swipe between tabs). | → Q19 (clashes with the sideways-scrolling table) |
| DS-14 | **Live password rules:** each requirement turns green as you type. | |
| DS-15 | ~~Last typed password letter shows briefly.~~ **Decided (P3):** an eye button to show / hide instead (doing it by hand breaks password managers). Android's own "Show passwords" setting still works. | |
| DS-16 | **Short clean videos** on setup pages and any page with lots of options, showing what a choice does (e.g. what subcategories look like before you turn them off). Also reused on the website. | → Q18 |
| DS-17 | Apply the motion and UX principles the user listed (exaggeration, staging, Fitts's law, Hick's law, Doherty threshold, etc.). | Each one explained for this app in `03` |
| DS-18 | **Design skills for Claude:** find and install skills that cover all of the above. | Research + recommendation in `03` |
| DS-19 ⭐ | **Dark mode** for each theme. | → Q8 |
| DS-20 ⭐ | **"Reduce motion"** respected (phone setting, plus a switch in the app). Needed once there's a lot of motion. | |
| DS-21 ⭐ | **Haptic taps** on phones for confirm buttons and +/− (a tiny vibration). Makes buttons feel physical. | |

## HOME · The inventory page

| Id | What | Notes |
|---|---|---|
| HOME-1 | **Stat cards redone.** Today they're too big, waste space on phones and don't show stats well. Something cleaner and smaller. | |
| HOME-2 | **Pick your stat cards.** Many more to choose from; each person chooses which ones show (total categories, subcategories, low stock, out of stock, discontinued, …). | RandomThoughts also: choose each card's colour |
| HOME-3 | **Table columns chosen per device (Must, main feature).** No hard-coded headers. On the phone maybe name, price, SKU, stock; on the tablet everything. Opened from a "⋯" on the table. Defaults: a few on phones, all on Windows. | |
| HOME-4 | **The table scrolls sideways smoothly** when the chosen columns don't fit, and the layout copes as it grows. | Goes with HOME-3 |
| HOME-5 | **Many more columns** to choose from (follows DATA-2's new fields). | |
| HOME-6 | **Filter bar rework (Maybe / experiment).** Feels a bit boring; two layers on phones; the two toggles take a lot of room. Ideas: price range (min/max slider), more toggles. "Free rein, or ignore it." | ⭐ ideas in `02` |
| HOME-7 | **Low stock:** a "show low on stock" filter and a colour marker in the stock column. | From RandomThoughts; needs DATA-2's low stock field |
| HOME-8 | Whether the small "out of stock" markers show at all is a choice. | From RandomThoughts |

## MKT · Market mode

| Id | What | Notes |
|---|---|---|
| MKT-1 | **Redo the market dashboard.** The title and many cards are inconsistent; it "feels kind of dead". | Includes FIX-14 |
| MKT-2 | **Pick your stats:** a clean place to choose which stats show and which don't. | |
| MKT-3 | **Stats for every product:** e.g. average sold per market, average revenue per market per product. | |
| MKT-4 | **More stats in general.** The user wants Claude's ideas to lift the whole stats side. | ⭐ list in `02` |
| MKT-5 | **Profit:** when "cost to make" is on, market mode shows overall profit after costs. | Needs DATA-2 |

## DATA · Product data and settings

| Id | What | Notes |
|---|---|---|
| DATA-1 | **SKU becomes optional and a plain text value (Must, do FIRST).** `sk0001` is valid. Everything that uses SKU to identify a product uses the product id instead. SKU can be turned off in settings. The user wants this first because it's the riskiest change and gets harder the longer we wait. **Decided (Q4):** the only rules are "unique" and a max length (Claude's calls: 50 characters, trimmed, unique = exactly the same text). | Turning SKUs off hides them but keeps them |
| DATA-1a | **Suggested SKU:** if the SKUs are all plain numbers, highest + 1 (like today). If they're text like `sku00001`, split off the number at the end, keep the rest and the zero padding → `sku00002`. Compare the numbers **as numbers**, never as text (as text, "10" comes before "2"). Skip any suggestion that's already taken. Mixed styles: follow the most recently added product's style. | "If we can" (user): yes, this is doable |
| DATA-2 | **Product fields, chosen per account (decided, Q3): default fields + suggested fields + fields people create themselves.** Add Product only shows the fields that are on. A big feature with full create / edit / delete of fields: plan it properly. Marketing point: "fits any business". Separate from HOME-3: HOME-3 is "which columns *this device* shows", DATA-2 is "which fields *this account's* products have". | Three kinds below |
| DATA-2-default | **Default fields** (on for everyone): name, price, stock, discontinued, categories / subcategory (if on). ⭐ Description, photo and patterns become switchable too (patterns are crochet-specific). | |
| DATA-2-suggested | **Suggested fields** (built in, off until picked): low stock level, cost to make (→ profit), created at, colour, size. ⭐ more ideas: barcode, weight, materials, supplier, location / bin, reorder amount. Built-in fields can have special powers (low stock drives alerts, cost drives profit). | |
| DATA-2-custom | **Custom fields:** the person names a field and picks its kind (text, number, money, yes/no, date, pick-from-list). Shows in Add / Edit Product, the table column picker (HOME-3), filters where it makes sense, export, and **import** (IO-2): a leftover column can become a new custom field in one tap instead of being thrown away. | |
| DATA-2a | Field: **low stock level**: when a product counts as low on stock. | → Q25 |
| DATA-2b | Field: **cost to make** → an automatic **profit** value (and MKT-5). | → Q26 |
| DATA-2c | Field: **created at**. | |
| DATA-2d | Field: **colour**. | |
| DATA-2e | Field: **size**. | |
| DATA-3 | **Turn categories and/or subcategories on or off.** | Settings already have unused `UseCategories` / `UseSubcategories` flags |
| DATA-4 | **Settings belong to an account or a device, never to "the phone" (decided, Q5).** **Account settings** = anything about the data (SKU on/off, categories / subcategories on/off, which fields exist): saved on the server, applied at every sign-in, on every device. **Device settings** = theme, table columns, stat cards, page layouts: also saved on the server as **layout profiles**, so a new machine can "link to this device" and match it. Fixes KI-1 (one settings file shared by every account). | Linked = stays matched or copy once → Q27 |
| DATA-5 | **Editing a subcategory's price offers to change all its products' prices** ("yes" changes every child). | From RandomThoughts |
| DATA-6 | Check for cache updates more often (a timer, or after every add / stock change), and on the Sync Issues retry success. | From RandomThoughts; ties to KI-5 |

## ACC · Account and device

| Id | What | Notes |
|---|---|---|
| ACC-1 | **Display name.** You choose the name you go by, not the Google-made name or a messy email. **Decided (Q7):** top-left shows the business name + logo when set, otherwise ~~the display name~~ the app's name + icon (changed 2026-12-13, design round 3). One account = one business (no team sign-ins planned; a helper at a market uses the same device). | |
| ACC-2 | **Business profile:** business name, logo (defaults to the app logo), maybe business type. Links to other features later. | → Q23 |
| ACC-3 | **Account setup wizard** on the first sign-up. Every step can be skipped and falls back to defaults: 1) username / display name, business name, business type, logo → 2) theme → 3) inventory table → 4) which features you want (categories, subcategories, SKU, low stock, profit, other fields) → 5) import your existing data (IO-2) → 6) market mode offer: a clean video of market mode and a "claim coupon" button. Progress shown (DS-10). | |
| ACC-4 | **Device setup** the first time an account signs in on a device: "copy from one of your devices" (theme and layout) or pick a theme. After sign-in, a notification suggests setting up this device's table (HOME-3). | → Q6 |

| ACC-5 | **"Please update" screen (decided, C-new-2).** The app sends its version with every request; the server can answer "too old"; the app then shows "Please update to keep going", with offline work kept safe. Must be in the very first published version. | |
| ACC-6 ⭐ | **Seed command for development (Q28):** one command that fills a fresh dev account with realistic products, categories, markets and sales, so every page and stat can be seen working. Also reused by tests and maybe the "demo inventory" idea. | Local data can be wiped freely |

## IO · Excel export and import

| Id | What | Notes |
|---|---|---|
| IO-1 | **Export to Excel (.xlsx), not CSV.** All products with the fields that matter to this person: SKU column only if SKUs are on; categories only if any exist; etc. "A big thing with lots of testing." | → Q14 |
| IO-2 | **Import with column matching.** Show the uploaded sheet as it is, then the person taps each header and picks which field it is (`ProductName` → Name, `id` → SKU). Columns we have no field for are left out (e.g. "cost to make" if that field doesn't exist). Friendly screen listing every problem found. Goal: anyone with a product spreadsheet can move in with little trouble. | → Q13 |
| IO-3 | **AI help with import (Maybe).** An AI reads the sheet and suggests the matches / imports for them. User isn't sure it's smart or scalable. | Claude's view in `02` |

## NOTIF · Notification bell

| Id | What | Notes |
|---|---|---|
| NOTIF-1 | A **bell** with a list of notifications. | → Q12 |
| NOTIF-2 | Sync problems show here; the bell **flashes red** to get attention. | |
| NOTIF-3 | Subscription ending soon. | |
| NOTIF-4 | "What's new" after an app update. | |
| NOTIF-5 | Planned server downtime: "your devices won't sync for X". | Sent from ADMIN |
| NOTIF-6 | Setup nudges: features not set up yet (e.g. this device's table). | |
| NOTIF-7 ⭐ | Low stock alerts (needs DATA-2a). | |
| NOTIF-8 | **Colour-coded** by kind (sync problems red, low stock amber, news neutral), and an **option to vibrate / pulse** the bell for major problems like sync. (User, 2026-12-13, while reviewing the design mockups.) | |

## ADMIN · Owner's dashboard

| Id | What | Notes |
|---|---|---|
| ADMIN-1 | **Admin page just for the owner, inside the app. Decided (Q11):** only in the **Windows build** (left out of Apple / Android), a narrow "app admin" switch on the account (not Django superuser), unlocked with an **authenticator-app code** for 15 minutes; every admin action logged, wrong codes email the owner. | Details: `02` → "Q11 answer" |
| ADMIN-2 | **Stats:** total users, when each signed up, users per month / year, active users per month (did something in the last month), revenue, average database calls, last active and average activity per user (if legal). | Legal notes in `02` |
| ADMIN-3 | **Suspicious activity alerts** (e.g. hundreds of sign-in attempts) and anything else that looks off. | Builds on the existing `AuthEvent` log |
| ADMIN-4 | **Coupons:** make codes for any number of free months or lifetime; or type an email and give that person a coupon directly. Used a lot: the plan is free promotions for the first year. **Decided (Q10):** one code = one person = one use, never shared. A coupon for an email with no account yet applies automatically at sign-up when the owner ticks that. | On iPhone, Apple offer codes (P4 answer) |
| ADMIN-5 ⭐ | Send announcements (NOTIF-4, NOTIF-5) from here. | |

## PAY · Market mode subscription

| Id | What | Notes |
|---|---|---|
| PAY-1 | **The base app is free. Market mode** (start markets, record sales, …) **is a subscription**, about $10–14 a month. | → Q9 |
| PAY-2 | Works the same on Android, Apple and Windows. Apple requires its own payment for subscriptions. | Store rules in `02` |
| PAY-3 | Coupons (ADMIN-4) give free months / years / lifetime and **never ask for a card**. | Store rules in `02` |
| PAY-4 | **Cancelling keeps the time you paid for** (cancel mid-month = keep the rest of the month). Cancelling is easy. | Good news in `02`: the stores already work this way |
| PAY-5 | **Promotions (decided, P4):** (1) **lifetime market mode** for local businesses the owner contacts on Instagram (given as an admin grant to their email, applied at sign-up); (2) a **3-month free trial for every new user**. Charging starts after the trial. | `02` → "P4 answered" |
| PAY-6 ⭐ | **One subscription answer on our server** fed by Apple, Google, the web checkout (Windows) and coupons, so the platforms never clash. | `02` → "P4 answer" |
| PAY-7 | **Offline grace (decided, Q9):** market mode keeps working offline up to 7 days past the last known end date. **Market data is never lost**: a refused sale waits until they renew. | |
| PAY-8 | **After market mode ends:** past markets and stats stay **viewable, not editable** (decided, Q9). Seeing them nudges people to renew. | |
| PAY-9 | **Nav after it ends (Q30):** if a market was left running when the subscription ended, hide the "current market" and "new sale" shortcuts in the nav; only "Market" stays. Three market links you can't use would be annoying. | Small question for later: can they still *end* that running market? |
| PAY-10 | **What's paid (Q30):** market mode, Square and advanced market stats. Everything about inventory (fields, import / export, themes, setup) stays free. | |

## SQ · Square

| Id | What | Notes |
|---|---|---|
| SQ-1 | **Connect your Square account;** every Square sale arrives in the app automatically. | → Q15 |
| SQ-2 | **Guess the matching product** for each Square item (by name, colour, word by word) and make a strong guess. | |
| SQ-3 | For each incoming sale the person **confirms or rejects** it and can quickly add cash/card, customer age type, etc. | |

## IOS · Apple (published FIRST, decided Q2)

Apple is the main platform people will use, so the app is published there first. Building for it waits on a MacBook and the Apple
developer membership. Until then, everything is planned so it works on Apple; Apple features come **before** the Appium suite (TEST-4)
and the website (WEB).

| Id | What | Notes |
|---|---|---|
| IOS-1 | **Build and run on iPhone / iPad** (Mac + Xcode + Apple developer membership). Fix whatever behaves differently on iOS (web view, file picking, photos, sharing). | Needs the Mac |
| IOS-2 | **Sign in with Apple.** Apple requires it when an app offers Google sign-in. Was A12 (parked). | |
| IOS-3 | **Apple subscriptions** (StoreKit) feeding PAY-6, plus Apple's free trial and offer codes (the iPhone "claim coupon" button). | |
| IOS-4 | **App Store listing:** privacy "nutrition label", screenshots, review notes + a reviewer sign-in (like L4), account deletion (already built, A9d). | |
| IOS-5 | Push notifications through Apple, if NOTIF gets push (Q12). | |
| IOS-6 ⭐ | Every new screen checked against iPhone sizes, the notch / home bar safe areas, and iOS's own swipe-back. | Part of the DS rules |

## TEST · Testing

**Decided (P2):** tests are written **after** the main changes, once the backend and app are in place. Until then, **every bug found is
written down** in `05-bug-and-test-log.md` so it gets a test later.

| Id | What | Notes |
|---|---|---|
| TEST-1 | **Huge backend test suite** (hundreds of tests, "no such thing as too many"): every field at its limit, one over, one under, rounding like `.9999999999`, 1,000 requests in the same second, lots of auth attack tests. Free rein. | Ideas already collected in `audit/05-suggested-tests.md` |
| TEST-2 | **App test suite with xUnit:** every class; repeat the backend-style tests on the app side (thousands of cache rows, etc.). Free rein. Run time doesn't matter. | |
| TEST-3 | **GitHub checks:** a pull request can't be merged until every test passes. **Only once the new GitHub repo exists.** | |
| TEST-4 | **UI tests with Appium + xUnit** on Android, Apple and Windows (real or emulated). **The user plans this one** and has lots of Appium experience. One of the very last steps before publishing. Claude just brings it up when we get there. | |

## WEB · Website (after the app is done)

| Id | What | Notes |
|---|---|---|
| WEB-1 | A website that walks through the app and its features with clean edited videos; why you should download it. | |
| WEB-2 | Help and setup guides for users. | |
| WEB-3 | Big download buttons: Windows installer hosted here (the Windows download source), links to Google Play / App Store. | Matches roadmap L7 |

## Other ideas from RandomThoughts (kept so they're not lost)

- **App name ideas:** Vennitity, Kinetic Stock, MetricPulse, DewTrack.
- **Logo idea:** a heart, a box and an arrow combined: friendliness and local business, stock for inventory, the arrow for tracking.

---

## Room for more

Add new items here or in their group (next free id, marked 💡).

| Id | What | Notes |
|---|---|---|
| | | |
