# Privacy impact assessment: personal information sent outside Quebec (internal)

*Written 2026-11-28 (L3), because D-1 keeps Quebec users in. Quebec's private-sector privacy law (as changed by Law 25) asks a business
to assess the privacy risks **before** sending Quebec residents' personal information outside Quebec, and to have a written agreement
with the recipient. This is that assessment, kept short to match a small free app. ⚖️ Lawyer to confirm it's enough (L8).
Finish the `{…}` parts when regions are chosen (P-3, K4).*

---

## 1. What leaves Quebec

All of it: the app has no servers in Quebec. A Quebec user's account details, consent record, security log, business data, photos and
pattern files are sent to the providers in `06-service-providers.md`: Render ({RENDER_REGION}), Neon ({NEON_REGION}), Cloudflare R2
({R2_LOCATION}), {EMAIL_PROVIDER} ({EMAIL_REGION}), and Google for sign-in (US). Also to Alberta, where the business is.

## 2. How sensitive is it?

| Information | Sensitivity | Why |
|---|---|---|
| Username, email | Low–moderate | Contact detail; could be used for phishing |
| Password | Low (as stored) | Only a slow, salted Argon2 hash is stored |
| Consent record, IPs, device names, security log | Moderate | IPs hint at rough location; kept 90 days |
| Business data (products, prices, sales, expenses) | Moderate | Commercially sensitive for the user, not about their private life |
| Customer age groups | Low | A rough bracket, never linked to an identifiable person |
| Pattern files | Moderate (copyright value), low (personal) | Private files, not about the user |

No health, financial account, government ID, biometric, precise location or children's information is collected.

## 3. Why it's sent (purposes)

Only to run the app: hosting, database, file storage, sending account emails, Google sign-in (if chosen). No provider may use it for its
own purposes (their data-processing terms say so). Same purposes as Privacy Policy §4.

## 4. How it's protected

- **In transit:** HTTPS everywhere (app ↔ server ↔ providers).
- **At rest:** providers encrypt stored data (check and note each one's statement at P-3); passwords, codes and tokens hashed by us.
- **Access:** only the owner (you) has dashboard access, with 2-step sign-in on each provider (breach plan "prepared in advance").
  Each user only sees their own data (ownership checks on every endpoint; G23 access test before launch).
- **Minimisation + retention:** only what's needed (G-f dropped Google `profile`; G-e switched off axes' sign-in log); old rows deleted
  daily (90 days / ~1 day).
- **Agreements:** each provider's data-processing terms (`06-service-providers.md`), accepted when the production accounts are set up.

## 5. The legal regime where it goes

In **{HOSTING_COUNTRIES}**, authorities may be able to demand access to data held by these companies under local law (for the US, e.g.
law-enforcement orders and national-security laws). The providers' terms generally commit them to resist overbroad requests and to
notify customers where allowed. The Privacy Policy §6 tells users this plainly.

## 6. Conclusion

Given the moderate sensitivity, the limited purposes, the encryption and access controls, and the providers' contractual commitments,
the information will receive **adequate protection** outside Quebec. Sending it is necessary for the app to work at all; users are told
where it goes before they agree. **Decision: proceed**, and redo this assessment if a provider, region or the kind of data changes
(e.g. Square/payments).

| Date | Assessed by | Notes |
|---|---|---|
| 2026-11-28 | Claude (draft) / {INSERT_LEGAL_NAME_HERE} (to confirm) | Regions + agreements still to fill in at P-3 / K4 |
