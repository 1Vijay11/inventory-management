"""
DATA-1 Task 2 mini test: the API's SKU checks (optional text, unique when filled in) and the removed suggested-sku endpoint.

Run from Inventory_management_django_backend/ (local dev DB, needs seed_demo):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-1/t_sku_api.py', encoding='utf-8').read())"
Everything it makes is deleted at the end.
"""
from django.contrib.auth.models import User
from django.utils import timezone
from rest_framework.test import APIClient

from inventory.models import Market, Product, Sale, SaleItem

user = User.objects.get(username="DemoShop")
client = APIClient(SERVER_NAME="localhost")
client.force_authenticate(user=user)
results = []
made_ids = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def create(sku, name=None):
    body = {"name": name or f"DATA-1 test {len(made_ids)}", "price": 2, "stock_quantity": 5}
    if sku is not None:
        body["sku"] = sku
    reply = client.post("/api/products/create/", body, format="json")
    if reply.status_code == 201:
        made_ids.append(reply.data["id"])
    return reply


def error_of(reply):
    return getattr(reply, "data", {}).get("error", "") if hasattr(reply, "data") and reply.data else ""


market = None
try:
    reply = create("sku00001")
    check(f"create sku00001 -> 201 [{reply.status_code}]", reply.status_code == 201)
    reply = create("sku00001")
    check(f"again -> 400 'SKU sku00001 is already taken.' [{error_of(reply)}]",
          reply.status_code == 400 and error_of(reply) == "SKU sku00001 is already taken.")
    first, second = create(""), create("")
    check("empty SKU twice -> 201 + 201", first.status_code == 201 and second.status_code == 201)
    check("left out -> 201, saved as ''", create(None).status_code == 201 and Product.objects.get(id=made_ids[-1]).sku == "")
    check("50 characters -> 201", create("x" * 50).status_code == 201)
    reply = create("y" * 51)
    check(f"51 characters -> 400 [{error_of(reply)}]", reply.status_code == 400 and error_of(reply) == "SKU must be 50 characters or fewer.")
    reply = create("  A1zz  ")
    check("'  A1zz  ' -> saved 'A1zz'", reply.status_code == 201 and Product.objects.get(id=made_ids[-1]).sku == "A1zz")
    reply = create("0009zz")
    check("'0009zz' -> saved '0009zz' (leading zeros kept)", reply.status_code == 201 and reply.data["sku"] == "0009zz")
    reply = create(12)
    check(f"12 as a number -> 400 'SKU must be text.' [{error_of(reply)}]", reply.status_code == 400 and error_of(reply) == "SKU must be text.")
    reply = create("a\x00b")
    check(f"NUL -> 400 [{reply.status_code}]", reply.status_code == 400)

    hat = create("HAT-3zz").data["id"]
    reply = client.put(f"/api/products/{hat}/update/", {"sku": "sku00001"}, format="json")
    check(f"edit to another product's SKU -> 400 [{reply.status_code}]", reply.status_code == 400)
    reply = client.put(f"/api/products/{hat}/update/", {"sku": "HAT-3zz", "name": "Hat renamed"}, format="json")
    check(f"edit keeping its own SKU -> 200 [{reply.status_code}]", reply.status_code == 200)
    empty_one = made_ids[1]
    reply = client.put(f"/api/products/{empty_one}/update/", {"sku": "", "name": "Still no SKU"}, format="json")
    check(f"edit a no-SKU product, keep it empty -> 200 [{reply.status_code}]", reply.status_code == 200)
    reply = client.put(f"/api/products/{hat}/update/", {"sku": ""}, format="json")
    check(f"edit to '' -> 200 [{reply.status_code}]", reply.status_code == 200)
    client.put(f"/api/products/{hat}/update/", {"sku": "HAT-3zz"}, format="json")

    market = Market.objects.create(user=user, name="DATA-1 test market", is_active=True, started_at=timezone.now())
    reply = client.post("/api/sales/create/", {"market_id": market.id, "payment_method": "cash", "customer_type": "adult",
                                               "items": [{"product_id": hat, "quantity": 1}]}, format="json")
    snapshot = SaleItem.objects.filter(sale__market=market).first()
    check(f"sale of HAT-3zz -> line snapshot 'HAT-3zz' [{reply.status_code}]", snapshot is not None and snapshot.product_sku_snapshot == "HAT-3zz")

    check("GET products/suggested-sku/ -> 404", client.get("/api/products/suggested-sku/").status_code == 404)
finally:
    if market is not None:
        Sale.objects.filter(market=market).delete()
        market.delete()
    Product.objects.filter(id__in=made_ids).delete()

print(f"{sum(results)}/{len(results)} passed")
