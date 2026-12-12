# Legal pages in the app + terms check by default + "what changed" (plan)

*Written 2026-11-28. User: "build all three", to see and test how accepting looks, even if it changes later.*

> **✅ Built 2026-11-28.** Backend: `legal_documents/` (moved), `inventory/legal_views.py`, `templates/legal/document.html`, 6 routes in the
> project `urls.py`, `markdown` 3.11.4 in requirements; `inventory/permissions.py` (HasAcceptedTerms moved), default permission in
> `REST_FRAMEWORK`, `inventory/checks.py` (W001) registered in `apps.py`; settings `TERMS_CHANGES` + `LEGAL_DOCUMENTS_FINAL`; `/me/`
> `terms_changes`. App: `Services/Account/LegalPages.cs`; links in Signup, Accept Terms (+ "What's changed" box), Login hint, Account "Legal"
> card; `TermsChanges` in CurrentUserResponse/AppState.
> **Checks:** 6 pages 200 (EN/FR), draft banner, placeholders highlighted, no cookies, version from settings, unknown page 404;
> `manage.py check` clean and W001 fires when a view loses its exemption; terms gate unchanged (old version → 403 terms_required, /me/ 200;
> current → 200); app build 0 errors. The 23 exempt views = exactly the sign-in/account views (listed in checks.py).

> **Changed the same day (user: "open it in the app itself, not a web page"): ✅ built.** The app now shows the documents INSIDE itself:
> - Server: `GET /api/legal/<page>/?lang=en|fr` (`legal_views.legal_document_api`, no login, exempt in `checks.py`) returns
>   `{page, language, title, version, is_draft, html}`, built by the SAME `document_html()` as the web pages (one copy of the text).
>   Links between documents become bold text (they'd point at web addresses).
> - App: `ILegalDocumentService`/`LegalDocumentService` (downloads, saves a copy in `AppData/legal/<page>.<lang>.json`, shows that copy
>   offline; not personal, so kept at sign-out), `Components/Legal/LegalDocumentPanel.razor` (+ `.css`): a **full-screen panel over the current
>   page** (not a separate page, so a half-filled sign-up form isn't lost), Close button, Draft note, "offline copy" note.
>   Signup / Accept Terms / Login / Account each have `_legalPage` + one `<LegalDocumentPanel>`. `LegalPages.cs` (browser) removed.
> - The public web pages stay, only for Google sign-in verification + Google Play (they require a public address on your domain).
> - **Why this is a normal approach:** most apps open the hosted page in an in-app browser sheet (Android Custom Tabs: what Android already
>   did here; on Windows it opened the external browser) or a web view; some render it natively with an offline copy (this). All of them
>   ALSO host it at a public URL, because Google's consent screen and Play need one.
> - Checks: API 200 for the 3 documents (EN/FR), version/draft present, 0 web links left, placeholders kept, bad page/lang → 404, a fake
>   token doesn't 401; `manage.py check` clean; app build 0 errors.

## 1. The documents are visible (Django serves them, the app links to them)
- **The documents move into the backend** (`Inventory_management_django_backend/legal_documents/*.md`, the 8 L2 drafts). That makes the
  server the ONE place holding both the text and `TERMS_VERSION`, so what people read always matches what they're asked to accept.
  `claude-notes/legal/drafts/README.md` stays as the notes about them.
- **Public pages, no login** (plain Django views, `inventory/legal_views.py`): `/privacy/`, `/terms/`, `/delete-account/` and
  `/fr/privacy/`, `/fr/terms/`, `/fr/delete-account/`. Markdown → HTML with the `markdown` package (new, small; tables extension).
  `{EFFECTIVE_DATE}` is filled from `TERMS_VERSION`; every other `{PLACEHOLDER}` is shown **highlighted**, so unfilled bits are obvious.
- **A "Draft" banner** while `LEGAL_DOCUMENTS_FINAL = False` (settings) ("not yet reviewed by a lawyer"). Flip it at L8.
- No cookies, no scripts, no outside fonts on these pages.
- **App:** `Services/Account/LegalPages.cs` opens a page with `Browser.OpenAsync(..., SystemPreferred)` (in-app browser sheet on Android;
  default browser on Windows), in French when the device language is French. Links in: Signup + Accept Terms checkbox labels, the Login
  hint, and a new "Legal" card on the Account page.
- Home page (`/`) is NOT added now: `/` is still the old web app on the dev PC (comes at L1 with a domain).

## 2. The terms check is the default for every API view
- `HasAcceptedTerms` moves to `inventory/permissions.py`; `REST_FRAMEWORK['DEFAULT_PERMISSION_CLASSES']` = IsAuthenticated + HasAcceptedTerms.
  A new view that forgets its `@permission_classes` line is now too strict, never too open.
- The account views that must stay open (sign in, me, terms/accept, logout, devices, password, Google, export, delete) keep their own
  explicit `@permission_classes`, as today.
- **Safety net:** a Django system check (`inventory/checks.py`) runs on every `runserver` / `check`: it lists every API view that doesn't
  require the terms and isn't on the written exempt list → warning `inventory.W001`. So a copied `@permission_classes([IsAuthenticated])`
  on a new inventory view is caught at once.

## 3. "What changed" on the re-accept page
- `TERMS_CHANGES` in settings, next to `TERMS_VERSION`: a short plain-English summary (empty = nothing shown).
- `/me/` returns `terms_changes`; Accept Terms shows it in a box under "We've updated our terms" (not for first-time accept).
- Changing the policy later = edit the document(s), set `TERMS_VERSION` to the new date, write `TERMS_CHANGES`. That's it.

## Mini tests
Open each page (EN/FR) in a browser; app links open them; checkbox labels still tick; Accept Terms shows the summary after bumping the
version; `manage.py check` lists no W001; a test view without the terms permission triggers W001.
