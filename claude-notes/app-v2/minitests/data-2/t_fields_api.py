"""
DATA-2 Task 3 mini test: the field-list endpoints (fields/, create/, update/, delete/).

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-2/t_fields_api.py', encoding='utf-8').read())"
It makes its own throwaway users and deletes them at the end.
"""
import threading

from django.conf import settings
from django.contrib.auth.models import User
from django.db import connection
from rest_framework.test import APIClient

from inventory.models import FieldDefinition, Product, UserSecurity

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
        UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})
    client = APIClient(SERVER_NAME="localhost")
    client.force_authenticate(user=user)
    return user, client


def create(client, label, kind="text", choices=None):
    body = {"label": label, "kind": kind}
    if choices is not None:
        body["choices"] = choices
    return client.post("/api/fields/create/", body, format="json")


user, client = new_user("data2_fields_test")
other, other_client = new_user("data2_fields_test_2")
_, no_terms_client = new_user("data2_fields_test_3", accepted_terms=False)
try:
    # ── GET on a new account ──
    reply = client.get("/api/fields/")
    keys = [row["key"] for row in reply.data] if reply.status_code == 200 else []
    on = [row["key"] for row in reply.data if row["enabled"]] if reply.status_code == 200 else []
    check(f"GET on a new account -> the 9 built-ins [{reply.status_code}, {len(keys)}]", reply.status_code == 200 and len(keys) == 9)
    check(f"new account: SKU, description, photo on {on}", on == ["sku", "description", "photo"])
    first = reply.data[0] if keys else {}
    check(f"one field's JSON has every key {sorted(first)}",
          sorted(first) == sorted(["id", "key", "label", "kind", "choices", "enabled", "position", "is_builtin", "updated_at"]))
    client.get("/api/fields/")
    check("a second GET makes no more rows", FieldDefinition.objects.filter(user=user).count() == 9)

    # ── create, each kind ──
    made = {}
    for kind in ["text", "long_text", "whole_number", "decimal", "money", "yes_no", "date"]:
        reply = create(client, f"My {kind}", kind)
        made[kind] = reply.data.get("id") if reply.status_code == 201 else None
    check(f"create one field of 7 kinds -> 201 each {list(made.values())}", None not in made.values())
    reply = create(client, "Yarn weight", "choice", ["  DK ", "Chunky"])
    yarn_id = reply.data.get("id") if reply.status_code == 201 else None
    check(f"pick list made, options trimmed [{reply.status_code}]", reply.status_code == 201
          and reply.data["choices"] == ["DK", "Chunky"] and reply.data["enabled"] is True and reply.data["key"] == ""
          and reply.data["is_builtin"] is False)
    check("a new field goes last", reply.status_code == 201
          and reply.data["position"] > FieldDefinition.objects.get(id=made["date"]).position)

    reply = create(client, "Yarn 2", "choice", [])
    check(f"pick list with no options -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "A pick list needs at least one option.")
    reply = create(client, "Yarn 3", "choice", [f"o{i}" for i in range(51)])
    check(f"pick list with 51 options -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = create(client, "x" * 41)
    check(f"label 41 characters -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "Field name must be 40 characters or fewer.")
    reply = create(client, "   ")
    check(f"empty label -> 400 [{error_of(reply)}]", reply.status_code == 400 and error_of(reply) == "Field name can't be empty.")
    reply = create(client, "colour")
    check(f"'colour' while the built-in 'Colour' exists -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "A field called colour already exists.")
    reply = create(client, "MY TEXT")
    check(f"'MY TEXT' while 'My text' exists -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = create(client, "Picture", "photo")
    check(f"kind 'photo' -> 400 [{error_of(reply)}]", reply.status_code == 400
          and error_of(reply) == "Kind must be one of: text, long_text, whole_number, decimal, money, yes_no, date, choice.")
    reply = client.post("/api/fields/create/", ["label"], format="json")
    check(f"a list as the body -> 400 [{error_of(reply)}]", reply.status_code == 400)

    # ── the 30-field cap (8 made so far) ──
    for number in range(21):
        create(client, f"Filler {number}")
    count = FieldDefinition.objects.filter(user=user, is_builtin=False).count()
    check(f"29 custom fields now [{count}]", count == 29)

    replies = []

    def create_in_thread(label):
        replies.append(create(client, label).status_code)
        connection.close()   # each thread has its own database connection

    threads = [threading.Thread(target=create_in_thread, args=(f"Race {n}",)) for n in range(2)]
    for thread in threads:
        thread.start()
    for thread in threads:
        thread.join()
    count = FieldDefinition.objects.filter(user=user, is_builtin=False).count()
    check(f"2 creates at the same moment at 29 -> only one gets in {sorted(replies)} [{count}]",
          sorted(replies) == [201, 400] and count == 30)
    reply = create(client, "One too many")
    check(f"the 31st -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "You can have at most 30 custom fields.")

    # ── update: switch, rename, options, position ──
    description = FieldDefinition.objects.get(user=user, key="description")
    product = Product.objects.create(user=user, name="Bunny", price=5, stock_quantity=1, description="Soft",
                                     custom_values={str(yarn_id): "DK", str(made["text"]): "hello"})
    reply = client.put(f"/api/fields/{description.id}/update/", {"enabled": False}, format="json")
    product.refresh_from_db()
    check(f"turn Description off -> 200, the product keeps its text [{reply.status_code}]",
          reply.status_code == 200 and reply.data["enabled"] is False and product.description == "Soft")
    reply = client.put(f"/api/fields/{description.id}/update/", {"enabled": True}, format="json")
    product.refresh_from_db()
    check("turn it on again -> the same text is there", reply.status_code == 200 and product.description == "Soft")

    colour = FieldDefinition.objects.get(user=user, key="colour")
    reply = client.put(f"/api/fields/{colour.id}/update/", {"label": "Yarn colour", "position": 2}, format="json")
    check(f"rename + move a built-in -> 200 [{reply.status_code}]", reply.status_code == 200
          and reply.data["label"] == "Yarn colour" and reply.data["position"] == 2 and reply.data["key"] == "colour")
    reply = client.put(f"/api/fields/{colour.id}/update/", {"choices": ["Red"]}, format="json")
    check(f"options on a built-in -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "Only pick-list fields have options.")
    reply = client.put(f"/api/fields/{made['text']}/update/", {"choices": ["Red"]}, format="json")
    check(f"options on a text field -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/fields/{colour.id}/update/", {"label": "yarn WEIGHT"}, format="json")
    check(f"rename to another field's name -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/fields/{colour.id}/update/", {"label": "YARN COLOUR"}, format="json")
    check("rename to its own name in other capitals -> 200", reply.status_code == 200 and reply.data["label"] == "YARN COLOUR")
    reply = client.put(f"/api/fields/{yarn_id}/update/", {"choices": ["Chunky", "Aran"]}, format="json")
    product.refresh_from_db()
    check(f"remove 'DK' from the pick list -> 200, the product keeps 'DK' (Q-F4) [{reply.status_code}]",
          reply.status_code == 200 and reply.data["choices"] == ["Chunky", "Aran"] and product.custom_values[str(yarn_id)] == "DK")
    reply = client.put(f"/api/fields/{yarn_id}/update/", {"enabled": "no"}, format="json")
    check(f"enabled 'no' -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/fields/{yarn_id}/update/", {"position": -1}, format="json")
    check(f"position -1 -> 400 [{error_of(reply)}]", reply.status_code == 400)
    reply = client.put(f"/api/fields/{yarn_id}/update/", {"kind": "text"}, format="json")
    check("kind can't change: ignored", reply.status_code == 200 and reply.data["kind"] == "choice")

    # ── delete ──
    other_product = Product.objects.create(user=user, name="Cat", price=5, stock_quantity=1,
                                           custom_values={str(yarn_id): "Aran"})
    third = Product.objects.create(user=user, name="Dog", price=5, stock_quantity=1, custom_values={str(yarn_id): "Chunky"})
    reply = client.delete(f"/api/fields/{yarn_id}/delete/")
    product.refresh_from_db()
    check(f"delete a field used by 3 products -> values_removed 3 [{reply.status_code}, {getattr(reply, 'data', None)}]",
          reply.status_code == 200 and reply.data == {"success": True, "values_removed": 3})
    check(f"its values are gone, the other key is kept {product.custom_values}",
          product.custom_values == {str(made["text"]): "hello"}
          and Product.objects.get(id=other_product.id).custom_values == {}
          and not FieldDefinition.objects.filter(id=yarn_id).exists())
    reply = client.delete(f"/api/fields/{description.id}/delete/")
    check(f"delete a built-in -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "Built-in fields can be turned off, not deleted.")

    # ── someone else's field, no terms ──
    reply = other_client.put(f"/api/fields/{made['text']}/update/", {"label": "Mine now"}, format="json")
    check(f"someone else's field (update) -> 404 [{reply.status_code}]", reply.status_code == 404)
    reply = other_client.delete(f"/api/fields/{made['text']}/delete/")
    check(f"someone else's field (delete) -> 404 [{reply.status_code}]", reply.status_code == 404)
    reply = other_client.get("/api/fields/")
    check("the other account only sees its own 9 built-ins", reply.status_code == 200 and len(reply.data) == 9)
    reply = no_terms_client.get("/api/fields/")
    check(f"no terms -> 403 [{reply.status_code}]", reply.status_code == 403)
finally:
    for name in ["data2_fields_test", "data2_fields_test_2", "data2_fields_test_3"]:
        User.objects.filter(username=name).delete()

print(f"{sum(results)}/{len(results)} passed")
