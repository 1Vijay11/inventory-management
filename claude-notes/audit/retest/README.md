# Audit re-test scripts

Copies of the scripts used for the 2026-11-30 audit (`../03-findings-log.md`). They exist so that after each fix stage we can
re-run the same checks and see FAIL turn into PASS. They are **tooling, not app code**: nothing in the app imports them.

**They only ever touch the throwaway database `inventory_audit`** (fake users). `orm.py` refuses to run if the database name is
anything else.

## The files

| File | What it does |
|---|---|
| `audit_settings.py` | Imports the real settings, then swaps in the `inventory_audit` database, writes emails to `./emails/`, uses `./media/`, trusts 1 proxy hop (so scripts can pick a client IP with `X-Forwarded-For`). `DEBUG` is off unless `AUDIT_DEBUG=True`. |
| `audit_urls.py` | F5d: the real urls + two routes (`/api/_boom/`, `/api/_boom_plain/`) that crash on purpose, plus `/_boom_outside/`, so a test can prove what a 500 looks like. `audit_settings.py` points `ROOT_URLCONF` at it. |
| `create_db.py` | Creates the empty `inventory_audit` database (does nothing if it exists). |
| `orm.py` | Lets scripts use Django's ORM on the audit DB. Has the backend folder path written in (see "If the repo moves"). |
| `lib.py` | HTTP helper (`call`), `record` (writes PASS / FAIL / INFO to `results.jsonl`), email-reading helpers, `make_user`. Talks to `http://127.0.0.1:8001/api/`. F7b: `clear_code_limits(username)` deletes a test user's per-account limit rows (code emails, wrong codes, warning, pause, restart); `full_login`, `t_auth.new_challenge` and `t_race_strong.run_round` call it so the daily budgets don't stop the scripts. F9a: `make_user` signs up and enters the emailed verify code (`verify_signup`; the old `activate` opened the link). A test of the limits themselves calls it ONCE at its start. |
| `t_auth.py` | Sign-in, 2FA codes, password reset, signup, tokens (T-2FA-*, T-AUTH-*, T-TOK-*). F8 (2026-12-02): T-AUTH-7 clears alice's per-account counts first (T-2FA-9 uses up her 10 codes) and expects `code_required`. F8d: T-AUTH-5 now expects the same 201 reply as a new email. F9b: T-AUTH-11 = GET / HEAD on an old link shows the "no longer used" page and activates nothing. |
| `t_verify.py` | Stage 9: verify a new account's email with a code (T-VER-*). F9a: non-text signup fields, check order, signup → code → activated + signed in, wrong codes, unactivated sign-in, resend wording, budget. F8d: decoys answer like real codes (reset + code page), signup with an existing email = a new signup (T-AUTH-5 deep check), the owner's notice once a day, equal timing, parallel signups, cleanup. |
| `t_race_strong.py` | Parallel guessing of a code (T-2FA-6b). |
| `t_api.py` | Inputs, sales/stock races, files, rate limits, sync (T-IN-*, T-RACE-*, T-FILE-*, T-RL-*, T-AZ-*). |
| `t_google.py` | Google sign-in and linking (T-GOOG-*). Does not talk to Google; it plays the browser's part. F6 (2026-12-01): unique Google ids each run (no rebuild needed), T-GOOG-8 / 9 / 11 / 12 rewritten for the new design, new T-GOOG-9b (squatters that must NOT be replaced; F8b: its "no security row" case expects 200 = a new account, the old one kept), 13 (parallel exchange races), 14 (broken bodies), 15 (Connect Google through the exchange). Expect 16 PASS. |
| `t_volume.py` | One user with 20,000 products: timing and query counts (T-VOL-1). Records FAIL only because of the CSV export (B-7, waiting for the CSV rework); every other endpoint ≤ 17 queries. |
| `t_logscan.py` | F12, T-OPS-2: run LAST, after the others: `python t_logscan.py <server-log> [<app-log>]`. Looks for every password the scripts use (read from the scripts), every code in `emails/`, token-shaped strings and secret-named values. Start the audit server with its output sent to a file to have a server log. |
| `t_ops3.py` | F12, T-OPS-3: forces a crash inside signup with DEBUG on (in-process, no server needed) and checks the debug page shows `********`, never the typed password. The password is made at run time on purpose: the debug page shows SOURCE lines around each frame, so a password written in the test file would show up from the test's own code. |

