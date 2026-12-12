"""Phase 3: Google sign-in, server side. Google itself is simulated (except T-GOOG-1, where Google's REAL public keys judge
a forged token). Runs in-process with Django's test client against the throwaway DB."""
import base64, hashlib, json, secrets, time, urllib.parse
from unittest import mock
import orm  # noqa
import lib
from lib import record
from django.test import Client
from django.contrib.auth.models import User
from inventory.models import SocialIdentity, UserSecurity, AppLoginCode, OAuthAttempt
from inventory import api_views


def client():
    return Client(HTTP_X_FORWARDED_FOR=lib.fake_ip())


def pkce():
    verifier = secrets.token_urlsafe(32)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).decode().rstrip("=")
    return verifier, challenge


class FakeGoogleReply:
    def __init__(self, id_token):
        self.status_code = 200
        self._id_token = id_token
        self.text = ""

    def json(self):
        return {"id_token": self._id_token}


def start(link_ticket=None, challenge=None):
    """GET google/start/ → returns (state, nonce) that the browser would carry to Google and back."""
    params = {"app_challenge": challenge or pkce()[1], "app_state": "appstate123"}
    if link_ticket:
        params["link_ticket"] = link_ticket
    r = client().get("/api/google/start/", params)
    query = urllib.parse.parse_qs(urllib.parse.urlparse(r["Location"]).query)
    return query["state"][0], query["nonce"][0]


def callback(state, claims, real_verify=False, id_token="fake.jwt.token"):
    """Google redirects back to google/callback/. Google's token endpoint is simulated; the ID token check too, unless real_verify."""
    with mock.patch.object(api_views.requests, "post", return_value=FakeGoogleReply(id_token)):
        if real_verify:
            r = client().get("/api/google/callback/", {"state": state, "code": "google-code"})
        else:
            with mock.patch.object(api_views.google_id_token, "verify_oauth2_token", return_value=claims):
                r = client().get("/api/google/callback/", {"state": state, "code": "google-code"})
    location = r.get("Location", "")
    return urllib.parse.parse_qs(urllib.parse.urlparse(location).query), location


def exchange(code, verifier, token=None, intent=None, password=None):
    extra = {"HTTP_AUTHORIZATION": f"Token {token}"} if token else {}
    body = {"code": code, "code_verifier": verifier, "device_name": "g"}
    if intent is not None:
        body["intent"] = intent          # F6c: "connect" = Settings → Connect Google
    if password is not None:
        body["password"] = password
    return client().post("/api/google/exchange/", json.dumps(body), content_type="application/json", **extra)


def google_sign_in(sub, email, verified=True):
    verifier, challenge = pkce()
    state, nonce = start(challenge=challenge)
    q, _ = callback(state, {"sub": sub, "email": email, "email_verified": verified, "nonce": nonce})
    return q, verifier


def new_google_account():
    """F6: a brand-new Google identity (unique sub + email each run, so the script works without rebuilding the DB)."""
    name = lib.unique("g")
    return lib.unique("s-"), f"{name}@gmail.example"


# ── T-GOOG-1: forged ID tokens judged by Google's REAL keys (network) ────────────────────
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.primitives import serialization
from google.auth import crypt, jwt as gjwt
from django.conf import settings
key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
pem = key.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption())
real_kids = list(__import__("requests").get("https://www.googleapis.com/oauth2/v1/certs", timeout=10).json().keys())
claims = {"iss": "https://accounts.google.com", "aud": settings.GOOGLE_CLIENT_ID, "sub": "forged-sub", "email": "forged@audit.test",
          "email_verified": True, "iat": int(time.time()), "exp": int(time.time()) + 600}
outcomes = {}
for label, kid in [("unknown key id", "not-a-google-key"), ("real Google key id, our signature", real_kids[0])]:
    state, nonce = start()
    token = gjwt.encode(crypt.RSASigner.from_string(pem.decode(), key_id=kid), dict(claims, nonce=nonce)).decode()
    q, _ = callback(state, None, real_verify=True, id_token=token)
    outcomes[label] = q.get("error", ["(signed in!)"])[0]
