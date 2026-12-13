"""
DATA-2 Task 4 mini test: products and sales carry the new values (built-in columns, custom_values, cost snapshot, export).

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-2/t_product_values_api.py', encoding='utf-8').read())"
It makes its own throwaway user and deletes it at the end.
"""
import csv
import io
import logging
import zipfile
from datetime import timedelta

from django.conf import settings
from django.contrib.auth.models import User
from django.utils import timezone
from rest_framework.test import APIClient

from inventory.models import FieldDefinition, Market, Product, SaleItem, UserSecurity

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def error_of(reply):
    data = getattr(reply, "data", None)
    return data.get("error", "") if isinstance(data, dict) else ""


class KeepLogLines(logging.Handler):
    """Collects the log lines of api_views, so the test can see the "ignored" warning."""
    def __init__(self):
        super().__init__()
        self.lines = []

    def emit(self, record):
        self.lines.append(record.getMessage())


log_lines = KeepLogLines()
logging.getLogger("inventory.api_views").addHandler(log_lines)

USERNAME = "data2_values_test"
User.objects.filter(username=USERNAME).delete()   # a leftover from a run that crashed
user = User.objects.create_user(username=USERNAME, password="not-used-123")
UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})
client = APIClient(SERVER_NAME="localhost")
client.force_authenticate(user=user)
try:
    client.get("/api/fields/")   # makes the built-in rows
    yarn = client.post("/api/fields/create/", {"label": "Yarn weight", "kind": "choice", "choices": ["DK", "Chunky"]},
                       format="json").data["id"]
    hook = client.post("/api/fields/create/", {"label": "Hook size", "kind": "decimal"}, format="json").data["id"]
    rows = client.post("/api/fields/create/", {"label": "Rows", "kind": "whole_number"}, format="json").data["id"]
    yarn, hook, rows = str(yarn), str(hook), str(rows)

    # ── create with every new value ──
    body = {"name": "Bunny", "price": "25.00", "stock_quantity": 3,
            "low_stock_level": 2, "cost": "3.2", "colour": "  Pink ", "size": "Small",
            "custom_values": {yarn: "Chunky", hook: "4.50"}}
    reply = client.post("/api/products/create/", body, format="json")
    product_id = reply.data.get("id") if reply.status_code == 201 else None
    data = reply.data if reply.status_code == 201 else {}
    check(f"create with every new value -> 201 [{reply.status_code} {error_of(reply)}]", reply.status_code == 201)
    check(f"reply carries them {[data.get(k) for k in ['low_stock_level', 'cost', 'colour', 'size', 'custom_values']]}",
          data.get("low_stock_level") == 2 and str(data.get("cost")) == "3.20" and data.get("colour") == "Pink"
          and data.get("size") == "Small" and data.get("custom_values") == {yarn: "Chunky", hook: "4.5"})
    check(f"created_at filled in (about now) [{data.get('created_at')}]", data.get("created_at") is not None
          and abs((Product.objects.get(id=product_id).created_at - timezone.now()).total_seconds()) < 60)

    reply = client.get("/api/products/")
    listed = [p for p in reply.data["products"] if p["id"] == product_id]
    check("GET products/ has the new keys", len(listed) == 1 and listed[0]["custom_values"] == {yarn: "Chunky", hook: "4.5"}
          and "low_stock_level" in listed[0] and "created_at" in listed[0])

    # ── create: limits and wrong values ──
    reply = client.post("/api/products/create/", {"name": "Cat", "price": 1, "stock_quantity": 1, "cost": "10000"}, format="json")
    check(f"cost 10000 -> 400 [{error_of(reply)}]", reply.status_code == 400 and error_of(reply) == "Cost must be from 0.00 to 9,999.99.")
    reply = client.post("/api/products/create/", {"name": "Cat", "price": 1, "stock_quantity": 1, "colour": "c" * 51}, format="json")
    check(f"colour 51 characters -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "Colour must be 50 characters or fewer.")
    reply = client.post("/api/products/create/", {"name": "Cat", "price": 1, "stock_quantity": 1, "low_stock_level": -1}, format="json")
    check(f"low stock level -1 -> 400 [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "Low stock level must be a whole number from 0 to 100,000.")
    reply = client.post("/api/products/create/", {"name": "Cat", "price": 1, "stock_quantity": 1, "custom_values": {rows: "abc"}},
                        format="json")
    check(f"'abc' for a number field on create -> 400, nothing made [{error_of(reply)}]", reply.status_code == 400
          and not Product.objects.filter(user=user, name="Cat").exists())

    # ── created_at sent by the phone (D8) ──
    hour_ago = timezone.now() - timedelta(hours=1)
    reply = client.post("/api/products/create/", {"name": "Offline made", "price": 1, "stock_quantity": 1,
                                                  "created_at": hour_ago.isoformat()}, format="json")
    stored = Product.objects.get(id=reply.data["id"]).created_at if reply.status_code == 201 else None
    check(f"created_at an hour ago is kept [{stored}]", stored is not None and abs((stored - hour_ago).total_seconds()) < 1)
    ten_days_ago = timezone.now() - timedelta(days=10)
    reply = client.post("/api/products/create/", {"name": "Old clock", "price": 1, "stock_quantity": 1,
                                                  "created_at": ten_days_ago.isoformat()}, format="json")
    stored = Product.objects.get(id=reply.data["id"]).created_at if reply.status_code == 201 else None
    check(f"created_at 10 days back -> now [{stored}]", stored is not None and abs((stored - timezone.now()).total_seconds()) < 60)

    # ── update: only the sent custom value changes (D6) ──
    reply = client.put(f"/api/products/{product_id}/update/", {"custom_values": {hook: "5"}}, format="json")
    check(f"update sending only Hook size -> Yarn weight untouched {getattr(reply, 'data', {}).get('custom_values')}",
          reply.status_code == 200 and reply.data["custom_values"] == {yarn: "Chunky", hook: "5"})

    # Review Focus 3: two devices each change a different custom field (two queued edits)
    client.put(f"/api/products/{product_id}/update/", {"custom_values": {yarn: "DK"}}, format="json")
    client.put(f"/api/products/{product_id}/update/", {"custom_values": {rows: "12"}}, format="json")
    stored_values = Product.objects.get(id=product_id).custom_values
    check(f"two edits to different custom fields -> both kept {stored_values}",
          stored_values == {yarn: "DK", hook: "5", rows: "12"})

    reply = client.put(f"/api/products/{product_id}/update/", {"custom_values": {rows: ""}}, format="json")
    check("'' removes that value", reply.status_code == 200 and rows not in reply.data["custom_values"])

    # Review Focus 1: a value for a deleted field -> 200, ignored, logged
    log_lines.lines.clear()
    reply = client.put(f"/api/products/{product_id}/update/", {"custom_values": {"999999999": "old", hook: "6"}}, format="json")
    check(f"a value for a deleted field id -> 200, ignored [{reply.status_code}]", reply.status_code == 200
          and "999999999" not in reply.data["custom_values"] and reply.data["custom_values"][hook] == "6")
    logged = [line for line in log_lines.lines if "999999999" in line]
    check(f"... and logged (id only, never the value) {logged}", len(logged) == 1 and "old" not in logged[0])

    # One bad value -> NOTHING saved, not even the name sent with it
    reply = client.put(f"/api/products/{product_id}/update/", {"name": "Renamed", "custom_values": {rows: "abc"}}, format="json")
    check(f"'abc' for a number field -> 400 and the name isn't saved [{error_of(reply)}]", reply.status_code == 400
          and error_of(reply) == "Rows must be a whole number from -1,000,000 to 1,000,000."
          and Product.objects.get(id=product_id).name == "Bunny")
    reply = client.put(f"/api/products/{product_id}/update/", {"custom_values": None}, format="json")
    check(f"custom_values null -> 400 [{error_of(reply)}]", reply.status_code == 400)

    # Built-ins on update: change, empty
    reply = client.put(f"/api/products/{product_id}/update/", {"cost": None, "low_stock_level": None, "colour": ""}, format="json")
    product = Product.objects.get(id=product_id)
    check("cost / low stock null and colour '' -> emptied", reply.status_code == 200
          and product.cost is None and product.low_stock_level is None and product.colour == "")
    reply = client.put(f"/api/products/{product_id}/update/", {"created_at": timezone.now().isoformat()}, format="json")
    check("created_at can't be changed by an update (Q-F9): ignored",
          reply.status_code == 200 and Product.objects.get(id=product_id).created_at == product.created_at)

    # A field turned off still takes values (hidden, not deleted)
    FieldDefinition.objects.filter(id=int(hook)).update(enabled=False)
    reply = client.put(f"/api/products/{product_id}/update/", {"custom_values": {hook: "7"}}, format="json")
    check("a field turned off still keeps / takes values", reply.status_code == 200 and reply.data["custom_values"][hook] == "7")

    # ── sales: the cost snapshot (Q26) ──
    client.put(f"/api/products/{product_id}/update/", {"cost": "3.20"}, format="json")
    no_cost = Product.objects.create(user=user, name="No cost", price=4, stock_quantity=5)
    market = Market.objects.create(user=user, name="Test market")
    reply = client.post("/api/sales/create/", {"market_id": market.id, "payment_method": "cash", "customer_type": "adult",
                                               "items": [{"product_id": product_id, "quantity": 1},
                                                         {"product_id": no_cost.id, "quantity": 1}]}, format="json")
    check(f"a sale -> 201 [{reply.status_code} {error_of(reply)}]", reply.status_code == 201)
    line = SaleItem.objects.filter(sale__market=market, product_id=product_id).first()
    plain_line = SaleItem.objects.filter(sale__market=market, product_id=no_cost.id).first()
    check(f"the line remembers cost 3.20 [{line and line.unit_cost_snapshot}]", line is not None and str(line.unit_cost_snapshot) == "3.20")
    check("a product without a cost -> the line's cost is empty", plain_line is not None and plain_line.unit_cost_snapshot is None)
    client.put(f"/api/products/{product_id}/update/", {"cost": "9.99"}, format="json")
    line.refresh_from_db()
    check("changing the cost later leaves the old line alone", str(line.unit_cost_snapshot) == "3.20")
    reply = client.get("/api/sale-items/")
    sent_lines = [item for item in reply.data if item["id"] == line.id] if reply.status_code == 200 else []
    check(f"GET sale-items/ has unit_cost_snapshot {sent_lines[:1]}", len(sent_lines) == 1 and sent_lines[0]["unit_cost_snapshot"] == 3.2)

    # ── the data export ──
    reply = client.post("/api/account/export/")
    content = b"".join(reply.streaming_content) if getattr(reply, "streaming", False) else reply.content
    archive = zipfile.ZipFile(io.BytesIO(content))
    names = archive.namelist()
    check(f"the export has fields.csv [{reply.status_code}]", reply.status_code == 200 and "fields.csv" in names)
    fields_csv = list(csv.reader(io.StringIO(archive.read("fields.csv").decode("utf-8-sig"))))
    check(f"fields.csv: header + 9 built-ins + 3 custom [{len(fields_csv)}]", len(fields_csv) == 13)
    products_csv = list(csv.DictReader(io.StringIO(archive.read("products.csv").decode("utf-8-sig"))))
    bunny = [row for row in products_csv if row["name"] == "Bunny"]
    check(f"products.csv has the new columns + one per custom field {list(products_csv[0].keys())[-8:]}",
          len(bunny) == 1 and bunny[0]["cost"] == "9.99" and bunny[0]["size"] == "Small" and bunny[0]["Hook size"] == "7"
          and bunny[0]["Yarn weight"] == "DK" and "created_at" in bunny[0] and "low_stock_level" in bunny[0])
    items_csv = list(csv.DictReader(io.StringIO(archive.read("sale_items.csv").decode("utf-8-sig"))))
    check("sale_items.csv has unit_cost", any(row.get("unit_cost") == "3.20" for row in items_csv))
finally:
    logging.getLogger("inventory.api_views").removeHandler(log_lines)
    User.objects.filter(username=USERNAME).delete()

print(f"{sum(results)}/{len(results)} passed")
