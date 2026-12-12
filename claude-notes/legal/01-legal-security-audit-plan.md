# Legal + security audit: the full plan (Canada only)

*Written 2026-11-28. **Nothing built yet.***

> **Update 2026-11-28 (user's answers):**
> - **Deployment is not now.** Releases are a couple of months away (Windows/Android first, Apple later). Everything about going live
>   (P-1 domain, P-2 email, P-3 production settings, L4 reviewer login, L5 Google production, L6 Play, L7 Windows installer, L8 lawyer)
>   is **🕓 keep in mind, don't do yet**. The work that happens now: Stage A tests, the audit fixes (G-steps), files (K1–K4), and
>   **drafting** the documents (L2, L3) so they're ready.
> - **French versions of the Terms, Privacy Policy, delete-account page and home page: yes** ("just in case"). D-1 is settled:
>   Quebec stays in. Claude drafts the French alongside the English. **⚖️ A professional/lawyer check of the French before launch.**
> - **No legal or business name yet**, and it won't be rushed. Every document uses **placeholders** (list in §6.0), filled in at launch.
> - **GitHub is out of scope for now.** The user will make a new repo with only the 2.0 code and do a full audit before that. G3, G24
>   and D-7 move to that audit (§13).
> - **D-2 to D-5:** no objection → Claude's suggestions are used as defaults (privacy officer = you by role with `{PRIVACY_EMAIL}`; 18+;
>   disclose device cache + rely on the OS; daily clean-up runs inside the app's own requests). Can still be changed.
> - **New gap found while checking the Google signup (G25)**, see §5.
*Scope (user, 2026-11-28): **Canada only**, and **only what the app does today**. Square is not in the app yet, so it's left out
on purpose. §11 lists what to look at again when it's added.*

> **Not legal advice.** Claude isn't a lawyer. This plan gets the app as close to "done right" as we can on our own: it covers every
> rule we know about, writes the documents from what the code really does, and keeps the records. Then **L8 (an Alberta lawyer
> reviews it once)** confirms it. Every spot marked **⚖️** is a question to bring to that lawyer.

This doc **adds to** `../roadmap-to-launch.md` (Part 1 files K1–K5, Part 2 legal L1–L8). It doesn't replace it. What's new here:
1. a **data map**: every piece of data the app collects, where it lives, who can see it, how long it's kept (§3),
2. an **audit** of the real code that found **24 gaps** (§5), each with a fix and the step it belongs to,
3. the full contents of every legal document (§6–§7),
4. one **ordered step list** for everything left (§9), and a **final launch checklist** (§12) so nothing is missed.

---

## 1. The overall order

```
Stage A  Finish auth     → you test A9b–A9f + A10 in the app, then fix anything found
Stage B  Audit fixes     → G-steps (§9): small code/config fixes the audit found. They're mostly about privacy,
                           so they have to be done BEFORE the Privacy Policy is written (the policy must describe the fixed app)
Stage C  Part 1 files    → K1–K5 (already planned in the roadmap), with the audit's file items folded in
Stage D  Part 2 legal    → P-1 domain, P-2 email, P-3 production settings, then L1–L8 (with the extra documents from §7)
Stage E  Final review    → the launch checklist (§12), ticked line by line together
```
*Why this order:* a privacy policy is a promise about how the app behaves. If we write it first and fix the app afterwards, the
policy is wrong in between. So: fix → measure → describe.

---

## 2. Which laws apply (Canada only)

| Law | Applies because | What it asks of you |
|---|---|---|
| **PIPEDA** (federal privacy law) | Personal info crosses provincial/national borders (users in other provinces, servers in the US) | The 10 fair-information principles: someone in charge of privacy, say why you collect, consent, collect only what's needed, keep it only as long as needed, keep it accurate, protect it, be open, give people access, handle complaints. **Report serious breaches** to the federal Privacy Commissioner + tell the people affected; **keep a record of every breach for 24 months**. |
| **Alberta PIPA** (Alberta's own privacy law) | You're a business in Alberta | Mostly the same as PIPEDA, plus: **name a person responsible** (s.5); when using **service providers outside Canada** (Render, Neon, Cloudflare, the email company, Google), your policy must say so and **name someone who can answer questions about it** (s.13.1); **report breaches** with a "real risk of significant harm" **to Alberta's Privacy Commissioner** without unreasonable delay (s.34.1). *The current L3 only mentions PIPEDA (gap G8).* |
| **Quebec Law 25** | "Canada" on Google Play includes Quebec. Once Quebec residents use it, the law can apply | Publish the privacy officer's **title + contact** on the website; an **incident register**; a short **privacy impact assessment** before sending Quebec residents' data **outside Quebec** (US servers); privacy by default. ⚖️ How much applies to a tiny free app. |
| **Quebec Charter of the French Language (Bill 96)** | Same as above | Terms that users can't negotiate ("contracts of adhesion") must be **offered in French first** to Quebec consumers, and software sold in Quebec should be available in French. **This is the biggest open decision (D-1 in §10).** |
| **CASL** (anti-spam) | The app sends emails | Activation links, sign-in codes, password and account-change emails are **transactional**, which CASL mostly allows without consent. **Never send newsletters/marketing** without separate opt-in consent. (Nothing to build, just a rule. Written in decisions-log.) |
| **Copyright Act** | Users upload pattern files, which may be paid patterns | The Terms must say users only upload what they have the right to, and give a contact for copyright complaints. Files are private (K1), so the risk is low, but the clause is standard. |
| **Contract law / age of majority** | The Terms are a contract | The age of majority is **18** in AB, SK, MB, ON, QC, PEI, but **19** in BC, NS, NB, NL, YT, NWT, NU. You've decided 18+ (D-3 in §10). ⚖️ |
| **Consumer protection acts** | Mostly about **paid** services | The app is free for now, so nothing extra. Comes back with payments/Square (§11). |
| **Accessibility laws** | Accessible Canada Act = federally regulated companies only; Alberta has none for private apps | Not legally required. Noted so nobody asks again. |

*Not applying (Canada only, user's call):* GDPR (EU), US state privacy laws, COPPA (US children's law). If the app ever leaves
Canada on Google Play, **this table has to be redone first** (written in decisions-log).

---

## 3. The data map: everything the app collects and where it goes

This table **is** the Privacy Policy's backbone and the Play Data safety form's answers. Every row was checked in `models.py` / the app code.

### 3.1 On the server (Neon Postgres + soon Cloudflare R2)

| Data | Where (model) | Why | Kept how long | Deleted when the account is deleted? |
|---|---|---|---|---|
| Username, email, password **hash** (Argon2) | `User`, `UserSecurity.email_key` | Sign in, emails | Until account deleted | ✅ CASCADE |
| Activated + when; terms version, time, **IP** at agreeing; 18+ box | `UserSecurity` (latest) + `TermsAcceptance` (every acceptance, F11) | Proof of consent and age confirmation (legal record) | Until account deleted | ✅ |
| Google account id (`sub`) + email at link time | `SocialIdentity` | Google sign-in | Until disconnected/deleted | ✅ |
| ~~Name from Google~~ | – | **Not asked for any more** (G-f: scope is `openid email`; the name was never used or stored) | – | – |
| Signed-in devices: device name, platform, sign-in time; hashed tokens | `DeviceSession`, knox `AuthToken` | Devices list, sign out a device | Until sign-out / 30 days unused | ✅ |
| Short-lived secrets (activation links, emailed codes, Google-trip rows, link tickets) — **hashed** | `ActivationLink`, `EmailCode`, `OAuthAttempt`, `AppLoginCode`, `LinkTicket` | Sign-in flows | Minutes–24 h, swept by `cleanup_auth_rows` | ✅ |
| **Audit log**: event, username, **IP**, **user agent**, time, small details | `AuthEvent` | Security: spot attacks, investigate breaches | **90 days**, *also after account deletion* (username kept) | ❌ on purpose. Must be stated in the policy (G14) |
| Failed-login counters (username + IP) | `axes` AccessAttempt | Lockouts | Until success, at most **1 day** (G-e) | swept daily |
| ~~Every successful sign-in (axes AccessLog)~~ | – | **Switched off** (G-e: duplicate of the audit log); old rows swept after 90 days | – | – |
| Rate-limit counters (IP / user id) | DB cache table | Rate limits | Minutes–1 h | expires |
| Notes "this token key belonged to a deleted account" (first 15 chars of a random token + time; no personal info, not linked to a user) | `DeletedAccountToken` | Tell the account's other devices to wipe its data (G26) | **31 days** | created *by* deletion |
| Products: SKU, name, price, stock, description, pattern notes, categories | `Product`, `Category`, `SubCategory` | The app's main job | Until deleted | ✅ |
| **Product photos**: 1600 px WebP + 400 px thumbnail, upright, **metadata/GPS removed** (K2); sizes on the row for the 1 GB quota | file storage | Inventory | Until deleted | ✅ (A9d + K1: also on product delete) |
| **Pattern files** (PDF/images, maybe paid patterns) + links | `PatternFile` + file storage | Inventory | Until deleted | ✅ (same) |
| Markets, sales, sale lines, expenses, stock snapshots, carts, notes | market models | Market mode | Until deleted | ✅ |
| **Buyer age group** per sale (child/teen/young adult/adult) | `Sale.customer_type` | Stats | Until deleted | ✅. A guess about *the user's customers*, not identifying. One line in the policy (G10) |
| Copies of replies the server already sent | `ProcessedRequest` | Stops a retried offline change being saved twice | **90 days** (G-e, swept daily) | ✅ |
| Server logs (Render's log tab): warnings, IPs in request lines | Render | Fixing bugs | Render's own retention (check the plan's number) | ❌. State it in the policy |
| **Backups** of the database | Neon | Disaster recovery | Neon's restore window (check the plan's number) | Deleted data stays in backups until the window passes. State it (G11) |

### 3.2 On the user's phone/PC

| Data | Where | Cleared when |
|---|---|---|
| Login token | `SecureStorage` (encrypted by the OS) | Logout / 401 / account deleted |
| Offline cache of everything above (SQLite, one file per user) | App data folder, **not encrypted by the app** | Logout (when nothing is unsent), account deleted |
| Cached photos, pending upload files | App data folder | Logout / account deleted |
| `logs/app.log` (app's own technical log: usernames, product/category/market names, errors; never passwords, codes or tokens; never sent anywhere) | App data folder | Sign out + account deleted (G-b ✅) |

### 3.3 Who else gets data (service providers, "sub-processors")

| Company | Gets | Why | Country |
|---|---|---|---|
| **Render** | Everything passes through it (it runs Django), server logs | Hosting | US (check region: G13) |
| **Neon** | The database | Database | US? (check region: G13) |
| **Cloudflare R2** (K4) | Photos + pattern files | File storage | Choose location hint (G13) |
| **Email provider** (P-2) | Email address, email contents (codes, links) | Sending emails | Usually US |
| **Google** (sign-in) | Google gives you `sub`, email, name. Google learns the person signed into your app | Optional sign-in | US |
| **Google Fonts + jsDelivr** | **Every user's IP address, each time the app opens** | Fonts + Bootstrap loaded from the internet (`wwwroot/index.html:9–12, 41`) | US/global. **Gap G1: remove by bundling the files in the app** |
| Google Play / Microsoft | Install data (their own policies, not yours) | Distribution | – |

**Not used anywhere, and the policy will say so:** analytics, crash reporting, advertising, ad IDs, location, contacts, camera
permission, selling or sharing data. (Checked: Android permissions are only `INTERNET` + `ACCESS_NETWORK_STATE`; no analytics package
in the `.csproj` or `requirements.txt`.) **Rule from now on: adding any of these means updating the policy + Data safety form first.**

---

## 4. How agreeing to the terms works (consent design)

Most of this is already built (A4, A9f, A10g). What it must look like at launch:

1. **Signup (password)** and **first Google sign-in** both show the same two checkboxes, **unticked**:
   - "I agree to the [Terms of Service] and have read the [Privacy Policy]" (both links open the real pages: G17)
   - "I'm 18 or older" (wording depends on D-3)
   The server refuses the signup without both, and stores version + time + IP (already built). ✅ check the Google path really
   shows the boxes before an account is created (Stage A test).
2. **When the Terms or Policy change:** bump `TERMS_VERSION` → everyone sees Accept Terms on next open (A9f), inventory/market API
   blocked until they agree (A10g), account page stays open so they can export or delete instead. ✅ built.
   **Small changes** (a typo, a new contact email) don't need a re-accept; the policy's "last updated" date changes. **Real changes**
   (new data, new company, new purpose) do. That rule goes in the policy itself.
3. **Withdrawing consent** = deleting the account (built, A9d). The policy explains that the app can't work without the data.
4. **Consent records** are kept as long as the account (`UserSecurity` = the latest; `TermsAcceptance` = every acceptance, one row
   each, never edited, F11 2026-12-02), plus 90 days in the audit log.
5. **Emails:** only transactional (CASL). No "subscribe" checkbox, because there's nothing to subscribe to.
6. **No cookie banner:** the app uses no cookies, and the public pages (L1) will use none (no analytics on the website either).

---

## 5. The audit: what's missing (24 gaps)

Severity: 🔴 must fix before launch · 🟠 should fix before launch · 🟢 document / small.

| # | Gap | Where | Fix | Sev | Step |
|---|---|---|---|---|---|
| G1 | App loads Google Fonts + Bootstrap from the internet on every open → users' IPs go to Google/jsDelivr; also breaks offline styling | `wwwroot/index.html:9–12, 41` | Download the font files + Bootstrap 5.3.8 into `wwwroot/lib/`, point the tags at them | 🔴 | G-a |
| G2 | `LogService` sends every log line over TCP (Logazmic) and uses a hard-coded path on your PC; `app.log` is never deleted, not even on account deletion | `Services/Logging/LogService.cs:27, 55–63` | Network target + PC path only in `#if DEBUG`; check what gets logged (no emails/tokens/product data); delete the log on logout + account delete | 🔴 | G-b |
| G3 | **Test media is committed to git** (`Inventory_management_django_backend/media/...`), the repo has no root `.gitignore`, `.vs/` is committed | repo | `.gitignore` for `media/`, `db.sqlite3`, `.env`, `.vs/`, `staticfiles/`; `git rm --cached` them. If the GitHub repo is public **and** any real paid pattern was ever committed → clean the history | 🔴 | G-c |
| G4 | API still accepts browser **session** logins (`SessionAuthentication`) | `settings.py` REST_FRAMEWORK | Remove it (the app only uses tokens; Django admin uses its own login, not DRF's) | 🟠 | G-d |
| G5 | `ProcessedRequest` keeps copies of replies forever (data kept longer than needed) | `idempotency.py`, `cleanup_auth_rows.py` | Sweep rows older than **90 days** in `cleanup_auth_rows` (long enough for any phone that was offline a while) | 🟠 | G-e |
| G6 | `cleanup_auth_rows` has to **run on a schedule** in production, or the "90 days" promise is false | Render | Render Cron Job (small paid) **or** run it once a day from inside the app's own requests (free). Claude suggests the free way: decision D-5 | 🔴 | G-e |
| G7 | Offline cache on the device isn't encrypted by the app | `LocalDatabaseService` | Decision D-4. Suggestion: **disclose + rely on the OS** (Android encrypts storage by default; on Windows, recommend BitLocker in the help text). App-level SQLite encryption is more code than it's worth right now | 🟢 | L2 |
| G8 | Breach plan only covers PIPEDA, not Alberta PIPA (or Quebec) | `roadmap-to-launch.md` L3 | L3 covers all three (§7.3) | 🔴 | L3 |
| G9 | No "only upload what you have rights to" clause + copyright contact | Terms | In the Terms (§6.2) | 🟠 | L2 |
| G10 | Buyer age group ("child", "teen") isn't explained anywhere | `Sale.customer_type` | One line in the policy: it's a rough guess the user picks, never linked to a person | 🟢 | L2 |
| G11 | Backup + server-log retention unknown | Neon, Render | Look up both numbers on your plans; write them into the policy | 🟠 | L2 |
| G12 | Age of majority is 19 in 7 provinces/territories | Signup wording, Terms | Decision D-3 | 🟠 | L2 |
| G13 | Server regions unknown (data outside Canada must be disclosed; Law 25 assessment) | Render, Neon, R2 | Look up regions; pick the closest available; list countries in the policy | 🔴 | P-3 / K4 |
| G14 | Audit log keeps username + IP for 90 days after an account is deleted | `AuthEvent` (SET_NULL) | Fine for security. Must be stated in the policy + on the delete-account page | 🟢 | L2 |
| G15 | Axes failure rows / old lockout data after account deletion | `axes` tables | Check what's left; sweep in `cleanup_auth_rows` with the same 90 days | 🟢 | G-e |
| G16 | Data export leaves out photo/pattern files | A9e | OK by law (they're your content and downloadable in the app). The policy says how to get them | 🟢 | L2 |
| G17 | Terms/Privacy links in the app are placeholders | Signup, AcceptTerms, Account | Point them at the real pages (A11 already planned this). ✅ **2026-11-28**: Django serves the pages (draft banner), app links in Signup / Accept Terms / Login / Account (`03-legal-pages-plan.md`). At L1 only the domain changes | 🔴 | L1 |
| G18 | Google `profile` scope asks for the user's name: is it used? | `api_views.py:937` | If the name isn't stored or shown → ask only `openid email` (collect only what's needed). Smaller consent screen too | 🟠 | G-f |
| G19 | No named privacy officer or privacy contact | everywhere | Decision D-2: you, with a role email like `privacy@<domain>` | 🔴 | L2 |
| G20 | Who the "company" is: Terms must name the legal person (you, or a registered trade name) | Terms | Decision D-6. If you trade under the app's name instead of your own, Alberta asks you to **register the trade name** (cheap, at a registry agent). ⚖️ incorporate or not | 🟠 | before L2 |
| G21 | Django admin is reachable at `/admin/` in production | `urls.py:25` | Path from `.env` (`ADMIN_URL`, not guessable), superuser with a long unique password; axes already locks it after 5 wrong tries. (Full admin replacement stays out of the plan) | 🟠 | G-d |
| G22 | No written process for "give me my data" / "correct my data" / complaints | – | Internal procedures (§7.4): answer within **30 days** (PIPEDA; Alberta allows 45, use the shorter one) | 🟠 | L3 |
| G23 | Access test for every endpoint not yet run (one user reading another's data) | API | A script: user B tries every id-based URL with user A's ids → all must be 404 (inventory, market, files, devices) | 🔴 | Stage E |
| G24 | Old secret key is in git history (before A1a) | git | Production must use a **fresh** key (P-3 already says so). Never reuse the old one | 🔴 | P-3 |
| G26 | **Other devices keep a deleted account's offline cache.** After an account is deleted, its other devices get a 401 and go to Login, but A3c keeps the cache on a 401 (meant for expired sessions) | `AuthHeaderHandler` / A3c | When the server says the account no longer exists, wipe that user's cache on that device. Found while drafting L2 (`drafts/README.md` §6). ✅ **applied 2026-11-28** (option A, `02-g26-plan.md`) | 🟠 | after Stage A |
| G25 | **A brand-new Google account agrees to the Terms and "18+" without ticking anything.** `find_or_create_google_user` (`api_views.py:863–876`) saves `terms_version`, `confirmed_18_plus=True` and the IP straight away; the only consent is the "By continuing you agree…" text under the Google button. The password signup makes people tick two boxes, so the two paths don't match, and an age confirmation nobody actively gave is weak proof | `api_views.py` Google signup | **Reuse what A9f already built:** new Google accounts are created with `terms_version=""` and `confirmed_18_plus=False`. `/me/` then says `terms_ok=false`, the app sends them to the **Accept Terms** page (both boxes, version + time + IP saved by `terms/accept/`), and A10g blocks inventory until they tick. A few changed lines, no new page | 🔴 | G-g |

---

## 6. The documents (what each must contain)

Claude drafts each one in **plain English** from §3 (what the code really does), you review, ⚖️ the lawyer checks.

### 6.0 Placeholders (no names chosen yet; filled in at launch)
Every draft uses exactly these, so one search-and-replace fills them all:

| Placeholder | Means |
|---|---|
| `{INSERT_LEGAL_NAME_HERE}` | The person or business legally responsible (your legal name, or a registered trade name / company) |
| `{INSERT_APP_NAME_HERE}` | The app's public name (`settings.APP_NAME` is `UNNAMEDAPP` today) |
| `{INSERT_DOMAIN_HERE}` | The website domain |
| `{PRIVACY_EMAIL}` | Privacy officer contact, e.g. `privacy@{INSERT_DOMAIN_HERE}` |
| `{SUPPORT_EMAIL}` | General support + copyright complaints |
| `{EFFECTIVE_DATE}` | Version date = `TERMS_VERSION` |
| `{BACKUP_DAYS}` / `{SERVER_LOG_DAYS}` | Neon's restore window / Render's log retention (looked up at P-3) |
| `{HOSTING_COUNTRIES}` | Where Render / Neon / R2 / the email provider keep data (looked up at P-3 / K4) |
| `{EMAIL_PROVIDER}`, `{LIABILITY_CAP}`, `{GOOGLE_PLAY_LINK}`, `{WINDOWS_DOWNLOAD_LINK}`, `{YEAR}` | Added while drafting (see `drafts/README.md` §1) |

**French:** every public document gets a French version (`/fr/privacy`, `/fr/terms`, …) with the same placeholders. Each page links to
the other language. The app's links follow the device language (French device → French page). ⚖️ Whether the **app's screens** also need
French (Bill 96 talks about software too) is a lawyer question for later. Translating the whole app is a big job and isn't planned.

### 6.1 Privacy Policy (`/privacy` on your domain)
1. **Who we are**: legal name (D-6), Alberta, contact.
2. **Privacy officer**: title + `privacy@<domain>` (G19, PIPA s.5, Law 25).
3. **What we collect**: one short section per group in §3.1 (account, sign-in security, your business data, files, device info).
4. **What we don't do**: no ads, no analytics, no tracking, no selling, no sharing except the service providers below.
5. **Why**: each group's purpose (run the app, keep your account safe, legal record of consent).
6. **Google sign-in**: exactly what Google gives you (`sub`, email, and name only if G18 keeps it) and that it's only used to sign
   you in. *(Required by Google's API Services User Data Policy, and checked during brand verification.)*
7. **Service providers + countries** (§3.3), and that data may be stored outside Canada under those countries' laws; the person to
   ask about it (PIPA s.13.1).
8. **How long**: the retention table (until deletion; audit log 90 days; replies 90 days; backups N days; server logs N days).
9. **Security**: in plain words (encrypted connections, hashed passwords + codes, emailed code at every password sign-in, lockouts,
   private files, GPS removed from photos). What's on *your* device and how to protect it (G7).
10. **Your rights**: access (Download my data), correction (edit in the app), deletion (Delete account + web request page),
    withdrawing consent (= deleting), how to complain to us, then to the **Privacy Commissioner of Canada** or **Alberta's OIPC**.
11. **Age**: the app is for adults only (D-3); accounts found to belong to minors are deleted.
12. **Customer age groups** (G10).
13. **Breaches**: we'll tell you and the commissioners if a breach could seriously harm you.
14. **Changes**: version + date at the top; big changes → asked to agree again in the app.

### 6.2 Terms of Service (`/terms`)
1. Who we are, what the service is (inventory + market sales tool for makers/vendors).
2. **Eligibility**: 18+ (D-3), Canada only for now, one person per account.
3. **Your account**: keep your password and devices safe; tell us about misuse.
4. **Your content is yours**: you own your products, photos, patterns, sales data. You give us only the permission needed to store,
   process (compress) and show it back to you.
5. **Uploading**: only upload files you have the right to use (paid patterns: for your own use under their licence); no illegal
   content; copyright complaints to `<contact>`; we may remove content after a valid complaint (G9).
6. **Acceptable use**: no attacking the service, no scraping, no automated abuse, no reselling access.
7. **Storage limits**: 1 GB per user (K2), file types + sizes.
8. **Free service, "as is"**: no warranty; the app is a record-keeping tool and **not tax or accounting advice**; keep your own
   records (export exists).
9. **Liability limit**: ⚖️ wording and cap.
10. **Ending**: you can delete your account any time; we can suspend accounts that break the terms; what happens to your data.
11. **Changes to the terms**: how you're told, re-accept in the app.
12. **Law**: Alberta + Canada, Alberta courts. ⚖️
13. **Contact**.

### 6.3 Delete your account page (`/delete-account`): needed by Google Play
How to delete in the app (Account → Delete account); what's deleted (everything in §3.1 marked ✅, files included); what's kept and
for how long (audit log 90 days, backups N days); **how to ask by email if you can't sign in** (send from the account's email; we
verify and delete within 30 days).

### 6.4 Home page (`/`)
What the app is (Google's reviewers reject a bare login page), screenshots, download links (Play, Windows), links to Privacy, Terms,
Delete account, contact. **Same privacy URL as the Google consent screen.** No cookies, no analytics, no external fonts (G1 applies here too).

---

## 7. Internal documents (kept in `claude-notes/legal/`, not public)

The law expects these to **exist**, even if nobody ever asks for them.

### 7.1 Privacy management notes (PIPEDA "accountability", PIPA s.6)
One page: who the privacy officer is, the data map (§3, linked), retention rules, where consent records are, how requests are
handled (7.4), when this file is reviewed (once a year + before any new feature that touches personal info, e.g. Square).

### 7.2 Quebec privacy impact assessment (only if D-1 keeps Quebec in)
A short form: what data goes outside Quebec, to whom, how it's protected (encryption, contracts = the providers' data processing
terms), conclusion. About one page.

### 7.3 Breach plan (L3) + breach register
1. **Contain**: revoke tokens (`logout-all` for everyone if needed), rotate keys (SECRET_KEY, R2, email, Google secret), take the
   affected part offline.
2. **Assess**: what data, how many people, could it cause **"real risk of significant harm"** (how sensitive + how likely misused).
3. **Report** if yes: **Privacy Commissioner of Canada** (PIPEDA), **Alberta OIPC** (PIPA s.34.1), **Quebec CAI** (if Quebec users
   affected); tell affected users by email; tell other organizations that could reduce the harm.
4. **Record every breach**, even small ones, in the register (date, what, who, decision + why), **kept 24 months** minimum.
5. **Review**: what to fix so it doesn't happen again.
Includes the commissioners' current reporting links (Claude looks them up when writing L3).

### 7.4 Request procedures
Access / correction / deletion-by-email / complaints: how to check it's really them (reply from the account's email + one detail),
answer **within 30 days**, free of charge, log each request (date, type, done).

### 7.5 Service-provider list
The §3.3 table + a link to each provider's privacy/data-processing terms + region chosen. Updated when a provider changes.

---

## 8. Platform requirements (beyond the law)

**Google sign-in (L5):** production project; consent screen with app name, logo, support email, home/privacy/terms URLs on **your**
domain, verified in Search Console; scopes `openid email` (+ `profile` only if G18 keeps it): these are not "sensitive" scopes, so
only **brand verification** is needed (no security assessment); follow Google's sign-in button branding rules; production callback URL.

**Google Play (L6):**
- **Data safety form**, answered from §3: data collected = name/email/user IDs (account), photos + files (user content), "other"
  business info (inventory, sales); purpose = app functionality + account management + security; **not shared**; **encrypted in
  transit**; **users can request deletion**; no ads. (Claude writes the exact answers when L6 starts, checked against Google's current
  definitions, e.g. whether IP addresses used only for security count.)
- **Account deletion**: in-app (built) + web URL (§6.3).
- **Target audience: 18+ only**; content rating questionnaire.
- **App access**: reviewer login (L4).
- **Target API level**: whatever Play requires at upload time (check in L6).
- Privacy policy link in the listing **and** inside the app (Account page).
- New personal developer accounts: closed test with testers first.

**Windows (L7):** signed installer (avoids SmartScreen warnings); installer or first screen links Terms + Privacy.

---

## 9. The full step list

Each step is its own reply: plan check → snippets + why → mini test → notes updated (working rules §8).

| Step | What | Who | Depends on |
|---|---|---|---|
| **Stage A** | You run the test steps for A9b–A9f and A10 (Claude writes one combined checklist), we fix what fails. Includes: Google first-sign-in shows both boxes | You + Claude | – |
| **G-a** | Bundle fonts + Bootstrap in the app (G1). ✅ **applied 2026-11-28**: Poppins 400–800 normal+italic (latin) + OFL licence, Bootstrap 5.3.8 (hash-identical to the CDN copy); unused Montagu Slab + Open Sans dropped; build 0 errors; user to test (checklist 12) | Claude | A |
| **G-b** | LogService: network/PC path Debug-only, no personal data in logs, delete log on logout + account delete (G2). ✅ **applied 2026-11-28**: log in `AppData/logs/app.log` on every platform, Logazmic Debug-only, `ClearLog` deletes the folder on sign out + account delete. Log content checked: usernames + product/category/market names, **no** passwords/codes/tokens/emails → kept (local only, deleted at sign out). Debug + Release build 0 errors; NLog clear/restart tested 4/4; user to test (checklist 13) | Claude | A |
| **G-c** | `.gitignore` + untrack media/.vs; check repo visibility; history clean-up only if needed (G3) | Claude + you | – |
| **G-d** | Drop SessionAuthentication; `ADMIN_URL` from `.env` (G4, G21). ✅ **applied 2026-11-28**: API accepts only knox tokens; `ADMIN_URL` setting (default `admin/`, trailing slash added if missing). Test client: 4/4 default, 5/5 with a secret address (rolled back). **At deploy (P-3):** set `ADMIN_URL` on Render to a long random path | Claude | A |
| **G-e** | `cleanup_auth_rows` also sweeps ProcessedRequest + old axes rows; runs daily in production (G5, G6, G15). ✅ **applied 2026-11-28**: logic moved to `inventory/cleanup.py`; `DailyCleanupMiddleware` runs it once a day in a background thread (in-memory hourly check + `cache.add` so only one process runs it); ProcessedRequest 90 d, axes AccessLog 90 d, axes counters 1 d; **`AXES_DISABLE_ACCESS_LOG = True`** (axes was keeping every sign-in forever, a duplicate of AuthEvent). Test 10/10 (rolled back) | Claude | D-5 |
| **G-f** | Google scope: drop `profile` if the name isn't used (G18). ✅ **applied 2026-11-28**: the server only ever read `sub`, `email`, `email_verified`, `nonce`, so scope is now `openid email`; redirect checked (rolled back). Optional for the user: remove `profile` from the Google Cloud consent screen's scopes too | Claude | A |
| **G-g** | New Google accounts go through the Accept Terms page (G25). ✅ **applied 2026-11-28**: backend check 11/11 (rolled back), app compiles; user to test (checklist 10.2) | Claude | A |
| **L2 draft** *(now)* | Draft Privacy Policy, Terms, delete-account page, home text in **English + French**, with placeholders (§6.0). Kept in `claude-notes/legal/drafts/` until there's a domain. ✅ **drafted 2026-11-28** (8 files + README); user to review | Claude drafts, you review | G-steps (so they describe the fixed app) |
| **L3 draft** *(now)* | Internal documents (§7). ✅ **drafted 2026-11-28** in `legal/internal/` (privacy management, breach plan + register, request procedures + log, service providers, Quebec assessment); user to review | Claude drafts | L2 draft |
| *🕓 everything below in this table* | *Keep in mind, not now (user, 2026-11-28): deployment steps. Stage E's code checks (G23 access test, audits) can still run early* | | |
| **K1–K5** | Files (roadmap Part 1). Extra checks from this audit: GPS stripping tested; delete-account removes R2 files; quota in Terms | Claude + you | G-steps |
| **P-1** | Domain | You | D-6 |
| **P-2** | Email provider + SPF/DKIM/DMARC; provider added to §7.5 | You + Claude | P-1 |
| **P-3** | Production settings, **fresh secret key** (G24), **regions checked** (G13), backup + log retention numbers written down (G11) | You + Claude | P-1 |
| **L0** | Business identity: your legal name or registered trade name (G20) | You | D-6 |
| **L2** | Write Privacy Policy, Terms, delete-account page, home page text (§6) | Claude drafts, you review | P-2, P-3, K-steps |
| **L1** | Public pages on the domain, real links in the app (G17), `TERMS_VERSION` bumped | Claude | L2 |
| **L3** | Internal documents: privacy notes, breach plan + register, request procedures, provider list, Quebec assessment if D-1 (§7) | Claude drafts | L2 |
| **L4** | Reviewer login | Claude | P-2 |
| **Stage E** | Final review: endpoint access test (G23), `check --deploy`, `pip-audit`, `dotnet list package --vulnerable`, §12 checklist | Claude + you | all above |
| **L5** | Google production sign-in | You (Claude's checklist) | L1, Stage E |
| **L6** | Google Play (Data safety from §3) | You (Claude's checklist) | L5 |
| **L7** | Windows installer | Claude plans | Stage E |
| **L8** | Lawyer review of Terms + Policy + the ⚖️ list. Suggest before going public; must be before payments | You | L2 |

---

## 10. Decisions only you can make

| # | Question | Claude's suggestion | Blocks |
|---|---|---|---|
| **D-1** | **Quebec.** Google Play can't hide an app from one province. Keep Quebec in (French Terms + Policy, plus Law 25's extra paperwork) or say "not offered in Quebec yet" in the Terms? | **Keep Quebec in, do Law 25's paperwork (cheap: §7.2 + officer contact), and ask the lawyer (⚖️) whether a free app needs French Terms right away.** If yes, have the Terms + Policy translated professionally. Not machine translation for a legal text | L2, L3 |
| **D-2** | Privacy officer: you, by role? Which contact email? | You, title "Privacy Officer", `privacy@<domain>` (forwards to your inbox) | L2 |
| **D-3** | Age: "18 or older", or "18 or older **and** the age of majority where you live" (that would lock out 18-year-olds in BC etc.)? | **18+ as you decided**; free app, low risk; ⚖️ revisit when payments come | L2 |
| **D-4** | Device cache: disclose + rely on the OS, or encrypt the SQLite file in the app? | Disclose + OS for now | L2 |
| **D-5** | Daily clean-up: Render Cron Job (paid, ~$1+/month) or run from inside the app's requests (free, a few lines)? | Inside the app (free) | G-e |
| **D-6** | Whose name is on the Terms: your own legal name, or a business/trade name (register it in Alberta)? Incorporate? ⚖️ | Ask the lawyer about incorporating; until then, your legal name or a registered trade name | P-1, L2 |
| **D-7** | Is the GitHub repo public? | Check; make it private if it is (code is fine, but the history has test files) | G-c |

---

**Status of the decisions (2026-11-28):** D-1 ✅ Quebec in + French documents · D-2–D-5 ✅ Claude's suggestions as defaults ·
D-6 🕓 no name yet, placeholders · D-7 🕓 moved to the new-repo audit (§13).

## 11. Later: when Square (or any payment) is added

Not planned now. When it comes, **before building**:
- Re-run §3 (new data: Square merchant id, OAuth tokens, transactions) and §5.
- Square's developer terms + its own 18+ rule; tokens stored encrypted; Square becomes a provider in §7.5.
- Payment-card data must **never** touch our server (Square handles it); confirm the PCI scope stays with Square.
- Terms: consumer protection rules if anything is paid; refunds; taxes (GST registration once revenue passes the threshold) ⚖️.
- Bump `TERMS_VERSION`, update the Play Data safety form ("financial info").
- Revisit D-3 (age of majority) with the lawyer.

---

## 12. Final launch checklist (Stage E: tick every line)

**Data + privacy**
- [ ] §3 data map re-checked against the code on launch day (no new fields since writing)
- [ ] No external requests from the app except our API and Google sign-in (G1 fixed, checked with a network log)
- [ ] Logs: no personal data/secrets on device or server (G2, A10j)
- [ ] Retention clean-up running daily in production (G6), numbers match the policy
- [ ] Delete account removes DB rows **and** R2 files **and** device data **and** `app.log`; tested end to end
- [ ] Export works; what it leaves out is explained
- [ ] GPS/metadata stripped from uploaded photos (tested with a geotagged photo)

**Security**
- [ ] Endpoint access test: user B gets 404 on all of user A's ids (G23)
- [ ] `check --deploy` clean with production settings; fresh secret key (G24); DEBUG off
- [ ] `pip-audit` + `dotnet list package --vulnerable` clean
- [ ] Admin at a secret path, strong password (G21); SessionAuthentication gone (G4)
- [ ] R2 bucket has no public URL; files only via the owner check
- [ ] Media/.env/db not in git (G3)

**Legal**
- [ ] Privacy Policy, Terms, Delete-account, Home live on the domain, no cookies/trackers on them
- [ ] Links in the app (signup, Google first sign-in, Accept Terms, Account) open the real pages
- [ ] `TERMS_VERSION` matches the published version date
- [ ] Privacy officer + contact published; `privacy@` mailbox receives mail
- [ ] Breach plan, breach register, request procedures, provider list saved in `claude-notes/legal/`
- [ ] Quebec decision (D-1) done
- [ ] Lawyer review done, or consciously scheduled before payments (L8)

**Stores**
- [ ] Google consent screen verified; URLs match exactly
- [ ] Play: Data safety = §3; target audience 18+; deletion URL; reviewer login works with the real emailing switched on
- [ ] Windows installer signed; links Terms + Privacy

---

## 13. Moved to the new 2.0 repo audit (user, 2026-11-28)

The user will make a new repo with only the 2.0 code (one big pull request) and run a full audit **before** that. These items wait for it:
- **G3:** media files, `.vs/` and other local files committed; no root `.gitignore`. The new repo starts with a proper `.gitignore`
  (`media/`, `db.sqlite3`, `.env`, `.vs/`, `staticfiles/`, `bin/`, `obj/`, `venv/`) so none of it comes across.
- **G24:** the old secret key lives in this repo's history. A fresh repo leaves that history behind; production still gets a brand-new key.
- **D-7:** visibility of the old and new repos.
- Also for that audit: `git log` / a secret scanner over the new repo's first commit (no keys, no `.env`, no real user data or patterns).
