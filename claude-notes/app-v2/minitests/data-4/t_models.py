"""
DATA-4 Task 1 mini test: the three new tables (AccountSettings, BusinessProfile, LayoutProfile).

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-4/t_models.py', encoding='utf-8').read())"
It makes its own throwaway user and deletes it at the end.
"""
from django.contrib.auth.models import User
from django.db import IntegrityError, transaction

from inventory.models import AccountSettings, BusinessProfile, LayoutProfile

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


User.objects.filter(username="data4_models_test").delete()   # a leftover from a run that crashed
user = User.objects.create_user(username="data4_models_test", password="not-used-123")
try:
    first = AccountSettings.for_user(user)
    second = AccountSettings.for_user(user)
    check("AccountSettings.for_user twice -> one row", first.id == second.id and AccountSettings.objects.filter(user=user).count() == 1)
    check("defaults: categories on, subcategories on, no low-stock default",
          first.use_categories and first.use_subcategories and first.low_stock_default is None)

    profile = BusinessProfile.for_user(user)
    BusinessProfile.for_user(user)
    check("BusinessProfile.for_user twice -> one row", BusinessProfile.objects.filter(user=user).count() == 1)
    check(f"display name starts as the username [{profile.display_name}]", profile.display_name == "data4_models_test")
    check("no business name / type / logo yet",
          profile.business_name == "" and profile.business_type == "" and not profile.logo and profile.logo_bytes == 0)

    LayoutProfile.objects.create(user=user, name="Phone", settings={"version": 1})
    try:
        with transaction.atomic():
            LayoutProfile.objects.create(user=user, name="phone")
        check("'phone' next to 'Phone' -> refused", False)
    except IntegrityError:
        check("'phone' next to 'Phone' -> refused", True)
    other = User.objects.create_user(username="data4_models_test_2", password="not-used-123")
    LayoutProfile.objects.create(user=other, name="Phone")
    check("another account can have its own 'Phone'", LayoutProfile.objects.filter(name="Phone").filter(user=other).count() == 1)
    other.delete()

    user_id = user.id
    user.delete()
    user = None
    gone = (not AccountSettings.objects.filter(user_id=user_id).exists()
            and not BusinessProfile.objects.filter(user_id=user_id).exists()
            and not LayoutProfile.objects.filter(user_id=user_id).exists())
    check("deleting the user deletes all three", gone)
finally:
    if user is not None:
        user.delete()
    User.objects.filter(username="data4_models_test_2").delete()

print(f"{sum(results)}/{len(results)} passed")
