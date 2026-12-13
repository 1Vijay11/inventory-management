"""
ACC-5 / AD-13 (app v2, P1-prep Task 3): the "please update" switch.

Why: once the app is in the stores, people keep old versions for months. If the server ever changes in a way an old app can't
handle, we need a way to tell those phones "please update" instead of letting them break. That switch has to be inside the very
FIRST published version, because a phone can only react to an answer it already knows about.

How:
  - the app sends its version in a header on every request: X-App-Version: 1.0 (Windows sends 4 parts, 1.0.0.1; padding makes them equal)
  - settings.MIN_APP_VERSION (from .env, empty = switched off) is the oldest version we still accept
  - an older app gets 426 {"error": "Please update the app to keep going.", "code": "app_update_required"}
    and shows a full-screen "please update" panel; its unsent changes stay safe on the phone.

It never locks anyone out by accident: no header (Postman, our test scripts), a header we can't read, or the switch being off
all let the request through.
"""
import logging

from django.conf import settings
from django.http import JsonResponse

logger = logging.getLogger(__name__)   # shows up as "inventory.app_version"

UPDATE_REQUIRED_REPLY = {"error": "Please update the app to keep going.", "code": "app_update_required"}


def parse_version(text):
    """
    "1.2.3" -> (1, 2, 3). Anything else (empty, "banana", "1.x", "-1") -> None.
    Why a tuple of numbers: compared as TEXT, "10.0" would come before "9.0". Python compares tuples number by number,
    so (10, 0) > (9, 0) and (2, 0, 1) > (2, 0), exactly like versions should.
    """
    if not text:
        return None

    numbers = []
    for part in text.strip().split("."):
        # isdigit() is False for "", "x", "-1" and "1a". isascii() too, because isdigit() says True for "²" and int("²")
        # would crash (review fix, 2026-12-12): a header we can't read must be let through, never a 500.
        if not (part.isascii() and part.isdigit()):
            return None
        numbers.append(int(part))
    return tuple(numbers)


def same_length(first, second):
    """
    Review fix (2026-12-12): pad the shorter version with zeros, so "1.2", "1.2.0" and "1.2.0.0" are all the same version.
    Without it Python says (1, 2) < (1, 2, 0), and a phone on "1.2" would be told to update when MIN_APP_VERSION is "1.2.0".
    (Android and iPhone send the 2-part ApplicationDisplayVersion, e.g. "1.0"; Windows sends 4 parts, e.g. "1.0.0.1".)
    """
    first = list(first)
    second = list(second)
    while len(first) < len(second):
        first.append(0)
    while len(second) < len(first):
        second.append(0)
    return tuple(first), tuple(second)


class AppVersionMiddleware:
    """Runs on every request (settings.MIDDLEWARE). Only API requests from an app that is too old get the 426."""

    def __init__(self, get_response):
        self.get_response = get_response
        # Review fix: a typo in MIN_APP_VERSION (e.g. "v1.3") would silently switch the check off. Say so once, at start-up.
        if settings.MIN_APP_VERSION and parse_version(settings.MIN_APP_VERSION) is None:
            logger.warning("MIN_APP_VERSION=%r can't be read, so the update check is OFF. Use numbers and dots, e.g. 1.2",
                           settings.MIN_APP_VERSION)

    def __call__(self, request):
        if self.is_too_old(request):
            return JsonResponse(UPDATE_REQUIRED_REPLY, status=426)   # 426 = "Upgrade Required"
        return self.get_response(request)

    def is_too_old(self, request):
        # Step 1: only the API. Legal pages, admin and the Google pages are opened in a browser, never by the app's code.
        if not request.path.startswith("/api/"):
            return False

        # Step 2: the switch is off (the normal state until we need it)
        minimum = parse_version(settings.MIN_APP_VERSION)
        if minimum is None:
            return False

        # Step 3: no header = not our app (Postman, scripts). Every published app version sends one.
        sent = request.headers.get("X-App-Version", "")
        if sent == "":
            return False

        # Step 4: a header we can't read: let it through and log it. A typo must never lock real people out.
        version = parse_version(sent)
        if version is None:
            logger.warning("Unreadable X-App-Version header %r on %s; let through.", sent[:40], request.path)
            return False

        # Step 5: older than the minimum? (same length first: "1.2" == "1.2.0")
        version, minimum = same_length(version, minimum)
        return version < minimum
