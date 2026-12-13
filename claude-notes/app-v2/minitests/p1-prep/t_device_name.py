"""
P1-prep Task 4 mini test, bug B-2: a sign-in whose device_name / platform isn't text must never crash (it was a 500 AFTER the token
was made). Calls create_device_token directly (every sign-in path ends there) on the seeded DemoShop account.

Run from Inventory_management_django_backend/ (needs seed_demo to have run):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/p1-prep/t_device_name.py').read())"

The tokens it makes are deleted again at the end.
"""
from django.contrib.auth.models import User
from knox.models import AuthToken
from rest_framework.parsers import JSONParser
from rest_framework.request import Request
from rest_framework.test import APIRequestFactory

from inventory.api_views import create_device_token
from inventory.models import DeviceSession

user = User.objects.get(username="DemoShop")
results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def sign_in_with(body):
    """Like a sign-in request with this JSON body. Returns the saved device row, or the error."""
    django_request = APIRequestFactory().post("/api/login/verify/", body, format="json")
    request = Request(django_request, parsers=[JSONParser()])
    try:
        token_row, _ = create_device_token(request, user)
        return DeviceSession.objects.get(token=token_row), None
    except Exception as error:   # anything here is exactly the bug we're testing for
        return None, error


cases = [
    ("a number", {"device_name": 12345, "platform": 7}, "12345", "7"),
    ("a list", {"device_name": ["a"], "platform": ["Android"]}, "['a']", "['Android']"),
    ("null", {"device_name": None, "platform": None}, "", ""),
    ("left out", {}, "", ""),
    ("300 characters", {"device_name": "x" * 300, "platform": "y" * 300}, "x" * 100, "y" * 30),
    ("a NUL character (review fix)", {"device_name": "Pix\x00el", "platform": "And\x00roid"}, "Pixel", "Android"),
    ("normal text (unchanged)", {"device_name": "Pixel 7", "platform": "Android"}, "Pixel 7", "Android"),
]

tokens_before = AuthToken.objects.filter(user=user).count()
for label, body, expected_name, expected_platform in cases:
    device, error = sign_in_with(body)
    check(f"{label}: no crash, saved as {expected_name[:20]!r} / {expected_platform[:20]!r}",
          error is None and device.device_name == expected_name and device.platform == expected_platform)

# Clean up: remove the tokens this script made (their device rows go with them)
for token in AuthToken.objects.filter(user=user).order_by("-created")[: len(cases)]:
    token.delete()
check("clean-up: token count back to where it started", AuthToken.objects.filter(user=user).count() == tokens_before)

print(f"{sum(results)}/{len(results)} passed")
if sum(results) != len(results):
    raise SystemExit(1)
