"""A-2 again, harder: 60 pre-connected sessions fire at the same instant (keep-alive, so no TCP setup jitter)."""
import threading, requests
import orm  # noqa
import lib
from lib import record
from inventory.models import EmailCode
from inventory.api_views import hash_secret

A = lib.make_user("race")


def run_round(n_threads=60):
    lib.clear_code_limits(A["username"])   # F7b: 6 rounds x 5 wrong codes would pause this user after round 2
    before = lib.count_emails_to(A["email"])
    r = lib.login_start(A["username"])
    challenge = r.json()["challenge_token"]
    code = lib.code_in(lib.wait_new_email(A["email"], before))
    wrong = f"{(int(code) + 1) % 1_000_000:06d}"
    sessions = []
    for i in range(n_threads):
        s = requests.Session()
        s.get(lib.BASE + "legal/terms/", headers={"X-Forwarded-For": lib.fake_ip()}, timeout=30)   # opens the connection
        sessions.append(s)
    gate = threading.Barrier(n_threads)
    out = [None] * n_threads

    def fire(i):
        guess = code if i == n_threads - 1 else wrong
        gate.wait()
        out[i] = sessions[i].post(lib.BASE + "login/verify/", json={"challenge_token": challenge, "code": guess},
                                  headers={"X-Forwarded-For": lib.fake_ip()}, timeout=60)

    threads = [threading.Thread(target=fire, args=(i,)) for i in range(n_threads)]
    [t.start() for t in threads]
    [t.join() for t in threads]
    evaluated = sum(1 for r in out if r is not None and "isn't right" in r.text)
    won = any(r is not None and r.status_code == 200 for r in out)
    # F2: every reply that really compared a code. After F2 a wrong guess can answer "Too many wrong codes"
    # (it read back attempts = 5), so counting only "isn't right" would undercount the comparisons.
    compared = sum(1 for r in out if r is not None and
                   ("isn't right" in r.text or "Too many wrong codes" in r.text or r.status_code == 200))
    row = EmailCode.objects.filter(challenge_hash=hash_secret(challenge)).first()
    return {"wrong_evaluated": evaluated, "compared": compared, "right_won": won, "attempts_in_db": row.attempts}


rounds = [run_round() for _ in range(6)]
worst = max(r["compared"] for r in rounds)
lost_updates = any(r["attempts_in_db"] < r["compared"] for r in rounds)
record("T-2FA-6b", "FAIL" if worst > 5 or lost_updates else "PASS",
       f"60 pre-connected parallel guesses x6 rounds -> {rounds}")