state, nonce = start()
none_token = (base64.urlsafe_b64encode(b'{"alg":"none","typ":"JWT"}').decode().rstrip("=") + "." +
              base64.urlsafe_b64encode(json.dumps(dict(claims, nonce=nonce)).encode()).decode().rstrip("=") + ".")
q, _ = callback(state, None, real_verify=True, id_token=none_token)
outcomes["alg=none"] = q.get("error", ["(signed in!)"])[0]
record("T-GOOG-1", "PASS" if all(v == "failed" for v in outcomes.values()) and not User.objects.filter(email="forged@audit.test").exists() else "FAIL",
       f"forged ID tokens -> {outcomes}")

# ── T-GOOG-3b: right signature, wrong nonce (token from another attempt) ─────────────────
state, nonce = start()
q, _ = callback(state, {"sub": "s-nonce", "email": "n@audit.test", "email_verified": True, "nonce": "someone-elses-nonce"})
record("T-GOOG-3", "PASS" if q.get("error") == ["failed"] else "FAIL", f"ID token with another attempt's nonce -> {q}")

# ── T-GOOG-4: email not verified by Google ───────────────────────────────────────────────
q, _ = google_sign_in("s-unverified", "unverified@audit.test", verified=False)
record("T-GOOG-4", "PASS" if q.get("error") == ["email_not_verified"] and not User.objects.filter(email="unverified@audit.test").exists() else "FAIL",
       f"email_verified=false -> {q}")

# ── T-GOOG-5: exchange rules (wrong verifier burns code, reuse, expiry, state replay) ────
q, verifier = google_sign_in("s-ex1", "ex1@audit.test")
code = q["code"][0]
wrong_v = exchange(code, "wrong-verifier").status_code
right_after = exchange(code, verifier).status_code
q2, verifier2 = google_sign_in("s-ex2", "ex2@audit.test")
ok = exchange(q2["code"][0], verifier2).status_code
reuse = exchange(q2["code"][0], verifier2).status_code
q3, verifier3 = google_sign_in("s-ex3", "ex3@audit.test")
AppLoginCode.objects.filter(code_hash=api_views.hash_secret(q3["code"][0])).update(expires_at=api_views.timezone.now() - api_views.timedelta(seconds=1))
expired = exchange(q3["code"][0], verifier3).status_code
state, nonce = start()
callback(state, {"sub": "s-replay", "email": "replay@audit.test", "email_verified": True, "nonce": nonce})
q4, loc = callback(state, {"sub": "s-replay", "email": "replay@audit.test", "email_verified": True, "nonce": nonce})
record("T-GOOG-5", "PASS" if (wrong_v, right_after, ok, reuse, expired) == (400, 400, 200, 400, 400) and "code" not in q4 else "FAIL",
       f"wrong verifier {wrong_v} then right {right_after}; normal {ok}; reuse {reuse}; expired {expired}; replayed state -> {'redirect' if loc else 'error page'}")

# ── T-GOOG-11: the account is created in the browser step, before the app proves anything ─
# F6a: the callback must only LEARN (code row holds the Google id); the account appears only at the exchange.
ORPHAN_SUB, ORPHAN_EMAIL = new_google_account()
q, verifier = google_sign_in(ORPHAN_SUB, ORPHAN_EMAIL)
orphan = User.objects.filter(email=ORPHAN_EMAIL).exists() or SocialIdentity.objects.filter(subject=ORPHAN_SUB).exists()
code_row = AppLoginCode.objects.filter(code_hash=api_views.hash_secret(q["code"][0])).first()
code_carries_identity = code_row is not None and code_row.google_sub == ORPHAN_SUB and code_row.google_email == ORPHAN_EMAIL
after_exchange = exchange(q["code"][0], verifier).status_code
created_at_exchange = User.objects.filter(email=ORPHAN_EMAIL).exists()
record("T-GOOG-11", "PASS" if not orphan and code_carries_identity and after_exchange == 200 and created_at_exchange else "FAIL",
       f"after the callback: account or Google link exists: {orphan}; code row carries the Google id: {code_carries_identity}; "
       f"exchange -> {after_exchange}, account exists now: {created_at_exchange}")

