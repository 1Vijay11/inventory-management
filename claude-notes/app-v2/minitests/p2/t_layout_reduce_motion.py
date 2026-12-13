"""
Phase 2 Task 6 mini test: a layout profile keeps the new theme.reduce_motion switch (true / false) and refuses anything else.

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/p2/t_layout_reduce_motion.py', encoding='utf-8').read())"
It makes its own throwaway user and deletes it at the end.
"""
from django.conf import settings
from django.contrib.auth.models import User
from rest_framework.test import APIClient

from inventory.models import LayoutProfile, UserSecurity

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def error_of(reply):
    data = getattr(reply, "data", None)
    return data.get("error", "") if isinstance(data, dict) else ""


USERNAME = "p2_reduce_motion_test"
User.objects.filter(username=USERNAME).delete()   # a leftover from a run that crashed
user = User.objects.create_user(username=USERNAME, password="not-used-123")
UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})
client = APIClient(SERVER_NAME="localhost")
client.force_authenticate(user=user)
try:
    reply = client.post("/api/layout-profiles/create/", {"name": "Phone"}, format="json")
    profile_id = reply.data.get("id")
    check(f"create a profile -> 201 [{reply.status_code}]", reply.status_code == 201)
    url = f"/api/layout-profiles/{profile_id}/update/"

    # true is kept, next to the other theme keys
    reply = client.put(url, {"settings": {"theme": {"brand": "#E8927C", "mode": "dark", "reduce_motion": True}}}, format="json")
    saved = LayoutProfile.objects.get(id=profile_id).settings
    check(f"theme.reduce_motion true -> saved [{reply.status_code}, {saved.get('theme')}]",
          reply.status_code == 200 and saved["theme"].get("reduce_motion") is True and saved["theme"]["mode"] == "dark")

    # false is kept too (it's a real choice, not "missing")
    reply = client.put(url, {"settings": {"theme": {"reduce_motion": False}}}, format="json")
    saved = LayoutProfile.objects.get(id=profile_id).settings
    check(f"theme.reduce_motion false -> saved [{reply.status_code}]", reply.status_code == 200 and saved["theme"].get("reduce_motion") is False)

    # anything that isn't true / false is refused with a message naming the key, and changes nothing
    for bad in ["yes", 1, None, "true"]:
        reply = client.put(url, {"settings": {"theme": {"reduce_motion": bad}}}, format="json")
        check(f"theme.reduce_motion {bad!r} -> 400 naming the key [{error_of(reply)}]",
              reply.status_code == 400 and error_of(reply) == "theme.reduce_motion must be true or false.")
    check("the refused saves changed nothing", LayoutProfile.objects.get(id=profile_id).settings["theme"].get("reduce_motion") is False)

    # a profile saved without it simply doesn't have it (the app reads a missing value as false: layoutcheck checks that)
    reply = client.put(url, {"settings": {"theme": {"mode": "light"}}}, format="json")
    saved = LayoutProfile.objects.get(id=profile_id).settings
    check(f"no reduce_motion sent -> not stored, nothing invented [{saved.get('theme')}]",
          reply.status_code == 200 and "reduce_motion" not in saved["theme"])
finally:
    User.objects.filter(username=USERNAME).delete()

print(f"{sum(results)}/{len(results)} passed")
