# 04 · Carried over from the old roadmap and audit

*Written 2026-12-11 (user, Q1: "store any concerns or test ideas that the roadmap brought up"). The old roadmap
(`roadmap-to-launch.md`) is mostly done; this file keeps everything from it, the audit and `known-issues.md` that is still open,
so nothing gets lost. Each line points at where the detail lives. Bugs from this list are also copied into `05-bug-and-test-log.md`.*

---

## 1. Steps still to do

| Item | What | Where it goes in v2 | Detail |
|---|---|---|---|
| **Phase 4 tests** | The user's own app tests: admin account (Part A), 22 open app tests from Stages 3–11 (Part B), real Google with 2 throwaway accounts (Part C), T-CLI-1…8 (Part D) | Before v2 coding starts (they test code v2 builds on) | `audit/08-phase4-checklist.md` |
| **A-11** | Your everyday `Jayden` account is still superuser + staff on dev. Make a separate staff-only admin account. | Phase 4 Part A. Matters for ADMIN-1 | `audit/08-phase4-checklist.md` Part A |
| **K4** | Cloudflare R2 private storage | Deploy time | `roadmap-to-launch.md` Part 1 |
| **K5** | Import the old account's pattern files. Planned to match products **by SKU**: with DATA-1 (optional SKU) it must match by product id or name instead. | After DATA-1 | `roadmap-to-launch.md` Part 1 |
| **P-1…P-3** | Own domain, real email sending (emails only print in the terminal today), production settings | Before any public release | `roadmap-to-launch.md` Part 2 |
| **L1–L8** | Legal pages, documents, breach plan, reviewer login, Google production, Google Play, Windows installer, lawyer | Publishing. **Add Apple** (App Store listing, Sign in with Apple) now that Apple is first (IOS) | `roadmap-to-launch.md` Part 2, `legal/` |
| **G-c** | GitHub audit of the new repo | When the new GitHub repo is made (same time as TEST-3) | `legal/01-legal-security-audit-plan.md` |
| **KI-F9b** | Delete the old "activation link no longer used" page around 2027-03 | Any time after 2027-03 | `known-issues.md` |

## 2. Open questions from the old roadmap

| # | Question | Status |
|---|---|---|
| R1 | Where are the old account's pattern files physically (PC `media/`, old Render service, copies)? | Open, blocks K5 |
| R2 | OK with the compression design (1600 px WebP + 400 px thumbnails, 2400 px pattern images, lossless PDF tidy, 1 GB quota)? | Built (K1–K3) on Claude's defaults; never formally confirmed |
| R3 | OK to buy a domain? A name in mind? | Open. Ties to the app name (Q20) and the website (WEB) |

## 3. Concerns still standing

| # | Concern | What would fix it | Where |
|---|---|---|---|
| C1 | **Custom-scheme sign-in interception (KI-4):** an app on the phone that claims `vividlyhooked://` could catch a Google sign-in code. | A claimed https redirect (Android App Links / Apple Universal Links) at deployment (W13). **Apple first makes this more relevant: plan Universal Links in IOS.** | `audit/06-fix-plan.md` F6 concerns |
| C2 | **Rate-limit burst (B-6, accepted):** 40 parallel requests vs a 10/min limit let 15 through. The limits that matter are exact database counts since F7b. | Accepted. TEST-1 load tests should re-measure it. | `audit/03-findings-log.md` |
| C3 | **The CSV export is slow (B-7):** 20,000 products → 45 s and 9,000+ queries; one request ties up a server worker. | Rewritten in IO-1 (Excel export) | `audit/03-findings-log.md` |
| C4 | **The old CSV import endpoint (B-11) is still live:** no size limit, whole file in memory, non-UTF-8 → 500, raw database errors returned, not atomic, not idempotent. | Replaced (and the old endpoint removed) in IO-2 | `audit/03-findings-log.md` |
| C5 | **Password policy vs NIST (A-17):** kept by your choice (12+ chars with capital, number, special). | No change unless you want it; DS-14 shows the rules live | `audit/03-findings-log.md` |
| C6 | **Deleting users in Django admin (Z5):** keep delete working (current) or lock it. | Revisit with ADMIN | `audit/06-fix-plan.md` Stage 11 concerns |
| C7 | **Deploy order:** run `migrate` BEFORE starting the new code (else deleting any user fails). Same rule for every v2 migration. | Write into the deploy checklist | `project-status.md` Stage 11 |
| C8 | **Lawyer questions** already collected (incl. consent wording, Z7). Add the new ones: payments, coupons, admin stats per user, AI import if ever. | L8 | `legal/drafts/README.md` §4 |
| C9 | `Blazor_Maui_Inventory_webapp-1.csproj` is a leftover duplicate project file. | Delete when convenient | `decisions-log.md` 2026-11-22 |
| C10 | **Privacy Policy changes** every time we collect something new (business profile, logo, custom fields, admin activity stats, subscription data, Square). Each = EN + FR edit + `TERMS_VERSION` bump. | One policy update per feature that adds data | `legal/03-legal-pages-plan.md` "How to publish a policy change" |

## 4. Known issues folded into v2

| KI | What | Goes into |
|---|---|---|
| KI-1 | Switching accounts keeps the old account's running market, filters and settings | DATA-4 (settings per account / layout profiles) + a "reset on sign-out" step |
| KI-2 | Sign-in with a number as `device_name` → 500 | Small fix, any time (bug log B-2) |
| KI-3 | Category / subcategory cache replaced in two steps, not one transaction | Small fix, any time (bug log B-3) |
| KI-4 | Custom-scheme interception | C1 above |
| KI-5 | Download the whole cache on first sign-in; "not downloaded yet" instead of "no data" offline | DATA-6, and the skeleton / empty states (DS-8, DS-11) |

## 5. Test ideas already collected

Nothing to copy: these stay where they are and feed TEST-1 / TEST-2 when tests start.
- `audit/05-suggested-tests.md`: hundreds of test ideas by area (★ = run in the audit, ⚠ = failed at the time), incl. B18 usernames
  (UN-1…28) and F8 (UA-1…8).
- `audit/retest/`: 12 Python scripts (`t_auth`, `t_verify`, `t_google`, `t_api`, `t_race_strong`, `t_volume`, `t_logscan`, `t_ops3`…)
  that already prove the auth, race, volume and cross-user rules against a live server. They become proper tests in TEST-1.
- `audit/limits-table.md`: every field limit and its exact sentence: the source for the "every field at max / max + 1" tests.
- The phone-side checker tests in Claude's old scratchpads (`limitcheck` 77/77, `f10dcheck` 15/15) are gone with those scratchpads;
  their cases are described in `project-status.md` (F5e, F10d) and get rewritten as xUnit tests in TEST-2.
