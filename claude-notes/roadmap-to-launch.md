# Roadmap: file compression + legal & publishing

*Written 2026-11-28, trimmed the same day at the user's request: **only two parts are planned now: (1) files: compression + private
storage, (2) legal & publishing.** Each part still gets the user's OK step by step; ⭐ = Claude's suggestion, ❓ = waiting on the user.*

*Removed from the plan on purpose (2026-11-28, user): testing-backlog phase, production-setup phase, retiring the web pages, admin
dashboard, Apple/iOS/Square. Don't plan or build those unless the user brings them back. Where publishing truly can't work without a
piece of server setup, that piece is listed inside Part 2 as a prerequisite, nothing more.*

---

## Part 1: Files: compression + private storage (A10k)

**Decided:** Cloudflare R2 (private bucket); file types PDF, JPEG, PNG, WebP; max sizes; **compress everything as much as possible**
so hundreds of photos per user is affordable. The private download views stay in this part because the compression runs in the same
upload/download code.

### Compression design

**Product photos: shrunk twice, stored in two sizes.**
1. **On the device, before upload** (app, `Microsoft.Maui.Graphics`, already part of MAUI): max **1600 px** long side, JPEG quality ~85.
   A 3–8 MB phone photo becomes ~0.3–0.5 MB *before* it uses mobile data or sits in the offline upload queue.
