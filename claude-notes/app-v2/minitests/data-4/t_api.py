"""
DATA-4 Task 2 mini test: account settings, business profile and layout profile endpoints.

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-4/t_api.py', encoding='utf-8').read())"
It makes its own throwaway users and deletes them at the end.
"""
import json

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


def new_user(username, accepted_terms=True):
    User.objects.filter(username=username).delete()   # a leftover from a run that crashed
    user = User.objects.create_user(username=username, password="not-used-123")
    if accepted_terms:
        UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})   # what HasAcceptedTerms reads
    client = APIClient(SERVER_NAME="localhost")
    client.force_authenticate(user=user)
    return user, client


user, client = new_user("data4_api_test")
other, other_client = new_user("data4_api_test_2")
_, no_terms_client = new_user("data4_api_test_3", accepted_terms=False)
try:
    # ── account settings ──
    reply = client.get("/api/account/settings/")
    check(f"GET settings on a new account -> defaults [{reply.status_code}]", reply.status_code == 200
          and reply.data["use_categories"] is True and reply.data["use_subcategories"] is True and reply.data["low_stock_default"] is None)
    reply = client.put("/api/account/settings/update/", {"low_stock_default": 100001}, format="json")
    check(f"low_stock_default 100001 -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put("/api/account/settings/update/", {"low_stock_default": 5.5}, format="json")
    check(f"low_stock_default 5.5 -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put("/api/account/settings/update/", {"low_stock_default": 3, "use_categories": False}, format="json")
    check("low_stock_default 3 + categories off -> saved", reply.status_code == 200 and reply.data["low_stock_default"] == 3
          and reply.data["use_categories"] is False and reply.data["use_subcategories"] is True)
    reply = client.put("/api/account/settings/update/", {"low_stock_default": None}, format="json")
    check("low_stock_default null -> 200, back to empty", reply.status_code == 200 and reply.data["low_stock_default"] is None)
    reply = client.put("/api/account/settings/update/", {"use_subcategories": "no"}, format="json")
    check(f"use_subcategories 'no' -> 400 [{error_of(reply)}]", reply.status_code == 400)

    # ── business profile ──
    reply = client.get("/api/account/profile/")
    check(f"GET profile -> display name = username, no logo [{reply.status_code}]", reply.status_code == 200
          and reply.data["display_name"] == "data4_api_test" and reply.data["logo_url"] is None)
    reply = client.put("/api/account/profile/update/", {"display_name": ""}, format="json")
    check(f"display name '' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put("/api/account/profile/update/", {"display_name": "x" * 51}, format="json")
    check(f"display name 51 characters -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put("/api/account/profile/update/", {"display_name": "  Jay  ", "business_name": "Jay's Knits"}, format="json")
    check("display name '  Jay  ' -> 'Jay', business name saved", reply.status_code == 200
          and reply.data["display_name"] == "Jay" and reply.data["business_name"] == "Jay's Knits")
    reply = client.put("/api/account/profile/update/", {"business_type": "cars"}, format="json")
    check(f"business type 'cars' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put("/api/account/profile/update/", {"business_type": "clothing"}, format="json")
    check("business type 'clothing' -> 200", reply.status_code == 200 and reply.data["business_type"] == "clothing")

    # ── layout profiles ──
    reply = client.post("/api/layout-profiles/create/", {"name": "Phone"}, format="json")
    check(f"create 'Phone' -> 201 [{reply.status_code}]", reply.status_code == 201 and reply.data["name"] == "Phone")
    phone_id = reply.data.get("id")
    reply = client.post("/api/layout-profiles/create/", {"name": "PHONE"}, format="json")
    check(f"create 'PHONE' next to 'Phone' -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "A layout profile called PHONE already exists.")
    made = 1
    for number in range(2, 11):
        if client.post("/api/layout-profiles/create/", {"name": f"Profile {number}"}, format="json").status_code == 201:
            made += 1
    check(f"10 profiles allowed [{made}]", made == 10)
    reply = client.post("/api/layout-profiles/create/", {"name": "Profile 11"}, format="json")
    check(f"11th -> 400 [{error_of(reply)}]", reply.status_code == 400)

    good = {"version": 1, "home": {"sort": "sku", "page_size": 50, "show_out_of_stock": False, "columns": ["name", "sku"]},
            "theme": {"mode": "dark", "brand": "#B9A5E8"}, "made_up": 7}
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": good}, format="json")
    saved = LayoutProfile.objects.get(id=phone_id).settings
    check("settings with an unknown key -> saved without it", reply.status_code == 200 and "made_up" not in saved
          and saved["home"]["sort"] == "sku" and saved["home"]["page_size"] == 50 and saved["theme"]["mode"] == "dark")
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"sort": 5}}}, format="json")
    check(f"home.sort = 5 -> 400 'home.sort must be text.' [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "home.sort must be text.")
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"page_size": 5000}}}, format="json")
    check(f"home.page_size 5000 -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"theme": {"brand": "red"}}}, format="json")
    check(f"theme.brand 'red' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"columns": ["x" * 41]}}}, format="json")
    check(f"a 41-character column -> 400 [{error_of(reply)}]", reply.status_code == 400)
    big = {"version": 1, "notes": "x" * 25_000}
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": big}, format="json")
    check(f"25 KB settings -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": "text"}, format="json")
    check(f"settings 'text' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    check("the bad updates changed nothing", LayoutProfile.objects.get(id=phone_id).settings == saved)
    # P3-3 Step 5 (HOME-8): home.mark_stock (colour low / out-of-stock numbers) is kept, not dropped like an unknown key
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"mark_stock": "no"}}}, format="json")
    check(f"home.mark_stock 'no' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"mark_stock": False, "sort": "sku"}}}, format="json")
    check("home.mark_stock false -> saved", reply.status_code == 200
          and LayoutProfile.objects.get(id=phone_id).settings["home"].get("mark_stock") is False)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"mark_stock": True}}}, format="json")
    check("home.mark_stock true -> saved", reply.status_code == 200
          and LayoutProfile.objects.get(id=phone_id).settings["home"].get("mark_stock") is True)

    # P3-3 review: home.columns can hold 14 built-ins + 30 own fields (44), so a list holds up to 60 items now (was 30)
    columns_44 = ["name"] + [f"field_{n}" for n in range(1, 44)]
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"columns": columns_44}}}, format="json")
    check(f"home.columns with 44 items -> saved [{reply.status_code} {error_of(reply)}]", reply.status_code == 200
          and len(LayoutProfile.objects.get(id=phone_id).settings["home"].get("columns", [])) == 44)
    columns_61 = [f"field_{n}" for n in range(1, 62)]
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"settings": {"home": {"columns": columns_61}}}, format="json")
    check(f"home.columns with 61 items -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"name": "Profile 2"}, format="json")
    check(f"rename to another profile's name -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/layout-profiles/{phone_id}/update/", {"name": "phone"}, format="json")
    check("rename to its own name in other capitals -> 200", reply.status_code == 200 and reply.data["name"] == "phone")

    reply = client.get("/api/layout-profiles/")
    ids = [row["id"] for row in reply.data]
    check(f"GET list -> 10, ordered by id [{len(ids)}]", reply.status_code == 200 and len(ids) == 10 and ids == sorted(ids))

    reply = other_client.put(f"/api/layout-profiles/{phone_id}/update/", {"name": "Mine now"}, format="json")
    check(f"another account's profile -> 404 [{reply.status_code}]", reply.status_code == 404)
    check(f"another account's delete -> 404", other_client.delete(f"/api/layout-profiles/{phone_id}/delete/").status_code == 404)
    for profile_id in ids[1:]:
        client.delete(f"/api/layout-profiles/{profile_id}/delete/")
    reply = client.delete(f"/api/layout-profiles/{ids[0]}/delete/")
    check(f"delete the last one -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "You need at least one layout profile.")

    # ── terms ──
    check("no terms accepted -> 403", no_terms_client.get("/api/account/settings/").status_code == 403
          and no_terms_client.get("/api/layout-profiles/").status_code == 403)
finally:
    User.objects.filter(username__startswith="data4_api_test").delete()

print(f"{sum(results)}/{len(results)} passed")
