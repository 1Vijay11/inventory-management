"""
G-e: deleting rows we promised not to keep (and rows that are just dead weight), once a day, automatically.

Two ways it runs:
  1. By itself: DailyCleanupMiddleware (inventory/middleware.py) calls start_daily_cleanup_if_due() after requests.
     The first request after 24 hours starts it in a background thread. Free: no Render cron job needed.
  2. By hand: python manage.py cleanup_auth_rows (prints how many rows each step deleted).

Why it matters legally: the Privacy Policy says how long things are kept (audit log 90 days, etc.).
If nothing actually deletes them, the policy is wrong. This file is what makes it true.
"""
import logging
import threading
from datetime import timedelta

from axes.models import AccessAttempt, AccessLog
from django.conf import settings
from django.contrib.auth.models import User
from django.core.cache import cache
from django.db import connection
from django.utils import timezone

from inventory import account_rules   # F8e: the "never activated, never used" rule + deleting an account
from inventory.models import (
    AppLoginCode, AuthEvent, DecoyChallenge, DeletedAccountToken, EmailCode, LinkTicket, OAuthAttempt,
    ProcessedRequest,
)

logger = logging.getLogger(__name__)

# How long each kind of row is kept. These numbers go into the Privacy Policy, so change both together.
AUDIT_LOG_DAYS = 90            # AuthEvent: sign-ins, wrong passwords, lockouts... (security investigations)
PROCESSED_REQUEST_DAYS = 90    # copies of replies, so a change re-sent by a phone that was offline isn't saved twice
                               # (90 days: longer than any phone should stay offline with unsent changes)
AXES_LOG_DAYS = 90             # old axes sign-in rows (axes no longer writes new ones, see AXES_DISABLE_ACCESS_LOG)
AXES_ATTEMPT_DAYS = 1          # axes' wrong-password counters only matter for 15 minutes (the lockout time)
DELETED_TOKEN_DAYS = 31        # G26: a knox token dies after 30 days unused anyway, so after that a deleted account's
                               # device would get a plain "expired" 401 no matter what; the note is no use any more
UNACTIVATED_ACCOUNT_DAYS = 7   # F8e (D7, V12): an account whose email was never confirmed, that never signed in and holds
                               # nothing. Nobody proved the email, and it blocks that email + username for their real owner.


