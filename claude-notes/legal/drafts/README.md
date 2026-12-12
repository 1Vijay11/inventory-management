# L2 drafts: public legal pages (English + French)

*Drafted by Claude 2026-11-28 from `../01-legal-security-audit-plan.md` §3 (data map) and §6 (contents), checked against the code
after G-a…G-g. **Drafts only: not legal advice, not published.** They become web pages at L1, once there's a domain.*

> **Moved 2026-11-28:** the 8 documents now live in **`Inventory_management_django_backend/legal_documents/`** and are served by
> Django at `/privacy/`, `/terms/`, `/delete-account/` (+ `/fr/...`) with a Draft banner (`legal/03-legal-pages-plan.md`). Edit them THERE.
> This README stays as the notes about them. The home page files are there too but not served yet (L1).

| File | Page (at L1) |
|---|---|
| `privacy-policy.en.md` / `.fr.md` | `/privacy` · `/fr/privacy` |
| `terms.en.md` / `.fr.md` | `/terms` · `/fr/terms` |
| `delete-account.en.md` / `.fr.md` | `/delete-account` · `/fr/delete-account` (Google Play needs this URL) |
| `home.en.md` / `.fr.md` | `/` · `/fr/` (Google's reviewers need a real home page) |

## 1. Placeholders (one search-and-replace each at launch)

| Placeholder | Fill in with | When known |
|---|---|---|
| `{INSERT_LEGAL_NAME_HERE}` | Your legal name, or registered trade name / company | When you choose (D-6) |
| `{INSERT_APP_NAME_HERE}` | The app's public name | When you choose |
| `{PRIVACY_EMAIL}` / `{SUPPORT_EMAIL}` | e.g. `privacy@domain` / `support@domain` | P-1 domain |
| `{EFFECTIVE_DATE}` | Same date as `settings.TERMS_VERSION` | Publishing day |
| `{EMAIL_PROVIDER}` | The email-sending company | P-2 |
| `{HOSTING_COUNTRIES}` | Where Render / Neon / R2 / email provider keep data (e.g. "the United States") | P-3 / K4 |
| `{BACKUP_DAYS}` / `{SERVER_LOG_DAYS}` | Neon's restore window / Render's log retention on your plans | P-3 |
| `{LIABILITY_CAP}` | e.g. "$100 CAD" | ⚖️ lawyer |
| `{GOOGLE_PLAY_LINK}` / `{WINDOWS_DOWNLOAD_LINK}` / `{YEAR}` | Store link / installer link / year | L6 / L7 |

## 2. Sentences that are only true after Part 1 (files)

Marked `<!-- needs K1 -->`, `<!-- needs K2 -->`, `<!-- needs K4 -->` in the drafts. **Don't publish until each is built**, or take the sentence out:

| Marker | Claim | True after |
|---|---|---|
| ~~needs K1~~ | Photos and pattern files are private, only the owner can open them | ✅ K1 built 2026-11-28: markers removed from the drafts |
| ~~needs K2~~ | Photos are shrunk and GPS/hidden data removed; 1 GB storage per account | ✅ K2 built 2026-11-28: markers removed |
| needs K4 | Cloudflare R2 stores the files | K4 |

## 3. Where each claim comes from (re-check on publishing day)

| Claim | Source in the code |
|---|---|
| Only Google `sub` + email + email_verified are asked for | `google_start` scope `openid email` (G-f); `google_callback` reads only these |
| Consent = version + time + IP + 18+ | `UserSecurity` fields; `signup`, `terms/accept/`; Google signups go through Accept Terms (G-g) |
| Passwords hashed with Argon2; codes/links/tokens hashed | `PASSWORD_HASHERS`; `EmailCode`, `ActivationLink`, knox, `LinkTicket` models |
| Code on every password sign-in | A5 (`login/` → `code_required`) |
| 5 wrong passwords → 15 min lock; rate limits | `AXES_*` settings (A10b), throttles (A10a) |
| Retention 90 d / ~1 d / 1 d / 90 d, daily | `inventory/cleanup.py` constants + `DailyCleanupMiddleware` (G-e) |
| Devices expire after 30 days unused | `REST_KNOX` TTL + auto-refresh (A3a) |
| Device log never sent, deleted at sign-out | `LogService` (network target Debug-only), `AuthService` (G-b) |
| No external requests from the app | `wwwroot/index.html` (G-a) |
| Offline copy deleted at sign-out if nothing unsent; everything on account delete | `AuthService.LogoutAsync` / `DeleteAccountAsync` |
| Export = account file + CSVs, not photos/patterns | `account_export` (A9e) |
| Delete: type DELETE + password, or emailed code for Google-only | `account/delete/start/` + `account/delete/` (A9d) |
| No analytics/ads/location/camera | `.csproj` packages, `AndroidManifest.xml` permissions |
| Customer age group options | `Sale.CUSTOMER_CHOICES` |

## 4. Questions for the lawyer (⚖️ in the drafts)

1. Terms §8: the liability cap amount and wording; is the "free service" limit enforceable?
2. Terms §11: Alberta law + courts, with the consumer carve-out (Quebec). Is that right?
3. Terms §12 + Bill 96: is "both versions equal" enough, or must the French be presented first / prevail for Quebec users? Do the
   **app's screens** need French too?
4. Age: 18+ while the age of majority is 19 in some provinces (D-3). Any problem for a free app?
5. Privacy Policy §6: is the "outside Canada" wording enough for Alberta PIPA s.13.1 and Quebec Law 25 (plus the internal
   assessment in L3)?
6. Incorporate or not (D-6), and whose name goes on the documents.
7. Breach register: 5-year retention (Quebec) and the "real risk of significant harm" test for all three laws (`../internal/02-breach-plan.md`).
8. Is the short Quebec privacy impact assessment enough (`../internal/07-…`)?
9. Police/court requests: what to check before answering.
10. Privacy Policy §3.1 was reworded on 2026-12-02 ("**each** version you accepted … the earlier one is kept too", F11)
    without a version bump, because nothing is launched yet. After launch, does a wording change like that need re-acceptance?

## 5. French

Written by Claude in Canadian French (Office québécois de la langue française vocabulary: *courriel*, *renseignements personnels*,
*téléverser*, *Responsable de la protection des renseignements personnels*). **Needs a professional translator or lawyer check before
publishing** (planned in the audit plan). The app's screens are English-only, so `DELETE` is typed in English even on the French page.

## 6. Found while drafting (added to the audit plan as G26) ✅ fixed 2026-11-28 (option A, `../02-g26-plan.md`); pages updated

The delete-account page says other devices keep their offline copy until the app is opened there. When the account is deleted, every
other device's token stops working, and on its next request the app gets a 401 and goes to Login, but **A3c keeps the offline cache on a
401** (on purpose, for an expired session). For a deleted account that cache belongs to nobody. Fix idea: when the server says the account
no longer exists, wipe that user's cache. Small; decide when we get to it.

## 7. Publishing checklist (at L1)
- [ ] All placeholders filled; no `{` left (search for it)
- [ ] Every `needs K` marker either true or removed
- [ ] French checked by a professional
- [ ] Lawyer's answers applied (§4)
- [ ] `settings.TERMS_VERSION` = `{EFFECTIVE_DATE}`, so everyone re-accepts (A9f)
- [ ] App links (Signup, Login hint, Accept Terms, Account) point at the real pages, in the device's language
