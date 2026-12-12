"""
Stage 9 (F9a / F8d / F9b): verify a new account's email with a code (T-VER-*).
Audit server + audit DB only, like every script here. Run from this folder: python t_verify.py
"""
import email.header
from datetime import timedelta

import lib
from lib import call, record
import orm  # noqa: F401  (Django ORM on the audit DB; refuses any other database)
from django.utils import timezone
from inventory.models import AuthEvent, EmailCode, UserSecurity
from inventory import user_limits


def subject_of(msg):
    """The email's subject as plain text (Django may encode it)."""
    parts = email.header.decode_header(msg.get("Subject") or "")
    text = ""
    for value, charset in parts:
        if isinstance(value, bytes):
            text += value.decode(charset or "utf-8", "replace")
        else:
            text += value
    return text


def new_signup(prefix):
    """Signs up a new user. Returns (username, address, reply)."""
    username = lib.unique(prefix)
    address = f"{username}@audit.test"
    return username, address, lib.signup(username, address)


# ── T-VER-0 (X3): non-text email / password at signup → 400 with the normal sentences, never a 500 ──────────────
results = []
for label, extra, sentence in [
    ("email as a list", {"email": ["a@b.c"]}, "That doesn't look like an email address."),
    ("email as a number", {"email": 12345}, "That doesn't look like an email address."),
    ("email missing", {"email": None}, "Email is required."),
    ("password as a list", {"password": ["x"], "password_confirm": ["x"]}, None),
    ("password as a number", {"password": 123456789012, "password_confirm": 123456789012}, None),
]:
    username = lib.unique("nt")
    body = {"username": username, "email": f"{username}@audit.test", "password": lib.GOOD_PASSWORD,
            "password_confirm": lib.GOOD_PASSWORD, "accept_terms": True, "confirm_18_plus": True}
    body.update(extra)
    r = call("POST", "signup/", json_body=body)
    error = r.json().get("error", "") if r.headers.get("content-type", "").startswith("application/json") else r.text[:60]
    ok = r.status_code == 400 and (sentence is None or error == sentence)
    results.append((label, r.status_code, error, ok))
record("T-VER-0", "PASS" if all(x[3] for x in results) else "FAIL",
       "; ".join(f"{label} -> {status} '{error}'" for label, status, error, _ in results))

# ── T-VER-9 (X2): an existing email with a weak password gets the PASSWORD sentence (the email check is last) ─────
A = lib.make_user("order")
weak = call("POST", "signup/", json_body={"username": lib.unique("o"), "email": A["email"], "password": "short",
                                          "password_confirm": "short", "accept_terms": True, "confirm_18_plus": True})
no_terms = call("POST", "signup/", json_body={"username": lib.unique("o"), "email": A["email"], "password": lib.GOOD_PASSWORD,
                                              "password_confirm": lib.GOOD_PASSWORD, "accept_terms": False, "confirm_18_plus": True})
record("T-VER-9", "PASS" if ("email" not in weak.json().get("error", "").lower()
                             and "Terms" in no_terms.json().get("error", "")) else "FAIL",
       f"existing email + weak password -> {weak.status_code} '{weak.json().get('error')}'; "
       f"existing email + no Terms -> {no_terms.status_code} '{no_terms.json().get('error')}'")

# ── T-VER-1: signup → code email → login/verify → token + activated ───────────────────────────────────────────────
username, address, r = new_signup("ver")
reply = r.json()
shape_ok = (r.status_code == 201 and reply.get("status") == "code_required" and reply.get("verify_email") is True
            and bool(reply.get("challenge_token")) and reply.get("resend_in") == 60 and "•••@" in reply.get("email_hint", ""))
activated_before = UserSecurity.objects.get(user__username=username).activated
msg = lib.wait_new_email(address, 0)
subject = subject_of(msg) if msg else ""
v = lib.verify_signup(address, reply["challenge_token"])
activated_after = UserSecurity.objects.get(user__username=username).activated
event = AuthEvent.objects.filter(user__username=username, event="account_activated").first()
me = call("GET", "me/", token=v.json().get("token")).status_code if v.status_code == 200 else None
record("T-VER-1", "PASS" if (shape_ok and not activated_before and "verify your email" in subject and v.status_code == 200
                             and activated_after and event is not None and event.metadata.get("how") == "email_code"
                             and me == 200) else "FAIL",
       f"signup -> {r.status_code} {sorted(reply.keys())} verify_email={reply.get('verify_email')}; activated before code: "
       f"{activated_before}; subject '{subject}'; verify -> {v.status_code}; activated after: {activated_after}; "
       f"account_activated row: {event.metadata if event else None}; /me/ with the token -> {me}")

