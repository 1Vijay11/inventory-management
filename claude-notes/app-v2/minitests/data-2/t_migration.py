"""
DATA-2 Task 1 mini test: migration 0045 on the local dev DB (Review Focus 5: "nothing disappears for the real account").
Run from Inventory_management_django_backend/ with the backend venv:
    venv/Scripts/python.exe ../claude-notes/app-v2/minitests/data-2/t_migration.py
It goes back to 0044, writes down every product's old columns, migrates to 0045, and checks:
- every product is exactly the same, and its new columns are empty;
- every existing account got the 9 built-in fields with SKU, description, photo AND patterns on (what they use today).
Local DB only (dev data is test data and can be wiped).
"""
import os
import subprocess
import sys

import django

os.environ.setdefault("DJANGO_SETTINGS_MODULE", "inventory-management-webapp.settings")
sys.path.insert(0, os.getcwd())
django.setup()
from django.db import connection   # noqa: E402

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


OLD_COLUMNS = ("id, user_id, sku, name, price, stock_quantity, discontinued, image, thumbnail, image_bytes, thumbnail_bytes, "
               "description, \"patternDescription\", \"subCategory_id\"")


def read_products():
    with connection.cursor() as cursor:
        cursor.execute(f"SELECT {OLD_COLUMNS} FROM inventory_product ORDER BY id")
        return cursor.fetchall()


def migrate_to(name):
    done = subprocess.run([sys.executable, "manage.py", "migrate", "inventory", name], capture_output=True, text=True)
    connection.close()   # the next query opens a fresh connection that sees the new tables
    return done.returncode == 0, done.stdout + done.stderr


ok, output = migrate_to("0044")
check("back to 0044", ok)
before = read_products()
with connection.cursor() as cursor:
    cursor.execute("SELECT id FROM auth_user ORDER BY id")
    user_ids = [row[0] for row in cursor.fetchall()]

ok, output = migrate_to("0045")
check("migrate to 0045", ok)
if not ok:
    print(output[-1500:])
else:
    after = read_products()
    check(f"all {len(before)} products exactly the same", before == after)

    with connection.cursor() as cursor:
        cursor.execute("SELECT count(*) FROM inventory_product WHERE low_stock_level IS NOT NULL OR cost IS NOT NULL "
                       "OR colour <> '' OR size <> '' OR created_at IS NOT NULL OR custom_values <> '{}'::jsonb")
        filled = cursor.fetchone()[0]
        check(f"new product columns all empty [{filled} filled]", filled == 0)

        cursor.execute("SELECT count(*) FROM inventory_saleitem WHERE unit_cost_snapshot IS NOT NULL")
        check("old sale lines have no cost", cursor.fetchone()[0] == 0)

        everyone_right = True
        for user_id in user_ids:
            cursor.execute("SELECT key, enabled FROM inventory_fielddefinition WHERE user_id = %s AND is_builtin ORDER BY position",
                           [user_id])
            rows = cursor.fetchall()
            on = [key for key, enabled in rows if enabled]
            if len(rows) != 9 or on != ["sku", "description", "photo", "patterns"]:
                everyone_right = False
                print(f"   user {user_id}: {rows}")
        check(f"all {len(user_ids)} existing accounts: 9 built-ins, SKU / description / photo / patterns on", everyone_right)

print(f"{sum(results)}/{len(results)} passed")
