"""
The legal documents: Privacy Policy, Terms of Service, Delete your account (English + French).

The text lives in legal_documents/*.md (next to manage.py). It's shown two ways, both built by document_html() below,
so there is only ever ONE copy of the text:
  1. Public web pages (/privacy/, /terms/, /delete-account/, + /fr/): for Google sign-in, Google Play and anyone without the app.
  2. GET /api/legal/<page>/?lang=en|fr: the same document as JSON, which the APP shows inside itself (and keeps for offline).
Serving it from the server means the server holds BOTH the text and settings.TERMS_VERSION, so what people read is always
the version they're asked to accept. No login needed for either: people read these BEFORE signing up.
No cookies, no scripts, no outside fonts (the Privacy Policy promises that).
"""
import re

import markdown
from django.conf import settings
from django.http import Http404
from django.shortcuts import render
from django.utils.html import escape
from rest_framework.decorators import api_view, authentication_classes, permission_classes
from rest_framework.permissions import AllowAny
from rest_framework.response import Response

# Which file each page shows. Anything not listed here is a 404 (so no other file can ever be read through these views).
DOCUMENTS = {
    "privacy": {"file": "privacy-policy", "title_en": "Privacy Policy", "title_fr": "Politique de confidentialité"},
    "terms": {"file": "terms", "title_en": "Terms of Service", "title_fr": "Conditions d'utilisation"},
    "delete-account": {"file": "delete-account", "title_en": "Delete your account", "title_fr": "Supprimer votre compte"},
}

PLACEHOLDER = re.compile(r"\{[A-Z_]+\}")   # e.g. {INSERT_LEGAL_NAME_HERE}

# A link from one document to another, e.g. <a href="/fr/delete-account">Supprimer votre compte</a>
LINK_TO_OTHER_DOCUMENT = re.compile(r'<a href="/(?:fr/)?(?:privacy|terms|delete-account)/?">(.*?)</a>')


def document_html(page, language):
    """
    Returns (title, html) for one document, or raises Http404. Shared by the web page and the app's API,
    so both always show exactly the same text.
    """
    document = DOCUMENTS.get(page)
    if document is None or language not in ("en", "fr"):
        raise Http404

    # Step 1: read the Markdown file
    path = settings.BASE_DIR / "legal_documents" / f"{document['file']}.{language}.md"
    try:
        text = path.read_text(encoding="utf-8")
    except FileNotFoundError:
        raise Http404

    # Step 2: fill in what we already know. The version date IS settings.TERMS_VERSION, so they can never disagree.
    text = text.replace("{EFFECTIVE_DATE}", settings.TERMS_VERSION)

    # Step 3: Markdown → HTML ("tables" turns the | rows | into real tables)
    html = markdown.markdown(text, extensions=["tables"])

    # Step 4: anything still in {CURLY_CAPITALS} isn't decided yet (legal name, emails...): highlight it so it stands out
    html = PLACEHOLDER.sub(lambda match: f'<mark class="placeholder">{escape(match.group(0))}</mark>', html)

    return document[f"title_{language}"], html


def legal_page(request, page, language="en"):
    """The public web page: GET /privacy/, /terms/, /delete-account/ and the same under /fr/."""
    title, html = document_html(page, language)
    other_language = "fr" if language == "en" else "en"
    other_language_url = f"/fr/{page}/" if other_language == "fr" else f"/{page}/"
    return render(request, "legal/document.html", {
        "title": title,
        "content": html,
        "language": language,
        "other_language_url": other_language_url,
        "is_draft": not settings.LEGAL_DOCUMENTS_FINAL,
    })


@api_view(['GET'])
@authentication_classes([])      # no login: people read these before signing up (and a stale token must not cause a 401)
@permission_classes([AllowAny])  # listed as allowed without accepting the Terms in inventory/checks.py
def legal_document_api(request, page):
    """
    GET /api/legal/<page>/?lang=en   (page = privacy, terms or delete-account; lang = en or fr)
    The same document as the web page, for the app to show inside itself:
    {"page", "language", "title", "version", "is_draft", "html"}
    """
    language = request.query_params.get("lang", "en")
    title, html = document_html(page, language)

    # Links between documents point at web addresses ("/privacy"). Inside the app those would go nowhere, so they become
    # plain bold text there (the app has its own links to every document).
    html = LINK_TO_OTHER_DOCUMENT.sub(r"<strong>\1</strong>", html)

    return Response({
        "page": page,
        "language": language,
        "title": title,
        "version": settings.TERMS_VERSION,
        "is_draft": not settings.LEGAL_DOCUMENTS_FINAL,
        "html": html,
    })
