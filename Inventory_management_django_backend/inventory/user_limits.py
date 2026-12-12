"""
F7b (audit W6, finding A-3): limits per ACCOUNT on emailed codes, plus a warning and a pause.

The problem (tests T-2FA-8, T-2FA-9):
  Every limit was per IP address. Someone who knows a password could sign in from 15 different IPs and get 15 code
  emails sent to the owner and 75 guesses at the code, and nothing stopped them or told the owner loudly.

The fix (decisions U1-U13 in claude-notes/audit/06-fix-plan.md, "F7 REVISED"):
  1. Daily budgets of code emails per account (U2):
       - account codes (sign-in, resend, set password, delete account): 10 per 24 hours
       - password-reset codes: 5 per 24 hours, counted on their OWN. Anyone who knows an email address can ask for a
         reset code, so if resets shared the sign-in budget, a stranger could use it up and block the owner's sign-in.
  2. Wrong SIGN-IN codes (U3): the 3rd in 24 hours sends the owner a warning email, the 10th PAUSES code sign-in for
     24 hours. Only sign-in codes count: you only reach the sign-in code after typing the RIGHT password, so only
     someone who knows the password can cause a pause. (Wrong reset codes don't count: a stranger can make those.)
  3. A password reset or change restarts the counts and lifts the pause (U4, U5).

Everything is counted from AuthEvent rows (the security log, kept 90 days), so there's no new table.
Each count looks back to window_start() (24 hours ago, or the last restart, whichever is later).
"""
from datetime import timedelta

from django.conf import settings
from django.contrib.auth.models import User
from django.db import transaction
from django.utils import timezone

from .models import AuthEvent

# ── The numbers (decision D4, split by U2) ──────────────────────────────────────────────────────────────────
SIGN_IN_CODE_EMAILS_PER_DAY = 10   # sign-in + resend + set password + delete account, together
RESET_CODE_EMAILS_PER_DAY = 5      # password-reset codes, on their own
WARN_AFTER_WRONG_CODES = 3         # wrong sign-in codes before the warning email
PAUSE_AFTER_WRONG_CODES = 10       # wrong sign-in codes before code sign-in is paused

# ── The sentences the views send back (U7) ──────────────────────────────────────────────────────────────────
PAUSED_MESSAGE = "Sign-in is paused for your safety. Check your email, or reset your password."
TOO_MANY_SIGN_IN_CODES_MESSAGE = ("Too many sign-in codes were sent in the last 24 hours. "
                                  "Please try again later, or reset your password.")
TOO_MANY_CODES_MESSAGE = "Too many codes were sent in the last 24 hours. Please try again later."

# ── The AuthEvent rows this file counts or writes (the names in one place) ──────────────────────────────────
CODE_SENT = "code_sent"                     # an account code was emailed (metadata: purpose)
RESET_CODE_SENT = "reset_code_sent"         # a password-reset code was emailed
CODE_FAILED = "code_failed"                 # a wrong code (written by the views since A10c; metadata: purpose)
WARNING_SENT = "wrong_code_warning_sent"    # the "someone typed your password but not the code" email went out
PAUSED = "code_sign_in_paused"              # code sign-in paused (needs_attention = True)
RESUMED = "code_sign_in_resumed"            # counts restarted by a password reset / change (metadata: how, was_paused)


# ═══════════════════════════════════════════════════════════════
#  Counting
# ═══════════════════════════════════════════════════════════════

def window_start(user):
    """
    Where every count starts: 24 hours ago, OR the last restart (a password reset or change), whichever is LATER.
    Why the restart (U4): without it, the 10 wrong codes from before a reset would still be inside the 24 hours,
    so the owner's first typo after resetting would pause sign-in again.
    """
    one_day_ago = timezone.now() - timedelta(hours=24)

    # The newest restart in the last 24 hours (None if there wasn't one)
    last_restart = (AuthEvent.objects
                    .filter(user=user, event=RESUMED, created_at__gte=one_day_ago)
                    .order_by("-created_at")
                    .values_list("created_at", flat=True)
                    .first())

    if last_restart is None:
        return one_day_ago
    return last_restart   # it's inside the last 24 hours, so it's the later of the two


def code_emails_sent(user, purpose):
    """How many code emails of this budget were sent. "password_reset" has its own budget; every other purpose shares one."""
    if purpose == "password_reset":
        # A restart does NOT give the reset budget back: it's the budget a stranger can use, so it stays a plain 24 hours.
        one_day_ago = timezone.now() - timedelta(hours=24)
        return AuthEvent.objects.filter(user=user, event=RESET_CODE_SENT, created_at__gte=one_day_ago).count()

    return AuthEvent.objects.filter(user=user, event=CODE_SENT, created_at__gte=window_start(user)).count()


def wrong_sign_in_codes(user):
    """Wrong SIGN-IN codes since window_start. metadata__purpose looks inside the row's metadata ({"purpose": "login"})."""
    return AuthEvent.objects.filter(user=user, event=CODE_FAILED, metadata__purpose="login",
                                    created_at__gte=window_start(user)).count()


def is_code_sign_in_paused(user):
    """
    True if code sign-in is paused for this user: a pause row since window_start.
    A pause older than 24 hours is outside the window (it ended by itself), and a restart moves the window past it.
    """
    return AuthEvent.objects.filter(user=user, event=PAUSED, created_at__gte=window_start(user)).exists()


def warning_already_sent(user):
    """True if the warning email already went out in this window (it's sent once per window, not on every wrong code)."""
    return AuthEvent.objects.filter(user=user, event=WARNING_SENT, created_at__gte=window_start(user)).exists()