# ── T-VER-1b (X5): a code of another kind can't be used on the code page ──────────────────────────────────────────
B = lib.make_user("kind")
before = lib.count_emails_to(B["email"])
fr = call("POST", "password/forgot/", json_body={"email": B["email"]})
reset_code = lib.code_in(lib.wait_new_email(B["email"], before))
cross = call("POST", "login/verify/", json_body={"challenge_token": fr.json()["challenge_token"], "code": reset_code})
record("T-VER-1b", "PASS" if cross.status_code == 400 and cross.json().get("status") == "start_again" else "FAIL",
       f"a password-reset challenge + its right code sent to login/verify/ -> {cross.status_code} {cross.json()}")

# ── T-VER-2 (X7): wrong verify code ×5 → start again; no F7b warning email, no pause ──────────────────────────────
username, address, r = new_signup("wrong")
challenge = r.json()["challenge_token"]
lib.wait_new_email(address, 0)
replies = []
for n in range(5):
    w = call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": "000000"})
    replies.append((w.status_code, w.json().get("attempts_left"), w.json().get("status")))
emails_after = lib.count_emails_to(address)      # only the verify email: no "someone tried to sign in" warning
warning_rows = AuthEvent.objects.filter(user__username=username, event=user_limits.WARNING_SENT).count()
failed_rows = AuthEvent.objects.filter(user__username=username, event="code_failed", metadata__purpose="verify_email").count()
expected = [(400, 4, None), (400, 3, None), (400, 2, None), (400, 1, None), (400, None, "start_again")]
record("T-VER-2", "PASS" if replies == expected and emails_after == 1 and warning_rows == 0 and failed_rows == 5 else "FAIL",
       f"5 wrong codes -> {replies}; emails to the address {emails_after}; warning rows {warning_rows}; "
       f"code_failed(verify_email) rows {failed_rows}")

# ── T-VER-3 (X4): unactivated sign-in → a NEW verify code; the older one stops working; the new one activates ────
username, address, r = new_signup("later")
old_challenge = r.json()["challenge_token"]
lib.wait_new_email(address, 0)
before = lib.count_emails_to(address)
s = lib.login_start(username)
new_challenge = s.json().get("challenge_token")
msg = lib.wait_new_email(address, before)
old_dead = call("POST", "login/verify/", json_body={"challenge_token": old_challenge, "code": "000000"})
v = call("POST", "login/verify/", json_body={"challenge_token": new_challenge, "code": lib.code_in(msg)})
activated = UserSecurity.objects.get(user__username=username).activated
record("T-VER-3", "PASS" if (s.status_code == 200 and s.json().get("verify_email") is True and msg is not None
                             and "verify your email" in subject_of(msg) and old_dead.json().get("status") == "start_again"
                             and v.status_code == 200 and activated) else "FAIL",
       f"sign-in -> {s.status_code} verify_email={s.json().get('verify_email')}; email '{subject_of(msg) if msg else None}'; "
       f"old challenge -> {old_dead.status_code} {old_dead.json().get('status')}; new code -> {v.status_code}; activated {activated}")

# ── T-VER-4 (X8): resend of a verify code keeps the "verify your email" wording ───────────────────────────────────
username, address, r = new_signup("resend")
challenge = r.json()["challenge_token"]
lib.wait_new_email(address, 0)
EmailCode.objects.filter(user__username=username, purpose="verify_email").update(last_sent_at=timezone.now() - timedelta(seconds=61))
rs = call("POST", "login/resend/", json_body={"challenge_token": challenge})
msg = lib.wait_new_email(address, 1)
sent_rows = list(AuthEvent.objects.filter(user__username=username, event=user_limits.CODE_SENT)
                 .values_list("metadata__purpose", flat=True))
record("T-VER-4", "PASS" if (rs.status_code == 200 and msg is not None and "verify your email" in subject_of(msg)
                             and sent_rows == ["verify_email", "verify_email"]) else "FAIL",
       f"resend -> {rs.status_code} {rs.json()}; email '{subject_of(msg) if msg else None}'; code_sent purposes {sent_rows}")

