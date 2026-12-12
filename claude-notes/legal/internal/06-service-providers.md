# Service providers (internal)

*Every company that handles users' personal information for us. Matches the Privacy Policy §6. Update both together.
"Region" and "terms" are filled in when each account is set up for production (P-1…P-3, K4).*

| Provider | Role | Personal info it handles | Region chosen | Data-processing / privacy terms (link) | Secret(s) we hold, where | Status |
|---|---|---|---|---|---|---|
| **Render** | Runs the Django server | Everything passing through the API; server logs (IPs, URLs) | {RENDER_REGION} | {RENDER_DPA_LINK} | Deploy access (your Render login) | In use (dev/test) |
| **Neon** | Postgres database | All account + business data, consent records, audit log | {NEON_REGION} | {NEON_DPA_LINK} | `DATABASE_URL` (Render env + your `.env`) | In use (dev/test) |
| **Cloudflare R2** | File storage (photos, patterns) | Product photos, pattern files | {R2_LOCATION} | {CLOUDFLARE_DPA_LINK} | R2 key id + secret (Render env only) | K4, not yet |
| **{EMAIL_PROVIDER}** | Sends emails | Email addresses, email contents (codes, links) | {EMAIL_REGION} | {EMAIL_DPA_LINK} | API key / SMTP password (Render env) | P-2, not yet |
| **Google (Sign-in)** | Identity provider for "Sign in with Google" | Learns the person signed in to our app; gives us `sub` + email | Global (US) | Google API Services User Data Policy | `GOOGLE_CLIENT_SECRET` (Render env + `.env`) | In use (dev project) |

**Not service providers for user data** (listed so nobody wonders):
- **Google Play / Microsoft:** distribute the app under their own policies; they don't get data from our server.
- **GitHub:** holds the code only. No user data or secrets must ever be in it (new-repo audit, §13 of the audit plan).
- **ngrok:** development only, carries test traffic from your PC. Not used in production.
- **Fontsource / jsDelivr / Google Fonts:** not contacted any more (G-a); files are inside the app.

## Before adding a new provider
1. Do we really need it? What's the least data it can work with?
2. Where does it store data? Does it have data-processing terms / a security page?
3. Add a row here, update the Privacy Policy §6 (+ French), and if users' data goes somewhere new, treat it as an important change
   (bump `TERMS_VERSION`). Quebec: update the assessment in `07-quebec-privacy-impact-assessment.md`.

## Rotating a secret (breach or routine)
Provider dashboard → create new key → paste into Render's environment → redeploy → delete the old key → note the date here.

| Date | Secret rotated | Why |
|---|---|---|
| | | |