# ── T-GOOG-6: Google email = existing ACTIVATED password account → no merge ──────────────
P = lib.make_user("pwuser")
PW_SUB = lib.unique("s-pw-owner-")   # F2: a new Google id each run, so re-running without rebuilding the DB still works
q, verifier = google_sign_in(PW_SUB, P["email"])
ex = exchange(q["code"][0], verifier)
linked = SocialIdentity.objects.filter(subject=PW_SUB).exists()
ticket = ex.json().get("link_ticket")
wrong = client().post("/api/google/link/confirm/", json.dumps({"link_ticket": ticket, "password": "Nope-Nope-123!"}), content_type="application/json")
right = client().post("/api/google/link/confirm/", json.dumps({"link_ticket": ticket, "password": lib.GOOD_PASSWORD, "device_name": "g"}),
                      content_type="application/json")
record("T-GOOG-6", "PASS" if ex.status_code == 409 and not linked and wrong.status_code == 401 and right.status_code == 200 else "FAIL",
       f"exchange -> {ex.status_code} {ex.json().get('status')}; linked before password: {linked}; wrong pw {wrong.status_code}; right pw {right.status_code}")

# ── T-GOOG-6c (F2): 20 parallel wrong passwords on ONE confirm ticket → at most 5 checked ──
# Real parallel HTTP to the audit server (port 8001), each from its own fake IP so the per-IP limits don't hide the result.
import threading
from inventory.models import LinkTicket


def parallel_confirm(raw_ticket, passwords):
    gate = threading.Barrier(len(passwords))
    out = [None] * len(passwords)

    def fire(i):
        gate.wait()
        out[i] = lib.call("POST", "google/link/confirm/", ip=lib.fake_ip(), timeout=60,
                          json_body={"link_ticket": raw_ticket, "password": passwords[i], "device_name": "g"})

    threads = [threading.Thread(target=fire, args=(i,)) for i in range(len(passwords))]
    [t.start() for t in threads]
    [t.join() for t in threads]
    return out


P2 = lib.make_user("pwrace")
raw = api_views.make_link_ticket("confirm", google_sub=lib.unique("s-race-wrong-"), google_email=P2["email"])
out = parallel_confirm(raw, ["Nope-Nope-123!"] * 20)
# "checked" = every reply that really compared a password (wrong → "isn't right" or, after the 5th, "Too many wrong passwords")
checked = sum(1 for r in out if "isn't right" in r.text or "Too many wrong passwords" in r.text or r.status_code == 200)
in_db = LinkTicket.objects.get(ticket_hash=api_views.hash_secret(raw)).attempts
record("T-GOOG-6c", "PASS" if checked <= 5 and in_db == checked else "FAIL",
       f"20 parallel wrong passwords on one confirm ticket -> {checked} checked, attempts in DB {in_db}, "
       f"statuses {sorted(set(r.status_code for r in out))}")

# ── T-GOOG-6d (F2): 10 parallel RIGHT passwords on one confirm ticket → exactly one connect + one token ──
RIGHT_SUB = lib.unique("s-race-right-")
raw = api_views.make_link_ticket("confirm", google_sub=RIGHT_SUB, google_email=P2["email"])
out = parallel_confirm(raw, [lib.GOOD_PASSWORD] * 10)
tokens = sum(1 for r in out if r.status_code == 200)
identities = SocialIdentity.objects.filter(subject=RIGHT_SUB).count()
record("T-GOOG-6d", "PASS" if tokens == 1 and identities == 1 else "FAIL",
       f"10 parallel right passwords -> {tokens} tokens, {identities} Google links, statuses {[r.status_code for r in out]}")

