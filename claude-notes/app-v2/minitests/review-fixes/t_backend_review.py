"""
Review fixes (2026-12-12) mini test: the backend data findings of the 5-agent review.

Run from Inventory_management_django_backend/ (needs seed_demo to have run; local dev DB only):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/review-fixes/t_backend_review.py', encoding='utf-8').read())"

Everything it makes is deleted again at the end. The "at the same moment" cases are faked by making a step inside the
request change the database, exactly like another device would in between.
"""
import io
import threading
from datetime import timedelta
from unittest import mock

from django.contrib.auth.models import User
from django.db import connection
from django.utils import timezone
from PIL import Image
from rest_framework.test import APIClient

from inventory import api_views, readers
from inventory.models import Market, Product, Sale, SaleItem, SubCategory

user = User.objects.get(username="DemoShop")
client = APIClient(SERVER_NAME="localhost")
client.force_authenticate(user=user)
results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def small_jpeg():
    picture = io.BytesIO()
    Image.new("RGB", (40, 40), "red").save(picture, "JPEG")
    picture.seek(0)
    picture.name = "photo.jpg"
    return picture


product = Product.objects.create(user=user, name="Review test product", price="5.00", stock_quantity=10, sku=99001)
market = Market.objects.create(user=user, name="Review test market", is_active=True, started_at=timezone.now() - timedelta(hours=2))
made_sub = None
try:
    # ── 1. update_product must not write back the stock it read at the start ──
    real_read_text = readers.read_text

    def read_text_while_a_sale_happens(*args, **kwargs):
        Product.objects.filter(id=product.id).update(stock_quantity=7)   # "another device sold 3"
        return real_read_text(*args, **kwargs)

    with mock.patch.object(readers, "read_text", read_text_while_a_sale_happens):
        client.put(f"/api/products/{product.id}/update/", {"name": "Renamed review product"}, format="json")
    product.refresh_from_db()
    check("rename during a sale keeps the sale's stock (7)", product.stock_quantity == 7 and product.name == "Renamed review product")

    # ── 2. a photo upload must not write back the old stock either ──
    real_process = api_views.process_product_photo

    def process_while_a_sale_happens(upload):
        Product.objects.filter(id=product.id).update(stock_quantity=4)
        return real_process(upload)

    with mock.patch.object(api_views, "process_product_photo", process_while_a_sale_happens):
        reply = client.post(f"/api/products/{product.id}/image/", {"image": small_jpeg()}, format="multipart")
    product.refresh_from_db()
    print("   upload reply:", reply.status_code, getattr(reply, "data", reply.content[:200]))
    check(f"photo upload during a sale keeps the sale's stock (4) [{reply.status_code}]", product.stock_quantity == 4 and bool(product.image))

    # ── 3. market_update must not bring an ended market back to life ──
    real_read_for_market = readers.read_text

    def read_while_market_ends(*args, **kwargs):
        Market.objects.filter(id=market.id).update(is_active=False, ended_at=timezone.now())
        return real_read_for_market(*args, **kwargs)

    with mock.patch.object(readers, "read_text", read_while_market_ends):
        client.put(f"/api/markets/{market.id}/update/", {"name": "Renamed market"}, format="json")
    market.refresh_from_db()
    check("market rename during market_end leaves it ended", market.is_active is False and market.name == "Renamed market")

    # ── 4. item 7: an ended market takes sales for 24 h, then refuses ──
    sale_body = {"market_id": market.id, "payment_method": "cash", "customer_type": "adult",
                 "items": [{"product_id": product.id, "quantity": 1}]}
    reply = client.post("/api/sales/create/", sale_body, format="json")
    check(f"sale on a market ended a moment ago -> 201 [{reply.status_code}]", reply.status_code == 201)
    Market.objects.filter(id=market.id).update(ended_at=timezone.now() - timedelta(hours=25))
    reply = client.post("/api/sales/create/", sale_body, format="json")
    check(f"sale on a market ended 25 h ago -> 400 [{reply.status_code}]", reply.status_code == 400)

    # ── 5. two deletes of the same sale at the same moment put the stock back ONCE ──
    Market.objects.filter(id=market.id).update(is_active=True, ended_at=None)
    stock_before_sale = Product.objects.get(id=product.id).stock_quantity
    reply = client.post("/api/sales/create/", dict(sale_body, items=[{"product_id": product.id, "quantity": 2}]),
                        format="json")
    print("   create for the delete test:", reply.status_code, getattr(reply, "data", reply.content[:200]))
    sale_id = reply.data["sale"]["id"]
    start_together = threading.Barrier(2)
    replies = []

    def delete_it():
        other = APIClient(SERVER_NAME="localhost")
        other.force_authenticate(user=user)
        start_together.wait()
        replies.append(other.delete(f"/api/sales/{sale_id}/delete/").status_code)
        connection.close()

    threads = [threading.Thread(target=delete_it) for _ in range(2)]
    for thread in threads:
        thread.start()
    for thread in threads:
        thread.join()
    stock_after = Product.objects.get(id=product.id).stock_quantity
    check(f"two deletes at once: stock back to {stock_before_sale} (got {stock_after}), replies {sorted(replies)}",
          stock_after == stock_before_sale and sorted(replies) == [204, 404])

    # ── 6. deleting a subcategory deletes its products' files too ──
    made_sub = SubCategory.objects.create(user=user, name="Review test sub")
    Product.objects.filter(id=product.id).update(subCategory=made_sub)
    product.refresh_from_db()
    photo_name = product.image.name
    storage = product.image.storage
    check("the photo file exists before", storage.exists(photo_name))
    client.delete(f"/api/subcategories/{made_sub.id}/")
    check("subcategory delete removed the product AND its photo file",
          not Product.objects.filter(id=product.id).exists() and not storage.exists(photo_name))
finally:
    Sale.objects.filter(market=market).delete()
    market.delete()
    if Product.objects.filter(id=product.id).exists():
        leftover = Product.objects.get(id=product.id)
        api_views.delete_product_files(leftover)
        leftover.delete()
    SubCategory.objects.filter(user=user, name="Review test sub").delete()

print(f"{sum(results)}/{len(results)} passed")
