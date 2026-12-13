"""
P1-prep Task 3 mini test: the "please update" switch (inventory/app_version.py).

Needs a server started with MIN_APP_VERSION=2.0, e.g. from Inventory_management_django_backend/:
    MIN_APP_VERSION=2.0 venv/Scripts/python.exe manage.py runserver 8002 --noreload
then:
    venv/Scripts/python.exe ../claude-notes/app-v2/minitests/p1-prep/t_app_version.py            (switch ON cases)
    venv/Scripts/python.exe ../claude-notes/app-v2/minitests/p1-prep/t_app_version.py off        (server started WITHOUT it)

No sign-in needed: the check runs before any view, so "let through" shows up as the normal 401 (not signed in) and
"too old" as 426. Base address: APP_VERSION_TEST_BASE (default http://127.0.0.1:8002).
"""
import json
import os
import sys
import urllib.error
import urllib.request

BASE = os.getenv("APP_VERSION_TEST_BASE", "http://127.0.0.1:8002")
results = []


def get(path, version=None):
    """Returns (status, body text). urllib raises on 4xx, so the error IS the reply here."""
    request = urllib.request.Request(BASE + path)
    if version is not None:
        request.add_header("X-App-Version", version)
    try:
        with urllib.request.urlopen(request) as reply:
            return reply.status, reply.read().decode()
    except urllib.error.HTTPError as error:
        return error.code, error.read().decode()


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


switch_off = len(sys.argv) > 1 and sys.argv[1] == "off"

if switch_off:
    status, _ = get("/api/me/", "0.1")
    check("switch off: version 0.1 is let through (401, not 426)", status == 401)
else:
    status, _ = get("/api/me/")
    check("no header -> let through (401)", status == 401)

    status, body = get("/api/me/", "1.9")
    expected = {"error": "Please update the app to keep going.", "code": "app_update_required"}
    check("1.9 -> 426 with the exact reply", status == 426 and json.loads(body) == expected)

    check("2.0 -> let through", get("/api/me/", "2.0")[0] == 401)
    check("2.0.1 -> let through", get("/api/me/", "2.0.1")[0] == 401)
    check("10.0 -> let through (compared as numbers, not text)", get("/api/me/", "10.0")[0] == 401)
    check("1.10 -> 426 (1.10 is older than 2.0)", get("/api/me/", "1.10")[0] == 426)
    check("banana -> let through (and a warning in the server log)", get("/api/me/", "banana")[0] == 401)
    check("a page outside /api/ is never blocked", get("/privacy/", "1.0")[0] == 200)
    # Review fixes (2026-12-12): versions of different lengths, and a crafted header
    check("2 -> let through (same as 2.0)", get("/api/me/", "2")[0] == 401)
    check("2.0.0.0 (Windows style) -> let through", get("/api/me/", "2.0.0.0")[0] == 401)
    check("1.9.9.9 -> 426", get("/api/me/", "1.9.9.9")[0] == 426)
    check("'²' (superscript two) -> let through, not a 500", get("/api/me/", "²")[0] == 401)

print(f"{sum(results)}/{len(results)} passed")
if sum(results) != len(results):
    raise SystemExit(1)
