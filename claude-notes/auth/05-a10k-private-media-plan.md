# A10k: Private media (product photos + pattern files): the plan

*Written 2026-11-24.*

> **K1 ✅ built 2026-11-28 (as built, differences from §3 below):**
> - New `inventory/files.py`: upload checks (photo = real JPEG/PNG/WebP by Pillow, ≤15 MB; pattern = `%PDF` ≤25 MB or such an image ≤15 MB),
>   random names `products/<user>/images|patterns/<uuid4><ext>` (extension from the CONTENT, not the phone's file name), addresses,
>   `content_type_for` (unknown old types → plain download), `delete_product_files`.
> - **Addresses end in the real extension, fingerprint in the path:** `/api/files/product-image/<id>/<12 hex>.png`,
>   `/api/files/pattern/<id>/<12 hex>.pdf` (not `?v=`): the app's `ImageCacheService` picks the image type from the extension, so it
>   needed **no change**. The last segment isn't checked by the server.
> - Views `download_product_image`, `download_pattern_file`: IsAuthenticated + HasAcceptedTerms + owner (else 404), own throttle
>   `file_download` 5000/hour, `Cache-Control: private`.
> - **Found + fixed:** `delete_product` left the photo + pattern files in storage forever → now `delete_product_files` first (also used by
>   account delete). `add_pattern` replies in the serializer's shape (`file` = address).
> - Not done in K1: the thumbnail view (comes with K2, when thumbnails exist); the old web pages still use `/media/` locally (dev only).
> - Test 17/17 (rolled back, temp media folder).
>
> **K2 ✅ built 2026-11-28 (as built):**
> - New `inventory/media_processing.py`: `make_webp` (exif_transpose → RGB/RGBA → `thumbnail()` shrink → WebP, no exif = no GPS),
>   `process_product_photo` (1600 q80 + 400 q75), `process_pattern_file` (images 2400 q85, PDFs `tidy_pdf` with pikepdf, kept only if smaller;
>   falls back to the original on any error). New package **pikepdf 10.18.3** (+ lxml) in `requirements.txt` (UTF-16 kept).
> - `files.py`: 60-megapixel cap (`TOO_LARGE`), `stored_thumbnail_name`, `product_thumbnail_address`, thumbnail deleted with the product,
>   `storage_used_bytes` + `quota_error` (1 GB; replacing a photo counts the freed space).
> - Migration **0032** (applied to dev DB): `Product.thumbnail`, `image_bytes`, `thumbnail_bytes`; `PatternFile.file_bytes`.
> - Views: photo upload → process → quota → replace (reply adds `thumbnail_url`); remove photo also removes thumbnail + zeroes sizes;
>   pattern uploads process + quota (multi-upload: all must fit together); `services.create_pattern_files` records `file_bytes`;
>   new `download_product_thumbnail` + route `files/product-thumb/...`; serializer `thumbnail`; `/me/` `storage_used_bytes`/`storage_limit_bytes`.
> - Command **`process_existing_media [--dry-run]`** for pre-K2 files (dev DB has 10 photos + 10 patterns waiting; **not run by Claude**).
> - App: `CurrentUserResponse`/`AppState` storage fields; Account page "X of 1 GB used" + bar. Build 0 errors.
> - Test 19/20 (rolled back, temp media); the 1 "fail" was the test assuming no other unprocessed files (it counted the real 20).
>
> **K3b ✅ 2026-11-28 (user: "no sync issues for bad files" + "allow documents, no zips"):**
> - **Pattern types widened** (server `files.py` + app `UploadRules.cs`, same list): PDF; images JPEG/PNG/WebP; `.docx .xlsx .pptx`
>   (zip inside: must contain `[Content_Types].xml` + its main part, no `vbaProject.bin`); `.odt .ods .odp` (mimetype entry must match,
>   no `Basic/`/`Scripts/`); `.rtf` (starts `{\rtf`); `.txt .md .csv` (no zero byte). 25 MB for documents. **Refused:** archives, old
>   `.doc/.xls/.ppt` and `*m` macro formats, HTML/SVG, programs. Documents stored exactly as uploaded (only PDFs tidied, images → WebP).
> - **The app checks every photo and pattern file BEFORE it's queued** (`UploadRules.CheckPhoto` / `CheckPatternFile` / `CheckStorage`
>   with the Account page's numbers), so a refused file shows its message on the spot and never becomes a Sync Issue. Pattern pickers
>   filter to the allowed types (`accept`). `PhotoShrinker` now also converts small non-JPEG/PNG/WebP photos (e.g. HEIC/GIF) to JPEG.
> - **Cross-check:** 26 sample files (14 good, 12 bad) → app and server gave the **same verdict and the same message** for all 26.
>   API: `.docx` + `.txt` stored and returned byte-for-byte with the right Content-Type; `.zip` → 400. Build 0 errors.
> - Remaining ways a file could still reach Sync Issues: a corrupt image that has a valid signature (the server's Pillow check is deeper),
>   or the account filling up between the last profile refresh and the upload. Both rare.
>
> **K3 ✅ built 2026-11-28 (as built):**
> - New `Services/Products/PhotoShrinker.cs` (+ `ShrunkPhoto` class): photos over 500 KB → longest side 1600, JPEG q85, **upright**.
>   Uses the platform decoders because re-encoding drops the EXIF "rotate me" note (MAUI Graphics ignores it → sideways photos forever):
>   Windows `BitmapDecoder` + `ExifOrientationMode.RespectExifOrientation`; Android `ImageDecoder` (API 28+, decodes straight to the target
>   size); older Android / iOS → original (server shrinks). Any failure → original. Only used if the result is smaller.
> - Add/Edit Product: photo limit 5 → 15 MB (server's), shrunk bytes are previewed/queued/uploaded. Pattern limit 10 → 25 MB.
> - Pattern files: `IImageCacheService.GetLocalFileAsync` (same per-user cache folder → cleared at sign-out/delete) +
>   `ProductService.OpenPatternFileAsync` (download with token → `Launcher.OpenAsync(OpenFileRequest)`); Edit Product: file patterns call it
>   ("opening…", errors in `_patternError`), link patterns still open in the browser.
> - **Thumbnails:** no list shows product photos today (only Edit Product shows the full photo), so nothing to switch; adding photos to lists
>   would be a design change (out of scope). The server's `thumbnail` field is ready for when that happens.
> - Checks: Windows build 0 errors; Android code compiled alone in a throwaway Android library 0/0 (found + fixed an obsolete-as-error
>   constant); Windows shrink run on a sideways GPS 3000×2000 photo → 1067×1600 upright JPEG, 4.66 MB → 0.83 MB, 0 EXIF tags.
>   The full Android app build fails on this PC at the aapt2 resource step (`microsoft_maui_essentials_fileprovider_file_paths.xml`, likely a
>   locked/stale `obj` file): **user to build Android in VS** (Clean + Rebuild if it repeats).

> **Update 2026-11-28 (user's answers):** storage = **Cloudflare R2**; file types = Claude's choice (**PDF, JPEG, PNG, WebP**); max sizes = yes;
> **new requirement: compress everything as much as possible** (hundreds of photos per user). The compression design, revised limits,
> 1 GB quota and the new step list **K1–K6** are in `../roadmap-to-launch.md` → P1, which replaces §3's limits and §4's steps below.
> Old account: a few pattern files worth keeping (photos don't matter): handled by K5 (import command); where the files are is still open.
Same rules as always: small steps, simple code, every snippet shown, a mini test per step, notes updated after each step.

---

## 1. What's wrong today (found while writing this plan)

1. **Anyone with the link can open any file.** Photos and pattern files are served from `/media/...` with no login check.
2. **The links are guessable.** Files are saved at `products/<user id>/<sku>/image/<file name>` and
   `products/<user id>/<sku>/patterns/<file name>`. User ids and SKUs are small numbers, so someone could walk through them.
   Pattern files may be **paid patterns**, so this matters.
3. **In production nothing is served at all.** `urls.py` uses `static(MEDIA_URL, ...)`, which only works while `DEBUG=True`.
4. **On Render's free plan, uploaded files disappear.** A free web service has no permanent disk: every deploy or restart starts with a
   clean folder, so photos uploaded on Render vanish. (Free web services can't attach a disk at all.)
5. **No upload limits.** The API accepts any file of any size or type as a "photo" or "pattern file".
6. **Pattern files don't open in the app.** `EditProduct.razor` uses a plain `<a href="/media/...">` link. In the app that relative link
   doesn't point at the server, and even if it did, it couldn't carry the login token once the files are private.

What already works and stays: the app downloads photos with its normal `HttpClient`, which **already sends the login token**
(`AuthHeaderHandler`), and caches them per user (`ImageCacheService`). So photos only need a new address, not new download code.

---

## 2. Where the files live: two options

| | **A. Cloudflare R2** (S3-style storage) ⭐ suggested | **B. Render persistent disk** |
|---|---|---|
| Cost now | Free tier: 10 GB stored, 1 million writes and 10 million reads a month, **no download (egress) fees** | $0.25 per GB a month, **and** the web service must be a paid instance (Starter, $7/month) |
| Survives deploys/restarts | Yes | Yes |
| Extra setup | A Cloudflare account, one private bucket, one API key in `.env`; package `django-storages[s3]` (+ `boto3`) | Add a disk in Render, point `MEDIA_ROOT` at it |
| Later | Works with more than one server, easy to move | Tied to one server; can't scale out; backups are on you |
| Locally | Keep the normal folder (`media/`) on your PC: a `.env` switch picks R2 only on Render | Same |

**Why A:** it's free at this size, it doesn't force a paid Render plan, and the files aren't tied to one machine. The bucket stays
**private** (no public link at all); only Django can read it, with its key.

---

## 3. How the app gets a file (same for both options)

Files are never linked directly. Instead, two small **download views** check who's asking first:

```
GET /api/files/product-image/<product_id>/      → the product's photo
GET /api/files/pattern/<pattern_id>/            → a pattern file
```
Each view: signed in (`IsAuthenticated`) + current terms (`HasAcceptedTerms`) → the product/pattern must belong to `request.user`
(anyone else's id gives **404**, exactly like every other view) → Django reads the file from storage and sends it back (`FileResponse`).

- **The API stops returning `/media/...` paths.** Product JSON's `image` becomes `/api/files/product-image/12/?v=3f9a1c` and a pattern's
  `file` becomes `/api/files/pattern/7/`. The `?v=` part is a short fingerprint of the stored file name: when a new photo is uploaded the
  address changes, so the app's photo cache knows to fetch it again (today that happens because the file name changes).
- **Photos in the app: almost no change.** `ImageCacheService` already turns a path starting with `/` into a full address and downloads
  it with the token. `/api/files/...` works the same way.
- **Pattern files in the app: new small method** `ProductService.OpenPatternFileAsync(pattern)`: download with the token → save in the
  app's cache folder → open it with the phone's / PC's default app (`Launcher.OpenAsync(new OpenFileRequest(...))`). Links (`is_link`)
  keep opening in the browser as now.
- **Why Django sends the bytes itself** (instead of handing out a temporary R2 link): one simple code path that works the same on your
  PC and on Render, and photos are cached by the app so they're rarely downloaded twice. If downloads ever get heavy, the view can
  switch to "redirect to a 5-minute signed R2 link" without changing the app.

**New uploads get unguessable names:** `products/<user id>/<random id>.<ext>` (a `uuid4`), instead of SKU + original file name.
Old files keep their old names (they're private now anyway).

**Upload limits** (both the photo and pattern endpoints):
- Photo: max **10 MB**, must really be an image (Pillow opens it; JPEG / PNG / WebP / HEIC as Pillow supports).
- Pattern file: max **25 MB**, allowed types: see question 2.
- Django's own `DATA_UPLOAD_MAX_MEMORY_SIZE` / `FILE_UPLOAD_MAX_MEMORY_SIZE` stay at their defaults (big files go to a temp file, not RAM).

---

## 4. Mini-steps

**K1 (backend, works with the local folder): private download views**
- `api_views.py`: `product_image_download`, `pattern_file_download` (ownership check, `FileResponse`). No audit event per download:
  photos load constantly, so it would drown out the events that matter.
- `serializers.py`: `image` and pattern `file` become the new `/api/files/...` addresses (`SerializerMethodField`), and
  `upload_product_image` returns the new address too.
- `models.py`: new `upload_to` functions with `uuid4` names (no migration needed for the files, Django only stores the name).
- Upload limits in `upload_product_image`, `add_pattern`, `add_pattern_files`, `create_product`, `update_product`.
- *Mini test:* Postman: your photo via the new address with your token → the image; with no token → 401; another user's product id →
  404; the old `/media/...` link still works locally (until K4); a 30 MB file → refused with a clear message.

**K2 (app): use the new addresses**
- Photos: check `ImageCacheService` with the new paths (expected: no code change; the cache keys change once, so photos re-download once).
- Pattern files: `OpenPatternFileAsync` + the Edit Product link calls it instead of `<a href>`.
- *Mini test:* photos show online and offline (from cache), a new photo replaces the old one, a pattern PDF opens on Windows and Android.

**K3 (production storage, Option A): Cloudflare R2**
- You: make a Cloudflare account, a **private** bucket, and an R2 API token limited to that bucket (Claude walks you through it).
- `pip install django-storages[s3]`; `settings.py`: a `STORAGES` setting that uses R2 when `USE_R2=True` (Render) and the local folder
  otherwise. This also fixes the leftover A10i note (Django 5.2 ignores the old `STATICFILES_STORAGE`, so whitenoise moves into `STORAGES`).
- `.env` on Render: `USE_R2=True`, bucket name, account id, key id, secret (secret only in Render's environment, never in git).
- A one-time command `copy_media_to_storage` in case there are files to move (see question 3).
- *Mini test:* on Render, upload a photo, redeploy, the photo is still there; the bucket has no public URL.

**K4 (after A2, when the web pages are retired): stop serving `/media/` at all**
- Remove the `static(settings.MEDIA_URL, ...)` line from `urls.py`. (Until A2, the old web pages still use it on your PC.)

Each K step is its own reply with snippets + mini test, like A10.

---

## 5. Questions for the user (needed before K1)

1. **Storage:** A (Cloudflare R2, free tier, suggested) or B (Render disk, needs a paid Render plan)?
2. **Pattern file types:** which should be allowed? Suggestion: **PDF and images** (JPEG / PNG). Anything else you upload patterns as
   (e.g. `.docx`, `.zip`)?
3. **Existing files:** do you have uploaded photos / patterns you need to keep? Where are they: only on your PC (`media/` folder), or on
   Render too? (On Render's free plan they're probably already gone after the last deploy.)
