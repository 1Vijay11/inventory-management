# Stage A: test everything auth that's built but not tested yet

*Written 2026-11-28. This is the first stage of `../legal/01-legal-security-audit-plan.md` §1. It covers A9b–A9f and A10a–A10j.
Work top to bottom; tick each box. When something fails, write down the step number + what you saw. Claude fixes it with the usual
system (snippet, why, mini test) and the box gets ticked after a re-test.*

## Before you start

1. **Django:** `python manage.py migrate` then `python manage.py createcachetable` (A10a's rate-limit table), then `runserver`.
   Emails (codes, links) **print in this terminal**: keep it visible.
2. **Admin** open in a browser (`/admin/`), signed in as your superuser. You'll check `Auth events` and `User security` there.
3. **Two test accounts** besides your real one: **T1** with a password, **T2** made with a Google test account. Use throwaway data.
4. **Reset lockouts between sections** if needed: `python manage.py axes_reset`.
5. Run the app on **Windows** first; repeat the ⭐ lines on **Android** at the end.

---

## 1. Sign up + activation + code (quick regression: A4/A5 still fine after A10)
- [ ] 1.1 Sign up T1 with an 11-character password → refused, with the rule shown (A10e).
- [ ] 1.2 Sign up T1 with a good password (12+, capital, lowercase, number, special) and both boxes ticked → Check Email page.
- [ ] 1.3 Try signing up without the boxes → refused.
- [ ] 1.4 Open the activation link from the terminal → "activated" page. Open it again → "already used".
- [ ] 1.5 Sign in → code page → code from the terminal → Home. ⭐
- [ ] 1.6 Admin → User security → T1: `terms_version`, `terms_accepted_at`, **`terms_accepted_ip`**, `confirmed_18_plus` all filled. Admin → Users → T1's password starts with `argon2`.

## 2. A9b: change password + set password (Google-only accounts)
- [ ] 2.1 T1 signed in on **two devices** (Windows + Android, or two Windows sign-ins). Account → change password with the **wrong** current password → refused.
- [ ] 2.2 Right current password + new good password → success. **The other device** is sent to Login on its next request; this device stays signed in.
- [ ] 2.3 The terminal shows a "password changed" email.
- [ ] 2.4 Sign out, sign in with the **old** password → refused; with the new one → code → Home.
- [ ] 2.5 T2 (Google-only): Account shows **Set password** (not Change). Start → code in the terminal → enter code + new password → success.
- [ ] 2.6 T2 can now sign in with username/email + that password (+ code).

## 3. A9c: forgot password
- [ ] 3.1 Login → Forgot password → T1's email → "if an account exists…" message. Terminal shows the email with a code.
- [ ] 3.2 Made-up email → **the same message**, about the same wait (A10f), no email printed.
- [ ] 3.3 Enter the code + a new password → success. Every device of T1 is signed out (check the second device).
- [ ] 3.4 Wrong code 5 times → told to start again.

## 4. A9d: delete account (do this LAST for T1 and T2, after every other section)
- [ ] 4.1 With an **unsent offline change** (stop Django, edit a product, start Django but don't let it sync… or simply stay offline): the delete card warns about unsent changes.
- [ ] 4.2 T1: type something other than `DELETE` → refused. Wrong password → refused.
- [ ] 4.3 Correct `DELETE` + password → back to Login. Terminal shows the goodbye email.
- [ ] 4.4 Admin: T1's user, products, markets, patterns are gone. `media/` folder: T1's photo + pattern files are gone.
- [ ] 4.5 Admin → Auth events: T1's events are **still there** with the username (kept 90 days on purpose).
- [ ] 4.6 On the device: the app's data folder has no T1 database / photos / pending files. *(`app.log` will still be there: known gap G2, fixed in G-b.)*
- [ ] 4.7 T2 (Google-only, if 2.5 wasn't done): delete asks for an **emailed code** instead of a password → works.

## 5. A9e: download my data
- [ ] 5.1 Account → Your data → Windows: a zip lands in Downloads. ⭐ Android: the share sheet opens.
- [ ] 5.2 The zip has `account.json`, the CSVs and a README. Open `account.json`: username, email, consent version/time/IP, **no password hash, no tokens**.
- [ ] 5.3 Ask for the export 4 times in one day → the 4th is refused (3/day limit), with a clear message.

## 6. A9f + A10g: terms re-accept
- [ ] 6.1 In `settings.py` change `TERMS_VERSION` to a new date, restart Django.
- [ ] 6.2 Open the app → sent to Accept Terms. Try going to Home / inventory → sent back.
- [ ] 6.3 Account page still opens (export + delete still possible without agreeing).
- [ ] 6.4 Make an offline change before agreeing → it stays **Pending** (not Failed) in Sync Issues.
- [ ] 6.5 Tick both boxes → Accept → Home works, the pending change syncs. Admin: new version + time + IP saved.
- [ ] 6.6 Put `TERMS_VERSION` back afterwards (or leave the new one and accept on your real account).

## 7. A10a + A10b: rate limits + lockouts
- [ ] 7.1 Wrong password 5 times for T1 → the 6th says **locked** for 15 minutes, **even with the right password**.
- [ ] 7.2 Admin → Auth events: a `locked_out` row with **needs attention** ticked (A10d).
- [ ] 7.3 `python manage.py axes_reset` → right password works again.
- [ ] 7.4 *(Postman)* 11 sign-in attempts within a minute from one IP → the 11th gets **429** with a "try again in …" reply. Restart Django → still 429 until the minute is up.
- [ ] 7.5 Normal app use (open, sync, browse) never hits a 429.

## 8. A10c: audit log
- [ ] 8.1 Sign in once, fail once, change password → three rows in Auth events, with your IP, the right usernames, and no passwords/codes in the details.
- [ ] 8.2 `python manage.py cleanup_auth_rows` runs without errors and prints its counts.

## 9. A10j: logs hold no secrets
- [ ] 9.1 Scroll back through the Django terminal after sections 1–8: no passwords, codes, tokens or tickets anywhere (emails' codes are expected; that's the console email backend standing in for real email).
- [ ] 9.2 `pip-audit` → clean (or show Claude what it lists).
- [ ] 9.3 `dotnet list package --vulnerable` → clean.

## 10. Google (A7/A8 regression)
- [ ] 10.1 T2 signs in with Google on Windows → Home. ⭐ Android too.
- [ ] 10.2 **G-g (built 2026-11-28, needs an app rebuild):** sign in with a Google test account that has **never** used the app
  (or delete T2 in admin first). → lands on **"One last step"** with two boxes. Before ticking: Home/inventory sends you back there.
  Tick both → Home. Admin → User security: version + time + IP + 18+ now filled. An **existing** Google account goes straight to Home as before.
- [ ] 10.3 Account → disconnect Google on an account **with** a password → works; on a Google-only account → not allowed (no way back in).

## 11. Logout + 401 (A3 regression)
- [ ] 11.1 Account → sign out all other devices → the other device goes to Login on its next request.
- [ ] 11.2 Sign out with Django **stopped** → still signs out locally; the outbox is kept if it had unsent changes.

## 12. G-a: fonts + Bootstrap inside the app (built 2026-11-28, needs an app rebuild)
- [ ] 12.1 The app looks exactly like before: same Poppins italic text, same buttons, menus and dropdowns (Bootstrap's JavaScript).
- [ ] 12.2 **Turn Wi-Fi off / unplug the network**, close and reopen the app → fonts and styling still look right (before, offline = plain fonts).
- [ ] 12.3 French letters show in Poppins: type `é è à ç` into a product description.
- [ ] 12.4 *(optional)* Windows: right-click → Inspect (Debug builds) → Network tab → reload → no requests to `fonts.googleapis.com`, `fonts.gstatic.com` or `cdn.jsdelivr.net`.

## 13. G-b: the app's log file (built 2026-11-28, needs an app rebuild)
- [ ] 13.1 Start the app (Debug). The first log line says `Log file: …\logs\app.log`. On Windows it's under the app's data folder,
  **not** `C:\StufForViv\...` any more. Open that file: lines are being written.
- [ ] 13.2 Logazmic still shows lines live (Debug only).
- [ ] 13.3 Sign out → open `app.log` again: the old lines are gone; it starts with "Signed out; previous log cleared."
- [ ] 13.4 Delete account (section 4) → same: the log starts with "Account deleted; previous log cleared."
- [ ] 13.5 *(clean-up, once)* You can delete the old log at `C:\StufForViv\inventory-management-webapp\Blazor_Maui_Inventory_Webapp\...`
  (a file named `Blazor_Maui_Inventory_webapp` with no extension). Nothing writes there any more.

## 14. G-d: tokens only + admin address (built 2026-11-28, Django reloads by itself)
- [ ] 14.1 The app works normally: sign in, inventory, sync (it only ever used tokens).
- [ ] 14.2 `/admin/` still opens on your PC and you can sign in.
- [ ] 14.3 While signed in to admin in the browser, open `http://127.0.0.1:8000/api/me/` in the same browser → **401** "Authentication
  credentials were not provided." (Before G-d it showed your account, because the admin cookie was accepted.)
- [ ] 14.4 *(optional)* Add `ADMIN_URL=my-secret-admin` to `.env`, restart Django → `/admin/` is "not found", `/my-secret-admin/` is the admin.
  Remove the line again afterwards (or keep it, your choice).

## 15. G-e: daily clean-up (built 2026-11-28, Django reloads by itself)
- [ ] 15.1 After Django restarts, use the app once. Within a few seconds the Django terminal shows
  `Daily clean-up finished: N old row(s) deleted. {...}` **once**. More requests in the next 24 hours → no second line.
- [ ] 15.2 `python manage.py cleanup_auth_rows` still works by hand and prints one line per kind of row.
- [ ] 15.3 Sign in successfully → admin → Axes → **Access logs**: no new row (switched off). Wrong passwords still lock you out (section 7).
- [ ] 15.4 *(to see it run again)* `python manage.py shell -c "from django.core.cache import cache; cache.delete('daily_cleanup_ran')"`,
  restart Django, use the app → the line appears again.

## 16. G-f: Google asks for less (built 2026-11-28, Django reloads by itself)
- [ ] 16.1 Google sign-in (existing account) still works on Windows ⭐ and Android.
- [ ] 16.2 With a Google account that has never used the app, Google's screen only mentions your **email address**
  (not your name and profile picture). Then the "One last step" page (10.2).
- [ ] 16.3 *(optional, Google Cloud console)* Google Auth Platform → Data Access → remove the `.../auth/userinfo.profile` scope, keep
  `openid` + `.../auth/userinfo.email`. Not required (the app's request decides what's asked), but keeps the console honest.

## 17. G26: deleting on one device wipes the others (built 2026-11-28, needs an app rebuild; migration already applied)
- [ ] 17.1 Make a throwaway account. Sign in on **Windows** and **Android**, add a product so both have a cache.
- [ ] 17.2 Delete the account on Android (section 4).
- [ ] 17.3 On Windows, do anything that talks to the server (refresh, open a page) → Login page says **"This account was deleted on another
  device, so its data was removed from this one."** The app's data folder no longer has that user's cache file; the log starts fresh.
- [ ] 17.4 **Normal case unchanged:** with your real account on two devices, use *Sign out all other devices* → the other device goes to
  Login with the usual "You were signed out…" message, and signing back in shows your data straight away (cache kept).

## 18. K1: private files (built 2026-11-28, Django reloads by itself; no app rebuild needed)
- [ ] 18.1 Open the inventory: photos still show (each downloads once more, because the addresses changed). Stop Django → still show (cache).
- [ ] 18.2 Add a new photo to a product → shows. In `media/products/<your id>/images/` the file has a long random name.
- [ ] 18.3 Try a non-photo as a photo (e.g. rename a .txt to .jpg) → "That file isn't a photo we can use…".
- [ ] 18.4 Add a PDF pattern → saved. Add a .docx/.zip → "Pattern files must be a PDF or an image…".
- [ ] 18.5 Copy a photo address from Postman (`GET /api/products/<id>/` → `image`), open `http://127.0.0.1:8000` + that address in a browser
  with no token → 401. With your token in Postman → the image. With another account's token → 404.
- [ ] 18.6 Delete a test product that has a photo + pattern → its files disappear from `media/`.
- [ ] *(Known, fixed in K3)* tapping a pattern file in Edit Product still doesn't open it (the app needs a "download with token, then open" step).

## 19. K2: compression, thumbnails, quota (built 2026-11-28; migration applied; app rebuild for the Account page)
- [ ] 19.1 Add a big phone photo (a few MB) to a product → it shows. In `media/products/<id>/images/` the file is a `.webp` of ~100–300 KB,
  and `thumbs/` has a small `.webp` too.
- [ ] 19.2 GPS gone: take a photo with location on, upload it, download it via Postman (`image` address + your token), open it in
  Windows Photos → Properties/Details: no GPS, no camera info. A photo taken sideways shows the right way up.
- [ ] 19.3 Add a PDF pattern → it opens the same as the original (open via Postman for now; the app opens it in K3).
- [ ] 19.4 Account page shows "Storage for photos and pattern files: X MB of 1 GB used" with a bar; it goes up after an upload, down after
  deleting a photo.
- [ ] 19.5 *(your old files)* `python manage.py process_existing_media --dry-run` → "20 file(s) would be processed". When you're happy,
  run it without `--dry-run`: your 10 photos and 10 patterns get compressed + thumbnails (the originals are replaced; back up `media/` first
  if you want to keep them).
- [ ] 19.6 Re-run `pip-audit` (two new packages: pikepdf, lxml).

## 20. K3: app side of files (built 2026-11-28, needs an app rebuild, Windows AND Android)
- [ ] 20.0 **Android build:** my Android build on this PC failed at the resource step on a MAUI-generated file in `obj` (not the C# code,
  which compiles on its own). In Visual Studio: build Android; if it shows the same aapt2 error, Clean Solution → Rebuild.
- [ ] 20.1 Edit Product → pick a big phone photo (5–15 MB, now allowed) → it uploads quickly; the log shows "… bytes picked, … bytes to
  upload" with a much smaller second number. The photo is the right way up.
- [ ] 20.2 Same on Android with a photo taken in portrait (the classic "sideways" case) → shows upright.
- [ ] 20.3 Offline: Add Product with a big photo while Django is stopped → preview shows; start Django → it syncs (small upload).
- [ ] 20.4 Tap a PDF pattern file → "(opening…)" → it opens in your PDF viewer (Windows) / a PDF app (Android). Tap again offline → opens
  from the cache. A link pattern still opens in the browser.
- [ ] 20.5 Sign out → sign back in → tap the pattern → it downloads again (the cache was cleared at sign-out).

## 21. K3b: more pattern types + checks before upload (built 2026-11-28, Django reloads; app rebuild)
- [ ] 21.1 Add a pattern file that ISN'T allowed (a `.zip`, an `.exe`, an old `.doc`) → the message shows **immediately** under the
  picker, nothing is added, and **no Sync Issue** appears afterwards.
- [ ] 21.2 Add a Word `.docx`, an Excel `.xlsx`, a `.txt` → added; after sync, tap it → opens in Word/Excel/Notepad.
- [ ] 21.3 Rename a `.zip` to `.docx` → "That file isn't a real DOCX document." on the spot.
- [ ] 21.4 A Word file with macros saved as `.docm` → refused by the picker/type check; a `.docx` that somehow has macros → "contains macros".
- [ ] 21.5 Photo: pick a GIF or HEIC (Windows) → converted to JPEG and uploads; pick a `.txt` renamed `.jpg` → refused on the spot.
- [ ] 21.6 Discard the old Sync Issue from before this fix if it's still there.

## 22. Legal pages + accepting (built 2026-11-28, Django reloads; app rebuild)
- [ ] 22.1 Browser: `http://127.0.0.1:8000/privacy/`, `/terms/`, `/delete-account/` → readable pages with an orange **Draft** banner and the
  undecided bits (`{INSERT_LEGAL_NAME_HERE}`…) highlighted in yellow. "Français" (top right) → the French page and back.
- [ ] 22.2 App, Sign up: type a username, then tap "Terms of Service" in the checkbox text → the Terms open **inside the app** as a
  full-screen panel (Draft note, highlighted placeholders) → Close → you're back on Sign up with what you typed still there, and the box
  NOT ticked. Tap the text outside the links → the box ticks.
- [ ] 22.3 Login: the links in "New here?…" open the panel. Account → "Legal" card → all three documents open in the panel.
- [ ] 22.3b Offline: open the Privacy Policy once online, stop Django, open it again → "You're offline, so this is the copy saved on this
  device" and the text. (A document never opened before shows "Connect to the internet to read this the first time".)
- [ ] 22.4 **Re-accept with "What's changed":** in `settings.py` set `TERMS_VERSION = "2026-12-02"` and
  `TERMS_CHANGES = "Test: we now accept Word and Excel pattern files."` → reopen the app → "We've updated our terms" with a "What's changed"
  box and links to both documents → tick both → Home. (Put both settings back afterwards, then accept again.)
- [ ] 22.5 First-time Google account (as 10.2) → "One last step" with the links, and **no** "What's changed" box.
- [ ] 22.6 `python manage.py check` → "no issues". (It now also checks that every API view requires the Terms unless it's an account view.)
- [ ] 22.7 French device (optional, Android: system language French) → links open the `/fr/` pages.

---

## After testing
Send Claude the list of failed step numbers (or "all passed"). Then:
1. Claude fixes the failures (if any).
2. `project-status.md`: A9b–A9f and A10 marked **tested**.
3. Next: the G-steps (`../legal/01-legal-security-audit-plan.md` §9). Claude writes each one's detail before touching code.