# ═══════════════════════════════════════════════════════════════
#  Called by the views
# ═══════════════════════════════════════════════════════════════

def reserve_code_email(request, user, purpose):
    """
    Call this BEFORE emailing a code.
      True  = there's room in today's budget. This email is counted NOW, so go ahead and send it.
      False = the budget is used up. Send nothing (the view replies "too many codes", or the decoy for forgot-password).
    purpose: "login" (also resend), "set_password", "delete_account" share one budget; "password_reset" has its own.
    """
    # Step 1: which budget?
    if purpose == "password_reset":
        budget = RESET_CODE_EMAILS_PER_DAY
        event = RESET_CODE_SENT
    else:
        budget = SIGN_IN_CODE_EMAILS_PER_DAY
        event = CODE_SENT

    with transaction.atomic():
        # Step 2: one request per user at a time from here (U8). Without the lock, 20 sign-ins arriving at the same
        # moment could all count "9" before any of them writes its row, and all 20 emails would go out.
        lock_user_row(user)

        # Step 3: is there room?
        if code_emails_sent(user, purpose) >= budget:
            return False

        # Step 4: count this email now, BEFORE it's sent (U10). Even if sending then fails, it was counted, so errors
        # can never be used to get extra emails.
        write_event(request, user, event, metadata={"purpose": purpose})

    return True


def after_wrong_sign_in_code(request, user):
    """
    Call this after a wrong SIGN-IN code (login_verify writes the "code_failed" row first, then calls this).
    The 3rd wrong code in the window sends a warning email (once). The 10th pauses code sign-in, flags the row for the
    admin (needs_attention) and emails the owner how to end the pause.
    Returns True if code sign-in is paused now (the view then sends the app back to the sign-in page).
    """
    send_warning = False
    send_pause = False

    with transaction.atomic():
        # Step 1: one request per user at a time from here (U8), so each email is decided by ONE request only,
        # even when several wrong codes arrive at the same moment.
        lock_user_row(user)

        # Step 2: already paused? Nothing more to decide (more wrong codes don't send more emails).
        if is_code_sign_in_paused(user):
            return True

        wrong_codes = wrong_sign_in_codes(user)

        # Step 3: the 10th → pause. (The pause email says everything the warning would, so no warning on top of it.)
        if wrong_codes >= PAUSE_AFTER_WRONG_CODES:
            write_event(request, user, PAUSED, metadata={"wrong_codes": wrong_codes}, needs_attention=True)
            send_pause = True

        # Step 4: the 3rd → the warning, once per window
        elif wrong_codes >= WARN_AFTER_WRONG_CODES and not warning_already_sent(user):
            write_event(request, user, WARNING_SENT, metadata={"wrong_codes": wrong_codes})
            send_warning = True

    # Step 5: send the email AFTER the lock is let go. Sending can take seconds, and nobody should wait on the lock for it.
    if send_pause:
        send_notice_in_background(
            user,
            f"Sign-in to your {settings.APP_NAME} account is paused",
            f"Someone typed your password correctly, but then entered the wrong sign-in code {PAUSE_AFTER_WRONG_CODES} "
            f"times in 24 hours, so signing in with your password is paused for 24 hours.\n\n"
            f"To end the pause now, reset your password: tap \"Forgot password?\" on the sign-in screen. "
            f"Changing your password under Account & security on a device that's still signed in ends it too. "
            f"Signing in with Google still works.",
        )
    if send_warning:
        send_notice_in_background(
            user,
            f"Someone tried to sign in to your {settings.APP_NAME} account",
            f"Someone typed your password correctly, but then entered the wrong sign-in code "
            f"{WARN_AFTER_WRONG_CODES} times. If that was you (a typo), you can ignore this email.",
        )

    return send_pause


def resume_code_sign_in(request, user, how):
    """
    After a successful password reset or change (U4, U5): lifts a pause and restarts the counts (account-code emails,
    wrong codes, the warning). how: "password_reset" or "password_change" (kept in the row for the admin).
    Written on EVERY reset / change, paused or not, so the counts always start fresh after a new password.
    """
    was_paused = is_code_sign_in_paused(user)
    write_event(request, user, RESUMED, metadata={"how": how, "was_paused": was_paused})


# ═══════════════════════════════════════════════════════════════
#  Small helpers
# ═══════════════════════════════════════════════════════════════

def lock_user_row(user):
    """
    Call inside transaction.atomic(). Locks this user's row in the auth_user table until the transaction ends:
    another request that calls this for the SAME user waits here until then. Requests for other users never wait.
    (The same idea as stock.py locking a product row.)
    """
    User.objects.select_for_update().filter(pk=user.pk).first()


def write_event(request, user, event, metadata=None, needs_attention=False):
    """Writes one AuthEvent row through api_views' log_auth_event, so it gets the same IP / app details as every other row."""
    # Imported HERE, not at the top of the file: api_views imports this file, so importing api_views at the top would be
    # a circle (each file waiting for the other to finish loading). Inside a function it runs later, when both are loaded.
    from .api_views import log_auth_event
    log_auth_event(request, event, user=user, metadata=metadata, needs_attention=needs_attention)


def send_notice_in_background(user, subject, message):
    """Sends a security notice email in a background thread (the A10f helper), so the reply isn't kept waiting."""
    from .api_views import send_in_background, send_account_notice_email   # imported here: same reason as write_event
    send_in_background(send_account_notice_email, user, subject, message)
