"""
DATA-1 Task 1 mini test: migration 0043 (SKU -> optional text).
Run from Inventory_management_django_backend/ with the backend venv:
    venv/Scripts/python.exe ../claude-notes/app-v2/minitests/data-1/t_migration.py
It saves the SKUs of 5 products + 3 sale lines, migrates to 0043, and checks they come back the same (as text). Then the new rule:
two empty SKUs OK, the same text twice refused, the same text for two users OK. Local DB only (dev data can be wiped).
"""
import os
import subprocess
import sys

import django

os.environ.setdefault("DJANGO_SETTINGS_MODULE", "inventory-management-webapp.settings")
sys.path.insert(0, os.getcwd())
django.setup()
from django.db import connection, IntegrityError, transaction   # noqa: E402

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def read_rows():
    with connection.cursor() as cursor:
        cursor.execute("SELECT id, sku FROM inventory_product ORDER BY id LIMIT 5")
        products = cursor.fetchall()
        cursor.execute("SELECT id, product_sku_snapshot FROM inventory_saleitem ORDER BY id LIMIT 3")
        lines = cursor.fetchall()
    return products, lines


subprocess.run([sys.executable, "manage.py", "migrate", "inventory", "0042"], check=True, capture_output=True)
before_products, before_lines = read_rows()
subprocess.run([sys.executable, "manage.py", "migrate", "inventory", "0043"], check=True, capture_output=True)
connection.close()
after_products, after_lines = read_rows()

check(f"5 product SKUs the same, now text: {after_products[:2]}",
      [(i, str(s)) for i, s in before_products] == after_products and all(isinstance(s, str) for _, s in after_products))
check(f"3 sale line snapshots the same, now text: {after_lines[:2]}",
      [(i, str(s)) for i, s in before_lines] == after_lines)

from django.contrib.auth.models import User   # noqa: E402
from inventory.models import Product   # noqa: E402

users = list(User.objects.order_by("id")[:2])
made = []
try:
    made.append(Product.objects.create(user=users[0], name="t-empty-1", sku="", price=1, stock_quantity=0))
    made.append(Product.objects.create(user=users[0], name="t-empty-2", sku="", price=1, stock_quantity=0))
    check("two products with no SKU for one user: allowed", True)
    made.append(Product.objects.create(user=users[0], name="t-a1", sku="T-A1-ZZ", price=1, stock_quantity=0))
    try:
        with transaction.atomic():
            Product.objects.create(user=users[0], name="t-a1-again", sku="T-A1-ZZ", price=1, stock_quantity=0)
        check("same SKU twice for one user: refused", False)
    except IntegrityError:
        check("same SKU twice for one user: refused", True)
    made.append(Product.objects.create(user=users[1], name="t-a1-other", sku="T-A1-ZZ", price=1, stock_quantity=0))
    check("same SKU for a different user: allowed", True)
finally:
    for product in made:
        product.delete()

print(f"{sum(results)}/{len(results)} passed")