# ── T-VER-5 (X8): verify codes share the daily budget: used up → too_many_codes at sign-in ───────────────────────
username, address, r = new_signup("budget")
lib.wait_new_email(address, 0)
user = UserSecurity.objects.get(user__username=username).user
for n in range(user_limits.SIGN_IN_CODE_EMAILS_PER_DAY - 1):   # signup already used 1
    AuthEvent.objects.create(user=user, username=username, event=user_limits.CODE_SENT, metadata={"purpose": "verify_email"})
s = lib.login_start(username)
record("T-VER-5", "PASS" if s.status_code == 429 and s.json().get("status") == "too_many_codes" else "FAIL",
       f"10 codes already sent today, sign-in -> {s.status_code} {s.json()}")


# ═══════════════════════════════════════════════════════════════
#  F8d: decoys act like real codes; signup never reveals an existing email
# ═══════════════════════════════════════════════════════════════
import statistics
import threading
import time
from django.contrib.auth.models import User
from inventory.models import DecoyChallenge
from inventory.api_views import hash_secret, SIGNUP_NOTICE_SENT


def six_wrong(path, challenge, extra=None):
    """Sends 6 wrong codes; returns each reply as (status, body) so a real and a decoy run can be compared exactly."""
    out = []
    for n in range(6):
        body = {"challenge_token": challenge, "code": "000000"}
        body.update(extra or {})
        r = call("POST", path, json_body=body)
        out.append((r.status_code, r.json()))
    return out


def short(run):
    return [(status, body.get("attempts_left"), body.get("status")) for status, body in run]


# ── T-VER-6 (X12): forgot-password decoy on the reset page = a real reset challenge, reply for reply ──────────────
new_pw = "Brand-New-Strong-9!"
reset_extra = {"new_password": new_pw, "new_password_confirm": new_pw}
R = lib.make_user("realreset")
real_forgot = call("POST", "password/forgot/", json_body={"email": R["email"]})
fake_forgot = call("POST", "password/forgot/", json_body={"email": lib.unique("nobody") + "@audit.test"})
real_run = six_wrong("password/reset/", real_forgot.json()["challenge_token"], reset_extra)
fake_run = six_wrong("password/reset/", fake_forgot.json()["challenge_token"], reset_extra)
other_fake = call("POST", "password/forgot/", json_body={"email": lib.unique("nobody") + "@audit.test"})
weak_fake = call("POST", "password/reset/", json_body={"challenge_token": other_fake.json()["challenge_token"], "code": "000000",
                                                       "new_password": "short", "new_password_confirm": "short"})
record("T-VER-6", "PASS" if real_run == fake_run and weak_fake.status_code == 400 and "attempts_left" not in weak_fake.json() else "FAIL",
       f"real reset {short(real_run)} vs decoy {short(fake_run)}; identical: {real_run == fake_run}; "
       f"decoy + weak new password -> {weak_fake.status_code} (password checked first, no try used)")

# ── T-VER-7 / T-AUTH-5 (X10, X11): signup with an existing email = a new signup, on every screen ───────────────────
O = lib.make_user("owner")
owner_emails_before = lib.count_emails_to(O["email"])
real_name, real_addr, real_signup = new_signup("newbie")
dup_name = lib.unique("dup")
dup_signup = lib.signup(dup_name, "  " + O["email"].upper() + " ")      # other capitals + spaces
same_reply = (real_signup.status_code == dup_signup.status_code == 201
              and sorted(real_signup.json().keys()) == sorted(dup_signup.json().keys())
              and dup_signup.json()["status"] == "code_required" and dup_signup.json()["verify_email"] is True)
no_account = not User.objects.filter(username=dup_name).exists()
real_ch = real_signup.json()["challenge_token"]
dup_ch = dup_signup.json()["challenge_token"]
# resend straight away: both must say "wait"
real_wait = call("POST", "login/resend/", json_body={"challenge_token": real_ch})
dup_wait = call("POST", "login/resend/", json_body={"challenge_token": dup_ch})
# a minute later (moved back in the DB): both "send" a new code
EmailCode.objects.filter(user__username=real_name, purpose="verify_email").update(last_sent_at=timezone.now() - timedelta(seconds=61))
DecoyChallenge.objects.filter(challenge_hash=hash_secret(dup_ch)).update(last_sent_at=timezone.now() - timedelta(seconds=61))
real_resend = call("POST", "login/resend/", json_body={"challenge_token": real_ch})
dup_resend = call("POST", "login/resend/", json_body={"challenge_token": dup_ch})
real_codes = six_wrong("login/verify/", real_ch)
dup_codes = six_wrong("login/verify/", dup_ch)
time.sleep(1.5)
owner_new_emails = lib.count_emails_to(O["email"]) - owner_emails_before
waits_match = (real_wait.status_code == dup_wait.status_code == 429
               and sorted(real_wait.json().keys()) == sorted(dup_wait.json().keys()))