def delete_old_rows():
    """
    Deletes everything that's past its keep-by date. Returns a dict {what was deleted: how many rows},
    so the command can print it and the background run can log it.
    Safe to run any time, as often as you like.
    """
    now = timezone.now()
    a_day_ago = now - timedelta(days=1)   # a day of slack for expired codes, so nothing goes while someone is mid-sign-in
    counts = {}

    # .delete() returns (count, details); [0] is the count.

    # 1. The audit log
    counts["Audit log rows older than 90 days"] = AuthEvent.objects.filter(
        created_at__lt=now - timedelta(days=AUDIT_LOG_DAYS)).delete()[0]

    # 2. One-time codes, links, attempts and tickets that expired (they can never work again)
    counts["Expired email codes"] = EmailCode.objects.filter(expires_at__lt=a_day_ago).delete()[0]
    counts["Expired decoy challenges"] = DecoyChallenge.objects.filter(expires_at__lt=a_day_ago).delete()[0]   # F8d
    counts["Expired Google sign-in attempts"] = OAuthAttempt.objects.filter(expires_at__lt=a_day_ago).delete()[0]
    counts["Expired Google one-time codes"] = AppLoginCode.objects.filter(expires_at__lt=a_day_ago).delete()[0]
    counts["Expired link tickets"] = LinkTicket.objects.filter(expires_at__lt=a_day_ago).delete()[0]

    # 3. G-e: copies of replies used to stop duplicate saves (these were kept forever before)
    counts["Saved replies older than 90 days"] = ProcessedRequest.objects.filter(
        created_at__lt=now - timedelta(days=PROCESSED_REQUEST_DAYS)).delete()[0]

    # 4. G-e: django-axes' own tables
    counts["Old axes sign-in rows (90+ days)"] = AccessLog.objects.filter(
        attempt_time__lt=now - timedelta(days=AXES_LOG_DAYS)).delete()[0]
    counts["Old axes wrong-password counters (1+ day)"] = AccessAttempt.objects.filter(
        attempt_time__lt=now - timedelta(days=AXES_ATTEMPT_DAYS)).delete()[0]

    # 5. G26: notes about deleted accounts' sign-in keys
    counts["Deleted-account token notes older than 31 days"] = DeletedAccountToken.objects.filter(
        deleted_at__lt=now - timedelta(days=DELETED_TOKEN_DAYS)).delete()[0]

    # 6. F6y: rate-limit counts that have run out (the cache table). Django only removes these by itself when the table is
    #    "full", and settings now make "full" a million rows (so live counts are never thrown away), so they're swept here.
    #    The table isn't a Django model, hence plain SQL; quote_name puts the table name in quotes the database's way.
    cache_table = connection.ops.quote_name(settings.CACHES["default"]["LOCATION"])
    with connection.cursor() as cursor:
        cursor.execute(f"DELETE FROM {cache_table} WHERE expires < %s", [now])
        counts["Expired rate-limit counts"] = cursor.rowcount

    # 7. F8e (audit B-15): accounts that were never activated, are 7+ days old, never signed in and hold nothing.
    #    One query finds the candidates; each one is then checked with the SAME rule Google sign-in uses when it replaces
    #    such an account (account_rules.is_unused_unactivated_account), so the two can never disagree. An account with no
    #    security row isn't a candidate: we can't tell whether it was activated, so it's left alone.
    old_unactivated = User.objects.filter(
        security__activated=False,
        date_joined__lt=now - timedelta(days=UNACTIVATED_ACCOUNT_DAYS),
        last_login__isnull=True,
    )
    removed = 0
    for user in old_unactivated:
        if account_rules.is_unused_unactivated_account(user):
            account_rules.delete_user_account(user)
            removed += 1
    counts["Unactivated accounts older than 7 days"] = removed

    return counts


# ── The daily automatic run ──────────────────────────────────────────────────────────────────────────

# This process's own note of when it should next look. Checking it costs nothing (no database), so most
# requests stop right here. It's per process: Render may run 2+ processes, which is why step 2 below exists.
_next_check_at = None


def start_daily_cleanup_if_due():
    """
    Called after every request (DailyCleanupMiddleware). Starts delete_old_rows() in the background
    at most once a day, across ALL server processes.
    """
    global _next_check_at   # "global" = change the variable above, not make a new one inside this function
    now = timezone.now()

    # Step 1: this process checked less than an hour ago → nothing to do (the common case, no database query)
    if _next_check_at is not None and now < _next_check_at:
        return
    _next_check_at = now + timedelta(hours=1)

    # Step 2: has ANY process run it in the last 24 hours? cache.add only saves the key if it isn't there yet,
    # and says True only to the one that saved it. The key disappears after 24 hours, so the next day someone wins again.
    # (The cache is the database table from A10a, shared by every process.)
    if not cache.add("daily_cleanup_ran", now.isoformat(), timeout=24 * 60 * 60):
        return

    # Step 3: we won → clean up in a background thread, so this request's user isn't kept waiting
    threading.Thread(target=_run_cleanup_in_background, daemon=True).start()


def _run_cleanup_in_background():
    try:
        counts = delete_old_rows()
        total = sum(counts.values())
        logger.info(f"Daily clean-up finished: {total} old row(s) deleted. {counts}")
    except Exception as error:
        # Never crash the server over this. It tries again tomorrow (or run the command by hand).
        logger.warning(f"Daily clean-up failed: {error}")
    finally:
        connection.close()   # each thread gets its own database connection; close it so it isn't left open
