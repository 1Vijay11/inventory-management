"""
F5d (audit W4): Django's own error pages (a too-big request, an unknown URL, a crash) are HTML. The app (and Postman) talk JSON,
so under /api/ these answer the same {"error": "<sentence>", "code": "<word>"} as every other API error. Everywhere else (the admin,
the legal pages, the old web pages) Django's normal pages stay exactly as they were.

These three functions are plugged in by handler400 / handler404 / handler500 in inventory-management-webapp/urls.py.
Django only uses them when DEBUG is off (with DEBUG on you get Django's own technical page, which is what you want on your PC).
"""
import logging
import secrets
import sys

from django.core.exceptions import RequestDataTooBig, TooManyFieldsSent
from django.http import JsonResponse
from django.views import defaults

logger = logging.getLogger(__name__)   # shows up as "inventory.error_views" in the log


def is_api_request(request):
    """True for anything under /api/ (the app's address space)."""
    return request.path.startswith("/api/")


def api_aware_bad_request(request, exception):
    """400 that Django raises BEFORE a view runs: a body over the size limit, a bad Host header, other 'suspicious' requests."""
    if not is_api_request(request):
        return defaults.bad_request(request, exception)

    if isinstance(exception, (RequestDataTooBig, TooManyFieldsSent)):
        return JsonResponse({"error": "That request is too big.", "code": "request_too_big"}, status=400)
    return JsonResponse({"error": "That request couldn't be understood.", "code": "bad_request"}, status=400)


def api_aware_page_not_found(request, exception):
    """404 for an address no URL matches (a wrong or removed endpoint). A missing object inside a view is DRF's 404, not this one."""
    if not is_api_request(request):
        return defaults.page_not_found(request, exception)

    return JsonResponse({"error": "Not found.", "code": "not_found"}, status=404)


def api_aware_server_error(request):
    """
    500: a crash nobody planned for. The reply says only "something went wrong" plus a short error_id. The same id is written to
    the log in one line, right after Django's own line + traceback, so you can find the crash from what the person tells you.
    Nothing internal (no exception text, no file names) ever goes in the reply.
    """
    if not is_api_request(request):
        return defaults.server_error(request)

    error_id = secrets.token_hex(4)   # 8 hex characters, e.g. "9f3a0c21"
    exception_type = sys.exc_info()[0]
    logger.error("error_id=%s %s %s %s", error_id, request.method, request.path,
                 exception_type.__name__ if exception_type is not None else "unknown")
    return JsonResponse({"error": "Something went wrong on our side. Please try again.", "code": "server_error", "error_id": error_id}, status=500)
