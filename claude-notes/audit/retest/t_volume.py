"""T-VOL-1: one user with 20,000 products. Times the main endpoints and counts SQL queries per request."""
import json, re, time
import orm  # noqa
import lib
from lib import record
from django.contrib.auth.models import User
from django.db import connection
from django.test import Client
from django.test.utils import CaptureQueriesContext
from inventory.models import Product, Category, SubCategory, Market, Sale, SaleItem

U = lib.make_user("bigshop")
user = User.objects.get(username=U["username"])
cats = [Category.objects.create(user=user, name=f"Cat {i}") for i in range(30)]
subs = [SubCategory.objects.create(user=user, name=f"Sub {i}") for i in range(300)]
products = [Product(user=user, sku=i, name=f"Product {i}", price=5, stock_quantity=100, subCategory=subs[i % 300]) for i in range(20000)]
Product.objects.bulk_create(products, batch_size=2000)
through = Product.categories.through
ids = list(Product.objects.filter(user=user).values_list("id", flat=True))
through.objects.bulk_create([through(product_id=pid, category_id=cats[n % 30].id) for n, pid in enumerate(ids)], batch_size=5000)
m = Market.objects.create(user=user, name="Big market", is_active=False)
sales = Sale.objects.bulk_create([Sale(market=m, payment_method="cash", subtotal=10, total=10) for _ in range(3000)])
SaleItem.objects.bulk_create([SaleItem(sale=s, product_id=ids[n], product_name_snapshot="p", product_sku_snapshot=n, unit_price_snapshot=5,
                                       quantity=2, line_total=10) for n, s in enumerate(sales)])

c = Client(HTTP_X_FORWARDED_FOR=lib.fake_ip(), HTTP_AUTHORIZATION=f"Token {U['token']}")
rows = []
for method, path in [("get", "/api/products/"), ("get", "/api/subcategories/"), ("get", "/api/sales/"), ("get", "/api/sale-items/"),
                     ("get", "/api/me/"), ("get", "/api/products/export-csv/"), ("post", "/api/account/export/"),
                     ("post", "/api/markets/create/")]:
    with CaptureQueriesContext(connection) as q:
        t = time.perf_counter()
        r = getattr(c, method)(path, json.dumps({"name": "Snapshot test"}) if path.endswith("create/") else None, content_type="application/json")
        ms = (time.perf_counter() - t) * 1000
    rows.append(f"{method.upper()} {path}: {r.status_code}, {ms:.0f} ms, {len(q.captured_queries)} queries, {len(r.content)/1024/1024:.1f} MB")
slow_or_n1 = [r for r in rows if int(re.search(r", (\d+) queries", r).group(1)) > 100]
record("T-VOL-1", "FAIL" if slow_or_n1 else "PASS", " | ".join(rows))
