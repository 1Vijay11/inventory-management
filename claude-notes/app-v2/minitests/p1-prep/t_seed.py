"""
P1-prep Task 1 mini test: seed_demo builds the same account every time.

Run from Inventory_management_django_backend/:
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/p1-prep/t_seed.py').read())"

It REBUILDS the DemoShop account (local database only; the command refuses anything else).
Checked by hand on 2026-12-11 (not in this script, because they need a different environment):
  - a fake remote DATABASE_URL (…neon.tech) → "Refusing: seed_demo only runs on a local database"
  - a weak password → the normal password rule sentences
  - an email owned by another account → "… belongs to another account"
"""
import io

from django.core.management import call_command
from django.core.management.base import CommandError
from django.utils import timezone

from inventory.models import Market, Product, Sale

PASSWORD = "DemoShop-Market-2026!"
results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def run_seed(**options):
    out = io.StringIO()
    call_command("seed_demo", password=PASSWORD, stdout=out, **options)
    return out.getvalue().strip().splitlines()[-1]   # the summary line


# 1. Two runs give the same summary (fixed random numbers)
first = run_seed(replace=True)
second = run_seed(replace=True)
print("   summary:", second)
check("two runs give the same summary", first == second)
check("150 products, 14 markets in the summary", "150 products" in second and "14 markets" in second)

# 2. Without --replace an existing account is refused
try:
    run_seed()
    check("refuses an existing account without --replace", False)
except CommandError as error:
    check("refuses an existing account without --replace", "already exists" in str(error))

# 3. The data itself
check("150 products in the database", Product.objects.filter(user__username="DemoShop").count() == 150)
markets = list(Market.objects.filter(user__username="DemoShop").order_by("started_at"))
check("14 ended markets", len(markets) == 14 and all(not m.is_active for m in markets))
check("every market is in the past", all(m.ended_at < timezone.now() for m in markets))

night = markets[6]
hours = set()
for sale in Sale.objects.filter(market=night):
    hours.add(timezone.localtime(sale.sold_at).hour)
check("market 7 runs 18:00 -> 01:00", timezone.localtime(night.started_at).hour == 18 and timezone.localtime(night.ended_at).hour == 1)
check("market 7 has sales before AND after midnight", 0 in hours and 18 in hours)

bad_totals = 0
for sale in Sale.objects.filter(market__user__username="DemoShop"):
    if sale.total != sale.subtotal - sale.discount_amount + sale.tip_amount or sale.discount_amount > sale.subtotal:
        bad_totals += 1
check("every sale's total = subtotal - discount + tip, discount <= subtotal", bad_totals == 0)

print(f"{sum(results)}/{len(results)} passed")
if sum(results) != len(results):
    raise SystemExit(1)   # so a script or CI run sees the failure, not just the printed line
