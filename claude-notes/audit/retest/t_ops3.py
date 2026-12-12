# T-OPS-3 (F12): with DEBUG on, a crash inside signup must NOT show the typed password on Django's debug page.
import sys
sys.path.insert(0, r"C:\StufForViv\inventory-management-webapp\inventory_management_web_app\claude-notes\audit\retest")
import orm, lib   # audit DB only
from unittest import mock
from django.test import Client, override_settings
from inventory import account_rules

import uuid
# Made at run time so it is in NO source file (the debug page shows source lines around each frame)
SECRET = "Typed-" + uuid.uuid4().hex[:10] + "-Pass-9!"
name = lib.unique("ops3")
body = {"username": name, "email": f"{name}@audit.test", "password": SECRET, "password_confirm": SECRET,
        "accept_terms": True, "confirm_18_plus": True}

def crash(*args, **kwargs):
    raise RuntimeError("forced crash for T-OPS-3")

with override_settings(DEBUG=True), mock.patch.object(account_rules, "find_user_by_email", crash):
    c = Client(raise_request_exception=False, HTTP_X_FORWARDED_FOR=lib.fake_ip())
    r = c.post("/api/signup/", body, content_type="application/json")
page = r.content.decode("utf-8", "replace")
shown = SECRET in page
masked = "********" in page
is_debug_page = "forced crash for T-OPS-3" in page
lib.record("T-OPS-3", "PASS" if (r.status_code == 500 and is_debug_page and not shown and masked) else "FAIL",
           f"status {r.status_code}, debug page: {is_debug_page}, typed password shown: {shown}, '********' shown: {masked}")

# Where does it show? Print each place with the nearest frame / section name before it.
import re, html as h
text = h.unescape(re.sub(r"<[^>]+>", " ", page))
text = re.sub(r"\s+", " ", text)
for m in re.finditer(re.escape(SECRET), text):
    print("...", text[max(0, m.start()-260):m.start()+40].replace(SECRET, "<SECRET>"), "...\n")
