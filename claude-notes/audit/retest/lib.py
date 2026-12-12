"""Shared helpers for the audit scripts. Talks to the AUDIT server (port 8001, throwaway DB) only."""
import email, glob, json, os, random, re, sys, time, uuid
import requests

HERE = os.path.dirname(os.path.abspath(__file__))
# F6: AUDIT_PORT picks another port (e.g. a second audit server started with new code while the old one still runs)
BASE = f"http://127.0.0.1:{os.environ.get('AUDIT_PORT', '8001')}/api/"
EMAIL_DIR = os.path.join(HERE, "emails")
RESULTS = os.path.join(HERE, "results.jsonl")
GOOD_PASSWORD = "Correct-Horse-9-Battery"


def fake_ip():
    """A random client IP. The audit server trusts 1 proxy hop, so X-Forwarded-For decides 'who' we are."""
    return f"10.{random.randint(0,255)}.{random.randint(0,255)}.{random.randint(1,254)}"


def call(method, path, token=None, ip=None, json_body=None, data=None, files=None, headers=None, timeout=30):
    h = {"X-Forwarded-For": ip or fake_ip()}
    if token:
        h["Authorization"] = f"Token {token}"
    if headers:
        h.update(headers)
    url = path if path.startswith("http") else BASE + path
    return requests.request(method, url, headers=h, json=json_body, data=data, files=files,
                            timeout=timeout, allow_redirects=False)


def record(test_id, verdict, detail):
    """verdict: PASS (defence held) / FAIL (defence broken = finding) / INFO (observation)."""
    line = {"id": test_id, "verdict": verdict, "detail": detail, "at": time.strftime("%H:%M:%S")}
    with open(RESULTS, "a", encoding="utf-8") as f:
        f.write(json.dumps(line) + "\n")
    print(f"[{verdict}] {test_id}: {detail}")


# ── emails written by Django's file backend ───────────────────────────────────────────────

def _all_messages():
    messages = []
    for path in sorted(glob.glob(os.path.join(EMAIL_DIR, "*.log")), key=os.path.getmtime):
        raw = open(path, encoding="utf-8", errors="replace").read()
        for chunk in raw.split("-" * 79):
            chunk = chunk.strip()
            if chunk:
                messages.append(email.message_from_string(chunk))
    return messages


def _body(msg, html=False):
    wanted = "text/html" if html else "text/plain"
    if msg.is_multipart():
        for part in msg.walk():
            if part.get_content_type() == wanted:
                return part.get_payload(decode=True).decode("utf-8", "replace")
        return ""
    if msg.get_content_type() == wanted:
        return msg.get_payload(decode=True).decode("utf-8", "replace")
    return ""


def emails_to(address):
    return [m for m in _all_messages() if address.lower() in (m.get("To") or "").lower()]


def count_emails_to(address):
    return len(emails_to(address))


def wait_new_email(address, before_count, timeout=6.0):
    """Waits for email number before_count+1 to `address` (some are sent from a background thread)."""
    end = time.time() + timeout
    while time.time() < end:
        found = emails_to(address)
        if len(found) > before_count:
            return found[-1]
        time.sleep(0.2)
    return None


def code_in(msg):
    m = re.search(r"\b(\d{6})\b", _body(msg))
    return m.group(1) if m else None


def activation_secret_in(msg):
    m = re.search(r"/api/activate/([A-Za-z0-9_\-]+)/", _body(msg))
    return m.group(1) if m else None


def html_of(msg):
    return _body(msg, html=True)


# ── account helpers ──────────────────────────────────────────────────────────────────────

def unique(prefix):
    return f"{prefix}{uuid.uuid4().hex[:8]}"


def signup(username, email_address, password=GOOD_PASSWORD, ip=None, **extra):
    body = {"username": username, "email": email_address, "password": password, "password_confirm": password,
            "accept_terms": True, "confirm_18_plus": True}
    body.update(extra)
    return call("POST", "signup/", ip=ip, json_body=body)


def verify_signup(email_address, challenge, before_count=0, device="audit-device"):
    """
    F9a: finishes a signup the new way: reads the "verify your email" code from the email and sends it to login/verify/.
    Returns the reply (200 = activated AND signed in, the token is in it). Replaces activate() (the old link).
    """
    msg = wait_new_email(email_address, before_count)
    code = code_in(msg) if msg else None
    assert code, f"no verify-email code for {email_address}"
    return call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": code,
                                                     "device_name": device, "platform": "audit"})


def login_start(username, password=GOOD_PASSWORD, ip=None):
    return call("POST", "login/", ip=ip, json_body={"username": username, "password": password})


def clear_code_limits(username):
    """
    F7b: deletes this TEST user's rows that the per-account code limits count (code emails, wrong codes, the warning,
    the pause, the restart). Without it, a script that signs the same user in many times would hit the daily budget
    (10 code emails) or the pause (10 wrong codes) and later tests would fail for the wrong reason.
    Tests that check the limits themselves call it ONCE at their start, never in the middle.
    Audit DB only (orm.py refuses any other database).
    """
    import orm  # noqa: F401  (imported here: only scripts that call this need Django)
    from inventory.models import AuthEvent
    from inventory import user_limits
    AuthEvent.objects.filter(user__username=username, event__in=[
        user_limits.CODE_SENT, user_limits.RESET_CODE_SENT, user_limits.CODE_FAILED,
        user_limits.WARNING_SENT, user_limits.PAUSED, user_limits.RESUMED,
    ]).delete()


def full_login(username, email_address, password=GOOD_PASSWORD, device="audit-device"):
    clear_code_limits(username)   # F7b: signing a test user in many times must not use up its daily code budget
    before = count_emails_to(email_address)
    r = login_start(username, password)
    assert r.status_code == 200, (r.status_code, r.text)
    challenge = r.json()["challenge_token"]
    msg = wait_new_email(email_address, before)
    code = code_in(msg)
    r2 = call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": code,
                                                    "device_name": device, "platform": "audit"})
    assert r2.status_code == 200, (r2.status_code, r2.text)
    return r2.json()["token"]


def make_user(prefix="u"):
    """Signs up a brand-new user and enters the emailed verify code (F9a: that activates AND signs in).
    Returns dict(username, email, token)."""
    username = unique(prefix)
    address = f"{username}@audit.test"
    r = signup(username, address)
    assert r.status_code == 201, (r.status_code, r.text)
    r2 = verify_signup(address, r.json()["challenge_token"])
    assert r2.status_code == 200, (r2.status_code, r2.text)
    return {"username": username, "email": address, "token": r2.json()["token"]}