resends_match = real_resend.status_code == dup_resend.status_code == 200 and real_resend.json() == dup_resend.json()
f8d_ok = same_reply and no_account and waits_match and resends_match and real_codes == dup_codes and owner_new_emails == 1
record("T-AUTH-5", "PASS" if f8d_ok else "FAIL",
       f"existing email in other case -> {dup_signup.status_code} {sorted(dup_signup.json().keys())} vs new email "
       f"{real_signup.status_code} {sorted(real_signup.json().keys())}; account made: {not no_account}")
record("T-VER-7", "PASS" if f8d_ok else "FAIL",
       f"same reply {same_reply}; no account {no_account}; resend at once {real_wait.status_code}/{dup_wait.status_code} "
       f"match {waits_match}; resend after 61 s {real_resend.json()}/{dup_resend.json()}; 6 wrong codes identical: "
       f"{real_codes == dup_codes} {short(dup_codes)}; emails to the owner {owner_new_emails} (the notice)")

# ── T-VER-8 (X14): the owner's notice goes out once a day, however many tries ──────────────────────────────────────
before = lib.count_emails_to(O["email"])
for n in range(3):
    lib.signup(lib.unique("again"), O["email"])
time.sleep(1.5)
extra_notices = lib.count_emails_to(O["email"]) - before
notice_rows = AuthEvent.objects.filter(user__username=O["username"], event=SIGNUP_NOTICE_SENT).count()
last_owner_mail = lib.emails_to(O["email"])[-1]
mentions_username = O["username"] in lib._body(last_owner_mail)
record("T-VER-8", "PASS" if extra_notices == 0 and notice_rows == 1 and mentions_username else "FAIL",
       f"3 more signups with the owner's email -> {extra_notices} more emails; notice rows {notice_rows}; "
       f"subject '{subject_of(last_owner_mail)}', names the username: {mentions_username}")


# ── T-VER-10 (X13): a new signup and an existing-email signup take about the same time ─────────────────────────────
def timed(fn):
    t = time.perf_counter()
    fn()
    return (time.perf_counter() - t) * 1000


new_times = []
dup_times = []
for n in range(10):      # taken in turns, so a slow moment of the PC hits both the same
    new_times.append(timed(lambda: new_signup("t")))
    dup_times.append(timed(lambda: lib.signup(lib.unique("t"), O["email"])))
new_avg = statistics.mean(new_times)
dup_avg = statistics.mean(dup_times)
close = abs(new_avg - dup_avg) <= 0.25 * max(new_avg, dup_avg)
record("T-VER-10", "PASS" if close else "FAIL",
       f"average new signup {new_avg:.0f} ms vs existing email {dup_avg:.0f} ms (medians {statistics.median(new_times):.0f} / "
       f"{statistics.median(dup_times):.0f})")

# ── T-VER-11 (X10): 5 parallel signups with one NEW email → all the same 201, one account, no 500 ──────────────────
shared = lib.unique("par") + "@audit.test"
parallel_replies = [None] * 5


def signup_in_thread(i):
    parallel_replies[i] = lib.signup(lib.unique(f"p{i}"), shared)


threads = [threading.Thread(target=signup_in_thread, args=(i,)) for i in range(5)]
for t in threads:
    t.start()
for t in threads:
    t.join()
statuses = [r.status_code for r in parallel_replies]
accounts = User.objects.filter(email__iexact=shared).count()
record("T-VER-11", "PASS" if statuses == [201] * 5 and accounts == 1 else "FAIL",
       f"5 parallel signups, same new email -> {statuses}, accounts {accounts}")

# ── T-VER-12: cleanup removes decoys more than a day past their expiry ─────────────────────────────────────────────
from inventory.cleanup import delete_old_rows
old_decoy = DecoyChallenge.objects.create(challenge_hash=lib.unique("x").ljust(64, "0"),
                                          last_sent_at=timezone.now() - timedelta(days=3),
                                          expires_at=timezone.now() - timedelta(days=2))
counts = delete_old_rows()
record("T-VER-12", "PASS" if not DecoyChallenge.objects.filter(id=old_decoy.id).exists() else "FAIL",
       f"cleanup -> 'Expired decoy challenges': {counts.get('Expired decoy challenges')}")
