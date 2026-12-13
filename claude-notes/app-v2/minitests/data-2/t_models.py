"""
DATA-2 Task 1 mini test: the field list (FieldDefinition) and the new Product / SaleItem columns.

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-2/t_models.py', encoding='utf-8').read())"
It makes its own throwaway users and deletes them at the end.
"""
from django.contrib.auth.models import User
from django.db import IntegrityError, transaction

from inventory import limits
from inventory.models import FieldDefinition, Product, SaleItem

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def refused(make_row):
    """True when the database refuses the row (the savepoint keeps the rest of the test working)."""
    try:
        with transaction.atomic():
            make_row()
        return False
    except IntegrityError:
        return True


User.objects.filter(username__startswith="data2_models_test").delete()   # leftovers from a run that crashed
user = User.objects.create_user(username="data2_models_test", password="not-used-123")
other = User.objects.create_user(username="data2_models_test_2", password="not-used-123")
try:
    # ── Built-in rows ──
    FieldDefinition.ensure_builtins(user)
    FieldDefinition.ensure_builtins(user)
    rows = list(FieldDefinition.objects.filter(user=user).order_by("position"))
    check(f"ensure_builtins twice -> 9 rows, not 18 [{len(rows)}]", len(rows) == 9)
    keys = [row.key for row in rows]
    check(f"the 9 built-in keys in order {keys}",
          keys == ["sku", "description", "photo", "patterns", "low_stock_level", "cost", "colour", "size", "created_at"])
    on = [row.key for row in rows if row.enabled]
    check(f"new account: SKU, description, photo on, the rest off {on}", on == ["sku", "description", "photo"])
    check("every built-in row is marked built-in", all(row.is_builtin for row in rows))

    # A row someone deleted by hand comes back, the others are left alone
    FieldDefinition.objects.filter(user=user, key="size").delete()
    FieldDefinition.objects.filter(user=user, key="sku").update(enabled=False, label="Item code")
    FieldDefinition.ensure_builtins(user)
    sku_row = FieldDefinition.objects.get(user=user, key="sku")
    check("a missing built-in comes back", FieldDefinition.objects.filter(user=user, key="size").count() == 1)
    check("an existing built-in keeps its label and switch", sku_row.label == "Item code" and not sku_row.enabled)

    check("two 'sku' rows for one account -> refused", refused(lambda: FieldDefinition.objects.create(
        user=user, key="sku", label="Another", kind="text", is_builtin=True, position=50)))

    # ── Custom fields: labels unique per account, ignoring capitals ──
    FieldDefinition.objects.create(user=user, label="Yarn", kind="choice", choices=["DK"], enabled=True, position=10)
    check("'yarn' next to 'Yarn' -> refused", refused(lambda: FieldDefinition.objects.create(
        user=user, label="yarn", kind="text", enabled=True, position=11)))
    check("'colour' next to the built-in 'Colour' -> refused", refused(lambda: FieldDefinition.objects.create(
        user=user, label="colour", kind="text", enabled=True, position=12)))
    FieldDefinition.objects.create(user=other, label="Yarn", kind="text", enabled=True, position=10)
    check("another account can have its own 'Yarn'", FieldDefinition.objects.filter(user=other, label="Yarn").count() == 1)
    FieldDefinition.objects.create(user=user, label="Hook size", kind="decimal", enabled=True, position=13)
    check("two custom fields (key '') for one account are fine",
          FieldDefinition.objects.filter(user=user, key="").count() == 2)

    # ── Product: the new columns ──
    product = Product.objects.create(user=user, name="Bunny", price=5, stock_quantity=1)
    product.refresh_from_db()
    check("a product saves with every new column empty",
          product.low_stock_level is None and product.cost is None and product.colour == "" and product.size == ""
          and product.created_at is None and product.custom_values == {})
    product.custom_values = {"17": "Chunky", "18": "4.5"}
    product.cost = "3.20"
    product.save()
    product.refresh_from_db()
    check(f"custom values + cost stored {product.custom_values} {product.cost}",
          product.custom_values == {"17": "Chunky", "18": "4.5"} and str(product.cost) == "3.20")
    check("cost -1 -> refused", refused(lambda: Product.objects.filter(id=product.id).update(cost=-1)))

    check("limits: 30 custom fields, labels 1-40", limits.CUSTOM_FIELDS_MAX == 30 and limits.FIELD_LABEL_MAX == 40)
    check("SaleItem has unit_cost_snapshot (empty allowed)",
          SaleItem._meta.get_field("unit_cost_snapshot").null)

    # ── Deleting the account deletes its fields ──
    user_id = user.id
    user.delete()
    user = None
    check("deleting the user deletes its fields", not FieldDefinition.objects.filter(user_id=user_id).exists())
finally:
    if user is not None:
        user.delete()
    other.delete()

print(f"{sum(results)}/{len(results)} passed")