The scripts create these next to themselves while running: `emails/`, `logs/`, `media/`, `results.jsonl`. They are scratch output,
safe to delete between runs (delete `results.jsonl` first if you want a clean list).

## How to run

Use the backend's own Python (its `venv`). All commands from `Inventory_management_django_backend/`.
`PowerShell` shown; the settings read `DATABASE_URL` from the backend `.env` by themselves.

1. **Make the empty database** (once): `python ..\claude-notes\audit\retest\create_db.py`
2. **Build its tables from the migrations:**
   ```
   $env:PYTHONPATH = "..\claude-notes\audit\retest"
   python manage.py migrate --settings=audit_settings
   python manage.py createcachetable --settings=audit_settings
   ```
   (`createcachetable` is needed too: the rate limits live in a database cache since A10a, and without it every signup answers 500.)
3. **Start the audit server** (second window, port 8001; the normal dev server on 8000 can keep running):
   ```
   $env:PYTHONPATH = "..\claude-notes\audit\retest"
   python manage.py runserver 8001 --noreload --settings=audit_settings
   ```
   For the debug-page check (T-OPS-3) start it with `$env:AUDIT_DEBUG = "True"` first.
   **Another port (F6):** `lib.py` reads `AUDIT_PORT` (default 8001). If an old audit server is still running with old code,
   start a second one (e.g. `runserver 8002 …`) and run the scripts with `$env:AUDIT_PORT = "8002"`.
4. **Run a script** (another window, from the `retest` folder): `python t_auth.py`, `python t_api.py`, `python t_race_strong.py`,
   `python t_google.py`, `python t_volume.py`. Each prints `[PASS|FAIL|INFO] T-xxx: detail` and appends the same to `results.jsonl`.
5. **Compare** with the table in `../03-findings-log.md`. A FAIL that the log lists as a known bug is expected until its fix task is done.

## Rebuild the throwaway database from scratch

Stop the audit server, then in `psql` (or pgAdmin): `DROP DATABASE inventory_audit;` — and repeat steps 1–2. Do this at the start
of every baseline / final re-test so old fake users and rate-limit rows don't change the result. After a task that adds a migration,
step 2 picks the new migration up automatically.

## Expected now (after Stage 12 = the final re-test, 2026-12-02)

Fresh audit DB: `t_auth` 31/31, `t_verify` 15/15, `t_google` 16/16, `t_race_strong` PASS, `t_api` 17 PASS + 3 INFO, only T-RL-2 FAIL
(accepted, B-6: the per-IP limit lets a parallel burst through); `t_volume` T-VOL-1 FAIL (CSV export only, B-7); `t_logscan` T-OPS-2 +
T-OPS-2b PASS; `t_ops3` PASS. Total 83 PASS + 3 INFO + those 2 FAILs. The server log shows ONE traceback: Django's own
`RequestDataTooBig` security log for T-IN-3's 3 MB body (the reply is a 400, the test passes).

F11 note: `t_google.py` T-GOOG-7 sets `gonly`'s `terms_version` straight in the database (no time, no history row). That's a
test shortcut, not an app path, so after a run exactly 1 accepted account has no `TermsAcceptance` row. If you ever re-run
migration 0041 on a NON-rebuilt audit DB, it stops on that account ("version but no accepted time"): rebuild instead.

## Expected baseline (before any fix)

FAIL list from `03-findings-log.md`: T-2FA-8, T-2FA-9, T-AUTH-4, 5, 6, 7, 11, 15, T-IN-1, T-IN-6, T-RACE-5, 7, 9, T-RL-2.
(Fix task F12 step 2 expects **all** of these to be PASS and every earlier PASS to stay PASS.)

## If the repo moves

Two files have a path written in: `orm.py` (`BACKEND = r"C:\StufForViv\..."`) and `create_db.py` (path to the backend `.env`).
Change those two lines; nothing else knows where the repo is.