# ── T-GOOG-7: Google-only account edge cases ─────────────────────────────────────────────
q, verifier = google_sign_in("s-gonly", "gonly@audit.test")
gtoken = exchange(q["code"][0], verifier).json()["token"]
UserSecurity.objects.filter(user__email="gonly@audit.test").update(terms_version=settings.TERMS_VERSION)
auth = {"HTTP_AUTHORIZATION": f"Token {gtoken}"}
change = client().post("/api/password/change/", json.dumps({"current_password": "", "new_password": "A-Strong-Pass-123!", "new_password_confirm": "A-Strong-Pass-123!"}), content_type="application/json", **auth).status_code
disc = client().post("/api/google/disconnect/", json.dumps({"password": ""}), content_type="application/json", **auth).status_code
link_ticket_req = client().post("/api/google/link-ticket/", json.dumps({"password": ""}), content_type="application/json", **auth).status_code   # F6c: 404 (gone)
delete_no_code = client().post("/api/account/delete/", json.dumps({"confirm": "DELETE"}), content_type="application/json", **auth).status_code
forgot = client().post("/api/password/forgot/", json.dumps({"email": "gonly@audit.test"}), content_type="application/json").status_code
gname = User.objects.get(email="gonly@audit.test").username
record("T-GOOG-7", "PASS" if (change, disc, delete_no_code) == (400, 400, 400) and forgot == 200 else "FAIL",
       f"Google-only: change pw {change}, disconnect {disc}, link-ticket {link_ticket_req}, delete without code {delete_no_code}, forgot pw {forgot}; "
       f"auto username the user never chose: '{gname}'")

# ── T-GOOG-8 (A-1): account-linking CSRF proof of concept ────────────────────────────────
# Before F6: the attacker got a "connect" ticket, put it in a start URL and sent it to the victim; the callback linked the
# victim's Google to the attacker. F6: the start URL ignores any ticket, the callback only learns, and the exchange (which
# needs the verifier of whoever started the trip) decides. Unique ids each run (F2 note: fixed ids broke re-runs).
attacker = lib.make_user("attacker")
old_ticket_url = Client(HTTP_X_FORWARDED_FOR=lib.fake_ip()).post(
    "/api/google/link-ticket/", json.dumps({"password": lib.GOOD_PASSWORD}),
    content_type="application/json", HTTP_AUTHORIZATION=f"Token {attacker['token']}")
attacker_ticket = (old_ticket_url.json().get("link_ticket") if old_ticket_url.status_code == 200 else None) or "an-old-style-ticket"
VICTIM_SUB, VICTIM_EMAIL = new_google_account()
# The attacker builds a start URL with a ticket and THEIR challenge, and sends it to the victim.
state, nonce = start(link_ticket=attacker_ticket, challenge=pkce()[1])
# The victim opens it and picks their own Google account (Google returns the victim's identity):
q, _ = callback(state, {"sub": VICTIM_SUB, "email": VICTIM_EMAIL, "email_verified": True, "nonce": nonce})
hijacked = SocialIdentity.objects.filter(subject=VICTIM_SUB).select_related("user").first()
# Later the victim taps "Continue with Google" in the real app:
q2, verifier = google_sign_in(VICTIM_SUB, VICTIM_EMAIL)
victim_login = exchange(q2["code"][0], verifier).json()
record("T-GOOG-8", "PASS" if hijacked is None and victim_login.get("username") not in (None, attacker["username"]) else "FAIL",
       f"old link-ticket URL -> {old_ticket_url.status_code}; after the victim's browser trip the victim's Google is linked to: "
       f"{hijacked.user.username if hijacked else None} (attacker = {attacker['username']}); "
       f"victim's own Google sign-in lands in account '{victim_login.get('username')}'")

