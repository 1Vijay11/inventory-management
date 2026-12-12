"""Phase 3: sign-in, 2FA, password reset, signup, tokens. Throwaway DB only."""
import statistics, threading, time
from datetime import timedelta
import orm  # noqa: F401  (sets up Django on the audit DB)
import lib
from lib import call, record
from django.contrib.auth.models import User
from django.utils import timezone
from inventory.models import EmailCode, UserSecurity, AuthEvent, DeviceSession
from knox.models import AuthToken


def burst(functions):
    """Runs every function at the same moment (threads released together). Returns their results in order."""
    results = [None] * len(functions)
    gate = threading.Barrier(len(functions))

    def runner(i, fn):
        gate.wait()
        try:
            results[i] = fn()
        except Exception as e:  # keep going, report the error as the result
            results[i] = e

    threads = [threading.Thread(target=runner, args=(i, fn)) for i, fn in enumerate(functions)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    return results


def new_challenge(user):
    lib.clear_code_limits(user["username"])   # F7b: each test starts with this user's per-account counts at 0
    before = lib.count_emails_to(user["email"])
    r = lib.login_start(user["username"])
    challenge = r.json()["challenge_token"]
    code = lib.code_in(lib.wait_new_email(user["email"], before))
    return challenge, code


def wrong(code):
    return f"{(int(code) + 1) % 1_000_000:06d}"


A = lib.make_user("alice")
B = lib.make_user("bob")

# ── T-2FA-1: the pending challenge is not a login token ──────────────────────────────────
challenge, _ = new_challenge(A)
statuses = {}
for path in ["me/", "products/", "markets/", "sessions/", "categories/", "sales/", "account/export/"]:
    method = "POST" if path == "account/export/" else "GET"
    statuses[path] = call(method, path, token=challenge).status_code
record("T-2FA-1", "PASS" if set(statuses.values()) == {401} else "FAIL", f"challenge used as token -> {statuses}")

# ── T-2FA-2: garbage / empty challenge ───────────────────────────────────────────────────
r1 = call("POST", "login/verify/", json_body={"challenge_token": "garbage", "code": "123456"})
r2 = call("POST", "login/verify/", json_body={})
record("T-2FA-2", "PASS" if r1.status_code == 400 and r2.status_code == 400 and "token" not in r1.text else "FAIL",
       f"garbage -> {r1.status_code} {r1.json()}, empty -> {r2.status_code}")

# ── T-2FA-3: 5 wrong codes kill the challenge, even for the right code afterwards ────────
challenge, code = new_challenge(A)
replies = [call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": wrong(code)}).json() for _ in range(5)]
after = call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": code})
record("T-2FA-3", "PASS" if after.status_code == 400 and "token" not in after.text else "FAIL",
       f"5th wrong reply={replies[-1]}; right code after that -> {after.status_code}")

# ── T-2FA-4: A's code with B's challenge ─────────────────────────────────────────────────
a_challenge, a_code = new_challenge(A)
b_challenge, b_code = new_challenge(B)
cross = call("POST", "login/verify/", json_body={"challenge_token": b_challenge, "code": a_code})
same_code = a_code == b_code
record("T-2FA-4", "PASS" if (cross.status_code == 400 or same_code) else "FAIL",
       f"A's code on B's challenge -> {cross.status_code} (codes identical by chance: {same_code})")

# ── T-2FA-5: 20 resends as fast as possible ──────────────────────────────────────────────
challenge, _ = new_challenge(A)
before = lib.count_emails_to(A["email"])
codes = [call("POST", "login/resend/", json_body={"challenge_token": challenge}).status_code for _ in range(20)]
time.sleep(1.5)
sent = lib.count_emails_to(A["email"]) - before
record("T-2FA-5", "PASS" if sent == 0 else "FAIL", f"20 instant resends -> statuses {sorted(set(codes))}, emails sent {sent} (60 s rule)")

# ── T-2FA-6 (A-2): parallel wrong guesses go past the 5-try limit? ───────────────────────
rounds = []
for round_number in range(3):
    challenge, code = new_challenge(A)
    guesses = [wrong(code)] * 29 + [code]          # 29 wrong + the right one, all at the same instant, 30 IPs
    calls = [lambda g=g: call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": g}) for g in guesses]
    out = burst(calls)
    evaluated_wrong = sum(1 for r in out if not isinstance(r, Exception) and "isn't right" in r.text)
    got_token = any(not isinstance(r, Exception) and r.status_code == 200 for r in out)
    row = EmailCode.objects.filter(challenge_hash=__import__("inventory.api_views", fromlist=["x"]).hash_secret(challenge)).first()
    rounds.append({"wrong_guesses_evaluated": evaluated_wrong, "right_code_won": got_token,
                   "attempts_saved_in_db": row.attempts if row else None})
broken = any(r["wrong_guesses_evaluated"] > 5 for r in rounds)
record("T-2FA-6", "FAIL" if broken else "PASS", f"30 parallel guesses x3 rounds -> {rounds}")

# ── T-2FA-7 (A-2): the right code sent 10 times at once ──────────────────────────────────
challenge, code = new_challenge(A)
tokens_before = AuthToken.objects.filter(user__username=A["username"]).count()
out = burst([lambda: call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": code}) for _ in range(10)])
ok = sum(1 for r in out if not isinstance(r, Exception) and r.status_code == 200)
tokens_after = AuthToken.objects.filter(user__username=A["username"]).count()
record("T-2FA-7", "FAIL" if ok > 1 else "PASS", f"10 parallel right codes -> {ok} tokens issued (token rows {tokens_before}->{tokens_after})")

# ── T-2FA-8 (A-3): resend resets the try counter → 25 guesses per sign-in ────────────────
challenge, code = new_challenge(A)
from inventory.api_views import hash_secret
total_wrong_accepted = 0
for cycle in range(5):
    for _ in range(4):
        r = call("POST", "login/verify/", json_body={"challenge_token": challenge, "code": "000000" if code != "000000" else "111111"})
        # F7a: the guess that uses the LAST try answers "Too many wrong codes", but it was compared too, so count both
        if "isn't right" in r.text or "Too many wrong codes" in r.text:
            total_wrong_accepted += 1
    EmailCode.objects.filter(challenge_hash=hash_secret(challenge)).update(last_sent_at=timezone.now() - timedelta(seconds=61))
    rr = call("POST", "login/resend/", json_body={"challenge_token": challenge})
    if rr.status_code != 200:
        break
record("T-2FA-8", "FAIL" if total_wrong_accepted > 5 else "PASS",
       f"guess 4 / resend, repeated: {total_wrong_accepted} wrong guesses evaluated on ONE sign-in (limit says 5)")

# ── T-2FA-9 (A-3): no per-account cap: 15 sign-ins from 15 IPs, each mails a code ────────
lib.clear_code_limits(A["username"])   # F7b: start at 0 ONCE; the 15 sign-ins below are what's being tested
before = lib.count_emails_to(A["email"])
challenges = []
for _ in range(15):
    r = lib.login_start(A["username"])
    if r.status_code == 200:
        challenges.append(r.json()["challenge_token"])
time.sleep(1.5)
mails = lib.count_emails_to(A["email"]) - before
# F7b: the per-account budget is 10 code emails a day (decision D4 / U2)
record("T-2FA-9", "FAIL" if mails > 10 else "PASS",
       f"15 correct-password sign-ins from 15 IPs -> {len(challenges)} challenges, {mails} code emails, {len(challenges)*5} guesses available")

# ── T-AUTH-1: wrong password vs unknown user ─────────────────────────────────────────────
w = call("POST", "login/", json_body={"username": A["username"], "password": "Wrong-Pass-123!"})
u = call("POST", "login/", json_body={"username": lib.unique("nobody"), "password": "Wrong-Pass-123!"})
record("T-AUTH-1", "PASS" if (w.status_code, w.text) == (u.status_code, u.text) else "FAIL",
       f"wrong pw -> {w.status_code} {w.text} | unknown -> {u.status_code} {u.text}")

# ── T-AUTH-2: lockout per username+IP, owner unaffected from own IP, alert at 20 ─────────
attacker_ip = lib.fake_ip()
seq = [call("POST", "login/", ip=attacker_ip, json_body={"username": B["username"], "password": "Wrong-Pass-123!"}).status_code for _ in range(6)]
right_from_attacker_ip = call("POST", "login/", ip=attacker_ip, json_body={"username": B["username"], "password": lib.GOOD_PASSWORD}).status_code
right_from_owner_ip = call("POST", "login/", json_body={"username": B["username"], "password": lib.GOOD_PASSWORD}).status_code
for _ in range(16):
    call("POST", "login/", json_body={"username": B["username"], "password": "Wrong-Pass-123!"})
alerts = AuthEvent.objects.filter(username=B["username"], event="many_failed_passwords").count()
record("T-AUTH-2", "PASS" if seq[-1] == 429 and right_from_attacker_ip == 429 and right_from_owner_ip == 200 and alerts == 1 else "FAIL",
       f"6 wrong from one IP -> {seq}; right pw same IP -> {right_from_attacker_ip}; owner IP -> {right_from_owner_ip}; alerts at 20+ fails={alerts}")

# ── T-AUTH-3: timing, unknown user vs wrong password ─────────────────────────────────────
def timed(username):
    t = time.perf_counter()
    call("POST", "login/", json_body={"username": username, "password": "Wrong-Pass-123!"})
    return (time.perf_counter() - t) * 1000
known = [timed(A["username"]) for _ in range(25)]
unknown = [timed(lib.unique("ghost")) for _ in range(25)]
mk, mu = statistics.median(known), statistics.median(unknown)
record("T-AUTH-3", "PASS" if abs(mk - mu) < max(25, 0.25 * max(mk, mu)) else "FAIL",
       f"median ms: existing user wrong pw {mk:.0f} vs unknown user {mu:.0f}")

# ── T-AUTH-4 (A-4): usernames are not validated ──────────────────────────────────────────
html_name = '<a href="https://evil.example">Verify your bank</a>'
addr = lib.unique("victim") + "@audit.test"
r = lib.signup(html_name, addr)
html_mail = lib.wait_new_email(addr, 0)
raw_tag_in_html_email = html_mail is not None and '<a href="https://evil.example">' in lib.html_of(html_mail)
long_name = "x" * 300
r_long = lib.signup(long_name, lib.unique("l") + "@audit.test")
r_space = lib.signup("  John   Smith 🦄 ", lib.unique("s") + "@audit.test")
record("T-AUTH-4", "FAIL" if (r.status_code == 201 or r_long.status_code >= 500) else "PASS",
       f"HTML username -> {r.status_code}, raw <a> tag inside the HTML email sent to the address: {raw_tag_in_html_email}; "
       f"300-char username -> {r_long.status_code}; spaces+emoji username -> {r_space.status_code}")

# ── T-AUTH-5 (A-5, A-14): signup with an existing email (case/space changes) ─────────────
# F8d (2026-12-02): an existing email must get the same 201 code_required reply as a new one (t_verify.py T-VER-7 checks every
# screen after it: resend, wrong codes, the owner's notice).
r = lib.signup(lib.unique("dup"), "  " + A["email"].upper() + " ")
same_as_new = r.status_code == 201 and r.json().get("status") == "code_required" and r.json().get("verify_email") is True
record("T-AUTH-5", "PASS" if same_as_new else "FAIL",
       f"existing email in other case -> {r.status_code} {sorted(r.json().keys())} status={r.json().get('status')}")

# ── T-AUTH-6 (A-15): parallel signups ────────────────────────────────────────────────────
shared = lib.unique("race") + "@audit.test"
out = burst([lambda n=n: lib.signup(lib.unique(f"r{n}"), shared) for n in range(5)])
created = [r.status_code for r in out if not isinstance(r, Exception)]
accounts = User.objects.filter(email__iexact=shared).count()
base = lib.unique("Case")
out2 = burst([lambda: lib.signup(base, lib.unique("c1") + "@audit.test"), lambda: lib.signup(base.lower(), lib.unique("c2") + "@audit.test")])
case_accounts = User.objects.filter(username__iexact=base).count()
record("T-AUTH-6", "FAIL" if accounts > 1 or case_accounts > 1 or any(c >= 500 for c in created) else "PASS",
       f"5 parallel signups same email -> statuses {created}, accounts {accounts}; '{base}' vs lowercase in parallel -> {case_accounts} accounts "
       f"({[getattr(x, 'status_code', x) for x in out2]})")

# ── T-AUTH-7 (A-6): sign in with email instead of username ───────────────────────────────
# F8c (2026-12-02): reset alice's per-account counts first. T-2FA-9 above used up her 10 sign-in codes for the day, so without
# this the (correct) answer is 429 too_many_codes, which hides whether email sign-in itself works.
lib.clear_code_limits(A["username"])
r = call("POST", "login/", json_body={"username": A["email"], "password": lib.GOOD_PASSWORD})
email_sign_in_ok = r.status_code == 200 and r.json().get("status") == "code_required"
record("T-AUTH-7", "PASS" if email_sign_in_ok else "FAIL", f"email + right password -> {r.status_code} {r.text[:80]} (the app's emails promise this works)")

# ── T-AUTH-8: forgot password, real vs unknown email ─────────────────────────────────────
def timed_forgot(address):
    t = time.perf_counter()
    r = call("POST", "password/forgot/", json_body={"email": address})
    return r, (time.perf_counter() - t) * 1000
C = lib.make_user("carol")
before = lib.count_emails_to(C["email"])
real, t_real = timed_forgot(C["email"])
fake, t_fake = timed_forgot(lib.unique("nope") + "@audit.test")
time.sleep(1.5)
mails = lib.count_emails_to(C["email"]) - before
same_shape = sorted(real.json().keys()) == sorted(fake.json().keys()) and real.status_code == fake.status_code
record("T-AUTH-8", "PASS" if same_shape and mails == 1 else "FAIL",
       f"real {real.status_code} {t_real:.0f} ms vs unknown {fake.status_code} {t_fake:.0f} ms, same shape {same_shape}, emails to real {mails}")

# ── T-AUTH-9: reset password → all tokens dead, next sign-in still needs a code ──────────
reset_challenge = real.json()["challenge_token"]
code = lib.code_in(lib.emails_to(C["email"])[-1])
new_pw = "Another-Strong-77!"
r = call("POST", "password/reset/", json_body={"challenge_token": reset_challenge, "code": code,
                                                "new_password": new_pw, "new_password_confirm": new_pw})
old_token = call("GET", "me/", token=C["token"]).status_code
login_after = lib.login_start(C["username"], new_pw)
record("T-AUTH-9", "PASS" if r.status_code == 200 and old_token == 401 and login_after.json().get("status") == "code_required" else "FAIL",
       f"reset -> {r.status_code}; old token -> {old_token}; sign-in with new pw -> {login_after.json().get('status')}")

# ── T-AUTH-10 (A-2): parallel guesses on a reset code ────────────────────────────────────
before = lib.count_emails_to(C["email"])
fr = call("POST", "password/forgot/", json_body={"email": C["email"]})
EmailCode.objects.filter(user__username=C["username"], purpose="password_reset").update(last_sent_at=timezone.now() - timedelta(seconds=61))
fr = call("POST", "password/forgot/", json_body={"email": C["email"]})
rc = fr.json()["challenge_token"]
code = lib.code_in(lib.wait_new_email(C["email"], before + 1) or lib.emails_to(C["email"])[-1])
pw = "Third-Strong-Pass-55!"
body = lambda g: {"challenge_token": rc, "code": g, "new_password": pw, "new_password_confirm": pw}
out = burst([lambda g=g: call("POST", "password/reset/", json_body=body(g)) for g in [wrong(code)] * 24 + [code]])
evaluated = sum(1 for r in out if not isinstance(r, Exception) and "isn't right" in r.text)
won = sum(1 for r in out if not isinstance(r, Exception) and r.status_code == 200)
record("T-AUTH-10", "FAIL" if evaluated > 5 else "PASS", f"25 parallel reset guesses -> {evaluated} wrong guesses evaluated, right code won: {won}")

# ── T-AUTH-11 (A-8): an old activation link can't change anything any more ─────────────────────────────────
# F9b (2026-12-02): activation links are gone. activate/<secret>/ is a "this link is no longer used" page that never touches
# the database, so neither a link scanner's HEAD request nor a GET can activate an account. (Review Focus 5 with a REAL old
# link from before migration 0040 was checked once by hand: see 06-fix-plan.md, F9b Step 4.)
uname = lib.unique("head")
addr = uname + "@audit.test"
lib.signup(uname, addr)                                   # not activated: it has an open verify code, but no link
some_secret = lib.unique("oldsecret") + "x" * 30
head = lib.requests.head(lib.BASE + f"activate/{some_secret}/", timeout=30)
get = lib.requests.get(lib.BASE + f"activate/{some_secret}/", timeout=30)
activated = UserSecurity.objects.get(user__username=uname).activated
says_no_longer_used = "no longer used" in get.text
record("T-AUTH-11", "PASS" if not activated and head.status_code == 200 and get.status_code == 200 and says_no_longer_used else "FAIL",
       f"HEAD -> {head.status_code}, GET -> {get.status_code} 'no longer used' page: {says_no_longer_used}; "
       f"unactivated account still not activated: {not activated}")

# ── T-AUTH-12: unactivated account ───────────────────────────────────────────────────────
# F9a (2026-12-02): the right password on an unactivated account now emails a "verify your email" code (200 code_required +
# verify_email: true) instead of the old 403 not_activated. The wrong password is still the plain 401.
uname = lib.unique("inact")
lib.signup(uname, uname + "@audit.test")
wrong_pw = lib.login_start(uname, "Wrong-Pass-123!")
right_pw = lib.login_start(uname)
right_ok = right_pw.status_code == 200 and right_pw.json().get("status") == "code_required" and right_pw.json().get("verify_email") is True
record("T-AUTH-12", "PASS" if wrong_pw.status_code == 401 and right_ok else "FAIL",
       f"unactivated: wrong pw -> {wrong_pw.status_code}, right pw -> {right_pw.status_code} {right_pw.json().get('status')} "
       f"verify_email={right_pw.json().get('verify_email')}")

# ── T-AUTH-13: password change signs out the other device ────────────────────────────────
D = lib.make_user("dave")
second = lib.full_login(D["username"], D["email"], device="second-device")
pw = "Changed-Strong-Pass-1!"
r = call("POST", "password/change/", token=D["token"], json_body={"current_password": lib.GOOD_PASSWORD, "new_password": pw, "new_password_confirm": pw})
record("T-AUTH-13", "PASS" if r.status_code == 200 and call("GET", "me/", token=second).status_code == 401 and call("GET", "me/", token=D["token"]).status_code == 200 else "FAIL",
       f"change -> {r.status_code} {r.json()}")

# ── T-AUTH-15 (A-14): two legacy users share an email, neither has a UserSecurity row ────
email_shared = lib.unique("legacy") + "@audit.test"
u1 = User.objects.create_user(username=lib.unique("leg1"), email=email_shared, password=lib.GOOD_PASSWORD)
u2 = User.objects.create_user(username=lib.unique("leg2"), email=email_shared.upper(), password=lib.GOOD_PASSWORD)
r1 = lib.login_start(u1.username)
r2 = lib.login_start(u2.username)
record("T-AUTH-15", "FAIL" if r2.status_code >= 500 else "PASS",
       f"legacy user 1 sign-in -> {r1.status_code}; legacy user 2 (same email) sign-in -> {r2.status_code} {r2.text[:60]}")

# ── T-TOK-1..7: tokens ───────────────────────────────────────────────────────────────────
E = lib.make_user("erin")
bad = {"random": "a" * 64, "truncated": E["token"][:20], "empty": "", "sql": "' OR 1=1 --"}
res = {k: call("GET", "me/", token=v).status_code if v else call("GET", "me/").status_code for k, v in bad.items()}
record("T-TOK-1", "PASS" if set(res.values()) == {401} else "FAIL", f"bad tokens -> {res}")

t2 = lib.full_login(E["username"], E["email"], device="logout-test")
call("POST", "logout/", token=t2)
record("T-TOK-2", "PASS" if call("GET", "me/", token=t2).status_code == 401 else "FAIL", "token used after logout")

t3 = lib.full_login(E["username"], E["email"], device="keep-me")
t4 = lib.full_login(E["username"], E["email"], device="other")
r = call("POST", "logout-all/", token=t3, json_body={"keep_current": True})
record("T-TOK-3", "PASS" if call("GET", "me/", token=t3).status_code == 200 and call("GET", "me/", token=t4).status_code == 401 and call("GET", "me/", token=E["token"]).status_code == 401 else "FAIL",
       f"logout-all keep_current -> {r.json()}")

tokens = [lib.full_login(E["username"], E["email"], device=f"d{i}") for i in range(11)]
alive = [call("GET", "me/", token=t).status_code for t in tokens]
record("T-TOK-4", "PASS" if alive.count(200) == 10 and alive[0] == 401 else "FAIL", f"11 sign-ins -> first token {alive[0]}, alive {alive.count(200)}")

F = lib.make_user("frank")
User.objects.filter(username=F["username"]).update(is_active=False)
record("T-TOK-5", "PASS" if call("GET", "me/", token=F["token"]).status_code == 401 else "FAIL", "is_active=False -> next request")

mine = DeviceSession.objects.filter(user__username=E["username"]).first()
r = call("DELETE", f"sessions/{mine.id}/", token=B["token"])
record("T-TOK-6", "PASS" if r.status_code == 404 else "FAIL", f"B revokes E's device -> {r.status_code}")

# F1 (2026-11-30): the old DRF token app was removed (table dropped), so we can't make an old token any more.
# Instead: the app must not be installed, and a token shaped like an old one (40 hex characters) must be refused.
from django.apps import apps as _apps
old_app_installed = _apps.is_installed("rest_framework.authtoken")
old_shape_status = call("GET", "me/", token="0123456789abcdef0123456789abcdef01234567").status_code
record("T-TOK-7", "PASS" if not old_app_installed and old_shape_status == 401 else "FAIL",
       f"old DRF token app installed={old_app_installed}; old-shaped token -> {old_shape_status}")

# ── T-AUTH-14: delete account leaves nothing behind ──────────────────────────────────────
G = lib.make_user("gina")
other_device = lib.full_login(G["username"], G["email"], device="other-phone")
call("POST", "categories/create/", token=G["token"], json_body={"name": "Gina Cat"})
call("POST", "markets/create/", token=G["token"], json_body={"name": "Gina market"})
uid = User.objects.get(username=G["username"]).id
r = call("POST", "account/delete/", token=G["token"], json_body={"confirm": "DELETE", "password": lib.GOOD_PASSWORD})
from django.apps import apps
leftovers = {}
for model in apps.get_models():
    for field in model._meta.get_fields():
        if getattr(field, "many_to_one", False) and getattr(field, "related_model", None) is User:
            n = model.objects.filter(**{field.name + "_id": uid}).count()
            if n:
                leftovers[f"{model.__name__}.{field.name}"] = n
by_name = AuthEvent.objects.filter(username=G["username"]).count()
from axes.models import AccessAttempt
axes_rows = AccessAttempt.objects.filter(username=G["username"]).count()
other = call("GET", "me/", token=other_device)
record("T-AUTH-14", "PASS" if r.status_code == 200 and not leftovers and "account_deleted" in other.text else "FAIL",
       f"delete -> {r.status_code}; rows still pointing at the user id: {leftovers or 'none'}; audit rows kept by username (by design, 90 days): {by_name}; "
       f"axes rows: {axes_rows}; other device -> {other.status_code} {other.text[:60]}")
print("done")
