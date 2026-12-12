# Internal privacy documents (L3)

*Drafted by Claude 2026-11-28. **Not public.** The law expects these to exist and be kept up to date, even if nobody asks for them.
Plan: `../01-legal-security-audit-plan.md` §7. Not legal advice; ⚖️ marks lawyer questions (L8).*

| File | What it's for | Use it when |
|---|---|---|
| `01-privacy-management.md` | Who's responsible, the 9 rules, where the evidence lives, review history | Once a year, and before any feature that touches personal info |
| `02-breach-plan.md` | Step-by-step: contain → assess → report → record → learn; commands; email template | Something leaked or might have |
| `03-breach-register.md` | Record of every breach (keep 5 years) | Every incident, even small |
| `04-request-procedures.md` | Access, correction, deletion by email, complaints, minors, police: answer within 30 days | Someone emails `{PRIVACY_EMAIL}` |
| `05-request-log.md` | Record of every request | Every request |
| `06-service-providers.md` | Every company that handles user data, region, terms, secrets, rotation log | Adding/changing a provider, rotating a secret |
| `07-quebec-privacy-impact-assessment.md` | The Law 25 assessment for data leaving Quebec | Fill regions at P-3/K4; redo if providers or data change |

**Placeholders used here** (in addition to `../drafts/README.md` §1): `{REVIEW_DATE}`, `{RENDER_REGION}`, `{NEON_REGION}`,
`{R2_LOCATION}`, `{EMAIL_REGION}`, `{RENDER_DPA_LINK}`, `{NEON_DPA_LINK}`, `{CLOUDFLARE_DPA_LINK}`, `{EMAIL_DPA_LINK}`.

**Lawyer questions from these files (add to `../drafts/README.md` §4):**
7. Breach register: is 5 years the right retention (Quebec), and is the "real risk of significant harm" test written correctly for all
   three laws?
8. Is the short Quebec assessment enough for a small free app?
9. Police/court requests: what to check before answering.

**Things to verify when it matters** (facts written from Claude's knowledge, not looked up today): each commissioner's current breach
form and wording; Quebec's register retention period; PIPEDA's extension rule. Look them up when writing to a commissioner or at L8.