# ── T-GOOG-9 (A-7): unactivated squatter account blocks the real owner's Google sign-up ──
from inventory.models import AuthEvent, Product
squat_email = lib.unique("realowner") + "@gmail.example"
squat_name = lib.unique("squatter")
lib.signup(squat_name, squat_email)      # never activated
q, verifier = google_sign_in(lib.unique("s-real-owner-"), squat_email)
ex = exchange(q["code"][0], verifier)
squatter_gone = not User.objects.filter(username=squat_name).exists()
owner = User.objects.filter(email__iexact=squat_email).first()
logged = AuthEvent.objects.filter(event="squatter_replaced", username=squat_name, needs_attention=True).exists()
record("T-GOOG-9", "PASS" if ex.status_code == 200 and "token" in ex.json() and squatter_gone and owner and logged else "FAIL",
       f"owner signs in with Google while an UNACTIVATED stranger's account holds the email -> {ex.status_code}; "
       f"squatter deleted: {squatter_gone}; owner's new account: {owner.username if owner else None}; squatter_replaced logged: {logged}")

# ── T-GOOG-9b (F6b, D8): a squatter that holds data / is staff / has signed in is NOT replaced ──
def squatter_case(label, prepare):
    email_address = lib.unique("held") + "@gmail.example"
    username = lib.unique("sq")
    lib.signup(username, email_address)
    user = User.objects.get(username=username)
    prepare(user)
    q, verifier = google_sign_in(lib.unique("s-held-"), email_address)
    r = exchange(q["code"][0], verifier)
    still_there = User.objects.filter(username=username).exists()
    return label, r.status_code, still_there


def give_product(user):
    Product.objects.create(user=user, sku=1, name="Squatter product", price=1)


def make_staff(user):
    User.objects.filter(id=user.id).update(is_staff=True)


def has_signed_in(user):
    User.objects.filter(id=user.id).update(last_login=api_views.timezone.now())


def remove_security_row(user):
    UserSecurity.objects.filter(user=user).delete()


cases = [squatter_case("has a product", give_product), squatter_case("is staff", make_staff),
         squatter_case("has signed in", has_signed_in)]
# F8b (user's choice "a", 2026-12-02): an account with NO security row can't be found by email any more (the one email finder only
# reads UserSecurity.email_key, never User.email). So Google doesn't see it: a NEW account is made (200) and the old one is left
# untouched. Only Django admin "add user" / createsuperuser can make such an account; get_user_security flags it at its first sign-in.
no_row = squatter_case("no security row", remove_security_row)
record("T-GOOG-9b", "PASS" if all(status == 409 and kept for _, status, kept in cases) and no_row[1] == 200 and no_row[2] else "FAIL",
       "not replaced (expect 409 + account kept): " + "; ".join(f"{label} -> {status}, kept {kept}" for label, status, kept in cases)
       + f"; no security row (expect 200 = a new account, old one kept) -> {no_row[1]}, kept {no_row[2]}")

# ── T-GOOG-12: one Google account per user, enforced by the database (F6a) ────────────────
G12_SUB, G12_EMAIL = new_google_account()
q, verifier = google_sign_in(G12_SUB, G12_EMAIL)
exchange(q["code"][0], verifier)
U = User.objects.get(email=G12_EMAIL)       # has exactly one Google identity now
from django.db import transaction
try:
    with transaction.atomic():
        SocialIdentity.objects.create(user=U, provider="google", subject=lib.unique("second-sub-same-user-"))
    db_allows = True
except Exception:
    db_allows = False
record("T-GOOG-12", "FAIL" if db_allows else "PASS",
       f"database accepts a 2nd Google identity for the same user: {db_allows} (identities now: {SocialIdentity.objects.filter(user=U).count()})")

# ── T-GOOG-13 (F6b, G5): parallel exchanges racing to create the same account → never a 500 ──
def parallel_exchanges(codes_and_verifiers):
    gate = threading.Barrier(len(codes_and_verifiers))
    out = [None] * len(codes_and_verifiers)

    def fire(i):
        code, verifier = codes_and_verifiers[i]
        gate.wait()
        out[i] = lib.call("POST", "google/exchange/", ip=lib.fake_ip(), timeout=60,
                          json_body={"code": code, "code_verifier": verifier, "device_name": "g"})

    threads = [threading.Thread(target=fire, args=(i,)) for i in range(len(codes_and_verifiers))]
    [t.start() for t in threads]
    [t.join() for t in threads]
    return out


