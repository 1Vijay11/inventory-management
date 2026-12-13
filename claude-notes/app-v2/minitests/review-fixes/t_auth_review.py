"""
Review fixes (2026-12-12) mini test: the two backend auth findings.
  1. A decoy challenge is only "found" on the screen a real code of its kind would be (no email-exists leak).
  2. google/link/confirm/ on an account that already has a different Google account: a clear 400, never a 500.

Run from Inventory_management_django_backend/ (local dev DB, needs seed_demo; password from SEED_DEMO_PASSWORD or the default
demo password):
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/review-fixes/t_auth_review.py', encoding='utf-8').read())"
Uses a made-up client IP per run so the per-IP limits of earlier runs don't get in the way. Cleans up after itself.
"""
import os
import random
import secrets
from datetime import timedelta

from django.contrib.auth.models import User
from django.utils import timezone
from rest_framework.test import APIClient

from inventory.api_views import hash_secret
from inventory.models import LinkTicket, SocialIdentity

ip = f"10.{random.randint(0, 255)}.{random.randint(0, 255)}.{random.randint(1, 254)}"
client = APIClient(SERVER_NAME="localhost", REMOTE_ADDR=ip, HTTP_X_FORWARDED_FOR=ip)
results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


# ── 1a. forgot-password for an email with NO account → a decoy. Tried on the sign-in code page it must look like any
#        reset challenge there: "expired / start again", not "that code isn't right" ──
reply = client.post("/api/password/forgot/", {"email": f"nobody-{secrets.token_hex(4)}@example.com"}, format="json")
challenge = reply.data.get("challenge_token")
reply = client.post("/api/login/verify/", {"challenge_token": challenge, "code": "000000"}, format="json")
check(f"reset decoy on the sign-in page -> start_again [{reply.status_code} {reply.data.get('status')}]",
      reply.data.get("status") == "start_again")

# 1b. the same decoy on its OWN page still acts like a real code (wrong code, tries counting down)
reply = client.post("/api/password/reset/", {"challenge_token": challenge, "code": "000000",
                                             "new_password": "Correct-Horse-Battery-77",
                                             "new_password_confirm": "Correct-Horse-Battery-77"}, format="json")
check(f"reset decoy on the reset page -> wrong code with tries left [{reply.status_code} {reply.data}]", "attempts_left" in reply.data)

# ── 2. a second, different Google account on DemoShop ──
user = User.objects.get(username="DemoShop")
password = os.getenv("SEED_DEMO_PASSWORD", "DemoShop-Market-2026!")
first_google = SocialIdentity.objects.create(user=user, provider="google", subject="review-test-g1", email_at_link=user.email)
raw_ticket = secrets.token_urlsafe(32)
ticket = LinkTicket.objects.create(ticket_hash=hash_secret(raw_ticket), kind="confirm", google_sub="review-test-g2",
                                   google_email=user.email, expires_at=timezone.now() + timedelta(minutes=10))
try:
    reply = client.post("/api/google/link/confirm/", {"link_ticket": raw_ticket, "password": password}, format="json")
    check(f"second Google account -> clear 400, not a 500 [{reply.status_code}]",
          reply.status_code == 400 and "different Google account" in reply.data.get("error", ""))
    check("still only one Google account on DemoShop", SocialIdentity.objects.filter(user=user, provider="google").count() == 1)
finally:
    first_google.delete()
    ticket.delete()

print(f"{sum(results)}/{len(results)} passed")
