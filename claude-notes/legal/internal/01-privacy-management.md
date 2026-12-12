# Privacy management notes (internal)

*Written 2026-11-28 (L3). Not public. This is the "accountability" record PIPEDA (Principle 1), Alberta PIPA (s.5–6) and Quebec
Law 25 (s.3.1–3.2) expect a business to keep: who's responsible, what the rules are, and where the evidence lives.
Not legal advice; checked by the lawyer at L8.*

---

## 1. Who's responsible

| Role | Who | Contact |
|---|---|---|
| **Privacy Officer** (Quebec: *Responsable de la protection des renseignements personnels*) | {INSERT_LEGAL_NAME_HERE}'s owner (you) | {PRIVACY_EMAIL} |
| Answers questions about service providers outside Canada (Alberta PIPA s.13.1) | Privacy Officer | {PRIVACY_EMAIL} |

Quebec law makes the person with the highest authority in the business the privacy officer by default, unless they delegate it
in writing. That's you either way. The title + contact must be **published on the website** (it's in the Privacy Policy §1).

If someone else ever helps run the app (an employee, a contractor with access to the server or database), add them here with what
they can access, and have them agree in writing to keep personal information confidential.

## 2. The rules we follow (one line each)

1. **Collect only what's needed.** New field or new data → first ask "what is it for?", then update the data map and the Privacy Policy
   (`../01-legal-security-audit-plan.md` §3, `../drafts/`). Examples already applied: Google `profile` scope dropped (G-f), axes
   sign-in log switched off (G-e).
2. **Use it only for the stated purposes** (Privacy Policy §4). A new purpose means a policy change **and** asking users again
   (bump `TERMS_VERSION`).
3. **Keep it only as long as stated.** The numbers live in `inventory/cleanup.py` and run daily (G-e). Changing a number = changing
   the Privacy Policy §7 at the same time.
4. **Consent is a real tick**, recorded with version + time + IP (`UserSecurity`). Both signup paths do this (G-g).
5. **No analytics, ads, crash reporting, location or new permissions** without updating the policy + Play Data safety form first.
6. **Only transactional emails** (CASL). Never newsletters/marketing without a separate opt-in.
7. **Each account sees only its own data.** Every new endpoint filters by `request.user` and returns 404 for other people's ids.
8. **Privacy by default** (Law 25): the app has no public profiles, sharing or tracking features. If any are ever added, they start
   **off**.
9. **Secrets never in git, logs, or the app.** (`.env`, BlankSecretsFilter, G-b.)

## 3. Where the evidence lives

| What | Where |
|---|---|
| Data map (every field, purpose, retention, providers) | `../01-legal-security-audit-plan.md` §3 |
| Consent records | `TermsAcceptance` table: one row per acceptance (version, time, IP, 18+, how), never edited, deleted with the account (F11); `UserSecurity` holds the latest one (terms_version, terms_accepted_at, terms_accepted_ip, confirmed_18_plus); audit log `terms_accepted` events (90 days) |
| Security log | `AuthEvent` table, 90 days |
| Retention rules (code) | `inventory/cleanup.py` |
| Service providers | `06-service-providers.md` |
| Breach plan + register | `02-breach-plan.md`, `03-breach-register.md` |
| Requests (access, correction, deletion, complaints) | `04-request-procedures.md`, `05-request-log.md` |
| Quebec privacy impact assessment | `07-quebec-privacy-impact-assessment.md` |
| Published policies | `../drafts/` (until L1), then the website |

## 4. When to review this folder

- **Once a year** (put a date in your calendar: {REVIEW_DATE}).
- **Before** any feature that touches personal information: Square/payments, new data fields, a new service provider, analytics,
  photos from the camera, anything that sends data somewhere new. (Square already has its own checklist: audit plan §11.)
- **After** any breach or complaint.

Each review: re-check the data map against the code, re-check provider regions, update `TERMS_VERSION` if the policy changed, and write
one line below.

## 5. Review history

| Date | What was checked / changed | By |
|---|---|---|
| 2026-11-28 | Folder created (L3). Audit fixes G-a, b, d, e, f, g built the same day | Claude (draft), you (to review) |