2. **On the server, always** (Pillow, already installed; the server can't trust old app versions or Postman):
   - turn the photo upright (`ImageOps.exif_transpose`),
   - **strip all metadata** (EXIF incl. **GPS location**: a privacy fix on its own),
   - full size: max **1600 px**, **WebP quality 80**,
   - **thumbnail**: max **400 px**, WebP quality 75 (lists and the product grid).
3. **Estimate:** full ~120–250 KB + thumbnail ~15–30 KB ≈ **~0.2 MB per photo** → 500 products ≈ ~100 MB per user.
4. The app shows **thumbnails in lists** and the full photo only on the product page, so the device's photo cache stays small too.

**Pattern files: readable first, then as small as is safe.**
- **Images** (photographed/scanned pages): max **2400 px**, WebP quality **85** (stitches stay readable), metadata stripped, no thumbnail.
- **PDFs:** checked to really be a PDF (starts with `%PDF`), then a **lossless** tidy with `pikepdf`; kept only if smaller. No lossy PDF
  squeezing: it can blur charts and small text. If `pikepdf` causes trouble on Render, PDFs are stored as uploaded.
- Any other format → refused with a clear message (it can still be saved as a **link**).

**Limits (checked on the server):**
| | Max upload | Stored as |
|---|---|---|
| Product photo | 15 MB | WebP full + WebP thumbnail |
| Pattern image | 15 MB | WebP |
| Pattern PDF | 25 MB | PDF (losslessly tidied if smaller) |
| **Storage quota** | **1 GB per user** (photos + pattern files) | shown on the Account page ("84 MB of 1 GB") |

Sizes are saved on the rows (`image_bytes`, `thumbnail_bytes`, `file_bytes`), so checking the quota is one quick sum.

### Steps

| Step | What | Where |
|---|---|---|
| **K1** ✅ 2026-11-28 | Private download views (`/api/files/product-image/<id>/`, `/api/files/product-thumb/<id>/`, `/api/files/pattern/<id>/`): signed in + current terms + owner only (others get 404); random (uuid) file names; file-type + size checks | Backend |
| **K2** ✅ 2026-11-28 | The compression pipeline (`inventory/media_processing.py`): photos → WebP full + thumb, pattern images → WebP, PDFs → lossless tidy; size fields (migration) + 1 GB quota; Account page shows storage used | Backend |
| **K3** ✅ 2026-11-28 (thumbnails: nothing to change, no list shows photos yet) | App: shrink photos before upload, thumbnails in lists / full photo on the product page, pattern files download with the token and open in the default app | App |
| **K4** | Cloudflare R2: private bucket + an API key limited to it (Claude walks you through the Cloudflare side), `django-storages[s3]`, a `STORAGES` setting that uses R2 when `USE_R2=True` and the local `media/` folder on your PC | Backend + your setup |
| **K5** | Bring over the old account's pattern files: a one-time command `import_old_media` reads a folder you point it at, runs each file through K2, and attaches it to the right product by SKU. Photos optional | Backend |

Detail for K1 (download views, app photo cache) is in `auth/05-a10k-private-media-plan.md` §3; this file's limits and steps replace that
doc's §3 limits and §4 steps.

---

## Part 2: Legal & publishing (A11)

### Prerequisites publishing can't work without
These are the only server pieces in this plan, because the steps below depend on them:
- **P-1. Your own domain** (~$10–20/year, e.g. through Cloudflare). Google's production verification needs the privacy policy and home
  page on a domain *you* own; `*.onrender.com` is Render's.
- **P-2. Real email sending** (an HTTP-API provider, chosen in that step). Right now emails only print in the terminal, so nobody outside
  your PC can activate an account or get a sign-in code, including Google's reviewers. Needs the domain for SPF/DKIM so mail isn't spam.
- **P-3. Production settings on Render:** `DEBUG=False`, `HTTPS_ONLY=True`, `TRUSTED_PROXY_HOPS=1`, the domain in `ALLOWED_HOSTS` /
  `APP_CALLBACK_URL`, a fresh 50+ character secret key, `ADMIN_URL` = a long random path (G-d); the app's Release `ApiConfig.BaseUrl` points at the domain.

### Steps

| Step | What | Choice |
|---|---|---|
| **L1** Public pages | Home (what the app is), **Privacy Policy**, **Terms of Service**, **Delete your account** (how + what's deleted), contact email | ⭐ 4 plain pages served by Django on your domain: no second website to run |
| **L2** Write the documents | **Privacy Policy:** what's collected (account, inventory, sales, photos/patterns, device names, IPs), why, where it's stored (Neon, Cloudflare R2, the email provider), how long (audit log 90 days, the rest until deletion), export + deletion, 18+, contact. **Terms:** 18+, your data is yours, acceptable use, no warranty, Alberta law | Claude drafts in plain English from what the app *actually* does; you review; then bump `TERMS_VERSION` so existing users re-accept (A9f/A10g already handle this) |
| **L3** Breach plan | One page: what to do if data leaks; Canada's privacy law (PIPEDA) requires reporting breaches with a "real risk of significant harm" to the Privacy Commissioner and to the people affected, and keeping a record of every breach | Claude drafts; kept in `claude-notes/` |
| **L4** Reviewer login | Google's reviewers can't receive your emailed code. ⭐ A `reviewer` flag on one account + a `REVIEWER_LOGIN_ENABLED` setting: that account accepts a fixed code you give Google, **only while the setting is on**; each use logged in the audit log | Backend, small |
| **L5** Google production sign-in | A production Google Cloud project, consent screen (app name, logo, domain, privacy URL), verify the domain, submit for brand verification; production client id/secret into Render's environment | You, with Claude's checklist |
| **L6** Google Play | Release signing key (backed up somewhere safe), store listing (text, screenshots, icon), **Data safety form** (answered from the Privacy Policy), privacy + account-deletion URLs, reviewer login, content rating; closed testing track first (new personal developer accounts must run a test with testers before going public) | You, with Claude's checklist |
| **L7** Windows download | ⭐ A signed installer offered on your website (the app is already unpackaged, which the Windows Google sign-in relies on). Microsoft Store later if wanted (needs MSIX packaging) | Claude plans the packaging |
| **L8** Lawyer | One-time review of the Privacy Policy + Terms by an Alberta lawyer, ⭐ before taking payments | You |

### Order
P-1 domain → P-2 email + P-3 settings → L2 documents → L1 pages → L3 breach plan → L4 reviewer login → L5 Google → L6 Play
→ L7 Windows → L8 lawyer (before payments). Part 1 (files) should be finished before L6/L7, so the published app has the compressed,
private files from day one.

---

## Open questions

| # | Question | Blocks |
|---|---|---|
| 1 | Where are the old account's pattern files physically (your PC's `media/` folder, the old Render service, copies somewhere)? | K5 |
| 2 | OK with the compression design (1600 px WebP + 400 px thumbnails, 2400 px pattern images, lossless PDF tidy, 1 GB quota)? | K1–K3 |
| 3 | OK to buy a domain? A name in mind? | Part 2 |