race_rounds = []
for round_number in range(5):
    # same Google account, 4 codes (4 devices pressing "Continue with Google" at the same moment)
    sub, email_address = new_google_account()
    pairs = []
    for _ in range(4):
        q, verifier = google_sign_in(sub, email_address)
        pairs.append((q["code"][0], verifier))
    out = parallel_exchanges(pairs)
    race_rounds.append((sorted(r.status_code for r in out), User.objects.filter(email=email_address).count(),
                        SocialIdentity.objects.filter(subject=sub).count()))
# two different new people whose emails give the SAME username ("samename@a…" / "samename@b…")
local = lib.unique("same")
pairs = []
for domain in ("a.example", "b.example", "c.example"):
    q, verifier = google_sign_in(lib.unique("s-"), f"{local}@{domain}")
    pairs.append((q["code"][0], verifier))
username_race = sorted(r.status_code for r in parallel_exchanges(pairs))
no_500 = all(500 not in statuses for statuses, _, _ in race_rounds) and 500 not in username_race
one_account = all(users == 1 and links == 1 for _, users, links in race_rounds)
record("T-GOOG-13", "PASS" if no_500 and one_account else "FAIL",
       f"same Google account, 4 parallel exchanges x 5 rounds -> (statuses, accounts, links) {race_rounds}; "
       f"3 new people, same username base -> {username_race}")

# ── T-GOOG-14 (F6b, G6): broken exchange bodies → 400, never 500 ─────────────────────────
bad_bodies = {"list body": [1, 2], "number code": {"code": 12345, "code_verifier": "x"},
              "null verifier": {"code": "abc", "code_verifier": None}, "empty object": {}}
bad_statuses = {}
for label, body in bad_bodies.items():
    bad_statuses[label] = client().post("/api/google/exchange/", json.dumps(body), content_type="application/json").status_code
record("T-GOOG-14", "PASS" if all(s == 400 for s in bad_statuses.values()) else "FAIL", f"broken bodies -> {bad_statuses}")

# ── T-GOOG-15 (F6c): Settings → Connect Google goes through the exchange with the app's token ──
def trip(sub, email_address):
    """A finished browser trip: returns (code, verifier) the app would hold."""
    q, verifier = google_sign_in(sub, email_address)
    return q["code"][0], verifier


def events(event, username):
    return AuthEvent.objects.filter(event=event, username=username).count()


C = lib.make_user("connector")
results = {}

# a. intent connect WITHOUT a token → refused, and it must NOT fall through to a sign-in (no account made)
sub_a, email_a = new_google_account()
code, verifier = trip(sub_a, email_a)
r = exchange(code, verifier, intent="connect", password=lib.GOOD_PASSWORD)
results["a no token"] = (r.status_code, User.objects.filter(email=email_a).exists() or SocialIdentity.objects.filter(subject=sub_a).exists())
ok_a = r.status_code == 400 and not results["a no token"][1]

# b. a token that isn't valid → 401 from the normal token check
code, verifier = trip(*new_google_account())
r = exchange(code, verifier, token="not-a-real-token", intent="connect", password=lib.GOOD_PASSWORD)
results["b bad token"] = r.status_code
ok_b = r.status_code == 401

# c. a typo in intent → refused, no account made
sub_c, email_c = new_google_account()
code, verifier = trip(sub_c, email_c)
r = exchange(code, verifier, intent="conect")
results["c intent typo"] = (r.status_code, User.objects.filter(email=email_c).exists())
ok_c = r.status_code == 400 and not results["c intent typo"][1]

