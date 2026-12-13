"""
DATA-2 review fix mini test: a brand-new account that makes a custom field BEFORE it ever asked for the field list.
Before the fix, a custom field called "Cost" took the name, and the built-in Cost could never be added (silently).
Run from Inventory_management_django_backend/:
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-2/t_review_fixes.py', encoding='utf-8').read())"
"""
from django.conf import settings
from django.contrib.auth.models import User
from rest_framework.test import APIClient

from inventory.models import FieldDefinition, UserSecurity

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


User.objects.filter(username="data2_review_test").delete()
user = User.objects.create_user(username="data2_review_test", password="not-used-123")
UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})
client = APIClient(SERVER_NAME="localhost")
client.force_authenticate(user=user)
try:
    check("a new account has no fields yet", FieldDefinition.objects.filter(user=user).count() == 0)

    # The very first call is a create (no GET fields/ before it)
    reply = client.post("/api/fields/create/", {"label": "Cost", "kind": "money"}, format="json")
    check(f"'Cost' as the first custom field -> refused, it's a built-in's name [{reply.status_code}, {reply.data}]",
          reply.status_code == 400 and reply.data.get("error") == "A field called Cost already exists.")
    builtin_cost = FieldDefinition.objects.filter(user=user, key="cost", is_builtin=True).exists()
    check("the built-in Cost exists", builtin_cost)

    reply = client.post("/api/fields/create/", {"label": "Hook size", "kind": "decimal"}, format="json")
    check(f"another first-time field works and goes after the 9 built-ins [{reply.status_code}]",
          reply.status_code == 201 and reply.data["position"] > 9)
finally:
    user.delete()

print(f"{sum(results)}/{len(results)} passed")
