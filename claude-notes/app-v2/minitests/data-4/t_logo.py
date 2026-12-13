"""
DATA-4 Task 3 mini test: the business logo (upload, replace, remove, download, the 1 GB count, deleted with the account).

Run from Inventory_management_django_backend/ (local dev DB):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-4/t_logo.py', encoding='utf-8').read())"
It makes its own throwaway users and deletes them (and their files) at the end.
"""
import io

from django.conf import settings
from django.contrib.auth.models import User
from django.core.files.storage import default_storage
from django.core.files.uploadedfile import SimpleUploadedFile
from PIL import Image
from rest_framework.test import APIClient

from inventory import account_rules
from inventory.files import storage_used_bytes
from inventory.models import BusinessProfile, UserSecurity

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def new_user(username):
    for leftover in User.objects.filter(username=username):   # from a run that crashed (files too)
        account_rules.delete_user_account(leftover)
    user = User.objects.create_user(username=username, password="not-used-123")
    UserSecurity.objects.update_or_create(user=user, defaults={"terms_version": settings.TERMS_VERSION})
    client = APIClient(SERVER_NAME="localhost")
    client.force_authenticate(user=user)
    return user, client


def png(width, height, colour):
    buffer = io.BytesIO()
    Image.new("RGB", (width, height), colour).save(buffer, format="PNG")
    return SimpleUploadedFile("logo.png", buffer.getvalue(), content_type="image/png")


user, client = new_user("data4_logo_test")
other, other_client = new_user("data4_logo_test_2")
try:
    before = storage_used_bytes(user)
    reply = client.post("/api/account/profile/logo/", {"image": png(2000, 1000, "purple")}, format="multipart")
    profile = BusinessProfile.objects.get(user=user)
    check(f"upload a 2000x1000 PNG -> 200 with a logo_url [{reply.status_code}]",
          reply.status_code == 200 and (reply.data.get("logo_url") or "").startswith("/api/files/logo/"))
    first_name = profile.logo.name
    with default_storage.open(first_name, "rb") as stored, Image.open(stored) as image:
        check(f"stored as WebP, longest side 512 [{image.format} {image.size}]", image.format == "WEBP" and max(image.size) == 512)
    check(f"logo_bytes counted in the 1 GB [{profile.logo_bytes}]",
          profile.logo_bytes > 0 and storage_used_bytes(user) == before + profile.logo_bytes)

    reply = client.get(reply.data["logo_url"])
    check(f"owner downloads it -> 200 [{reply.status_code}]", reply.status_code == 200)
    reply.close()   # a download reply keeps the file open; Windows can't delete an open file
    check("GET profile shows the same logo_url", client.get("/api/account/profile/").data["logo_url"] is not None)
    check(f"another account at that address -> 404", other_client.get(f"/api/files/logo/x.webp").status_code == 404)

    reply = client.post("/api/account/profile/logo/", {"image": png(300, 300, "green")}, format="multipart")
    profile.refresh_from_db()
    check("a second upload replaces it: old file gone from storage",
          reply.status_code == 200 and profile.logo.name != first_name and not default_storage.exists(first_name))

    fake = SimpleUploadedFile("logo.png", b"this is not a picture at all", content_type="image/png")
    reply = client.post("/api/account/profile/logo/", {"image": fake}, format="multipart")
    profile.refresh_from_db()
    check(f"text renamed .png -> 400, the logo stays [{reply.status_code}]", reply.status_code == 400 and bool(profile.logo))
    check("no file -> 400", client.post("/api/account/profile/logo/", {}, format="multipart").status_code == 400)

    second_name = profile.logo.name
    reply = client.delete("/api/account/profile/logo/remove/")
    profile.refresh_from_db()
    check("remove -> file gone, logo_bytes 0, logo_url null", reply.status_code == 200 and not profile.logo
          and profile.logo_bytes == 0 and reply.data["logo_url"] is None and not default_storage.exists(second_name))
    check("download after remove -> 404", client.get("/api/files/logo/x.webp").status_code == 404)

    client.post("/api/account/profile/logo/", {"image": png(100, 100, "blue")}, format="multipart")
    last_name = BusinessProfile.objects.get(user=user).logo.name
    account_rules.delete_user_account(user)
    user = None
    check("deleting the account deletes the logo file", not default_storage.exists(last_name))
finally:
    for leftover in User.objects.filter(username__startswith="data4_logo_test"):
        account_rules.delete_user_account(leftover)

print(f"{sum(results)}/{len(results)} passed")