# d. wrong password → 400 (never 401: the app would sign itself out), nothing linked, the failure counted (axes path)
sub_d, email_d = new_google_account()
failed_before = events("password_failed", C["username"])
code, verifier = trip(sub_d, email_d)
r = exchange(code, verifier, token=C["token"], intent="connect", password="Nope-Nope-123!")
counted = events("password_failed", C["username"]) - failed_before
results["d wrong password"] = (r.status_code, r.json().get("error"), "linked" if SocialIdentity.objects.filter(subject=sub_d).exists() else "not linked", f"counted {counted}")
ok_d = r.status_code == 400 and "isn't right" in r.json().get("error", "") and not SocialIdentity.objects.filter(subject=sub_d).exists() and counted == 1

# e. right password → linked to the account whose token sent it + notice email + audit event
sub_e, email_e = new_google_account()
mails_before = lib.count_emails_to(C["email"])
code, verifier = trip(sub_e, email_e)
r = exchange(code, verifier, token=C["token"], intent="connect", password=lib.GOOD_PASSWORD)
link_e = SocialIdentity.objects.filter(subject=sub_e).select_related("user").first()
notice = lib.wait_new_email(C["email"], mails_before)
results["e right password"] = (r.status_code, r.json(), link_e.user.username if link_e else None,
                               "notice sent" if notice and "connected" in (notice.get("Subject") or "") else "no notice")
ok_e = (r.status_code == 200 and r.json().get("status") == "linked" and link_e and link_e.user.username == C["username"]
        and notice is not None and events("google_linked", C["username"]) >= 1 and "token" not in r.json())

# f. already has Google → already_connected, no password try used
failed_before = events("password_failed", C["username"])
code, verifier = trip(*new_google_account())
r = exchange(code, verifier, token=C["token"], intent="connect", password="Nope-Nope-123!")
results["f already connected"] = (r.status_code, r.json().get("code"), f"password tries used {events('password_failed', C['username']) - failed_before}")
ok_f = r.status_code == 400 and r.json().get("code") == "already_connected" and events("password_failed", C["username"]) == failed_before

# g. that Google account belongs to someone else → already_linked_elsewhere, never moved
D = lib.make_user("other")
code, verifier = trip(sub_e, email_e)
r = exchange(code, verifier, token=D["token"], intent="connect", password=lib.GOOD_PASSWORD)
still_c = SocialIdentity.objects.get(subject=sub_e).user.username == C["username"]
results["g linked elsewhere"] = (r.status_code, r.json().get("code"), f"still on the first account: {still_c}")
ok_g = r.status_code == 400 and r.json().get("code") == "already_linked_elsewhere" and still_c

# h. the old endpoint (an old app build, Review Focus 1) → clean JSON 404
r = client().post("/api/google/link-ticket/", json.dumps({"password": lib.GOOD_PASSWORD}), content_type="application/json",
                  HTTP_AUTHORIZATION=f"Token {C['token']}")
results["h old link-ticket URL"] = (r.status_code, r.json())
ok_h = r.status_code == 404 and r.json().get("code") == "not_found"

# i. connect has its own per-user limit (20/hour, like the old link-ticket): find the first 429
# (Before F6y this check had to empty the rate-limit cache first: Django's database cache deleted the alphabetically-first
#  third of its rows once it held 300, so the script's hundreds of random-IP rows wiped this user's count mid-test. Since F6y
#  (MAX_ENTRIES 1,000,000 + a daily sweep of expired rows) the count survives, so the cache is NOT emptied any more.)
first_429 = None
throttled_reply = None
for attempt in range(1, 26):
    code, verifier = trip(*new_google_account())
    r = exchange(code, verifier, token=D["token"], intent="connect", password=lib.GOOD_PASSWORD)
    if r.status_code == 429:
        first_429 = attempt
        throttled_reply = r.json()
        break
results["i throttle"] = (f"first 429 at D's connect attempt {first_429} (D used 1 in g)", throttled_reply)
ok_i = first_429 == 20 and throttled_reply is not None and throttled_reply.get("code") == "throttled"

record("T-GOOG-15", "PASS" if all([ok_a, ok_b, ok_c, ok_d, ok_e, ok_f, ok_g, ok_h, ok_i]) else "FAIL",
       " | ".join(f"{k}: {v}" for k, v in results.items()))
print("done")
