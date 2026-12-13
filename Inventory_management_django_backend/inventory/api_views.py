import csv                                     # CSV export
from decimal import Decimal                     # exact money maths (market mode)

from django.contrib.auth import authenticate
from django.contrib.auth.models import User
from django.contrib.auth.hashers import make_password   # F8d: hashes a password (the decoy signup's timing)
from django.db import transaction              # "all of these DB changes happen, or none of them"
from django.db import connection               # A10f: a background thread closes its own database connection
from django.db import IntegrityError           # F3c: the error the database raises when a rule (constraint) refuses a save
import threading                               # A10f: send some emails in the background
import logging                                 # A10j: log lines go through the secret-blanking filter (settings.LOGGING)

logger = logging.getLogger(__name__)           # A10j: one logger for this file; its name shows up as "inventory.api_views"
from django.db.models import Max, Prefetch
from django.http import HttpResponse, FileResponse, Http404   # K1: FileResponse sends a stored file back
from django.shortcuts import get_object_or_404
from django.utils import timezone

import base64
import urllib.parse
import requests                                                  # Django → Google's token service
from google.oauth2 import id_token as google_id_token            # checks Google's signed ID token
from google.auth.transport import requests as google_requests    # the "transport" google-auth uses to fetch Google's public keys
from django.http import HttpResponseRedirect
from django.views.decorators.debug import sensitive_variables   # F1: hides secrets on Django's error page

from rest_framework.decorators import api_view, permission_classes, authentication_classes
from rest_framework.decorators import throttle_classes          # A9e: rate limits per view
from rest_framework.throttling import UserRateThrottle, AnonRateThrottle   # A9e + A10a
from rest_framework.views import exception_handler                # A10a: DRF's normal error handling
from rest_framework.exceptions import Throttled, ParseError       # A10a: the error a rate limit raises; F5d: broken JSON
from .renderers import default_code_for_status                    # F5d: the `code` word for an HTTP status number
import io        # A9e: build the zip in memory
import json      # A9e: account.json
import zipfile   # A9e: the download is one .zip file
from rest_framework.permissions import IsAuthenticated, AllowAny, BasePermission   # A10g: BasePermission
from rest_framework.response import Response
import hmac   # compare_digest: compares two secrets safely (always takes the same time, so it leaks nothing)
from .idempotency import idempotent
from .one_time import use_attempt, use_once   # F2: the database counts tries / "works once", safe with parallel requests
from .stock import remove_stock, add_stock, add_to_snapshot   # F3a: the database changes stock, safe with parallel requests
from . import limits    # F5b: the size limits (the same numbers as the app's FieldLimits)
from . import readers   # F5a: checks one value from a request body; also the phone's times (read_sold_at...). Called as readers.read_xxx(...)
from . import user_limits   # F7b: per-account limits on emailed codes (daily budgets, warning, pause). Called as user_limits.xxx(...)
from . import account_rules   # F8: who an account is (username rules, Google usernames). Called as account_rules.xxx(...)
from . import field_values    # DATA-2: checks and merges custom field values. Called as field_values.xxx(...)
from .models import Product, Category, SubCategory, PatternFile, Market, Sale, SaleItem, StockSnapshot, MarketExpense, DeviceSession,EmailCode, SocialIdentity,AppLoginCode, OAuthAttempt, LinkTicket, AuthEvent
from .models import DecoyChallenge   # F8d: pretend code challenges (see the model)
from .models import TermsAcceptance   # F11: the history of every Terms acceptance (see the model)
from .serializers import ProductDetailSerializer, CategorySerializer, SubCategorySerializer, PatternFileSerializer
from .services import create_pattern_files, process_csv_upload
from .files import (   # K1/K2: upload checks, private addresses, serving + deleting stored files, the quota
    check_image_upload, check_pattern_upload, product_image_address, product_thumbnail_address, content_type_for,
    delete_product_files, quota_error, storage_used_bytes, STORAGE_QUOTA_BYTES,
)
from .media_processing import process_product_photo, process_pattern_file   # K2: compression
from .media_processing import process_logo   # DATA-4
from .files import logo_address              # DATA-4
from .permissions import HasAcceptedTerms   # A10g: accepted the current Terms? (also the default for every view)
from knox.models import AuthToken   # knox's token table (stores a hash, not the real token)
from .models import Product, Category, SubCategory, DeviceSession, UserSecurity, DeletedAccountToken   # G26

import hashlib    # sha256: turn a secret into a hash we can safely store
import secrets    # cryptographically strong random strings (code challenges, the 6-digit codes, Google tickets)
from datetime import timedelta

from django.conf import settings
from django.core.mail import send_mail
from django.http import JsonResponse                              # A10b: the lockout reply works for DRF AND plain views
from axes.handlers.proxy import AxesProxyHandler                  # A10b: "is this username + IP locked out?"
from rest_framework.throttling import BaseThrottle                # A10b: reuse DRF's "real IP" logic
from django.core.validators import validate_email
from django.core.exceptions import ValidationError
from django.contrib.auth.password_validation import validate_password   # A9: Django's password rules from settings
# ═══════════════════════════════════════════════════════════════
#  Auth — Login endpoint (token-based)
# ═══════════════════════════════════════════════════════════════
MAX_DEVICES_PER_USER = 10   # signing in on an 11th device signs out the oldest one

def get_user_security(user):
    """
    Returns this user's UserSecurity row, creating it if it doesn't exist yet.
    Signup and Google make the row together with the account. A user made another way (Django admin "add user",
    createsuperuser) has no row until the first time this runs; then it's made here, not activated.
    F8b (audit A-14, decision V8): this never crashes. email_key is unique, so it used to crash with a 500 when this user's
    email already belonged to ANOTHER account (test T-AUTH-15).
    """
    email_key = user.email.strip().lower() if user.email else None
    try:
        # get_or_create = "find the row for this user, or make one with these starting values"
        security, created = UserSecurity.objects.get_or_create(user=user, defaults={'email_key': email_key})
    except IntegrityError:
        # The database refused the email: another account already owns it. Make the row WITHOUT an email instead
        # (this account then can't be found by email), and flag it so the admin can sort it out by hand.
        log_auth_event(None, "email_clash", user=user, needs_attention=True)
        security, created = UserSecurity.objects.get_or_create(user=user, defaults={'email_key': None})
    return security

@sensitive_variables("raw_secret")   # F1: hidden on Django's error page
def hash_secret(raw_secret):
    """sha256 of a secret. The same secret always gives the same hash, but the hash can't be turned back into the secret."""
    return hashlib.sha256(raw_secret.encode()).hexdigest()

def hide_email(email):
    """'jayden@gmail.com' -> 'j•••@gmail.com', so replies can mention the address without showing all of it."""
    name, _, domain = email.partition("@")
    return f"{name[:1]}•••@{domain}"


def send_in_background(send_function, *args, **kwargs):
    """
    A10f: runs send_function(*args, **kwargs) in a background thread and returns straight away.
    Used where the reply time must NOT depend on whether an email was sent (forgot password, signup):
    sending a real email takes noticeably longer than sending none, which would hint that the account exists.
    A failure can't be shown to anyone (the reply already went out, and it's the same reply either way), so it's printed.
    """
    def run():
        try:
            send_function(*args, **kwargs)
        except Exception as error:
            logger.warning(f"Background email failed: {error}")
        finally:
            connection.close()   # each thread gets its own database connection; close it so it isn't left open

    threading.Thread(target=run, daemon=True).start()   # daemon: never stops the server from shutting down


CODE_LIFETIME_MINUTES = 10
MAX_CODE_ATTEMPTS = 5
MAX_CODE_EMAILS = 5        # per sign-in attempt
RESEND_WAIT_SECONDS = 60


def make_six_digit_code():
    """A random number from 000000 to 999999, as text. secrets = truly unpredictable (unlike random)."""
    return f"{secrets.randbelow(1_000_000):06d}"


@sensitive_variables("code")   # F1: hidden on Django's error page
def hash_code(code):
    """Hash the code TOGETHER with SECRET_KEY. Even with a copy of the database, nobody can try all
    million codes against the hash without also knowing the secret key."""
    return hash_secret(settings.SECRET_KEY + ":" + code)


@sensitive_variables("code", "subject")   # F1: hidden on Django's error page
def send_login_code_email(user, code, purpose="login"):
    """Emails a 6-digit code. purpose decides the wording: "login" (sign in), "verify_email" (a new account, F9a),
    "set_password", "password_reset" or "delete_account" (A9)."""
    if purpose == "verify_email":   # F9a: replaces the old activation link email
        subject = f"Your {settings.APP_NAME} code to verify your email: {code}"
        what_for = f"Welcome to {settings.APP_NAME}! Your code to verify your email is"
        warning = "Didn't sign up? You can ignore this email: the account can't be used without this code."
    elif purpose == "set_password":
        subject = f"Your {settings.APP_NAME} code to set a password: {code}"
        what_for = "Your code to set a password for your account is"
        warning = "If you didn't ask for this, you can ignore this email: nothing changes without the code."
    elif purpose == "delete_account":   # A9d
        subject = f"Your {settings.APP_NAME} code to DELETE your account: {code}"
        what_for = "Your code to permanently delete your account is"
        warning = "If you didn't ask to delete your account, don't share this code with anyone, and change your password."
    elif purpose == "password_reset":   # A9c
        subject = f"Your {settings.APP_NAME} password reset code: {code}"
        what_for = "Your code to reset your password is"
        warning = "If you didn't ask to reset your password, you can ignore this email: nothing changes without the code."
    else:
        subject = f"Your {settings.APP_NAME} sign-in code: {code}"
        what_for = "Your sign-in code is"
        warning = "If you didn't just try to sign in, someone may know your password. Please change it."

    send_mail(
        subject=subject,
        message=(
            f"Hi {user.username},\n\n"
            f"{what_for}: {code}\n\n"
            f"It expires in {CODE_LIFETIME_MINUTES} minutes.\n"
            f"{warning}"
        ),
        from_email=settings.DEFAULT_FROM_EMAIL,
        recipient_list=[user.email],
    )


@sensitive_variables("raw_challenge", "code")   # F1: hidden on Django's error page
def start_login_code(user, purpose="login", in_background=False):
    """Emails a fresh code and returns the raw challenge secret for the app.
    purpose: "login" (sign-in code), "verify_email" (F9a: proves a new account's email), "set_password" (A9: proves a
    Google-only user really owns the email), "password_reset" or "delete_account".
    in_background=True (A10f): the code is saved now, the email is sent in the background."""
    # Step 1: older unused codes of this kind for this user stop working
    EmailCode.objects.filter(user=user, purpose=purpose, used_at__isnull=True).delete()

    # Step 2: the two secrets
    raw_challenge = secrets.token_urlsafe(32)
    code = make_six_digit_code()

    # Step 3: save only their hashes
    now = timezone.now()
    EmailCode.objects.create(
        user=user,
        purpose=purpose,
        challenge_hash=hash_secret(raw_challenge),
        code_hash=hash_code(code),
        last_sent_at=now,
        expires_at=now + timedelta(minutes=CODE_LIFETIME_MINUTES),
    )

    # Step 4: email the code (the challenge goes back to the app in the reply, never by email)
    if in_background:
        send_in_background(send_login_code_email, user, code, purpose)
    else:
        send_login_code_email(user, code, purpose)
    return raw_challenge


@sensitive_variables("raw_challenge")   # F1: hidden on Django's error page
def find_open_login_code(raw_challenge, purposes):
    """
    The EmailCode row for this challenge, or None if it's unknown, used, expired or out of tries.
    purposes: the kinds of code this screen accepts, as a list, e.g. ["password_reset"].
    F9a: a list because the code page takes TWO kinds: ["login", "verify_email"] (a sign-in code, or the code that proves
    a new account's email). A code of any other kind is "not found", so a reset code can never sign anyone in.
    """
    row = (EmailCode.objects
           .filter(challenge_hash=hash_secret(raw_challenge), purpose__in=purposes)
           .select_related('user')
           .first())
    if row is None:
        return None
    if row.used_at is not None or row.expires_at < timezone.now() or row.attempts >= MAX_CODE_ATTEMPTS:
        return None
    return row


# ═══════════════════════════════════════════════════════════════
#  F8d (audit A-5): decoy challenges
#  When there's no real code to send (signup with an email that already has an account, forgot-password for an email
#  with no account), the reply still needs a challenge_token, or the missing token would give the secret away.
#  A decoy is a pretend challenge that answers EXACTLY like a real one on the code page: same sentences, same tries,
#  same resend waits, same expiry. It has no right code, so it can never verify anything.
#  The sentences below must stay word for word the same as the real ones in login_verify / login_resend / password_reset.
# ═══════════════════════════════════════════════════════════════

@sensitive_variables("raw_challenge")   # F1: hidden on Django's error page
def start_decoy_challenge(purpose):
    """
    Saves a new decoy (only its hash, like a real code) and returns the raw challenge for the reply. Sends nothing.
    purpose: the kind of real code it stands in for ("verify_email" or "password_reset"), see DecoyChallenge.purpose.
    """
    raw_challenge = secrets.token_urlsafe(32)        # the same length and look as a real challenge
    now = timezone.now()
    DecoyChallenge.objects.create(
        challenge_hash=hash_secret(raw_challenge),
        purpose=purpose,
        last_sent_at=now,
        expires_at=now + timedelta(minutes=CODE_LIFETIME_MINUTES),
    )
    return raw_challenge


@sensitive_variables("raw_challenge")   # F1: hidden on Django's error page
def find_open_decoy(raw_challenge, purposes):
    """
    The DecoyChallenge for this challenge, or None if it's unknown, expired or out of tries (the same rules as a real code).
    purposes: the same list the screen gives find_open_login_code, so a decoy is only found where a real code would be.
    """
    decoy = DecoyChallenge.objects.filter(challenge_hash=hash_secret(raw_challenge), purpose__in=purposes).first()
    if decoy is None:
        return None
    if decoy.expires_at < timezone.now() or decoy.attempts >= MAX_CODE_ATTEMPTS:
        return None
    return decoy


def decoy_wrong_code_reply(decoy, again_text):
    """
    What the code page says when a code is typed for a decoy: always "wrong", counting down like a real code.
    again_text: the end of the "start again" sentences, the same as the real view's:
      "Please sign in again."      (login/verify/)
      "Please ask for a new one."  (password/reset/)
    """
    # Step 1: use up a try, exactly like a real code (F2: the database counts, safe in parallel)
    if not use_attempt(DecoyChallenge, decoy.id, MAX_CODE_ATTEMPTS):
        return Response({"status": "start_again", "error": f"This code has expired. {again_text}"}, status=400)

    # Step 2: say how many tries are left. After the 5th: start again.
    decoy.refresh_from_db(fields=["attempts"])
    attempts_left = MAX_CODE_ATTEMPTS - decoy.attempts
    if attempts_left <= 0:
        return Response({"status": "start_again", "error": f"Too many wrong codes. {again_text}"}, status=400)
    return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)


def decoy_resend_reply(decoy):
    """'Resend code' for a decoy: the same waits and limits as login_resend, but nothing is emailed."""
    # Step 1: one email a minute
    seconds_since_last = (timezone.now() - decoy.last_sent_at).total_seconds()
    if seconds_since_last < RESEND_WAIT_SECONDS:
        wait = int(RESEND_WAIT_SECONDS - seconds_since_last) + 1
        return Response({"error": "Please wait before asking for another code.", "resend_in": wait}, status=429)

    # Step 2: at most MAX_CODE_EMAILS per sign-in
    if decoy.send_count >= MAX_CODE_EMAILS:
        return Response({"status": "start_again", "error": "Too many codes sent. Please sign in again later."}, status=429)

    # Step 3: a pretend new code: fresh 10 minutes, tries kept (exactly what a real resend does to its row)
    now = timezone.now()
    decoy.send_count += 1
    decoy.last_sent_at = now
    decoy.expires_at = now + timedelta(minutes=CODE_LIFETIME_MINUTES)
    decoy.save(update_fields=["send_count", "last_sent_at", "expires_at"])
    return Response({"resend_in": RESEND_WAIT_SECONDS})


def simple_page(title, message):
    """A tiny HTML page for the browser (the Google sign-in steps, the old activation link page). No template file needed."""
    html = (
        "<!DOCTYPE html><html><head><meta name='viewport' content='width=device-width, initial-scale=1'>"
        f"<title>{title}</title></head>"
        "<body style='font-family:sans-serif;max-width:420px;margin:60px auto;padding:0 20px;text-align:center;'>"
        f"<h2>{title}</h2><p>{message}</p></body></html>"
    )
    return HttpResponse(html)
@sensitive_variables("raw_token")   # F1: hidden on Django's error page
def create_device_token(request, user):
    """
    Every successful sign-in ends here (login and signup now, Google later), so the rules live in ONE place.
    Returns (token_row, raw_token), the same two things AuthToken.objects.create gives back.
    """
    # Step 0 (bug B-2, P1-prep): read the device's name and platform FIRST, as text. The app always sends text, but a
    # hand-made request could send a number or a list, and cutting a number with [:100] crashed with a 500 AFTER the token
    # below was already made. str() turns anything into text; [:100] / [:30] cut off anything too long.
    # Review fix (2026-12-12): NUL characters taken out too, because Postgres refuses them (it was still a 500 + orphan token)
    device_name = str(request.data.get('device_name') or '').replace('\x00', '')[:100]
    platform = str(request.data.get('platform') or '').replace('\x00', '')[:30]

    # Step 1: tidy up. Delete this user's tokens that have already expired (their DeviceSession rows go with them).
    AuthToken.objects.filter(user=user, expiry__lt=timezone.now()).delete()

    # Step 2: at most MAX_DEVICES_PER_USER devices. If full, sign out the OLDEST until there's room for this one.
    tokens = AuthToken.objects.filter(user=user).order_by('created')
    while tokens.count() >= MAX_DEVICES_PER_USER:
        tokens.first().delete()

    # Step 3: make the new token (knox only stores its hash)
    token_row, raw_token = AuthToken.objects.create(user=user)

    # Step 4: remember which device it is (the two values read in step 0)
    DeviceSession.objects.create(
        user=user,
        token=token_row,
        device_name=device_name,
        platform=platform,
    )

    # Step 5 (A10c): record the sign-in. last_login is Django's own field; knox doesn't set it, so we do.
    # (The admin dashboard will count "active users" from it.)
    user.last_login = timezone.now()
    user.save(update_fields=['last_login'])
    log_auth_event(request, "signed_in", user=user, metadata={
        "device_name": device_name,
        "platform": platform,
        "path": request.path,     # which sign-in it was: login/verify/, google/exchange/, google/link/confirm/
    })

    return token_row, raw_token
# ═══════════════════════════════════════════════════════════════
#  A10a: Rate limits
#  The numbers live in settings.py (REST_FRAMEWORK["DEFAULT_THROTTLE_RATES"]); these classes only give each group a name.
#  AnonRateThrottle = counted per IP address (for signed-out screens).
#  UserRateThrottle = counted per signed-in user. (AnonRateThrottle SKIPS signed-in users, so they need this one.)
# ═══════════════════════════════════════════════════════════════

class LoginThrottle(AnonRateThrottle):
    scope = "auth_login"

class CodeCheckThrottle(AnonRateThrottle):
    scope = "auth_code_check"

class CodeSendThrottle(AnonRateThrottle):
    scope = "auth_code_send"

class SignupThrottle(AnonRateThrottle):
    scope = "auth_signup"

class GoogleThrottle(AnonRateThrottle):
    scope = "auth_google"

class PasswordResetThrottle(AnonRateThrottle):
    scope = "auth_password_reset"

class SensitiveActionThrottle(UserRateThrottle):
    scope = "account_sensitive"

class ExportThrottle(UserRateThrottle):
    """At most 3 downloads a day per user (A9e)."""
    scope = "account_export"

class FileDownloadThrottle(UserRateThrottle):
    """K1: photo + pattern downloads, counted separately from the normal 1000/hour (see settings 'file_download')."""
    scope = "file_download"

class UploadThrottle(UserRateThrottle):
    """
    F10c: photo + pattern uploads, at most 200 an hour per user (see settings 'file_upload'). Each upload is compressed on
    the server (K2), which costs real CPU. Used TOGETHER with the normal UserRateThrottle, so uploads still count towards
    the 1000/hour as well (a view's @throttle_classes list replaces the default list, it doesn't add to it).
    """
    scope = "file_upload"


def is_throttled(request, throttle_class):
    """
    @throttle_classes only works on @api_view views. google_start and google_callback are plain
    Django views (they show a browser page), so they ask the same throttle class directly: same counts, same rates.
    """
    throttle = throttle_class()
    return not throttle.allow_request(request, None)


# F5d: the sentence for each error DRF raises by itself (DRF's own text is English for developers: "Invalid token.",
# "No Product matches the given query."). Every error reply is {"error": <sentence>, "code": <word>}.
DRF_ERROR_SENTENCES = {
    401: "Please sign in again.",
    403: "You don't have permission to do that.",
    404: "Not found.",
    405: "That kind of request isn't allowed here.",
    415: "The request must be sent as JSON.",
}


def api_exception_handler(exc, context):
    """
    Settings point DRF here for every error. DRF builds its normal reply first, then we put it into the one error shape
    {"error": "<sentence>", "code": "<word>"} (F5d), keeping any extra keys a reply already has.
    A reply that is already ours ({"error": ..., "status": ...}, e.g. terms_required, account_deleted) only gets its `code`
    from the renderer (inventory/renderers.py), so it is left alone here.
    """
    response = exception_handler(exc, context)
    if response is None:
        return None   # not an error DRF knows: Django's own 500 handling takes it (inventory/error_views.py)

    # The rate limit: DRF's {"detail": "Request was throttled..."} isn't the shape the app reads, so reword it.
    if isinstance(exc, Throttled):
        seconds = int(exc.wait or 60)
        if seconds < 60:
            wait_text = f"{seconds} seconds"
        else:
            minutes = (seconds + 59) // 60          # round up: 61 seconds -> 2 minutes
            wait_text = f"{minutes} minute" if minutes == 1 else f"{minutes} minutes"
        response.data = {
            "error": f"Too many attempts. Please wait {wait_text} and try again.",
            "resend_in": seconds,                   # same name the app already uses for its "wait" countdowns
            "code": "throttled",
        }
        return response

    # DRF's own plain {"detail": "..."} (no token, not found, wrong method, wrong content type, broken JSON)
    if isinstance(response.data, dict) and "detail" in response.data and "error" not in response.data:
        if isinstance(exc, ParseError):
            sentence = "The request body isn't valid JSON."
            code = "parse_error"
        else:
            # DRF's own text only if we have no sentence for this status. Never the model name from "No Product matches...".
            sentence = DRF_ERROR_SENTENCES.get(response.status_code, str(response.data["detail"]))
            code = default_code_for_status(response.status_code)
        response.data = {"error": sentence, "code": code}
        return response

    # Anything else that is not already our own shape (a list or a dict of field errors): wrap it, keep the original
    if not (isinstance(response.data, dict) and "error" in response.data):
        response.data = {"error": "That request wasn't valid.", "code": "invalid", "details": response.data}

    return response


# ═══════════════════════════════════════════════════════════════
#  A10g: Server-side terms check
# ═══════════════════════════════════════════════════════════════

# HasAcceptedTerms moved to inventory/permissions.py (2026-11-28), so settings can make it the DEFAULT for every view.


# ═══════════════════════════════════════════════════════════════
#  A10c: Audit log (AuthEvent)
# ═══════════════════════════════════════════════════════════════

FAILED_PASSWORDS_ALERT = 20    # this many wrong passwords on ONE username in 24 hours → a needs-attention notice


def log_auth_event(request, event, user=None, username="", metadata=None, needs_attention=False):
    """
    Saves one AuthEvent row. Called from every security-related spot in this file.
    Never raises: a problem writing the log must never stop someone signing in.
    NEVER pass passwords, codes, tokens or tickets in metadata.
    """
    try:
        if user is not None and not username:
            username = user.username
        AuthEvent.objects.create(
            user=user,
            username=(username or "")[:150],
            event=event,
            ip_address=get_client_ip(request) if request is not None else None,
            user_agent=(request.META.get('HTTP_USER_AGENT', '') if request is not None else '')[:300],
            metadata=metadata or {},
            needs_attention=needs_attention,
        )
    except Exception as error:
        logger.warning(f"Couldn't write auth event '{event}': {error}")


# ═══════════════════════════════════════════════════════════════
#  A10b: Lockouts (django-axes). The numbers are in settings.py (AXES_...).
# ═══════════════════════════════════════════════════════════════

def get_client_ip(request):
    """
    The visitor's real IP, worked out the SAME way as the rate limits (DRF + TRUSTED_PROXY_HOPS in .env),
    so a lockout and a rate limit always agree on who someone is. Settings point axes here.
    """
    return BaseThrottle().get_ident(request)


def lockout_response(request, *args, **kwargs):
    """The one lockout reply, used by our views AND by axes' middleware (AXES_LOCKOUT_CALLABLE)."""
    return JsonResponse({
        "status": "locked_out",
        "error": "Too many wrong passwords. For your security, please wait 15 minutes and try again.",
        "code": "locked_out",   # F5d: a plain JsonResponse (not DRF), so the renderer can't add this one
    }, status=429)


@sensitive_variables("password")   # F1: hidden on Django's error page
def check_password(request, username, password):
    """
    Every password check in the API goes through here. Returns (user, locked_out):
      (user, False)  right password
      (None, False)  wrong password (axes counts it)
      (None, True)   this username + IP is locked out: don't even look at the password
    Why request._request: DRF wraps Django's request in its own object. axes needs the ORIGINAL Django request,
    because its middleware looks at that one when deciding whether to send the lockout reply.
    """
    django_request = request._request

    # Step 1: already locked? Then stop here, even if the password happens to be right.
    if AxesProxyHandler.is_locked(django_request, credentials={"username": username}):
        return None, True

    # Step 2: the normal check. A wrong password is counted by axes automatically.
    user = authenticate(request=django_request, username=username, password=password)
    if user is not None:
        return user, False

    # ── Wrong password from here down ──
    # A10c: log it. (The account might not exist; then user stays None and only the typed username is kept.)
    account = User.objects.filter(username=username).first()
    log_auth_event(request, "password_failed", user=account, username=username or "", metadata={"path": request.path})

    # A10c: many failures on one username from ANY IPs (axes only counts per username + IP) → tell the admin, once
    one_day_ago = timezone.now() - timedelta(hours=24)
    failures_today = AuthEvent.objects.filter(event="password_failed", username=username or "",
                                              created_at__gte=one_day_ago).count()
    if failures_today == FAILED_PASSWORDS_ALERT:
        log_auth_event(request, "many_failed_passwords", user=account, username=username or "",
                       metadata={"failures_in_24h": failures_today}, needs_attention=True)

    # Step 3: that wrong password might have been the 5th one, which locks it right now
    if getattr(django_request, "axes_locked_out", False):
        log_auth_event(request, "locked_out", user=account, username=username or "", needs_attention=True)
        return None, True

    return None, False


def activate_account(request, secret):
    """
    GET (or HEAD) /api/activate/<secret>/   (opened from an OLD activation email, in a browser)
    F9b: activation links are gone; new accounts verify their email with a 6-digit code in the app (F9a). This page stays
    for a few months so people holding an old email get a clear message instead of an error page. It never looks at the
    secret or the database, so opening it (or a link scanner sending a HEAD request, audit A-8) can't change anything.
    Signing in from the app emails a code that activates the account.
    """
    return simple_page("This link is no longer used",
                       f"Open the {settings.APP_NAME} app and sign in: we'll email you a code to finish setting up your account.")


@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])  # no token needed — this IS the login
@throttle_classes([LoginThrottle])          # A10a
@sensitive_variables("password", "challenge")   # F1: hidden on Django's error page
def api_login(request):
    """
    POST /api/login/
    Body: {"username": "...", "password": "..."}     ("username" may hold the username OR the email, F8c)
    Right password → {"status": "code_required", "challenge_token", "email_hint", "resend_in", "verify_email"}: a 6-digit
    code is emailed, and login/verify/ gives the token. verify_email is True when the account isn't activated yet (F9a).
    """
    # Step 1: read credentials from the request body.
    # F8c: "username" may be a username OR an email. username_for_sign_in turns it into the account's real username, and
    # that one name is used for the password check, the lockout counter and the security log.
    username = account_rules.username_for_sign_in(request.data.get('username'))
    password = request.data.get('password')
    if not isinstance(password, str):
        password = ""   # F8c: a list or number here used to crash the password check with a 500; now it's just wrong

    # Step 2: verify the password (A10b: through check_password, so 5 wrong tries locks this username + IP)
    user, locked_out = check_password(request, username, password)
    if locked_out:
        return lockout_response(request)

    # Step 3: reject if credentials are wrong
    if user is None:
        return Response({'error': 'Invalid credentials'}, status=401)
    # Step 3b (F9a): right password. Which code to email?
    #   activated account     → a normal sign-in code ("login")
    #   not activated yet     → a "verify your email" code. The right code activates the account AND signs in, so someone
    #                           who signed up but never entered their code just signs in again to get a new one.
    #                           (Before F9a this was a 403 "check your email for the activation link".)
    # This comes AFTER the password check on purpose: someone without the password can't learn anything here.
    security = get_user_security(user)
    if security.activated:
        purpose = "login"
    else:
        purpose = "verify_email"

    # Step 4: email a 6-digit code. Still NO token: that comes from login/verify/.
    if not user.email:
        return Response({"error": "This account has no email address, so a sign-in code can't be sent."}, status=400)

    # Step 4b (F7b): this account's limits. Only reached with the RIGHT password, so someone without it learns nothing here.
    # A verify code shares the sign-in budget (decision X8).
    if user_limits.is_code_sign_in_paused(user):
        return Response({"status": "paused", "error": user_limits.PAUSED_MESSAGE}, status=429)
    if not user_limits.reserve_code_email(request, user, purpose):
        return Response({"status": "too_many_codes", "error": user_limits.TOO_MANY_SIGN_IN_CODES_MESSAGE}, status=429)

    try:
        challenge = start_login_code(user, purpose=purpose)
    except Exception as error:
        logger.warning(f"Sign-in code email failed for user {user.id}: {error}")
        return Response({"error": "Couldn't send your sign-in code. Please try again."}, status=503)

    # Step 5: tell the app to show the code screen. It keeps challenge_token in memory and sends it back with the code.
    # verify_email (F9a): True = this code also verifies the email of an account that isn't activated yet, so the code page
    # can say "Verify your email" instead of "Enter your code".
    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(user.email),
        "resend_in": RESEND_WAIT_SECONDS,
        "verify_email": purpose == "verify_email",
    })
@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
@throttle_classes([CodeCheckThrottle])          # A10a
@sensitive_variables("raw_challenge", "code", "raw_token")   # F1: hidden on Django's error page
def login_verify(request):
    """
    POST /api/login/verify/
    Body: {"challenge_token": "...", "code": "123456", "device_name": "...", "platform": "..."}
    Right code → the token (same reply shape as login used to give).
    F9a: the code may be a sign-in code OR a new account's "verify your email" code; a right verify code also activates
    the account. So after signing up, entering the code is all it takes: activated and signed in.
    """
    raw_challenge = (request.data.get('challenge_token') or '').strip()
    code = (request.data.get('code') or '').strip()

    # Step 1: find this sign-in attempt (unknown / used / expired / out of tries → start again)
    row = find_open_login_code(raw_challenge, ["login", "verify_email"])
    if row is None:
        # F8d: a decoy from signup (an email that already has an account) answers like a real code: wrong, tries counting down
        decoy = find_open_decoy(raw_challenge, ["login", "verify_email"])
        if decoy is not None:
            return decoy_wrong_code_reply(decoy, "Please sign in again.")
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 1b (F7b): sign-in paused for this account? Then a code that's still open can't be used either.
    if user_limits.is_code_sign_in_paused(row.user):
        return Response({"status": "start_again", "error": user_limits.PAUSED_MESSAGE}, status=429)

    # Step 2 (F2): use up a try BEFORE comparing. The database refuses once 5 tries are gone, even if many
    # guesses arrive at the same moment (a parallel request may have used the last try since Step 1).
    if not use_attempt(EmailCode, row.id, MAX_CODE_ATTEMPTS):
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 3: wrong code? Say how many tries are left (read back from the database: other requests may have used some too).
    if not hmac.compare_digest(row.code_hash, hash_code(code)):
        log_auth_event(request, "code_failed", user=row.user, metadata={"purpose": row.purpose})   # A10c
        # F7b: count it for this account: the 3rd wrong code in 24 hours emails a warning, the 10th pauses sign-in.
        # F9a (decision X7): only SIGN-IN codes. Those emails say "someone typed your password correctly", which is wrong
        # for a new account's verify code, and only the person who just created the account can be guessing it.
        # The 5 tries per code still apply to verify codes (Step 2 above).
        if row.purpose == "login":
            if user_limits.after_wrong_sign_in_code(request, row.user):
                return Response({"status": "start_again", "error": user_limits.PAUSED_MESSAGE}, status=429)
        row.refresh_from_db(fields=["attempts"])
        attempts_left = MAX_CODE_ATTEMPTS - row.attempts
        if attempts_left <= 0:
            return Response({"status": "start_again", "error": "Too many wrong codes. Please sign in again."}, status=400)
        return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)

    # Step 4 (F2): right code → use it up. Only ONE request can do this, so two right codes at once can't give two tokens.
    if not use_once(EmailCode, row.id):
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 4b (F9a): a "verify your email" code proves this person reads the account's inbox, so the account is activated
    # now (this replaces tapping the old activation link). Already activated meanwhile (e.g. by a password reset)? Then
    # there's nothing to change, and the code just signs in like a sign-in code.
    if row.purpose == "verify_email":
        security = get_user_security(row.user)
        if not security.activated:
            security.activated = True
            security.activated_at = timezone.now()
            security.save(update_fields=["activated", "activated_at"])
            log_auth_event(request, "account_activated", user=row.user, metadata={"how": "email_code"})   # A10c

    # Step 5: sign this device in
    token_row, raw_token = create_device_token(request, row.user)
    return Response({
        'token': raw_token,
        'expiry': token_row.expiry,
        'user_id': row.user.id,
        'username': row.user.username,
    })


@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
@throttle_classes([CodeSendThrottle])          # A10a
@sensitive_variables("raw_challenge", "code")   # F1: hidden on Django's error page
def login_resend(request):
    """
    POST /api/login/resend/
    Body: {"challenge_token": "..."}
    Emails a NEW code for the same sign-in attempt (the old code stops working).
    F9a: also for a new account's "verify your email" code (the same code page sends both).
    """
    raw_challenge = (request.data.get('challenge_token') or '').strip()

    # Step 1: same lookup as verify
    row = find_open_login_code(raw_challenge, ["login", "verify_email"])
    if row is None:
        # F8d: a decoy gets the same waits and limits as a real code, but nothing is emailed
        decoy = find_open_decoy(raw_challenge, ["login", "verify_email"])
        if decoy is not None:
            return decoy_resend_reply(decoy)
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 1b (F7b): sign-in paused for this account → no new code
    if user_limits.is_code_sign_in_paused(row.user):
        return Response({"status": "start_again", "error": user_limits.PAUSED_MESSAGE}, status=429)

    # Step 2: one email a minute
    seconds_since_last = (timezone.now() - row.last_sent_at).total_seconds()
    if seconds_since_last < RESEND_WAIT_SECONDS:
        wait = int(RESEND_WAIT_SECONDS - seconds_since_last) + 1
        return Response({"error": "Please wait before asking for another code.", "resend_in": wait}, status=429)

    # Step 3: at most MAX_CODE_EMAILS per sign-in
    if row.send_count >= MAX_CODE_EMAILS:
        return Response({"status": "start_again", "error": "Too many codes sent. Please sign in again later."}, status=429)

    # Step 3b (F7b): this account's daily budget of codes. No "start_again" here: the last code sent still works,
    # so the app stays on the code screen. F9a: row.purpose ("login" or "verify_email"), so the log says which it was
    # (both share the same budget).
    if not user_limits.reserve_code_email(request, row.user, row.purpose):
        return Response({"status": "too_many_codes", "error": user_limits.TOO_MANY_SIGN_IN_CODES_MESSAGE}, status=429)

    # Step 4: new code, fresh 10 minutes, tries KEPT (F7a, audit A-3). Wrong guesses used on the old code still count,
    # so one sign-in gets at most MAX_CODE_ATTEMPTS wrong guesses in total, however many times "Resend" is pressed.
    code = make_six_digit_code()
    now = timezone.now()
    row.code_hash = hash_code(code)
    row.send_count += 1
    row.last_sent_at = now
    row.expires_at = now + timedelta(minutes=CODE_LIFETIME_MINUTES)
    # Save ONLY the fields changed above. A plain save() would also write back the "attempts" number read in Step 1,
    # and undo a wrong guess that use_attempt counted in the meantime (a guess sent at the same instant as this resend).
    row.save(update_fields=["code_hash", "send_count", "last_sent_at", "expires_at"])

    try:
        # F9a: row.purpose, so a new account's resent code says "verify your email", not "sign-in code"
        send_login_code_email(row.user, code, row.purpose)
    except Exception as error:
        logger.warning(f"Resend sign-in code failed for user {row.user.id}: {error}")
        return Response({"error": "Couldn't send a new code. Please try again."}, status=503)

    return Response({"resend_in": RESEND_WAIT_SECONDS})
@api_view(['POST'])
@permission_classes([IsAuthenticated])   # you must send your token to log it out
def api_logout(request):
    """
    POST /api/logout/
    Signs out THIS phone only: deletes the token that came with this request.
    The user's other phones stay signed in.
    """
    # request.auth is the knox token row that matched the "Authorization: Token ..." header.
    # (It's None if someone is signed in with a browser session instead of a token, so check first.)
    if request.auth is not None:
        request.auth.delete()   # the token can never be used again
    log_auth_event(request, "logout", user=request.user)   # A10c

    return Response(status=204)   # 204 = "done, nothing to send back"


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def api_logout_all(request):
    """
    POST /api/logout-all/
    Body (optional): {"keep_current": true}
    Signs out EVERY device this user is signed in on (e.g. a phone was lost or stolen).
    A9: with "keep_current": true, the device asking stays signed in ("sign out all OTHER devices").
    """
    tokens = AuthToken.objects.filter(user=request.user)

    # A9: leave this device's own token alone?
    keep_current = request.data.get('keep_current') is True
    if keep_current and request.auth is not None:
        tokens = tokens.exclude(pk=request.auth.pk)

    # Count FIRST: .delete() returns a number that also includes the DeviceSession rows deleted along with
    # each token (CASCADE), so it would show double.
    signed_out = tokens.count()
    tokens.delete()
    log_auth_event(request, "logout_all", user=request.user,   # A10c
                   metadata={"signed_out_devices": signed_out, "kept_this_device": keep_current})

    return Response({"signed_out_devices": signed_out})

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def device_session_list(request):
    """
    GET /api/sessions/
    Lists the devices this user is signed in on, newest first.
    """
    sessions = (DeviceSession.objects
                .filter(user=request.user, token__expiry__gt=timezone.now())   # only tokens that still work
                .select_related('token')                                        # fetch the token in the same query
                .order_by('-created_at'))

    result = []
    for session in sessions:
        # Is this row the device that's asking right now? (request.auth = the token used for this request)
        is_this_device = request.auth is not None and session.token_id == request.auth.pk

        result.append({
            "id": session.id,
            "device_name": session.device_name or "Unknown device",
            "platform": session.platform,
            "signed_in_at": session.created_at,
            "expires_at": session.token.expiry,   # moves forward every time that device uses the app
            "is_this_device": is_this_device,
        })

    return Response(result)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def device_session_delete(request, session_id):
    """
    DELETE /api/sessions/<id>/
    Signs out ONE of this user's devices.
    """
    # user=request.user means you can only ever find (and sign out) your OWN devices: anyone else's id gives 404
    session = get_object_or_404(DeviceSession, id=session_id, user=request.user)

    device_name = session.device_name
    session.token.delete()   # the device can't use its token anymore; this row is deleted with it (CASCADE)
    log_auth_event(request, "device_signed_out", user=request.user, metadata={"device_name": device_name})   # A10c
    return Response(status=204)

OAUTH_ATTEMPT_MINUTES = 10
APP_CODE_SECONDS = 60          # tip: set to 300 while testing by hand in Postman, then back to 60
LINK_TICKET_MINUTES = 10       # A8: how long a "confirm" ticket works
MAX_LINK_PASSWORD_ATTEMPTS = 5 # A8: wrong passwords allowed on one "confirm" ticket


@sensitive_variables("raw_ticket")   # F1: hidden on Django's error page
def make_link_ticket(kind, google_sub="", google_email=""):
    """A8: makes a one-time LinkTicket and returns the RAW ticket (only its hash is saved).
    F6c: "confirm" is the only kind left (the "connect" kind and its user went with google/link-ticket/)."""
    raw_ticket = secrets.token_urlsafe(32)
    LinkTicket.objects.create(
        ticket_hash=hash_secret(raw_ticket),
        kind=kind,
        google_sub=google_sub,
        google_email=google_email,
        expires_at=timezone.now() + timedelta(minutes=LINK_TICKET_MINUTES),
    )
    return raw_ticket


@sensitive_variables("raw_ticket")   # F1: hidden on Django's error page
def find_open_link_ticket(raw_ticket, kind):
    """A8: the LinkTicket of this kind, or None if it's unknown, used, expired or out of tries."""
    # (F6c: no select_related('user') any more: a ticket no longer has a user)
    ticket = LinkTicket.objects.filter(ticket_hash=hash_secret(raw_ticket or ""), kind=kind).first()
    if ticket is None:
        return None
    if ticket.used_at is not None or ticket.expires_at < timezone.now() or ticket.attempts >= MAX_LINK_PASSWORD_ATTEMPTS:
        return None
    return ticket


def send_account_notice_email(user, subject, message):
    """A8: a short security notice ("Google was connected/disconnected"). A failure here never blocks the action."""
    if not user.email:
        return
    try:
        send_mail(
            subject=subject,
            message=f"Hi {user.username},\n\n{message}\n\nIf this wasn't you, change your password straight away.",
            from_email=settings.DEFAULT_FROM_EMAIL,
            recipient_list=[user.email],
        )
    except Exception as error:
        logger.warning(f"Account notice email failed for user {user.id}: {error}")


class AppSchemeRedirect(HttpResponseRedirect):
    """Django only allows redirects to http/https by default (a safety rule).
    This one allows our app's own scheme too, so the browser can hand control back to the app."""
    allowed_schemes = ['vividlyhooked']


def redirect_to_app(attempt, params):
    """Send the browser to vividlyhooked://auth/callback?<params> (the app catches it).
    Always adds two values from the attempt:
    - app_state: the app's own random value, handed back so the app knows the answer is for ITS sign-in.
    - state: only on Windows. WinUIEx (the Windows sign-in library) adds its own "state" to the start URL, and needs it
      back UNCHANGED: it's how the second copy of the app (opened by the browser) finds the copy that's waiting.
      If we change or drop it, the app just opens a new window and the sign-in never finishes."""
    params["app_state"] = attempt.app_state
    if attempt.windows_state:
        params["state"] = attempt.windows_state
    return AppSchemeRedirect(settings.APP_CALLBACK_URL + "?" + urllib.parse.urlencode(params))


@sensitive_variables("verifier")   # F1: hidden on Django's error page
def make_pkce_challenge(verifier):
    """PKCE 'fingerprint' of a verifier: base64url(sha256(verifier)) without '=' padding (the standard "S256" method).
    The verifier stays secret; the fingerprint can be shown to others. Later, whoever has the real verifier proves it was them."""
    digest = hashlib.sha256(verifier.encode()).digest()
    return base64.urlsafe_b64encode(digest).decode().rstrip("=")


def decide_google_account(request, google_sub, google_email):
    """
    F6b: decides who this Google account is. Called by google_exchange AFTER the app proved (PKCE) that it started this
    trip, so every account change happens for the app that asked for it (audit A-1). Returns (result, user):
       ("signed_in", user)     a known Google account (an account we already had)
       ("created", user)       F7c: a brand-new account was just made for this person (no "new sign-in" email for it)
       ("link_required", None) the email belongs to an existing account → its owner must type that password first (A8)
       ("try_again", None)     another request made the same account at the same moment (rare): ask to try again
    """
    # a. Seen this Google account before? Then it's that user. (Matched by Google's permanent id, NOT the email.)
    identity = SocialIdentity.objects.filter(provider="google", subject=google_sub).select_related('user').first()
    if identity is not None:
        return "signed_in", identity.user

    # b/c. Does an account already own this email? (F8b: the one email finder)
    account = account_rules.find_user_by_email(google_email)

    if account is not None and account_rules.is_unused_unactivated_account(account):
        # c. An account that was never activated or used holds this email (audit A-7). Google just proved THIS person owns
        #    the email, so the old empty account is deleted and they get their own account below (step d).
        old_user_id = account.id
        old_username = account.username
        account_rules.delete_user_account(account)
        log_auth_event(request, "squatter_replaced", username=old_username,
                       metadata={"deleted_user_id": old_user_id, "method": "google"}, needs_attention=True)
        # Look again: one account per email (F8b), so normally nobody is found now. But another request may have made an
        # account with this email in the meantime (two taps at the same moment). Anyone there → step b.
        account = account_rules.find_user_by_email(google_email)

    if account is not None:
        # (Two devices pressing "Continue with Google" at the same moment: step a found nothing, but by now the other
        #  request has made the account for THIS same Google account. Then it's simply that user. Found by the audit's
        #  race test: without this, 1 in 6 such races got "enter the password" for an account that has no password.)
        if SocialIdentity.objects.filter(user=account, provider="google", subject=google_sub).exists():
            return "signed_in", account

        # b. An activated account (or one we may not replace) owns this email: don't sign in. Its owner proves it's them by
        #    typing that account's password at google/link/confirm/ (A8, unchanged).
        return "link_required", None

    # d. New person → new account. No password (Google is how they sign in), already activated (Google proved the email).
    #    G-g: they have NOT agreed to anything yet. Tapping "Continue with Google" isn't ticking a box, so we don't record
    #    consent here. terms_version stays empty → /me/ says terms_ok: false → the app shows the Accept Terms page (A9f)
    #    with the same two boxes as the password signup, and terms/accept/ saves version + time + IP there.
    #    Until then, HasAcceptedTerms (A10g) keeps every inventory/market view closed to them.
    try:
        with transaction.atomic():
            # F8a: the username follows the same rules as a typed one (V4), e.g. 'jayden.b' from 'jayden.b@gmail.com'
            user = User.objects.create_user(username=account_rules.username_from_email(google_email), email=google_email)
            # (create_user with no password = "unusable password": nobody can sign in with a password until one is set)
            UserSecurity.objects.create(
                user=user,
                email_key=google_email.lower(),
                activated=True,
                activated_at=timezone.now(),
                terms_version="",              # G-g: not agreed yet (filled in by terms/accept/)
                confirmed_18_plus=False,       # G-g: not confirmed yet (filled in by terms/accept/)
            )
            SocialIdentity.objects.create(user=user, provider="google", subject=google_sub, email_at_link=google_email)
    except IntegrityError:
        # F6b: another request saved the same thing at the same moment (same Google account, same email, or two new people
        # whose emails give the same username). The database refused THIS one and nothing of it was saved.
        # Same idea as F5x: look again. Same Google account → the other request made it for this person: sign them in.
        identity = SocialIdentity.objects.filter(provider="google", subject=google_sub).select_related('user').first()
        if identity is not None:
            return "signed_in", identity.user
        # Anything else (a username taken a moment ago, ...): asking them to try again is enough.
        logger.warning("Google sign-up: another request saved the same email or username at the same moment. Asked to try again.")
        return "try_again", None

    log_auth_event(request, "signup", user=user, metadata={"method": "google"}, needs_attention=True)   # A10c
    return "created", user   # F7c: a new account, so google_exchange sends no "new sign-in" email

@sensitive_variables("state", "nonce", "google_verifier")   # F1: hidden on Django's error page
def google_start(request):
    """
    GET /api/google/start/?app_challenge=...&app_state=...
    Opened in the phone's browser by the app. Remembers this attempt, then sends the browser to Google.
    F6a: the same for signing in AND for connecting Google from Settings. The browser trip never says WHO it's for:
    google_exchange decides that later, once the app proves it started this trip. (An old "link_ticket" in the
    address is simply ignored: nothing reads it any more.)
    """
    # A10a: rate limit (plain Django view, so it asks the throttle directly)
    if is_throttled(request, GoogleThrottle):
        return simple_page("Too many attempts", "Please wait a minute, then try signing in with Google again.")

    app_challenge = request.GET.get('app_challenge', '')
    app_state = request.GET.get('app_state', '')
    # Windows only: WinUIEx adds its own "state" here. We don't read it, just keep it and hand it back (see redirect_to_app).
    windows_state = request.GET.get('state', '')

    # Step 1: quick sanity check of what the app sent (a PKCE fingerprint is 43 characters)
    if len(app_challenge) < 43 or len(app_challenge) > 128 or not app_state or len(app_state) > 128:
        return simple_page("Sign-in failed", "Something went wrong starting Google sign-in. Please try again from the app.")
    if len(windows_state) > 255:
        return simple_page("Sign-in failed", "Something went wrong starting Google sign-in. Please try again from the app.")

    # Step 2: our own secrets for this trip to Google
    state = secrets.token_urlsafe(32)
    nonce = secrets.token_urlsafe(32)
    google_verifier = secrets.token_urlsafe(64)

    # Step 3: remember the attempt (state only as a hash)
    OAuthAttempt.objects.create(
        state_hash=hash_secret(state),
        nonce=nonce,
        google_verifier=google_verifier,
        app_challenge=app_challenge,
        app_state=app_state,
        windows_state=windows_state,
        expires_at=timezone.now() + timedelta(minutes=OAUTH_ATTEMPT_MINUTES),
    )

    # Step 4: send the browser to Google's sign-in page
    params = {
        "client_id": settings.GOOGLE_CLIENT_ID,
        "redirect_uri": settings.GOOGLE_REDIRECT_URI,
        "response_type": "code",                  # "give me a one-time code I'll swap for the real answer"
        # G-f: only "openid email" = Google's permanent id for this person (sub) + their email (and whether Google
        # verified it). "profile" (name + photo) was dropped: nothing here ever used it, and the Privacy Policy
        # promises we only collect what we need. Smaller Google consent screen too.
        "scope": "openid email",
        "state": state,
        "nonce": nonce,
        "code_challenge": make_pkce_challenge(google_verifier),
        "code_challenge_method": "S256",
        "prompt": "select_account",               # always show the account picker
    }
    return HttpResponseRedirect("https://accounts.google.com/o/oauth2/v2/auth?" + urllib.parse.urlencode(params))


@sensitive_variables("state", "raw_code")   # F1: hidden on Django's error page
def google_callback(request):
    """
    GET /api/google/callback/?code=...&state=...   (Google sends the browser here)
    Checks everything Google sent, then hands the browser back to the app with a one-time code.
    F6a: this step only LEARNS which Google account it is. It never looks up, creates or links an account: anyone can
    open a start link in a browser, but only the app that started the trip holds the verifier for the exchange, and
    google_exchange is where every account decision happens (audit A-1, T-GOOG-8, T-GOOG-11).
    """
    # A10a: rate limit (plain Django view, so it asks the throttle directly)
    if is_throttled(request, GoogleThrottle):
        return simple_page("Too many attempts", "Please wait a minute, then try signing in with Google again.")

    # Step 1: find OUR attempt from the state Google sent back. Unknown / used / too old → stop here (no redirect anywhere).
    state = request.GET.get('state', '')
    attempt = OAuthAttempt.objects.filter(state_hash=hash_secret(state)).first()
    if attempt is None or attempt.used_at is not None or attempt.expires_at < timezone.now():
        return simple_page("Sign-in failed", "This sign-in has expired. Please try again from the app.")

    # Used up straight away: even if a later step fails, this attempt can't be replayed.
    # F2: the database decides, so if Google's redirect arrives twice at the same moment only ONE carries on.
    if not use_once(OAuthAttempt, attempt.id):
        return simple_page("Sign-in failed", "This sign-in has expired. Please try again from the app.")

    # Step 2: the user pressed Cancel on Google's page (or Google refused)
    if request.GET.get('error'):
        return redirect_to_app(attempt, {"error": "cancelled"})

    # Step 3: swap Google's code for Google's answer. The client SECRET is used here, on the server only.
    try:
        google_reply = requests.post("https://oauth2.googleapis.com/token", data={
            "code": request.GET.get('code', ''),
            "client_id": settings.GOOGLE_CLIENT_ID,
            "client_secret": settings.GOOGLE_CLIENT_SECRET,
            "redirect_uri": settings.GOOGLE_REDIRECT_URI,
            "grant_type": "authorization_code",
            "code_verifier": attempt.google_verifier,
        }, timeout=10)
    except requests.RequestException as error:
        logger.warning(f"Google token swap failed: {error}")
        return redirect_to_app(attempt, {"error": "failed"})

    if google_reply.status_code != 200:
        logger.warning(f"Google token swap refused: {google_reply.status_code} {google_reply.text[:200]}")
        return redirect_to_app(attempt, {"error": "failed"})

    # Step 4: check Google's ID token. The library checks: Google's signature, meant for OUR client id, not expired, issued by Google.
    try:
        info = google_id_token.verify_oauth2_token(
            google_reply.json().get("id_token", ""), google_requests.Request(), settings.GOOGLE_CLIENT_ID)
    except ValueError as error:
        logger.warning(f"Google ID token rejected: {error}")
        return redirect_to_app(attempt, {"error": "failed"})

    if info.get("nonce") != attempt.nonce:              # must be the token made for THIS attempt
        logger.warning("Google ID token nonce mismatch.")
        return redirect_to_app(attempt, {"error": "failed"})
    if not info.get("email_verified"):                  # Google must vouch for the email
        return redirect_to_app(attempt, {"error": "email_not_verified"})

    google_sub = info["sub"]
    google_email = info.get("email", "")
    # (Google's own access/refresh tokens are simply not kept: we never call Google APIs, so we don't store them.)

    # Step 5: a one-time code for the app that carries WHICH Google account came back (only its hash is saved).
    # It only works together with the app's PKCE verifier (A7c). No account is touched here (F6a).
    raw_code = secrets.token_urlsafe(32)
    AppLoginCode.objects.create(
        code_hash=hash_secret(raw_code),
        google_sub=google_sub,
        google_email=google_email,
        app_challenge=attempt.app_challenge,
        expires_at=timezone.now() + timedelta(seconds=APP_CODE_SECONDS),
    )
    return redirect_to_app(attempt, {"code": raw_code})

@api_view(['POST'])
# F6c: no @authentication_classes([]) any more: the normal token check runs, so a signed-in app's token (Settings →
# Connect Google) tells us WHO is connecting. A sign-in sends no token and stays allowed (AllowAny).
@permission_classes([AllowAny])
@throttle_classes([GoogleThrottle])          # A10a (per IP, signed-out requests; connect has its own limit below)
@sensitive_variables("raw_code", "verifier", "raw_token")   # F1: hidden on Django's error page
def google_exchange(request):
    """
    POST /api/google/exchange/
    Sign in:  {"code": "<one-time code>", "code_verifier": "<the app's secret>", "device_name": "...", "platform": "..."}
    Connect (F6c, signed in, with the app's token): the same + "intent": "connect", "password": "..."
    Right code + right verifier → THEN decide (F6b): a token (same reply shape as login_verify), or 409 link_required,
    or for connect {"status": "linked"}.
    """
    # Every failure gives the SAME plain message, so nobody can learn what exactly went wrong
    failed = Response({"error": "Google sign-in failed. Please try again."}, status=400)

    # F6b: the body must be a JSON object, and the two secrets must be text (a list body or a number used to crash: 500)
    data, problem = readers.body_as_dict(request)
    if problem is not None:
        return problem
    raw_code = data.get('code')
    verifier = data.get('code_verifier')
    if not isinstance(raw_code, str) or not isinstance(verifier, str):
        return failed
    raw_code = raw_code.strip()
    verifier = verifier.strip()

    # F6c: what the app wants. Left out = sign in. "connect" = Settings → Connect Google. Anything else is refused,
    # so a typo can never quietly turn a connect into a sign-in (which could make a second account).
    intent = data.get('intent', "")
    if intent != "" and intent != "connect":
        return failed

    # Step 1: find the one-time code by its hash. Unknown / used / older than 60 s → fail.
    row = AppLoginCode.objects.filter(code_hash=hash_secret(raw_code)).first()
    if row is None or row.used_at is not None or row.expires_at < timezone.now():
        return failed

    # Step 2: use it up FIRST: even if the verifier turns out wrong, this code can never be tried again.
    # F2: the database decides, so two exchanges of the same code at the same moment can't both get a token.
    if not use_once(AppLoginCode, row.id):
        return failed

    # Step 3: PKCE: the fingerprint of the verifier must match the one the app gave at the start
    if not verifier or not hmac.compare_digest(make_pkce_challenge(verifier), row.app_challenge):
        logger.warning("Google exchange: verifier didn't match the challenge.")
        return failed

    # (A code without a Google id or email can't be used: one saved before F6a, or Google sent no email.)
    if not row.google_sub or not row.google_email:
        return failed

    # Step 4a (F6c): Settings → Connect Google. Connects to the account whose token is on THIS request.
    if intent == "connect":
        return connect_google_from_settings(request, data, row.google_sub, row.google_email)

    # Step 4 (F6b): the app proved it started this trip. NOW decide who this Google account is.
    result, user = decide_google_account(request, row.google_sub, row.google_email)
    if result == "try_again":
        return failed

    # Step 4b (A8): the email already belongs to an account → don't sign in. Instead hand out a "confirm" ticket:
    # the app asks for that account's password, and google/link/confirm/ connects Google once the password is right.
    if result == "link_required":
        link_ticket = make_link_ticket("confirm", google_sub=row.google_sub, google_email=row.google_email)
        return Response({
            "status": "link_required",
            "error": "An account with this email already exists. Enter its password to connect Google to it.",
            "email_hint": hide_email(row.google_email),
            "link_ticket": link_ticket,
        }, status=409)   # 409 = "conflict": it clashes with an existing account

    # Step 5: signed in ("signed_in" = an account we already had, "created" = one made just now).
    # The same token maker as every other sign-in (10-device cap, DeviceSession row).
    token_row, raw_token = create_device_token(request, user)

    # Step 6 (F7c, audit A-16): tell the owner about a Google sign-in to an EXISTING account. A password sign-in already
    # emails a code every time, which works as a notice; a Google sign-in sent nothing. A brand-new account gets no email:
    # its owner is the person signing in right now.
    if result == "signed_in":
        send_google_sign_in_notice(user, token_row)

    return Response({
        'token': raw_token,
        'expiry': token_row.expiry,
        'user_id': user.id,
        'username': user.username,
    })


def send_google_sign_in_notice(user, token_row):
    """
    F7c: emails "New sign-in to your account" after a Google sign-in, naming the device.
    Sent in the background (A10f helper), so the sign-in reply isn't kept waiting for the email.
    Sent on EVERY Google sign-in (decision U11): a phone can't be recognised again reliably (thousands are called "Pixel 7").
    """
    # Step 1: the device name and type, read back from the DeviceSession row create_device_token just saved
    # (already cut to 100 / 30 characters there), instead of reading the request a second time.
    device = DeviceSession.objects.filter(token=token_row).first()
    where = "a device without a name"
    if device is not None and device.device_name:
        where = device.device_name
    if device is not None and device.platform:
        where = f"{where} ({device.platform})"

    # Step 2: the email (send_account_notice_email adds "If this wasn't you, change your password straight away.")
    send_in_background(
        send_account_notice_email,
        user,
        f"New sign-in to your {settings.APP_NAME} account",
        f"Someone signed in to your account with Google on {where}.\n\n"
        f"If that was you, you can ignore this email. If it wasn't, sign that device out in the app under "
        f"Account & security → Signed-in devices, and check your Google account's security.",
    )


@sensitive_variables("password")   # F1: hidden on Django's error page
def connect_google_from_settings(request, data, google_sub, google_email):
    """
    F6c: Settings → Connect Google. Called by google_exchange once the one-time code and the app's PKCE proof are good.
    Google is connected to the account whose TOKEN is on this request (request.user). Before F6c a "connect" ticket in
    the start URL said who it was for, and anyone could send that URL to someone else (audit A-1). Returns the reply.
    A wrong password answers 400, never 401: the app treats ANY 401 as "your sign-in has ended" and signs the user out.
    """
    user = request.user

    # Step 1: must be signed in (the app sends its token with this request)
    if not user.is_authenticated:
        return Response({"error": "Google sign-in failed. Please try again."}, status=400)

    # Step 2: the same limit the old google/link-ticket/ had (20 an hour per user, "account_sensitive").
    # GoogleThrottle on the view only counts signed-OUT requests, so a signed-in one needs this. (Asked directly, the
    # same way is_throttled does it, because only the connect half of this view should count against it.)
    throttle = SensitiveActionThrottle()
    if not throttle.allow_request(request, None):
        raise Throttled(wait=throttle.wait())   # → the usual 429 reply with "please wait …" (api_exception_handler)

    # Step 3: only one Google account per user. Checked before the password, so no password try is used up.
    if SocialIdentity.objects.filter(user=user, provider="google").exists():
        return Response({"status": "already_connected",
                         "error": "A Google account is already connected. Disconnect it first."}, status=400)

    # Step 4: re-check the password: a phone left unlocked shouldn't be enough to attach someone's Google to this account
    password = data.get('password')
    if not isinstance(password, str):
        password = ""
    user_ok, locked_out = check_password(request, user.username, password)   # A10b: axes counts a wrong one
    if locked_out:
        return lockout_response(request)
    if user_ok is None:
        return Response({"error": "That password isn't right."}, status=400)

    # Step 5: this Google account already belongs to SOMEONE ELSE: never move it
    if SocialIdentity.objects.filter(provider="google", subject=google_sub).exists():
        return Response({"status": "already_linked_elsewhere",
                         "error": f"That Google account is already connected to a different {settings.APP_NAME} account."},
                        status=400)

    # Step 6: connect it. If another request connected something at the same moment, the database rules (one Google
    # account per user, one user per Google account) refuse this one: ask to try again (it then hits step 3 or 5).
    try:
        with transaction.atomic():
            SocialIdentity.objects.create(user=user, provider="google", subject=google_sub, email_at_link=google_email)
    except IntegrityError:
        return Response({"error": "Couldn't connect Google. Please try again."}, status=400)

    log_auth_event(request, "google_linked", user=user, metadata={"google_email": google_email})   # A10c
    send_account_notice_email(user, f"Google was connected to your {settings.APP_NAME} account",
                              f"The Google account {google_email} can now be used to sign in to your account.")
    # The app is already signed in, so no new token: just say it worked.
    return Response({"status": "linked"})


@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
@throttle_classes([LoginThrottle])          # A10a
@sensitive_variables("raw_ticket", "password", "raw_token")   # F1: hidden on Django's error page
def google_link_confirm(request):
    """
    POST /api/google/link/confirm/     (A8: Google sign-in found an existing account with the same email)
    Body: {"link_ticket": "...", "password": "...", "device_name": "...", "platform": "..."}
    Right password for that account → Google is connected to it AND this device is signed in (token).
    Why no email code here: the person just proved they own the Google account with this email (Google checked),
    AND knows the account's password. That's already two proofs; a code would go to the same inbox.
    """
    raw_ticket = (request.data.get('link_ticket') or '').strip()
    password = request.data.get('password') or ''
    start_again = Response({"status": "start_again", "error": "This request has expired. Please sign in with Google again."}, status=400)

    # Step 1: find the waiting Google account (unknown / used / expired / 5 wrong passwords → start again)
    ticket = find_open_link_ticket(raw_ticket, "confirm")
    if ticket is None:
        return start_again

    # Step 2: the account that owns this email (F8b: the one email finder)
    account = account_rules.find_user_by_email(ticket.google_email)
    if account is None or not account.has_usable_password():
        return start_again

    # Step 3 (F2): use up one of the ticket's 5 password tries BEFORE checking the password (the database counts,
    # so 20 parallel guesses still only get 5 password checks between them)
    if not use_attempt(LinkTicket, ticket.id, MAX_LINK_PASSWORD_ATTEMPTS):
        return start_again

    # Review fix (2026-12-12): one Google account per user (models.py, one_identity_per_provider_per_user). If this account
    # already has a DIFFERENT Google account connected, connecting a second one would crash (500) on every try. Say why instead.
    if SocialIdentity.objects.filter(user=account, provider="google").exists():
        return Response({"status": "start_again",
                         "error": "This account already has a different Google account connected. Sign in with your "
                                  "password, and change it in Settings if you want to."}, status=400)

    # Step 3b: the account's password
    user_ok, locked_out = check_password(request, account.username, password)   # A10b
    if locked_out:
        return lockout_response(request)
    if user_ok is None:
        ticket.refresh_from_db(fields=["attempts"])   # other requests may have used tries too
        attempts_left = MAX_LINK_PASSWORD_ATTEMPTS - ticket.attempts
        if attempts_left <= 0:
            return Response({"status": "start_again", "error": "Too many wrong passwords. Please try again later."}, status=400)
        return Response({"error": "That password isn't right.", "attempts_left": attempts_left}, status=401)

    # Step 4: in the meantime, did this Google account get connected somewhere else? Then stop.
    if SocialIdentity.objects.filter(provider="google", subject=ticket.google_sub).exists():
        return start_again

    # Step 5: use up the ticket, connect it. Google proved the email, so the account counts as activated too.
    with transaction.atomic():
        # F2: claim the ticket FIRST (only one request can). Two right passwords at once → one connects, the other starts again.
        # Inside the transaction: if anything below fails, the claim is undone too and the ticket still works.
        if not use_once(LinkTicket, ticket.id):
            return start_again
        try:
            # Review fix: a savepoint, so a link made by another request at the same moment is a clean "start again", not a 500
            with transaction.atomic():
                SocialIdentity.objects.create(user=account, provider="google", subject=ticket.google_sub,
                                              email_at_link=ticket.google_email)
        except IntegrityError:
            transaction.set_rollback(True)   # undo the ticket claim too, like any other failure in this block
            return start_again
        security = get_user_security(account)
        if not security.activated:
            security.activated = True
            security.activated_at = timezone.now()
            security.save()

    send_account_notice_email(account, f"Google was connected to your {settings.APP_NAME} account",
                              f"The Google account {ticket.google_email} can now be used to sign in to your account.")
    log_auth_event(request, "google_linked", user=account, metadata={"google_email": ticket.google_email})   # A10c

    # Step 6: sign this device in (same token maker as every other sign-in)
    token_row, raw_token = create_device_token(request, account)
    return Response({
        'token': raw_token,
        'expiry': token_row.expiry,
        'user_id': account.id,
        'username': account.username,
    })


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("password")   # F1: hidden on Django's error page
def google_disconnect(request):
    """
    POST /api/google/disconnect/       (A8: Settings → Disconnect Google)
    Body: {"password": "..."}
    Refused if Google is the ONLY way into the account (no password yet): that would lock the user out.
    """
    user = request.user

    identity = SocialIdentity.objects.filter(user=user, provider="google").first()
    if identity is None:
        return Response({"error": "No Google account is connected."}, status=404)

    # Never remove the last way in
    if not user.has_usable_password():
        return Response({"error": "Google is the only way into this account. Set a password first."}, status=400)

    # Re-check the password (same reason as connecting)
    password = request.data.get('password') or ''
    user_ok, locked_out = check_password(request, user.username, password)   # A10b
    if locked_out:
        return lockout_response(request)
    if user_ok is None:
        return Response({"error": "That password isn't right."}, status=400)

    google_email = identity.email_at_link
    identity.delete()
    log_auth_event(request, "google_disconnected", user=user, metadata={"google_email": google_email})   # A10c
    send_account_notice_email(user, f"Google was disconnected from your {settings.APP_NAME} account",
                              f"The Google account {google_email} can no longer be used to sign in to your account.")
    return Response({"google_connected": False})


# ═══════════════════════════════════════════════════════════════
#  A9: passwords (change / set)
# ═══════════════════════════════════════════════════════════════

@sensitive_variables("new_password", "new_password_confirm")   # F1: hidden on Django's error page
def check_new_password(user, new_password, new_password_confirm):
    """A9: returns an error message, or None if the new password is fine.
    Uses Django's password rules from settings.AUTH_PASSWORD_VALIDATORS (not too like the username/email,
    at least 12 characters, a capital + lowercase + number + special character, not a common password),
    so the rules live in ONE place. A10e: signup uses it too."""
    if not new_password:
        return "Enter a new password."
    if new_password != new_password_confirm:
        return "The new passwords don't match."
    try:
        validate_password(new_password, user=user)
    except ValidationError as error:
        return " ".join(error.messages)   # e.g. "This password is too common."
    return None


def sign_out_other_devices(request, user):
    """A9: deletes every token of this user EXCEPT the one used for this request. Returns how many were signed out."""
    tokens = AuthToken.objects.filter(user=user)
    if request.auth is not None:
        tokens = tokens.exclude(pk=request.auth.pk)
    count = tokens.count()   # count first (delete() would also count the DeviceSession rows)
    tokens.delete()
    return count


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("current_password", "new_password")   # F1: hidden on Django's error page
def password_change(request):
    """
    POST /api/password/change/
    Body: {"current_password": "...", "new_password": "...", "new_password_confirm": "..."}
    Changes the password and signs out every OTHER device (if someone else knew the old password, they're out now).
    """
    user = request.user

    # Step 1: Google-only accounts have no password to change (they use "set a password")
    if not user.has_usable_password():
        return Response({"error": "This account doesn't have a password yet. Use 'Set a password' instead."}, status=400)

    # Step 2: prove it's you with the CURRENT password
    current_password = request.data.get('current_password') or ''
    user_ok, locked_out = check_password(request, user.username, current_password)   # A10b
    if locked_out:
        return lockout_response(request)
    if user_ok is None:
        return Response({"error": "Your current password isn't right."}, status=400)

    # Step 3: is the new one OK?
    new_password = request.data.get('new_password') or ''
    error = check_new_password(user, new_password, request.data.get('new_password_confirm') or '')
    if error:
        return Response({"error": error}, status=400)

    # Step 4: save it (Django stores only a hash), sign out the other devices, tell the user by email
    user.set_password(new_password)
    user.save()
    signed_out = sign_out_other_devices(request, user)
    log_auth_event(request, "password_changed", user=user, metadata={"signed_out_devices": signed_out})   # A10c
    # F7b (U5): a new password ends a pause and restarts the code counts, the same as a reset does
    user_limits.resume_code_sign_in(request, user, "password_change")
    send_account_notice_email(user, f"Your {settings.APP_NAME} password was changed",
                              "Your password was just changed, and your other devices were signed out.")

    return Response({"signed_out_devices": signed_out})


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("challenge")   # F1: hidden on Django's error page
def password_set_start(request):
    """
    POST /api/password/set/start/
    Google-only accounts: emails a 6-digit code first, to prove it's really the account owner (not just someone
    holding an unlocked phone). Reply: {"status": "code_required", "challenge_token", "email_hint", "resend_in"}
    """
    user = request.user

    if user.has_usable_password():
        return Response({"error": "This account already has a password. Use 'Change password' instead."}, status=400)
    if not user.email:
        return Response({"error": "This account has no email address, so a code can't be sent."}, status=400)

    # Basic limit: one email a minute (asking again makes a new code and cancels the old one)
    one_minute_ago = timezone.now() - timedelta(seconds=RESEND_WAIT_SECONDS)
    if EmailCode.objects.filter(user=user, purpose="set_password", used_at__isnull=True,
                                last_sent_at__gt=one_minute_ago).exists():
        return Response({"error": "Please wait a minute before asking for another code."}, status=429)

    # F7b: this account's daily budget of codes (shared with sign-in codes)
    if not user_limits.reserve_code_email(request, user, "set_password"):
        return Response({"status": "too_many_codes", "error": user_limits.TOO_MANY_CODES_MESSAGE}, status=429)

    try:
        challenge = start_login_code(user, purpose="set_password")
    except Exception as error:
        logger.warning(f"Set-password code email failed for user {user.id}: {error}")
        return Response({"error": "Couldn't send the code. Please try again."}, status=503)

    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(user.email),
        "resend_in": RESEND_WAIT_SECONDS,
    })


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("raw_challenge", "code", "new_password")   # F1: hidden on Django's error page
def password_set(request):
    """
    POST /api/password/set/
    Body: {"challenge_token": "...", "code": "123456", "new_password": "...", "new_password_confirm": "..."}
    Right code → the account gets a password (so it can also sign in with username/email + password,
    and Google can be disconnected).
    """
    user = request.user
    raw_challenge = (request.data.get('challenge_token') or '').strip()
    code = (request.data.get('code') or '').strip()

    if user.has_usable_password():
        return Response({"error": "This account already has a password."}, status=400)

    # Step 1: find the code (it must belong to THIS user)
    row = find_open_login_code(raw_challenge, ["set_password"])
    if row is None or row.user_id != user.id:
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)

    # Step 2: check the new password BEFORE the code, so a typo in the password doesn't use up a try
    new_password = request.data.get('new_password') or ''
    error = check_new_password(user, new_password, request.data.get('new_password_confirm') or '')
    if error:
        return Response({"error": error}, status=400)

    # Step 3 (F2): use up a try BEFORE comparing (same as login_verify: the database counts, safe in parallel)
    if not use_attempt(EmailCode, row.id, MAX_CODE_ATTEMPTS):
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)

    # Step 4: the code (same rules as the sign-in code: 5 tries)
    if not hmac.compare_digest(row.code_hash, hash_code(code)):
        log_auth_event(request, "code_failed", user=row.user, metadata={"purpose": row.purpose})   # A10c
        row.refresh_from_db(fields=["attempts"])
        attempts_left = MAX_CODE_ATTEMPTS - row.attempts
        if attempts_left <= 0:
            return Response({"status": "start_again", "error": "Too many wrong codes. Please ask for a new one."}, status=400)
        return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)

    # Step 5 (F2): use up the code (only one request can), then save the password and tell the user
    if not use_once(EmailCode, row.id):
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)
    user.set_password(new_password)
    user.save()
    log_auth_event(request, "password_set", user=user)   # A10c
    send_account_notice_email(user, f"A password was set for your {settings.APP_NAME} account",
                              "You can now also sign in with your username or email and this password.")

    return Response({"has_password": True})


@api_view(['POST'])
@authentication_classes([])          # signed out: that's the whole point of "forgot password"
@permission_classes([AllowAny])
@throttle_classes([PasswordResetThrottle])          # A10a
@sensitive_variables("challenge")   # F1: hidden on Django's error page
def password_forgot(request):
    """
    POST /api/password/forgot/        (A9c)
    Body: {"email": "..."}
    ALWAYS replies {"status": "sent_if_exists", "challenge_token": "...", "resend_in": 60}, whether or not the email has
    an account, so nobody can use this to find out who has an account. If there's no account, the challenge is a
    decoy challenge, and no email is sent. F8d: the decoy acts like a real code on the reset page (see DecoyChallenge).
    """
    # The decoy reply is built only when it's needed (each one saves a DecoyChallenge row), so it's a small function.
    def decoy():
        return Response({"status": "sent_if_exists", "challenge_token": start_decoy_challenge("password_reset"),
                         "resend_in": RESEND_WAIT_SECONDS})

    # Step 1: find the account (none, or no email on it → the decoy reply).
    # F8b: the one email finder. It also ignores spaces and capitals, and treats a value that isn't text as "no account"
    # (a list sent as the email used to crash this view with a 500).
    account = account_rules.find_user_by_email(request.data.get('email'))
    if account is None or not account.email:
        return decoy()

    # Step 2: basic limit: one email a minute per account (a decoy reply also hides that the limit was hit)
    one_minute_ago = timezone.now() - timedelta(seconds=RESEND_WAIT_SECONDS)
    if EmailCode.objects.filter(user=account, purpose="password_reset", used_at__isnull=True,
                                last_sent_at__gt=one_minute_ago).exists():
        return decoy()

    # Step 2b (F7b): this account's daily budget of RESET codes (5, its own budget: anyone who knows an email address can
    # ask, so it must never use up the sign-in budget). Used up → the decoy again: no email, and no hint.
    if not user_limits.reserve_code_email(request, account, "password_reset"):
        return decoy()

    # Step 3: email a reset code; the real challenge goes back to the app.
    # A10f: the email goes in the background, so this reply is as fast as the decoy one (no hint that the account exists).
    try:
        challenge = start_login_code(account, purpose="password_reset", in_background=True)
    except Exception as error:
        logger.warning(f"Password reset email failed for user {account.id}: {error}")
        return decoy()

    return Response({"status": "sent_if_exists", "challenge_token": challenge, "resend_in": RESEND_WAIT_SECONDS})


@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
@throttle_classes([CodeCheckThrottle])          # A10a
@sensitive_variables("raw_challenge", "code", "new_password")   # F1: hidden on Django's error page
def password_reset(request):
    """
    POST /api/password/reset/         (A9c)
    Body: {"challenge_token": "...", "code": "123456", "new_password": "...", "new_password_confirm": "..."}
    Right code → new password, and EVERY device is signed out (whoever might have had the old password is out).
    No token here: the user signs in normally afterwards (new password + sign-in code).
    """
    raw_challenge = (request.data.get('challenge_token') or '').strip()
    code = (request.data.get('code') or '').strip()

    # Step 1: find the code
    row = find_open_login_code(raw_challenge, ["password_reset"])
    if row is None:
        # F8d (decision X12): a decoy from forgot-password (an email with no account) answers like a real code: the new
        # password is checked first (as below), then the code is always wrong, with tries counting down.
        decoy = find_open_decoy(raw_challenge, ["password_reset"])
        if decoy is not None:
            # No account, so the rules get an empty unsaved User (only "too similar to your username/email" can differ)
            error = check_new_password(User(), request.data.get('new_password') or '',
                                       request.data.get('new_password_confirm') or '')
            if error:
                return Response({"error": error}, status=400)
            return decoy_wrong_code_reply(decoy, "Please ask for a new one.")
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)
    user = row.user

    # Step 2: check the new password BEFORE the code, so a typo in the password doesn't use up a try
    new_password = request.data.get('new_password') or ''
    error = check_new_password(user, new_password, request.data.get('new_password_confirm') or '')
    if error:
        return Response({"error": error}, status=400)

    # Step 3 (F2): use up a try BEFORE comparing (same as login_verify: the database counts, safe in parallel)
    if not use_attempt(EmailCode, row.id, MAX_CODE_ATTEMPTS):
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)

    # Step 4: the code (5 tries, like every other code)
    if not hmac.compare_digest(row.code_hash, hash_code(code)):
        log_auth_event(request, "code_failed", user=row.user, metadata={"purpose": row.purpose})   # A10c
        row.refresh_from_db(fields=["attempts"])
        attempts_left = MAX_CODE_ATTEMPTS - row.attempts
        if attempts_left <= 0:
            return Response({"status": "start_again", "error": "Too many wrong codes. Please ask for a new one."}, status=400)
        return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)

    # Step 5 (F2): use up the code (only one request can), then set the password and sign out EVERY device
    if not use_once(EmailCode, row.id):
        return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)
    user.set_password(new_password)
    user.save()
    AuthToken.objects.filter(user=user).delete()
    log_auth_event(request, "password_reset", user=user)   # A10c
    # F7b: a new password ends a pause and restarts the code counts (the old password is useless to whoever had it)
    user_limits.resume_code_sign_in(request, user, "password_reset")

    # The code proved they can read this email, so a not-yet-activated account counts as activated now
    security = get_user_security(user)
    if not security.activated:
        security.activated = True
        security.activated_at = timezone.now()
        security.save()

    send_account_notice_email(user, f"Your {settings.APP_NAME} password was reset",
                              "Your password was just reset, and every device was signed out.")

    return Response({"status": "password_reset"})


# ═══════════════════════════════════════════════════════════════
#  A9d: delete account (Google Play and Apple both require this)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("challenge")   # F1: hidden on Django's error page
def account_delete_start(request):
    """
    POST /api/account/delete/start/      (A9d, Google-only accounts)
    Accounts without a password prove it's them with an emailed code before deleting.
    """
    user = request.user

    if user.has_usable_password():
        return Response({"error": "This account has a password: confirm with that instead."}, status=400)
    if not user.email:
        return Response({"error": "This account has no email address, so a code can't be sent."}, status=400)

    one_minute_ago = timezone.now() - timedelta(seconds=RESEND_WAIT_SECONDS)
    if EmailCode.objects.filter(user=user, purpose="delete_account", used_at__isnull=True,
                                last_sent_at__gt=one_minute_ago).exists():
        return Response({"error": "Please wait a minute before asking for another code."}, status=429)

    # F7b: this account's daily budget of codes (shared with sign-in codes)
    if not user_limits.reserve_code_email(request, user, "delete_account"):
        return Response({"status": "too_many_codes", "error": user_limits.TOO_MANY_CODES_MESSAGE}, status=429)

    try:
        challenge = start_login_code(user, purpose="delete_account")
    except Exception as error:
        logger.warning(f"Delete-account code email failed for user {user.id}: {error}")
        return Response({"error": "Couldn't send the code. Please try again."}, status=503)

    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(user.email),
        "resend_in": RESEND_WAIT_SECONDS,
    })


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([SensitiveActionThrottle])          # A10a
@sensitive_variables("password", "raw_challenge", "code")   # F1: hidden on Django's error page
def account_delete(request):
    """
    POST /api/account/delete/          (A9d)
    Body: {"confirm": "DELETE", "password": "..."}                          (accounts with a password)
       or {"confirm": "DELETE", "challenge_token": "...", "code": "123456"}  (Google-only accounts)
    Deletes the account and everything in it, then emails a goodbye note.
    """
    user = request.user

    # Step 1: the typed confirmation, so a stray tap can never delete an account
    if (request.data.get('confirm') or '') != "DELETE":
        return Response({"error": "Type DELETE to confirm."}, status=400)

    # Step 2: prove it's really the owner
    if user.has_usable_password():
        password = request.data.get('password') or ''
        user_ok, locked_out = check_password(request, user.username, password)   # A10b
        if locked_out:
            return lockout_response(request)
        if user_ok is None:
            return Response({"error": "That password isn't right."}, status=400)
    else:
        raw_challenge = (request.data.get('challenge_token') or '').strip()
        code = (request.data.get('code') or '').strip()
        row = find_open_login_code(raw_challenge, ["delete_account"])
        if row is None or row.user_id != user.id:
            return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)
        # F2: use up a try BEFORE comparing (the database counts, safe in parallel)
        if not use_attempt(EmailCode, row.id, MAX_CODE_ATTEMPTS):
            return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)
        if not hmac.compare_digest(row.code_hash, hash_code(code)):
            log_auth_event(request, "code_failed", user=row.user, metadata={"purpose": row.purpose})   # A10c
            row.refresh_from_db(fields=["attempts"])
            attempts_left = MAX_CODE_ATTEMPTS - row.attempts
            if attempts_left <= 0:
                return Response({"status": "start_again", "error": "Too many wrong codes. Please ask for a new one."}, status=400)
            return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)
        # F2: right code → use it up (only one request can)
        if not use_once(EmailCode, row.id):
            return Response({"status": "start_again", "error": "This code has expired. Please ask for a new one."}, status=400)

    # Step 3: remember where to send the goodbye email (the user row is about to disappear)
    email = user.email
    username = user.username
    user_id = user.id

    # Step 4: delete everything. Logged FIRST: the row keeps the username after the user is gone (user becomes empty).
    log_auth_event(request, "account_deleted", user=user, metadata={"user_id": user_id}, needs_attention=True)   # A10c
    # G26: remember each device's token key BEFORE the tokens are deleted with the account, so the account's OTHER
    # devices get "account_deleted" (not just "invalid token") next time and wipe its data. No personal info is kept.
    for device_token in AuthToken.objects.filter(user=user):
        DeletedAccountToken.objects.create(token_key=device_token.token_key)
    account_rules.delete_user_account(user)   # F8e: moved to account_rules.py (the clean-up uses it too)
    logger.info(f"Account {user_id} was deleted at the owner's request.")   # a record that it happened (no personal details)

    # Step 5: goodbye email (a failure here doesn't matter: the account is already gone)
    if email:
        try:
            send_mail(
                subject=f"Your {settings.APP_NAME} account was deleted",
                message=(
                    f"Hi {username},\n\n"
                    f"Your {settings.APP_NAME} account and everything in it (products, photos, patterns, markets and sales) "
                    f"has been permanently deleted.\n\n"
                    f"If you didn't do this, please contact us straight away."
                ),
                from_email=settings.DEFAULT_FROM_EMAIL,
                recipient_list=[email],
            )
        except Exception as error:
            logger.warning(f"Goodbye email failed for deleted account {user_id}: {error}")

    return Response({"status": "deleted"})


# ═══════════════════════════════════════════════════════════════
#  A9e: Download my data (data only: JSON + CSV, no photo/pattern files)
# ═══════════════════════════════════════════════════════════════

def as_text(value):
    """Dates → '2026-11-22T23:05:00-07:00', nothing → '', everything else as it is. Keeps the CSV cells simple."""
    if value is None:
        return ""
    if hasattr(value, "isoformat"):
        return value.isoformat()
    return value


def add_csv_to_zip(zip_file, filename, header, rows):
    """Writes one CSV file (header row + data rows) into the zip."""
    text = io.StringIO()
    writer = csv.writer(text)
    writer.writerow(header)
    for row in rows:
        writer.writerow([as_text(cell) for cell in row])
    zip_file.writestr(filename, text.getvalue())


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@throttle_classes([ExportThrottle])
def account_export(request):
    """
    POST /api/account/export/          (A9e)
    Returns a .zip with everything this account stores, as JSON + CSV files anyone can open.
    Only rows that belong to request.user, like every other view. Photos and pattern FILES aren't included
    (their file names are listed), and neither are internal things like password hashes, tokens or codes.
    """
    user = request.user
    security = get_user_security(user)
    google = SocialIdentity.objects.filter(user=user, provider="google").first()
    devices = DeviceSession.objects.filter(user=user, token__expiry__gt=timezone.now()).order_by('created_at')

    products = (Product.objects.filter(user=user)
                .select_related('subCategory').prefetch_related('categories').order_by('sku'))
    markets = Market.objects.filter(user=user).order_by('started_at')

    # F11: every time this account agreed to the Terms, oldest first (decision Z6)
    terms_history = []
    for acceptance in TermsAcceptance.objects.filter(user=user).order_by('accepted_at', 'id'):
        terms_history.append({
            "version": acceptance.version,
            "accepted_at": as_text(acceptance.accepted_at),
            "from_ip": acceptance.ip_address,
            "confirmed_18_plus": acceptance.confirmed_18_plus,
            "how": acceptance.how,
        })

    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as zip_file:

        # 1. The account itself
        account = {
            "username": user.username,
            "email": user.email,
            "account_created": as_text(user.date_joined),
            "activated_at": as_text(security.activated_at),
            "terms_version_accepted": security.terms_version,
            "terms_accepted_at": as_text(security.terms_accepted_at),
            "terms_accepted_from_ip": security.terms_accepted_ip,
            "confirmed_18_plus": security.confirmed_18_plus,
            "terms_history": terms_history,   # F11: the 4 keys above are the LATEST acceptance; this is every one
            "has_password": user.has_usable_password(),
            "google_account": google.email_at_link if google else None,
            "signed_in_devices": [
                {"device_name": d.device_name, "platform": d.platform, "signed_in_at": as_text(d.created_at)}
                for d in devices
            ],
        }
        zip_file.writestr("account.json", json.dumps(account, indent=2))

        # 2. Inventory
        add_csv_to_zip(zip_file, "categories.csv", ["id", "name"],
                       [[c.id, c.name] for c in Category.objects.filter(user=user).order_by('name')])
        add_csv_to_zip(zip_file, "subcategories.csv", ["id", "name"],
                       [[s.id, s.name] for s in SubCategory.objects.filter(user=user).order_by('name')])

        # DATA-2: the account's product fields (built-in + custom), in form order
        product_fields = list(FieldDefinition.objects.filter(user=user).order_by('position', 'id'))
        add_csv_to_zip(zip_file, "fields.csv", ["id", "label", "built_in_key", "kind", "options", "enabled", "position"],
                       [[f.id, f.label, f.key, f.kind, "; ".join(f.choices), f.enabled, f.position] for f in product_fields])

        # DATA-2: one extra column per custom field, headed by its name, so the file reads like the product form
        custom_fields = []
        for field in product_fields:
            if not field.is_builtin:
                custom_fields.append(field)

        product_rows = []
        for p in products:
            category_names = "; ".join(c.name for c in p.categories.all())
            row = [
                p.id, p.sku, p.name, p.price, p.stock_quantity, p.discontinued,
                category_names, p.subCategory.name if p.subCategory else "",
                p.description, p.patternDescription, p.image.name if p.image else "",
                p.low_stock_level, p.cost, p.colour, p.size, p.created_at,
            ]
            for field in custom_fields:
                row.append(p.custom_values.get(str(field.id), ""))
            product_rows.append(row)
        product_header = ["id", "sku", "name", "price", "stock_quantity", "discontinued",
                          "categories", "subcategory", "description", "pattern_description", "photo_file",
                          "low_stock_level", "cost", "colour", "size", "created_at"]
        for field in custom_fields:
            product_header.append(field.label)
        add_csv_to_zip(zip_file, "products.csv", product_header, product_rows)

        add_csv_to_zip(zip_file, "pattern_files.csv", ["product_sku", "name", "link", "file", "added_at"],
                       [[pf.product.sku, pf.name, pf.url, pf.file.name if pf.file else "", pf.uploaded_at]
                        for pf in PatternFile.objects.filter(product__user=user).select_related('product').order_by('id')])

        # 3. Markets and everything inside them
        add_csv_to_zip(zip_file, "markets.csv", ["id", "name", "started_at", "ended_at", "is_active", "notes"],
                       [[m.id, m.name, m.started_at, m.ended_at, m.is_active, m.notes] for m in markets])

        add_csv_to_zip(zip_file, "sales.csv",
                       ["id", "market_id", "created_at", "payment_method", "customer_type",
                        "subtotal", "discount_amount", "tip_amount", "total"],
                       [[s.id, s.market_id, s.created_at, s.payment_method, s.customer_type,
                         s.subtotal, s.discount_amount, s.tip_amount, s.total]
                        for s in Sale.objects.filter(market__user=user).order_by('created_at')])

        add_csv_to_zip(zip_file, "sale_items.csv",
                       ["sale_id", "product_sku", "product_name", "unit_price", "unit_cost", "quantity", "line_total"],
                       [[i.sale_id, i.product_sku_snapshot, i.product_name_snapshot, i.unit_price_snapshot,
                         i.unit_cost_snapshot, i.quantity, i.line_total]
                        for i in SaleItem.objects.filter(sale__market__user=user).order_by('sale_id', 'id')])

        add_csv_to_zip(zip_file, "expenses.csv", ["market_id", "description", "amount", "created_at"],
                       [[e.market_id, e.description, e.amount, e.created_at]
                        for e in MarketExpense.objects.filter(market__user=user).order_by('created_at')])

        add_csv_to_zip(zip_file, "stock_snapshots.csv", ["market_id", "product_sku", "product_name", "stock_at_start"],
                       [[s.market_id, s.product_sku_snapshot, s.product_name_snapshot, s.stock_at_start]
                        for s in StockSnapshot.objects.filter(market__user=user).order_by('market_id', 'product_sku_snapshot')])

        # 4. A short note explaining the files
        zip_file.writestr("README.txt", (
            f"Your {settings.APP_NAME} data, downloaded {timezone.localtime().strftime('%Y-%m-%d %H:%M')}.\n\n"
            "account.json  - your account details\n"
            "*.csv         - your inventory, markets and sales (open with Excel, Google Sheets or Numbers)\n\n"
            "Product photos and pattern files are not included; their file names are listed in products.csv and pattern_files.csv.\n"
        ))

    log_auth_event(request, "data_exported", user=user)   # A10c
    file_name = f"{settings.APP_NAME}-data-{timezone.localdate().isoformat()}.zip"
    response = HttpResponse(buffer.getvalue(), content_type="application/zip")
    response['Content-Disposition'] = f'attachment; filename="{file_name}"'
    return response


# ═══════════════════════════════════════════════════════════════
#  A9f: Accept new Terms of Service / Privacy Policy
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def terms_accept(request):
    """
    POST /api/terms/accept/          (A9f)
    Body: {"terms_version": "2026-12-01", "accept_terms": true, "confirm_18_plus": true, "username": "my.shop"}
    Records that this user agreed to the CURRENT Terms + Privacy Policy (when we change them, we bump
    settings.TERMS_VERSION, /me/ starts saying terms_ok: false, and the app asks again).
    F8f: "username" is optional and only allowed the FIRST time (a brand-new Google account on "One last step"): the
    person picks their own username instead of keeping the one made from their email. Left out → the suggestion stays.
    """
    user = request.user

    # Step 1: both boxes must be ticked, exactly like signup (true, not just "something")
    if request.data.get('accept_terms') is not True:
        return Response({"error": "Please accept the Terms of Service and Privacy Policy."}, status=400)
    if request.data.get('confirm_18_plus') is not True:
        return Response({"error": f"You must be 18 or older to use {settings.APP_NAME}."}, status=400)

    # Step 2: the app must be agreeing to the version that's current RIGHT NOW.
    # (If we bumped the version while the screen was open, they haven't seen the newest one yet.)
    if request.data.get('terms_version') != settings.TERMS_VERSION:
        return Response({
            "error": "The terms were updated again. Please review the latest version.",
            "terms_version_required": settings.TERMS_VERSION,
        }, status=409)

    security = get_user_security(user)

    # Step 2b (F11, decision Z1): already agreed to THIS version (a double tap, or a retry after a lost reply)?
    # Then there's nothing new to record: say "accepted" like before, but don't add a second history row and don't move
    # the original time / IP (the first time is the real proof). This comes before the username step so a double tap on
    # "One last step" gets "accepted" instead of "your username can only be chosen when your account is created".
    if security.terms_version == settings.TERMS_VERSION:
        return Response({"status": "accepted"})

    # Step 3 (F8f, decisions C2 + C3): a username chosen on "One last step". Everything is checked BEFORE anything is saved,
    # so a bad username changes nothing (the terms stay not accepted and the person just fixes the name).
    new_username = None
    if "username" in request.data:
        # 3a. Only the first time. terms_version is empty only for a brand-new Google account (password signups agree at
        #     signup), so this can't be used to rename an account later.
        if security.terms_version != "":
            return Response({"error": "Your username can only be chosen when your account is created."}, status=400)
        # 3b. The same rules as signup (3-30 characters, letters / numbers / . _ -, starts with a letter or number)
        new_username, error = account_rules.check_username(request.data.get('username'))
        if error:
            return Response({"error": error}, status=400)
        # 3c. Taken by SOMEONE ELSE (ignoring capitals)? Their own suggestion in other capitals is fine.
        if User.objects.filter(username__iexact=new_username).exclude(id=user.id).exists():
            return Response({"error": "That username is already taken."}, status=400)

    # Step 4: save the username (if it changed) and the terms TOGETHER: both happen, or neither does.
    # The terms part remembers which version they agreed to, and when (this is our proof if it ever matters).
    old_username = user.username
    username_changed = new_username is not None and new_username != old_username

    # F11 (decision Z2): which kind of acceptance this is, for the history row. An empty version means this account has
    # never agreed (a new Google account, or one made in admin); otherwise they're agreeing to a NEWER version.
    if security.terms_version == "":
        how = "first_time"
    else:
        how = "re_accept"
    # Worked out once, so the security row and the history row record exactly the same moment and IP
    accepted_at = timezone.now()
    accepted_ip = get_client_ip(request)   # consent record: where they agreed from

    try:
        with transaction.atomic():
            if username_changed:
                user.username = new_username
                user.save(update_fields=['username'])
            security.terms_version = settings.TERMS_VERSION
            security.terms_accepted_at = accepted_at
            security.terms_accepted_ip = accepted_ip
            security.confirmed_18_plus = True
            security.save(update_fields=['terms_version', 'terms_accepted_at', 'terms_accepted_ip', 'confirmed_18_plus'])
            # F11: one new row in the history. Inside the same atomic block: if the username is refused below, this row
            # is not saved either.
            TermsAcceptance.objects.create(
                user=user,
                version=settings.TERMS_VERSION,
                accepted_at=accepted_at,
                ip_address=accepted_ip,
                confirmed_18_plus=True,
                how=how,
            )
    except IntegrityError:
        # F8f: someone else took the same username at the same moment (the database refuses the second one, F8a's index).
        # Nothing was saved; put the old name back on this object too.
        user.username = old_username
        return Response({"error": "That username is already taken."}, status=400)

    if username_changed:
        log_auth_event(request, "username_chosen", user=user, metadata={"from": old_username, "to": new_username})   # F8f (C5)
    log_auth_event(request, "terms_accepted", user=user, metadata={"terms_version": settings.TERMS_VERSION})   # A10c

    return Response({"status": "accepted"})


# ═══════════════════════════════════════════════════════════════
#  Inventory — Product endpoints
# ═══════════════════════════════════════════════════════════════


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def product_list(request):
    """
    GET /api/products/
    Returns EVERY product with all its details as one flat list.
    The app builds its own subcategory groups and totals from this.
    """
    products = (
        Product.objects
        .filter(user=request.user)
        .select_related('subCategory')   # one JOIN instead of one query per product
        .prefetch_related(
            'categories',                # one extra query for ALL products' categories
            Prefetch('patterns', queryset=PatternFile.objects.order_by('id')),  # same, in a fixed order
        )
        .order_by('id')                  # fixed order, so the app can compare old vs new
    )
    serializer = ProductDetailSerializer(products, many=True)
    return Response({"products": serializer.data})

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def product_detail(request, product_id):
    """
    GET /api/products/<product_id>/
    Returns full product detail — same shape as create/update product responses.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def category_list(request):
    """
    GET /api/categories/
    Returns: [{"id": 1, "name": "Yarn"}, ...]
    """
    categories = Category.objects.filter(user=request.user)
    return Response([{"id": c.id, "name": c.name} for c in categories])


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def subcategory_list(request):
    """
    GET /api/subcategories/
    Returns: [{"id": 1, "name": "Hats"}, ...]
    """
    subcategories = SubCategory.objects.filter(user=request.user)
    return Response([{"id": s.id, "name": s.name} for s in subcategories])

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def change_stock(request, product_id):
    """
    POST /api/products/<product_id>/change-stock/
    Body: {"action": "add"} or {"action": "minus"}

    Updates stock by 1. If a market is active and adding stock,
    also increments that product's snapshot so start-of-market counts stay accurate.

    Returns the updated values so C# can confirm its local state matches.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # F5b: only "add" and "minus" mean something. An unknown action used to answer 200 and do nothing (audit B-8).
    action = data.get("action")
    if action != "add" and action != "minus":
        return Response({"error": 'Action must be "add" or "minus".'}, status=400)

    active_market = Market.objects.filter(user=request.user, is_active=True).first()

    # F3a: the database does the +1 / -1 (stock.py), so parallel taps from two devices are never lost.
    # The product row itself is never saved here: that would write every column back and could undo a parallel edit.
    if action == "add":
        with transaction.atomic():   # stock and snapshot change together, or not at all
            new_stock = add_stock(product.id, 1)
            if active_market:
                add_to_snapshot(active_market.id, product, 1)
    elif action == "minus":
        new_stock, was_clamped = remove_stock(product.id, 1)
        if was_clamped:
            # Stock was already 0, so nothing changed (it can't go below 0). Same reply as before.
            return Response({"error": "Cannot go below 0"}, status=400)

    # Only for the reply below (total_value uses it). Never saved.
    product.stock_quantity = new_stock

    # Return updated values so C# can confirm its local state
    subcategory_stock = None
    subcategory_total_value = None
    subcategory_id = None
    if product.subCategory:
        subcategory_stock = product.subCategory.total_stock
        subcategory_total_value = float(product.subCategory.total_value)
        subcategory_id = product.subCategory.id    

    return Response({
        "stock": product.stock_quantity,
        "total_value": float(product.total_value),
        "subcategory_stock": subcategory_stock,
        "subcategory_total_value": subcategory_total_value,
        "subcategory_id": subcategory_id,   
    })
@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def edit_category(request, category_id):
    """
    PUT /api/categories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 3, "name": "New Name"}

    Rules:
    - Name is 3 to 100 characters (spaces before and after are not saved)
    - Case insensitive duplicate check (excluding self)
    - The name is saved exactly as typed: no title-casing (user's decision, F5b P1)
    """
    category = get_object_or_404(Category, id=category_id, user=request.user)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    new_name, problem = readers.read_text(data.get("name"), "Category name", limits.CATEGORY_NAME_MIN, limits.CATEGORY_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)
    if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=category_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    category.name = new_name
    try:   # F5x: another rename to the same name may have just won; the database refuses ours: same 400 as the check above
        with transaction.atomic():
            category.save()
    except IntegrityError:
        if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=category_id).exists():
            return Response({"error": f'"{new_name}" already exists.'}, status=400)
        raise
    return Response({"id": category.id, "name": category.name})


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def edit_subcategory(request, subcategory_id):
    """
    PUT /api/subcategories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 1, "name": "New Name"}
    """
    sub = get_object_or_404(SubCategory, id=subcategory_id, user=request.user)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # Same rules as a category: 3 to 100 characters, saved exactly as typed (no title-casing, F5b P1)
    new_name, problem = readers.read_text(data.get("name"), "Subcategory name", limits.CATEGORY_NAME_MIN, limits.CATEGORY_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)
    if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=subcategory_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    sub.name = new_name
    try:   # F5x: same idea as edit_category above
        with transaction.atomic():
            sub.save()
    except IntegrityError:
        if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=subcategory_id).exists():
            return Response({"error": f'"{new_name}" already exists.'}, status=400)
        raise
    return Response({"id": sub.id, "name": sub.name})
# ═══════════════════════════════════════════════════════════════
#  Create Product
# ═══════════════════════════════════════════════════════════════

def sku_taken_response(user, sku):
    """
    The 400 for "that SKU is already used by one of this user's products" (used by create + update).
    DATA-1: no "Next available" any more. The app works that out from its own cache (SkuRules.SuggestNext), because SKUs are
    text now and only the app knows how to continue "sku00001" (backend rule: the server only gives data).
    (user is unused now; kept so the 3 callers stay the same.)
    """
    return Response({"error": f"SKU {sku} is already taken."}, status=400)


def read_product_extra_fields(data):
    """
    DATA-2: reads the built-in fields a person types in (low stock level, cost, colour, size) for create AND update.
    Only the fields that were SENT are in the answer, so an update leaves the others alone.
    null (or "" for colour / size) empties a field. Returns (values, None) or (None, problem).
    """
    values = {}

    if 'low_stock_level' in data:
        if data.get('low_stock_level') is None:
            values['low_stock_level'] = None   # empty = use the account's low-stock default
        else:
            level, problem = readers.read_whole_number(data.get('low_stock_level'), "Low stock level",
                                                       limits.LOW_STOCK_MIN, limits.LOW_STOCK_MAX)
            if problem is not None:
                return None, problem
            values['low_stock_level'] = level

    if 'cost' in data:
        if data.get('cost') is None:
            values['cost'] = None
        else:
            cost, problem = readers.read_money(data.get('cost'), "Cost", limits.COST_MIN, limits.COST_MAX)
            if problem is not None:
                return None, problem
            values['cost'] = cost

    if 'colour' in data:
        colour, problem = readers.read_text(data.get('colour'), "Colour", 0, limits.COLOUR_SIZE_MAX)   # null counts as ""
        if problem is not None:
            return None, problem
        values['colour'] = colour

    if 'size' in data:
        size, problem = readers.read_text(data.get('size'), "Size", 0, limits.COLOUR_SIZE_MAX)
        if problem is not None:
            return None, problem
        values['size'] = size

    return values, None


def log_ignored_custom_values(which_product, ignored_ids):
    """
    DATA-2 (D7): values sent for custom fields this account no longer has (deleted while an edit waited offline) are
    skipped, never refused. Write it down so it can be found later. Only the ids, never the values (they're the person's data).
    """
    if len(ignored_ids) > 0:
        logger.warning(f"Product {which_product}: ignored values for unknown custom field ids {ignored_ids}")


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def create_product(request):
    # F5b: every field is read through the readers BEFORE anything is saved. The first problem answers 400 with its sentence
    # (the same words as the app's FieldLimits, see audit/limits-table.md). Nothing here can crash with a 500 any more.
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    name, problem = readers.read_text(data.get('name'), "Product name", limits.PRODUCT_NAME_MIN, limits.PRODUCT_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # DATA-1: optional text, 0-50 characters, trimmed. Left out = "" (no SKU).
    sku, problem = readers.read_text(data.get('sku'), "SKU", 0, limits.SKU_MAX_LENGTH)
    if problem is not None:
        return Response({"error": problem}, status=400)
    # Only a FILLED-IN SKU must be unique: any number of products may have none
    if sku != "" and Product.objects.filter(sku=sku, user=request.user).exists():
        return sku_taken_response(request.user, sku)

    price, problem = readers.read_money(data.get('price'), "Price", limits.PRICE_MIN, limits.PRICE_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    stock, problem = readers.read_whole_number(data.get('stock_quantity'), "Stock", limits.STOCK_MIN, limits.STOCK_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # The next two may be left empty: read_text turns a missing value into ""
    description, problem = readers.read_text(data.get('description'), "Description", 0, limits.DESCRIPTION_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    pattern_description, problem = readers.read_text(data.get('patternDescription'), "Pattern notes", 0, limits.DESCRIPTION_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # Left out = not discontinued (as before). If it IS sent it must be a real true / false.
    discontinued = False
    if 'discontinued' in data:
        discontinued, problem = readers.read_yes_no(data.get('discontinued'), "Discontinued")
        if problem is not None:
            return Response({"error": problem}, status=400)

    # Left out or null = no categories (as before)
    category_ids = []
    if data.get('categories') is not None:
        category_ids, problem = readers.read_id_list(
            data.get('categories'), "Categories", limits.PRODUCT_CATEGORIES_MAX,
            f"A product can have at most {limits.PRODUCT_CATEGORIES_MAX} categories.")
        if problem is not None:
            return Response({"error": problem}, status=400)

    # Left out or null = no subcategory (as before). Anything else must be a real id.
    sub_category_id = None
    if data.get('sub_category') is not None:
        sub_category_id, problem = readers.read_whole_number(data.get('sub_category'), "Subcategory", limits.ID_MIN, limits.ID_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    # DATA-2: the built-in fields low stock level, cost, colour, size (only the ones sent)
    extras, problem = read_product_extra_fields(data)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # DATA-2: custom field values. A new product starts with none, so the merge starts from {}.
    custom_values = {}
    if 'custom_values' in data:
        custom_values, problem, ignored_ids = field_values.merge_custom_values(
            {}, data.get('custom_values'), field_values.custom_fields_by_id(request.user))
        if problem is not None:
            return Response({"error": problem}, status=400)
        log_ignored_custom_values("new product", ignored_ids)

    # DATA-2 (D8): when it was made, as the phone recorded it (made offline = earlier than now). Never changed afterwards.
    created_at = readers.read_product_created_at(data.get('created_at'))

    # ── Create the product ──
    # F5x: the check above can't stop two creates for the same SKU arriving at the same moment (both see "free" before either
    # saves). The database rule (user + sku) refuses the second one; we turn that refusal into the same 400 as the check above.
    # The try is OUTSIDE the atomic block, so the refused save is undone cleanly first. Anything else is a real bug: re-raised.
    try:
        with transaction.atomic():
            product = Product.objects.create(
                user=request.user,
                sku=sku,
                name=name,
                price=price,
                stock_quantity=stock,
                discontinued=discontinued,
                description=description,
                patternDescription=pattern_description,
                # DATA-2: a value that wasn't sent stays empty
                low_stock_level=extras.get('low_stock_level'),
                cost=extras.get('cost'),
                colour=extras.get('colour', ""),
                size=extras.get('size', ""),
                created_at=created_at,
                custom_values=custom_values,
            )
    except IntegrityError:
        if sku != "" and Product.objects.filter(sku=sku, user=request.user).exists():
            return sku_taken_response(request.user, sku)
        raise

    # ── Set categories (many-to-many) ──
    if category_ids:
        # Only allow categories that belong to this user
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    if sub_category_id is not None:
        product.subCategory = SubCategory.objects.filter(id=sub_category_id, user=request.user).first()
        product.save()

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data, status=201)


# ═══════════════════════════════════════════════════════════════
#  Add Pattern Files to a Product (separate endpoint for file uploads)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@throttle_classes([UserRateThrottle, UploadThrottle])   # F10c: uploads have their own hourly limit
@idempotent   # a retried pattern upload (reply lost) must not create it twice
def add_pattern_files(request, product_id):
    """
    POST /api/products/<product_id>/patterns/
    Content-Type: multipart/form-data

    Form fields (same structure as the HTML form):
        pattern_name[]   = list of name strings
        pattern_type[]   = list of 'link' or 'file'
        pattern_url[]    = list of URL strings (for link rows)
        pattern_file[]   = list of file uploads (for file rows)

    Uses the shared create_pattern_files() from services.py.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    data, bad_body = readers.body_as_dict(request)   # a multipart form counts as an object
    if bad_body is not None:
        return bad_body

    # ── Pull the same lists the HTML form submits ──
    pattern_names = request.POST.getlist('pattern_name')
    pattern_types = request.POST.getlist('pattern_type')
    pattern_urls = request.POST.getlist('pattern_url')
    pattern_files = request.FILES.getlist('pattern_file')

    # F5b (P4): check EVERY row's name and link first, so one bad row means NOTHING is saved (same idea as the K1 file
    # checks below). Rows that create_pattern_files skips stay skipped, as before: an empty name, or a link row with an
    # empty link (the old form sent empty rows).
    link_position = 0   # link rows take their link from pattern_urls in order, exactly like create_pattern_files does
    for row in range(len(pattern_types)):
        row_name = pattern_names[row].strip() if row < len(pattern_names) else ''
        row_url = ''
        if pattern_types[row] == 'link':
            if link_position < len(pattern_urls):
                row_url = pattern_urls[link_position].strip()
            link_position += 1   # advances even when the name is empty, like the service does

        if row_name == '':
            continue   # skipped row, nothing to check

        _, problem = readers.read_text(row_name, "Pattern name", limits.PATTERN_NAME_MIN, limits.PATTERN_NAME_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

        if row_url != '':
            _, problem = readers.read_web_link(row_url)
            if problem is not None:
                return Response({"error": problem}, status=400)

    # K1: check EVERY file first, so one bad file means nothing is saved (not half the list)
    for pattern_file in pattern_files:
        error = check_pattern_upload(pattern_file)
        if error:
            return Response({"error": error}, status=400)

    # K2: shrink/tidy every file, then check they ALL fit in the 1 GB together
    stored_files = []
    total_bytes = 0
    for pattern_file in pattern_files:
        stored_file = process_pattern_file(pattern_file)
        stored_files.append(stored_file)
        total_bytes = total_bytes + stored_file.size
    error = quota_error(request.user, total_bytes)
    if error:
        return Response({"error": error}, status=400)
    pattern_files = stored_files   # the service below saves the small versions (it also records each file's size)

    # ── Shared logic from services.py ──
    create_pattern_files(product, pattern_names, pattern_types, pattern_urls, pattern_files)

    # Return the updated product with its patterns
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Create / Delete Category
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
def create_category(request):
    """
    POST /api/categories/create/
    Body: {"name": "Animals"}
    Returns the created category as JSON.

    Rules:
    - Name is 3 to 100 characters (spaces before and after are not saved)
    - Case insensitive duplicate check
    - The name is saved exactly as typed: no title-casing (user's decision, F5b P1)
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    name, problem = readers.read_text(data.get('name'), "Category name", limits.CATEGORY_NAME_MIN, limits.CATEGORY_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # Case insensitive duplicate check
    if Category.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a category.'}, status=400)

    # F5x: two creates with the same name at the same moment both pass the check above; the database rule (user + name)
    # refuses the second one: answer the same 400 (anything else is a real bug: re-raised).
    try:
        with transaction.atomic():
            category = Category.objects.create(name=name, user=request.user)
    except IntegrityError:
        if Category.objects.filter(name__iexact=name, user=request.user).exists():
            return Response({"error": f'"{name}" already exists as a category.'}, status=400)
        raise
    serializer = CategorySerializer(category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def delete_category(request, category_id):
    """
    DELETE /api/categories/<id>/
    Deletes a category. Returns 204 No Content on success.
    """
    deleted_count, _ = Category.objects.filter(id=category_id, user=request.user).delete()
    if deleted_count == 0:
        return Response({"error": "Category not found."}, status=404)
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Create / Delete Subcategory
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
def create_subcategory(request):
    """
    POST /api/subcategories/create/
    Body: {"name": "Whales"}
    Returns the created subcategory as JSON.

    Rules:
    - Name is 3 to 100 characters (spaces before and after are not saved)
    - Case insensitive duplicate check
    - The name is saved exactly as typed: no title-casing (user's decision, F5b P1)
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    name, problem = readers.read_text(data.get('name'), "Subcategory name", limits.CATEGORY_NAME_MIN, limits.CATEGORY_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    if SubCategory.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a subcategory.'}, status=400)

    try:   # F5x: same idea as create_category above
        with transaction.atomic():
            sub_category = SubCategory.objects.create(name=name, user=request.user)
    except IntegrityError:
        if SubCategory.objects.filter(name__iexact=name, user=request.user).exists():
            return Response({"error": f'"{name}" already exists as a subcategory.'}, status=400)
        raise
    serializer = SubCategorySerializer(sub_category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def delete_subcategory(request, subcategory_id):
    """
    DELETE /api/subcategories/<id>/
    Deletes a subcategory. Returns 204 No Content on success.
    """
    subcategory = SubCategory.objects.filter(id=subcategory_id, user=request.user).first()
    if subcategory is None:
        return Response({"error": "Subcategory not found."}, status=404)

    # Review fix (2026-12-12): deleting a subcategory deletes its products too (on_delete=CASCADE). Their photo + pattern
    # files must go as well (like delete_product, K1), or they'd stay in storage forever and stop counting toward the 1 GB.
    for product in Product.objects.filter(subCategory=subcategory, user=request.user):
        delete_product_files(product)
    subcategory.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  CSV Upload
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def upload_csv(request):
    """
    POST /api/products/upload-csv/
    Content-Type: multipart/form-data
    Form field: csv_file = the .csv file

    Uses the shared process_csv_upload() from services.py.
    Returns a summary of what was created/skipped/errored.
    """
    csv_file = request.FILES.get("csv_file")
    if not csv_file:
        return Response({"error": "No CSV file provided."}, status=400)

    # ── Shared logic from services.py ──
    result = process_csv_upload(csv_file, request.user)

    status_code = 200 if not result["errors"] else 207  # 207 = Multi-Status (partial success)
    return Response({
        "rows_added": result["rows_added"],
        "rows_skipped": result["rows_skipped"],
        "skipped_skus": result["skipped_skus"],
        "errors": result["errors"],
    }, status=status_code)

# ═══════════════════════════════════════════════════════════════
#  CSV Export
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def export_products_csv(request):
    """
    GET /api/products/export-csv/
    Returns a CSV file download of all products for this user.

    Same logic as the HTML view — the response IS a file, not JSON.
    C# will receive this as a file download and save it to the device.
    """
    # Create response with CSV header
    response = HttpResponse(content_type='text/csv')
    response['Content-Disposition'] = 'attachment; filename="products.csv"'

    writer = csv.writer(response)

    writer.writerow([
        "name", "sku", "price", "stock", "category", "subCategory", "discontinued"
    ])

    products = Product.objects.filter(user=request.user)

    for product in products:
        categories = ", ".join(
            c.name for c in product.categories.all()
        )

        sub_category = product.subCategory.name if product.subCategory else ""

        writer.writerow([
            product.name,
            product.sku,
            product.price,
            product.stock_quantity,
            categories,
            sub_category,
            product.discontinued
        ])

    return response


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Update (main form save)
# ═══════════════════════════════════════════════════════════════

@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def update_product(request, product_id):
    """
    PUT /api/products/<product_id>/update/
    Body (JSON): {
        "name": "Pink Whale",
        "price": 7.50,
        "stock_quantity": 10,
        "categories": [1, 3],
        "sub_category": 2,
        "discontinued": false
    }

    Updates an existing product's core fields. It's a PARTIAL update: a field that isn't in the body is left alone.
    Returns the updated product as JSON.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # Review fix (2026-12-12): the columns this request really changes. Only these are saved, so a sale that takes stock
    # off at the same moment isn't undone by writing back the old stock we read above.
    changed_fields = []

    # F5b: step 1 = read every field that was sent. The values are only put on the product in memory; NOTHING is saved
    # until all of them are fine, so one bad field means no change at all (the old code could save some and then crash).
    # The sentences are the app's (audit/limits-table.md).
    if 'name' in data:
        # A name that IS sent must be valid, an empty one is refused (F5b P2). Not sent = left alone.
        name, problem = readers.read_text(data.get('name'), "Product name", limits.PRODUCT_NAME_MIN, limits.PRODUCT_NAME_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.name = name
        changed_fields.append('name')

    if 'price' in data:
        price, problem = readers.read_money(data.get('price'), "Price", limits.PRICE_MIN, limits.PRICE_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.price = price
        changed_fields.append('price')

    if 'stock_quantity' in data:
        stock, problem = readers.read_whole_number(data.get('stock_quantity'), "Stock", limits.STOCK_MIN, limits.STOCK_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.stock_quantity = stock
        changed_fields.append('stock_quantity')

    # SKU change — check for duplicates (excluding self)
    # (compare to the product's own current SKU — the URL now carries the id, not the SKU)
    if 'sku' in data:
        new_sku, problem = readers.read_text(data.get('sku'), "SKU", 0, limits.SKU_MAX_LENGTH)   # DATA-1: optional text
        if problem is not None:
            return Response({"error": problem}, status=400)
        if new_sku != product.sku:
            # an empty SKU is never "taken" (many products can have none)
            if new_sku != "" and Product.objects.filter(sku=new_sku, user=request.user).exclude(pk=product.pk).exists():
                return sku_taken_response(request.user, new_sku)
            product.sku = new_sku
            changed_fields.append('sku')

    if 'discontinued' in data:
        discontinued, problem = readers.read_yes_no(data.get('discontinued'), "Discontinued")
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.discontinued = discontinued
        changed_fields.append('discontinued')

    if 'description' in data:
        description, problem = readers.read_text(data.get('description'), "Description", 0, limits.DESCRIPTION_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.description = description
        changed_fields.append('description')

    if 'patternDescription' in data:
        pattern_description, problem = readers.read_text(data.get('patternDescription'), "Pattern notes", 0, limits.DESCRIPTION_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        product.patternDescription = pattern_description
        changed_fields.append('patternDescription')

    # None = "leave the categories alone". A list (even an empty one) replaces them. "categories": null is refused:
    # it would be easy to wipe a product's categories by accident.
    category_ids = None
    if 'categories' in data:
        category_ids, problem = readers.read_id_list(
            data.get('categories'), "Categories", limits.PRODUCT_CATEGORIES_MAX,
            f"A product can have at most {limits.PRODUCT_CATEGORIES_MAX} categories.")
        if problem is not None:
            return Response({"error": problem}, status=400)

    # sub_category: not sent = left alone, null = take the subcategory off (as before), otherwise it must be a real id (P3)
    change_sub_category = 'sub_category' in data
    sub_category_id = None
    if change_sub_category and data.get('sub_category') is not None:
        sub_category_id, problem = readers.read_whole_number(data.get('sub_category'), "Subcategory", limits.ID_MIN, limits.ID_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    # DATA-2: low stock level, cost, colour, size: only the ones sent
    extras, problem = read_product_extra_fields(data)
    if problem is not None:
        return Response({"error": problem}, status=400)
    for column_name, value in extras.items():
        setattr(product, column_name, value)   # e.g. product.cost = value
        changed_fields.append(column_name)

    # DATA-2 (D6): custom values. The app sends only the ones that changed; they're MERGED into the stored ones, so a value
    # another device changed meanwhile isn't wiped. "created_at" is never read here: it can't be changed (Q-F9).
    if 'custom_values' in data:
        merged, problem, ignored_ids = field_values.merge_custom_values(
            product.custom_values, data.get('custom_values'), field_values.custom_fields_by_id(request.user))
        if problem is not None:
            return Response({"error": problem}, status=400)
        log_ignored_custom_values(product.id, ignored_ids)
        if merged != product.custom_values:   # nothing to save when every sent value was the same (or ignored)
            product.custom_values = merged
            changed_fields.append('custom_values')

    # Step 2 = everything was fine, now save.
    # F5x: if another request took the same new SKU a moment ago, the database refuses the save: answer the same 400 as the
    # check above (anything else is a real bug: re-raised).
    try:
        with transaction.atomic():
            product.save(update_fields=changed_fields)   # an empty list saves nothing
    except IntegrityError:
        if 'sku' in data and product.sku != "" and Product.objects.filter(sku=product.sku, user=request.user).exclude(pk=product.pk).exists():
            return sku_taken_response(request.user, product.sku)
        raise

    # ── Set categories (many-to-many) ──
    if category_ids is not None:
        # Only allow categories that belong to this user
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    if change_sub_category:
        if sub_category_id is not None:
            product.subCategory = SubCategory.objects.filter(id=sub_category_id, user=request.user).first()
        else:
            product.subCategory = None
        product.save(update_fields=['subCategory'])

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Delete
# ═══════════════════════════════════════════════════════════════

@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def delete_product(request, product_id):
    """
    DELETE /api/products/<product_id>/delete/
    Deletes a product. Returns 204 No Content on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    delete_product_files(product)   # K1: the photo + pattern files go too (deleting the row alone left them in storage forever)
    product.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Image upload / remove
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@throttle_classes([UserRateThrottle, UploadThrottle])   # F10c: uploads have their own hourly limit
@idempotent   # a retried upload (reply lost) must not store the photo twice
def upload_product_image(request, product_id):
    """
    POST /api/products/<product_id>/image/
    Content-Type: multipart/form-data
    Form field: image = the image file

    Replaces any existing image. Returns the new image URL.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    image_file = request.FILES.get("image")
    if not image_file:
        return Response({"error": "No image provided"}, status=400)

    # K1: a real JPEG/PNG/WebP, 15 MB at most. Checked BEFORE the old photo is deleted, so a bad file changes nothing.
    error = check_image_upload(image_file)
    if error:
        return Response({"error": error}, status=400)

    # K2: shrink to a 1600 px WebP + a 400 px thumbnail, upright, with the hidden data (GPS!) removed
    full_photo, thumbnail = process_product_photo(image_file)

    # K2: does it fit in the 1 GB? The old photo's space comes back, so it doesn't count.
    error = quota_error(request.user, full_photo.size + thumbnail.size,
                        freed_bytes=product.image_bytes + product.thumbnail_bytes)
    if error:
        return Response({"error": error}, status=400)

    # Delete the old photo + thumbnail if there are any
    if product.image:
        product.image.delete(save=False)
    if product.thumbnail:
        product.thumbnail.delete(save=False)

    product.image = full_photo
    product.thumbnail = thumbnail
    product.image_bytes = full_photo.size
    product.thumbnail_bytes = thumbnail.size
    # Review fix: only the photo columns. Shrinking the photo takes seconds; a full save would write back the stock (and
    # everything else) as it was when this request started, undoing any sale made in between.
    product.save(update_fields=['image', 'thumbnail', 'image_bytes', 'thumbnail_bytes'])
    # K1: the private addresses (the app's photo cache downloads them with the login token)
    return Response({
        "success": True,
        "image_url": product_image_address(product),
        "thumbnail_url": product_thumbnail_address(product),   # K2
    })


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def remove_product_image(request, product_id):
    """
    DELETE /api/products/<product_id>/image/remove/
    Removes the product's image. Returns 200 on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    if product.image:
        product.image.delete(save=False)
        product.image = None
    if product.thumbnail:                      # K2: the thumbnail goes with it
        product.thumbnail.delete(save=False)
        product.thumbnail = None
    product.image_bytes = 0                    # K2: that space is free again
    product.thumbnail_bytes = 0
    product.save(update_fields=['image', 'thumbnail', 'image_bytes', 'thumbnail_bytes'])   # review fix: photo columns only

    return Response({"success": True})


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Pattern file add / delete
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@throttle_classes([UserRateThrottle, UploadThrottle])   # F10c: uploads have their own hourly limit
@idempotent   # a retried pattern upload (reply lost) must not create it twice
def add_pattern(request, product_id):
    """
    POST /api/products/<product_id>/patterns/add/
    For links — JSON body: {"name": "Main", "type": "link", "url": "https://..."}
    For files — multipart/form-data: name, type="file", pattern_file

    Returns the created pattern as JSON.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    # request.data handles both JSON and multipart (a multipart form counts as an object for body_as_dict)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    name, problem = readers.read_text(data.get("name"), "Pattern name", limits.PATTERN_NAME_MIN, limits.PATTERN_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    # F5b (P5): the type is "link" or "file" (left out = "file", as before). Anything else used to be treated as a file.
    pattern_type = data.get("type", "file")
    if pattern_type != "link" and pattern_type != "file":
        return Response({"error": 'Type must be "link" or "file".'}, status=400)

    if pattern_type == "link":
        # http:// or https:// only, at most 500 characters (a "javascript:" link would run when someone taps it)
        url, problem = readers.read_web_link(data.get("url"))
        if problem is not None:
            return Response({"error": problem}, status=400)
        pattern = PatternFile.objects.create(product=product, name=name, url=url)
        return Response({
            "success": True,
            "pattern": {
                "id": pattern.id,
                "name": pattern.name,
                "url": pattern.url,
                "is_link": True,
            },
        }, status=201)
    else:
        pattern_file = request.FILES.get("pattern_file")
        if not pattern_file:
            return Response({"error": "File is required"}, status=400)
        # K1: a PDF (25 MB) or a JPEG/PNG/WebP image (15 MB); anything else → save it as a link instead
        error = check_pattern_upload(pattern_file)
        if error:
            return Response({"error": error}, status=400)
        # K2: images → 2400 px WebP, PDFs → lossless tidy; then the 1 GB check
        stored_file = process_pattern_file(pattern_file)
        error = quota_error(request.user, stored_file.size)
        if error:
            return Response({"error": error}, status=400)
        pattern = PatternFile.objects.create(product=product, name=name, file=stored_file, file_bytes=stored_file.size)
        # K1: same shape as the product list's patterns: "file" = the private address, "url" = None (links only)
        return Response({"success": True, "pattern": PatternFileSerializer(pattern).data}, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def delete_pattern(request, product_id, pattern_id):
    """
    DELETE /api/products/<product_id>/patterns/<pattern_id>/
    Deletes a pattern file/link. Returns 204 on success.

    Ensures the pattern belongs to a product owned by this user.
    """
    pattern = get_object_or_404(
        PatternFile,
        id=pattern_id,
        product__id=product_id,
        product__user=request.user
    )

    # Delete the actual file from disk if it exists
    if pattern.file:
        pattern.file.delete(save=False)
    pattern.delete()

    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  K1: Private file downloads
# ═══════════════════════════════════════════════════════════════
# The ONLY way to get a stored photo or pattern file. The API hands out these addresses (inventory/files.py) instead of
# /media/... links. Each view: signed in + current terms → the file must belong to the person asking (anyone else's id
# gets 404, exactly like every other view, so nobody can even tell the file exists) → Django sends the bytes.
# The last part of the address (the fingerprint + extension) is only there for the app's photo cache; it isn't checked.

def send_stored_file(stored_file):
    """Sends a stored photo/pattern file back. Unknown types go as a plain download, never displayed."""
    content_type, as_download = content_type_for(stored_file.name)
    try:
        opened = stored_file.open("rb")
    except FileNotFoundError:
        raise Http404   # the row points at a file that's missing from storage (e.g. lost on Render before R2)
    response = FileResponse(opened, content_type=content_type, as_attachment=as_download)
    response["Cache-Control"] = "private, max-age=86400"   # only the user's own device may keep a copy (no shared caches)
    return response


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@throttle_classes([FileDownloadThrottle])
def download_product_image(request, product_id, file_label):
    """GET /api/files/product-image/<product_id>/<fingerprint>.<ext>"""
    product = get_object_or_404(Product, id=product_id, user=request.user)   # someone else's product → 404
    if not product.image:
        raise Http404
    return send_stored_file(product.image)


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@throttle_classes([FileDownloadThrottle])
def download_product_thumbnail(request, product_id, file_label):
    """K2: GET /api/files/product-thumb/<product_id>/<fingerprint>.webp (the 400 px copy, for lists)"""
    product = get_object_or_404(Product, id=product_id, user=request.user)   # someone else's product → 404
    if not product.thumbnail:
        raise Http404
    return send_stored_file(product.thumbnail)


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@throttle_classes([FileDownloadThrottle])
def download_pattern_file(request, pattern_id, file_label):
    """GET /api/files/pattern/<pattern_id>/<fingerprint>.<ext>"""
    pattern = get_object_or_404(PatternFile, id=pattern_id, product__user=request.user)   # someone else's → 404
    if not pattern.file:
        raise Http404   # a link pattern has no file
    return send_stored_file(pattern.file)


# ═══════════════════════════════════════════════════════════════
#  MARKET MODE
# ═══════════════════════════════════════════════════════════════
# Rules every market endpoint follows:
#  - Only MODEL data goes out. No totals, no grouping, no stats: the app works all of that out in C#.
#  - Each model has ONE "xxx_to_json" helper. GETs and writes both use it, so every reply has the
#    exact same shape as the GET, and the app can drop it straight into its cache.
#  - Every list is ordered by id, so the app can compare "old vs new" reliably.
#  - Every write has @idempotent, so a retried request (reply got lost) is never done twice.
#  - Writes check EVERYTHING first, then change the database inside transaction.atomic(),
#    so a sale and the stock it changes can never get out of step.
#
#  URL                                   Method  What it does
#  markets/                              GET     every market
#  markets/create/                       POST    start a market (+ takes the stock snapshot)
#  markets/<id>/update/                  PUT     change name and/or notes
#  markets/<id>/end/                     POST    end the running market
#  stock-snapshots/                      GET     every snapshot (only made by markets/create/)
#  market-expenses/                      GET     every expense
#  market-expenses/create/               POST    add an expense to a market
#  market-expenses/<id>/delete/          DELETE  remove an expense
#  sales/                                GET     every sale
#  sales/create/                         POST    the whole sale in one request (the cart lives on the phone)
#  sales/<id>/update/                    PUT     change payment / customer / discount / tip / quantities
#  sales/<id>/delete/                    DELETE  remove a sale and put its stock back
#  sale-items/                           GET     every sale line
#  sale-items/<id>/delete/               DELETE  remove one line from a sale and put its stock back

# The only values Django accepts for these two fields (same as Sale.PAYMENT_CHOICES / CUSTOMER_CHOICES).
PAYMENT_METHODS = ('cash', 'card')
CUSTOMER_TYPES = ('child', 'teen', 'young_adult', 'adult')


# ── JSON helpers: one per model ──

def market_to_json(market):
    return {
        "id": market.id,
        "name": market.name,
        "notes": market.notes,
        "started_at": market.started_at,
        "ended_at": market.ended_at,          # None while the market is still running
        "is_active": market.is_active,
    }


def sale_to_json(sale):
    return {
        "id": sale.id,
        "market_id": sale.market_id,          # the raw id column, so no extra query
        "created_at": sale.created_at,        # when the server saved it
        "sold_at": sale.sold_at,              # F3d: when it really happened (the phone's time, checked). Stats use this.
        "payment_method": sale.payment_method,
        "customer_type": sale.customer_type,
        "subtotal": float(sale.subtotal),
        "discount_amount": float(sale.discount_amount),
        "tip_amount": float(sale.tip_amount),
        "total": float(sale.total),
    }


def sale_item_to_json(item):
    return {
        "id": item.id,
        "sale_id": item.sale_id,
        "product_id": item.product_id,        # None if the product was deleted later
        "product_name_snapshot": item.product_name_snapshot,
        "product_sku_snapshot": item.product_sku_snapshot,
        "unit_price_snapshot": float(item.unit_price_snapshot),
        # DATA-2: None = no cost known (a sale from before DATA-2, or a product without a cost)
        "unit_cost_snapshot": float(item.unit_cost_snapshot) if item.unit_cost_snapshot is not None else None,
        "quantity": item.quantity,
        "line_total": float(item.line_total),
    }


def stock_snapshot_to_json(snapshot):
    return {
        "id": snapshot.id,
        "market_id": snapshot.market_id,
        "product_id": snapshot.product_id,    # None if the product was deleted later
        "product_name_snapshot": snapshot.product_name_snapshot,
        "product_sku_snapshot": snapshot.product_sku_snapshot,
        "stock_at_start": snapshot.stock_at_start,
    }


def expense_to_json(expense):
    return {
        "id": expense.id,
        "market_id": expense.market_id,
        "description": expense.description,
        "amount": float(expense.amount),
        "created_at": expense.created_at,
    }


def sale_with_items_to_json(sale):
    # Sale writes reply with the sale AND all its lines, because changing one changes the other.
    items = sale.items.order_by('id')
    return {
        "sale": sale_to_json(sale),
        "items": [sale_item_to_json(item) for item in items],
    }


# (F5c: the old read_money(value) / read_whole_number(value) helpers that used to be here are gone: every view now reads
# its values with readers.read_money(...) / readers.read_whole_number(...), which also check the limits.)

def recalculate_sale_totals(sale):
    """Works out subtotal and total again from the sale's lines, then saves the sale."""
    subtotal = Decimal("0.00")
    for item in sale.items.all():
        subtotal += item.line_total
    sale.subtotal = subtotal
    sale.total = subtotal - sale.discount_amount + sale.tip_amount
    sale.save()


# ═══════════════════════════════════════════════════════════════
#  Markets
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def market_list(request):
    """
    GET /api/markets/
    Every market this user has (running and ended).
    """
    markets = Market.objects.filter(user=request.user).order_by('id')
    return Response([market_to_json(m) for m in markets])


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def market_create(request):
    """
    POST /api/markets/create/
    Body: {"name": "Saturday Market", "notes": "Downtown pavilion", "started_at": "2026-12-01T10:00:00Z"}
          (notes optional; started_at optional (F3d): when the phone started it, e.g. offline; missing -> now)

    Starts a market. Only one market can be running at a time.
    Also saves how much stock every (not discontinued) product has right now,
    so the app can work out "% sold" later.

    Returns: {"market": {...}, "stock_snapshots": [{...}, ...]}
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # ── Check everything first (F5c: through the readers, the app's sentences, see audit/limits-table.md) ──
    name, problem = readers.read_text(data.get('name'), "Market name", limits.MARKET_NAME_MIN, limits.MARKET_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    notes, problem = readers.read_text(data.get('notes'), "Notes", 0, limits.MARKET_NOTES_MAX)   # may be left empty
    if problem is not None:
        return Response({"error": problem}, status=400)

    if Market.objects.filter(user=request.user, is_active=True).exists():
        return Response({"error": "You already have a running market. End it before starting a new one."}, status=400)

    # F3d: when it really started (a market started offline reaches us later). Checked; a bad time -> now.
    started_at = readers.read_market_started_at(data.get('started_at'))

    # ── Save ──
    # F3c: the check above can't stop two "start market" requests arriving at the same moment (both see "no running
    # market" before either saves). The database rule one_running_market_per_user refuses the second one; we turn that
    # refusal into the same 400 as the check above. The try is OUTSIDE the atomic block, so the refused save is undone
    # cleanly first.
    try:
        with transaction.atomic():
            market = Market.objects.create(user=request.user, name=name, notes=notes, is_active=True, started_at=started_at)

            # One snapshot per product, built as a list and saved in one query (much faster than one at a time).
            snapshots = []
            for product in Product.objects.filter(user=request.user, discontinued=False):
                snapshots.append(StockSnapshot(
                    market=market,
                    product=product,
                    product_name_snapshot=product.name,
                    product_sku_snapshot=product.sku,
                    stock_at_start=product.stock_quantity,
                ))
            StockSnapshot.objects.bulk_create(snapshots)
    except IntegrityError as error:
        if "one_running_market_per_user" in str(error):
            return Response({"error": "You already have a running market. End it before starting a new one."}, status=400)
        raise   # any other database refusal is a real bug: let it show up as an error, don't hide it

    # Read them back so every snapshot has its id
    saved_snapshots = StockSnapshot.objects.filter(market=market).order_by('id')
    return Response({
        "market": market_to_json(market),
        "stock_snapshots": [stock_snapshot_to_json(s) for s in saved_snapshots],
    }, status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def market_update(request, market_id):
    """
    PUT /api/markets/<market_id>/update/
    Body: {"name": "New name", "notes": "New notes"}     (send one or both)

    Works on running and ended markets. Returns the market.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # F5c: partial update, so a field is only read if it was sent. Both are read BEFORE saving: one bad field = no change.
    if 'name' in data:
        name, problem = readers.read_text(data.get('name'), "Market name", limits.MARKET_NAME_MIN, limits.MARKET_NAME_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        market.name = name

    if 'notes' in data:
        notes, problem = readers.read_text(data.get('notes'), "Notes", 0, limits.MARKET_NOTES_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        market.notes = notes

    # Review fix: only name + notes. A full save could write is_active=True back over a market_end that ran at the same time.
    market.save(update_fields=['name', 'notes'])
    return Response(market_to_json(market))


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def market_end(request, market_id):
    """
    POST /api/markets/<market_id>/end/
    Body: none

    Ends a running market. Returns the market.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    if not market.is_active:
        return Response({"error": "This market has already ended."}, status=400)

    market.is_active = False
    market.ended_at = timezone.now()
    market.save(update_fields=['is_active', 'ended_at'])   # review fix: only what ending changes
    return Response(market_to_json(market))


# ═══════════════════════════════════════════════════════════════
#  Stock snapshots (read only — made by market_create)
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def stock_snapshot_list(request):
    """
    GET /api/stock-snapshots/
    The starting stock of each product, for every one of this user's markets.
    """
    snapshots = StockSnapshot.objects.filter(market__user=request.user).order_by('id')
    return Response([stock_snapshot_to_json(s) for s in snapshots])


# ═══════════════════════════════════════════════════════════════
#  Market expenses
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def market_expense_list(request):
    """
    GET /api/market-expenses/
    Every expense from every one of this user's markets.
    """
    expenses = MarketExpense.objects.filter(market__user=request.user).order_by('id')
    return Response([expense_to_json(e) for e in expenses])


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def market_expense_create(request):
    """
    POST /api/market-expenses/create/
    Body: {"market_id": 7, "description": "Booth fee", "amount": 25.00}

    Works on running and ended markets. Returns the expense.
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # F5c (S2): something that isn't an id at all is a 400. A real-looking id that isn't this user's market stays a 404
    # (to the app a 404 means "gone on the server", so it must not be used for a malformed value).
    market_id, problem = readers.read_whole_number(data.get('market_id'), "Market id", limits.ID_MIN, limits.ID_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)
    market = get_object_or_404(Market, id=market_id, user=request.user)

    description, problem = readers.read_text(data.get('description'), "Description", limits.EXPENSE_DESCRIPTION_MIN, limits.EXPENSE_DESCRIPTION_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    amount, problem = readers.read_money(data.get('amount'), "Amount", limits.EXPENSE_AMOUNT_MIN, limits.EXPENSE_AMOUNT_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    expense = MarketExpense.objects.create(market=market, description=description, amount=amount)
    return Response(expense_to_json(expense), status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def market_expense_delete(request, expense_id):
    """
    DELETE /api/market-expenses/<expense_id>/delete/
    Returns 204 (no body).
    """
    expense = get_object_or_404(MarketExpense, id=expense_id, market__user=request.user)
    expense.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Sales
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def sale_list(request):
    """
    GET /api/sales/
    Every sale from every one of this user's markets. The lines come from /api/sale-items/.
    """
    sales = Sale.objects.filter(market__user=request.user).order_by('id')
    return Response([sale_to_json(s) for s in sales])


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def sale_create(request):
    """
    POST /api/sales/create/
    Body: {
        "market_id": 7,
        "payment_method": "cash",            # "cash" or "card"
        "customer_type": "adult",            # "child", "teen", "young_adult" or "adult"
        "discount_amount": 0,                # optional, defaults to 0
        "tip_amount": 2.00,                  # optional, defaults to 0
        "sold_at": "2026-12-01T15:04:05Z",   # optional (F3d): when the phone recorded it; missing -> now
        "items": [ {"product_id": 41, "quantity": 2}, {"product_id": 12, "quantity": 1} ]
    }

    The phone keeps the cart. When the user presses "Add sale", the whole sale arrives here at once.
    Prices come from the SERVER's products (never trusted from the phone) and are copied into the
    snapshot fields, so the sale never changes even if the product does later.
    Takes the sold quantity off each product's stock (never below 0).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # F5c: every field is read through the readers BEFORE anything is saved, with the app's sentences (audit/limits-table.md).

    # ── 1. The market: must be this user's, and still running ──
    # (S2: something that isn't an id is a 400. A real-looking id that isn't this user's market stays a 404, which to the app
    # means "gone on the server", so a malformed value must not use it.)
    market_id, problem = readers.read_whole_number(data.get('market_id'), "Market id", limits.ID_MIN, limits.ID_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)
    market = get_object_or_404(Market, id=market_id, user=request.user)
    # Review fix (2026-12-12), the approved rule in audit/04-change-plan.md item 7: an ENDED market still takes sales for 24
    # hours after it ended, because a second device may have recorded sales offline before it heard about the end. Without
    # this those real sales were refused for good (only "Discard" was left). read_sold_at then keeps the sale's time inside
    # the market's window. After 24 hours it's refused as before.
    if not market.is_active and timezone.now() > market.ended_at + timedelta(hours=24):
        return Response({"error": "This market has ended. Sales can only be added to a running market."}, status=400)

    # ── 2. Payment, customer, discount, tip ──
    payment_method = data.get('payment_method')
    if payment_method not in PAYMENT_METHODS:
        return Response({"error": "Payment method must be 'cash' or 'card'."}, status=400)

    customer_type = data.get('customer_type')
    if customer_type not in CUSTOMER_TYPES:
        return Response({"error": "Invalid customer type."}, status=400)

    # Left out = 0 (as before). If it IS sent (even as null) it must be real money.
    discount_amount = Decimal("0.00")
    if 'discount_amount' in data:
        discount_amount, problem = readers.read_money(data.get('discount_amount'), "Discount", limits.DISCOUNT_TIP_MIN, limits.DISCOUNT_TIP_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    tip_amount = Decimal("0.00")
    if 'tip_amount' in data:
        tip_amount, problem = readers.read_money(data.get('tip_amount'), "Tip", limits.DISCOUNT_TIP_MIN, limits.DISCOUNT_TIP_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    # ── 3. The lines. Same product sent twice? Add the quantities together. ──
    items = data.get('items')
    if not isinstance(items, list) or len(items) == 0:
        return Response({"error": "A sale needs at least one item."}, status=400)
    # S1: at most 200 entries. The app sends one entry per product, so a real sale never gets near this; it stops a request
    # with a million entries from keeping the server busy in the loop below.
    if len(items) > limits.SALE_LINES_MAX:
        return Response({"error": f"A sale can have at most {limits.SALE_LINES_MAX} different products."}, status=400)

    quantity_by_product_id = {}
    for item in items:
        if not isinstance(item, dict):
            return Response({"error": "Each item must look like {\"product_id\": 1, \"quantity\": 1}."}, status=400)
        product_id, problem = readers.read_whole_number(item.get('product_id'), "Product id", limits.ID_MIN, limits.ID_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        quantity, problem = readers.read_whole_number(item.get('quantity'), "Quantity", limits.SALE_QUANTITY_MIN, limits.SALE_QUANTITY_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        quantity_by_product_id[product_id] = quantity_by_product_id.get(product_id, 0) + quantity

    # ── 4. The products: must all be this user's and not discontinued ──
    products = Product.objects.filter(id__in=quantity_by_product_id.keys(), user=request.user)
    product_by_id = {}
    for product in products:
        product_by_id[product.id] = product

    for product_id in quantity_by_product_id:
        product = product_by_id.get(product_id)
        if product is None:
            return Response({"error": f"Product {product_id} doesn't exist."}, status=400)
        if product.discontinued:
            return Response({"error": f"'{product.name}' is discontinued and can't be sold."}, status=400)
        # The same product may appear twice in the list: the quantities were added together, so check the SUM too
        # (the app's own sentence for this: "Quantity of '<name>' must be a whole number from 1 to 10,000.")
        if quantity_by_product_id[product_id] > limits.SALE_QUANTITY_MAX:
            return Response({"error": f"Quantity of '{product.name}' must be a whole number from "
                                      f"{readers.format_whole_number(limits.SALE_QUANTITY_MIN)} to {readers.format_whole_number(limits.SALE_QUANTITY_MAX)}."}, status=400)

    # ── 5. The money must fit the database columns, and the discount can't make the total negative ──
    # (the same checks as the app's CheckSaleMoney; discount-vs-subtotal comes first here, decision S4)
    subtotal = Decimal("0.00")
    for product_id, quantity in quantity_by_product_id.items():
        subtotal += product_by_id[product_id].price * quantity
    if subtotal > limits.SALE_TOTAL_MAX:
        return Response({"error": f"Subtotal must be from 0.00 to {readers.format_money(limits.SALE_TOTAL_MAX)}."}, status=400)
    if discount_amount > subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)
    if subtotal - discount_amount + tip_amount > limits.SALE_TOTAL_MAX:
        return Response({"error": f"Total must be from 0.00 to {readers.format_money(limits.SALE_TOTAL_MAX)}."}, status=400)

    # ── 6. When it happened (F3d): the phone's time, checked against the market's window. Never refused. ──
    sold_at = readers.read_sold_at(data.get('sold_at'), market)

    # ── 7. Everything checked: save the sale, its lines and the new stock together ──
    with transaction.atomic():
        sale = Sale.objects.create(
            market=market,
            sold_at=sold_at,
            payment_method=payment_method,
            customer_type=customer_type,
            subtotal=subtotal,
            discount_amount=discount_amount,
            tip_amount=tip_amount,
            total=subtotal - discount_amount + tip_amount,
        )

        # F3a: products whose stock was lower than the quantity sold (stock stopped at 0, decision D1).
        stock_clamped_product_ids = []

        # sorted(): smallest product id first, so two parallel sales lock products in the same order (no deadlock, see stock.py).
        for product_id in sorted(quantity_by_product_id):
            quantity = quantity_by_product_id[product_id]
            product = product_by_id[product_id]
            SaleItem.objects.create(
                sale=sale,
                product=product,
                product_name_snapshot=product.name,
                product_sku_snapshot=product.sku,
                unit_price_snapshot=product.price,
                unit_cost_snapshot=product.cost,   # DATA-2 (Q26): the cost now, so later cost changes never alter old profit
                quantity=quantity,
                line_total=product.price * quantity,
            )
            # F3a: the database takes the stock off (no product.save(): it could undo a parallel edit of this product).
            new_stock, was_clamped = remove_stock(product.id, quantity)
            if was_clamped:
                stock_clamped_product_ids.append(product.id)

    reply = sale_with_items_to_json(sale)
    reply["stock_clamped_product_ids"] = stock_clamped_product_ids   # F3a: empty list normally
    return Response(reply, status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def sale_update(request, sale_id):
    """
    PUT /api/sales/<sale_id>/update/
    Body (send only what changed):
    {
        "payment_method": "card",
        "customer_type": "teen",
        "discount_amount": 5.00,
        "tip_amount": 0,
        "quantities": { "301": 3, "302": 1 }     # sale item id -> new quantity (keys are text in JSON)
    }

    A quantity change also fixes the product's stock by the difference
    (sold more -> less stock, sold fewer -> stock goes back). Totals are worked out again.

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    # Review fix (2026-12-12): lock this sale's row first, inside one transaction. A second request for the SAME sale (another
    # device, or two outboxes flushing at once) now waits here until this one is finished, then sees the new state. Without
    # it, two deletes could both put the stock back, or an edit could bring back a line that was just deleted.
    # of=("self",): lock only the sale row, not the market row it's joined to.
    with transaction.atomic():
        sale = get_object_or_404(Sale.objects.select_for_update(of=("self",)), id=sale_id, market__user=request.user)
        return update_locked_sale(request, sale)


def update_locked_sale(request, sale):
    """The work of sale_update, run while the sale's row is locked (see sale_update)."""
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # ── Check everything first, keep the new values in local variables ──
    # F5c: partial update, so each field is only read if it was sent. NOTHING is saved until all of them (and the money
    # checks at the end) are fine, so one bad field means no change at all. Sentences = the app's (audit/limits-table.md).
    payment_method = sale.payment_method
    if 'payment_method' in data:
        payment_method = data.get('payment_method')
        if payment_method not in PAYMENT_METHODS:
            return Response({"error": "Payment method must be 'cash' or 'card'."}, status=400)

    customer_type = sale.customer_type
    if 'customer_type' in data:
        customer_type = data.get('customer_type')
        if customer_type not in CUSTOMER_TYPES:
            return Response({"error": "Invalid customer type."}, status=400)

    discount_amount = sale.discount_amount
    if 'discount_amount' in data:
        discount_amount, problem = readers.read_money(data.get('discount_amount'), "Discount", limits.DISCOUNT_TIP_MIN, limits.DISCOUNT_TIP_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    tip_amount = sale.tip_amount
    if 'tip_amount' in data:
        tip_amount, problem = readers.read_money(data.get('tip_amount'), "Tip", limits.DISCOUNT_TIP_MIN, limits.DISCOUNT_TIP_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)

    # New quantity for each of this sale's lines (anything not sent keeps its old quantity)
    # F3a: in product-id order, so two parallel requests lock products in the same order (no deadlock, see stock.py).
    # (The reply reads the lines again in their normal order.)
    items = list(sale.items.select_related('product').order_by('product_id'))
    new_quantity_by_item_id = {}
    for item in items:
        new_quantity_by_item_id[item.id] = item.quantity

    quantities = data.get('quantities', {})
    if not isinstance(quantities, dict):
        return Response({"error": "quantities must look like {\"<item id>\": <quantity>}."}, status=400)
    for item_id_text, quantity_value in quantities.items():
        # The key must be a whole number that is one of THIS sale's lines
        item_id, problem = readers.read_whole_number(item_id_text, "Item id", limits.ID_MIN, limits.ID_MAX)
        if problem is not None or item_id not in new_quantity_by_item_id:
            # S5: the key is echoed back, but only its first 30 characters (it could be a million characters long)
            shown_key = str(item_id_text)
            if len(shown_key) > 30:
                shown_key = shown_key[:30] + "..."
            return Response({"error": f"Item {shown_key} isn't part of this sale."}, status=400)
        quantity, problem = readers.read_whole_number(quantity_value, "Quantity", limits.SALE_QUANTITY_MIN, limits.SALE_QUANTITY_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        new_quantity_by_item_id[item_id] = quantity

    # The money must fit the database columns, and the discount can't make the total negative: the same checks as
    # sale_create, worked out on the NEW subtotal (discount-vs-subtotal first, decision S4)
    new_subtotal = Decimal("0.00")
    for item in items:
        new_subtotal += item.unit_price_snapshot * new_quantity_by_item_id[item.id]
    if new_subtotal > limits.SALE_TOTAL_MAX:
        return Response({"error": f"Subtotal must be from 0.00 to {readers.format_money(limits.SALE_TOTAL_MAX)}."}, status=400)
    if discount_amount > new_subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)
    if new_subtotal - discount_amount + tip_amount > limits.SALE_TOTAL_MAX:
        return Response({"error": f"Total must be from 0.00 to {readers.format_money(limits.SALE_TOTAL_MAX)}."}, status=400)

    # ── Everything checked: save ──
    with transaction.atomic():
        stock_clamped_product_ids = []   # F3a: products whose stock stopped at 0 (decision D1)

        for item in items:
            new_quantity = new_quantity_by_item_id[item.id]
            difference = new_quantity - item.quantity     # +2 = sold 2 more, -1 = sold 1 fewer
            if difference == 0:
                continue

            # F3a: the database changes the stock by the difference (no product.save()).
            if item.product_id is not None:               # the product might have been deleted
                if difference > 0:
                    new_stock, was_clamped = remove_stock(item.product_id, difference)
                    if was_clamped:
                        stock_clamped_product_ids.append(item.product_id)
                else:
                    add_stock(item.product_id, -difference)   # -difference: sold 1 fewer -> put 1 back

            item.quantity = new_quantity
            item.line_total = item.unit_price_snapshot * new_quantity
            item.save()

        sale.payment_method = payment_method
        sale.customer_type = customer_type
        sale.discount_amount = discount_amount
        sale.tip_amount = tip_amount
        recalculate_sale_totals(sale)                     # also saves the sale

    reply = sale_with_items_to_json(sale)
    reply["stock_clamped_product_ids"] = stock_clamped_product_ids   # F3a: empty list normally
    return Response(reply)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def sale_delete(request, sale_id):
    """
    DELETE /api/sales/<sale_id>/delete/
    Deletes the sale and its lines, and puts each line's quantity back into stock.
    Returns 204 (no body).
    """
    # Review fix (2026-12-12): lock this sale's row first, inside one transaction. A second request for the SAME sale (another
    # device, or two outboxes flushing at once) now waits here until this one is finished, then sees the new state. Without
    # it, two deletes could both put the stock back, or an edit could bring back a line that was just deleted.
    # of=("self",): lock only the sale row, not the market row it's joined to.
    with transaction.atomic():
        # A sale another request deleted while we waited is simply gone now: 404, and its stock isn't put back twice.
        sale = get_object_or_404(Sale.objects.select_for_update(of=("self",)), id=sale_id, market__user=request.user)

        # F3a: the database puts each line's quantity back (no product.save()).
        # order_by('product_id'): same locking order as the other sale views (no deadlock, see stock.py).
        for item in sale.items.order_by('product_id'):
            if item.product_id is not None:               # the product might have been deleted
                add_stock(item.product_id, item.quantity)
        sale.delete()     # its SaleItems are deleted with it (on_delete=CASCADE)

    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Sale items
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
def sale_item_list(request):
    """
    GET /api/sale-items/
    Every sale line from every one of this user's sales.
    """
    items = SaleItem.objects.filter(sale__market__user=request.user).order_by('id')
    return Response([sale_item_to_json(i) for i in items])


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])   # A10g
@idempotent
def sale_item_delete(request, item_id):
    """
    DELETE /api/sale-items/<item_id>/delete/
    Removes one line from a sale, puts its quantity back into stock, and works out the sale's totals again.
    The last line can't be removed (delete the whole sale instead).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    item = get_object_or_404(SaleItem, id=item_id, sale__market__user=request.user)

    # Review fix (2026-12-12): lock this sale's row first, inside one transaction. A second request for the SAME sale (another
    # device, or two outboxes flushing at once) now waits here until this one is finished, then sees the new state. Without
    # it, two deletes could both put the stock back, or an edit could bring back a line that was just deleted.
    # of=("self",): lock only the sale row, not the market row it's joined to.
    with transaction.atomic():
        sale = Sale.objects.select_for_update(of=("self",)).filter(id=item.sale_id).first()
        # Read the line again now that we hold the lock: another request may have deleted it (or the whole sale) while we waited.
        item = SaleItem.objects.filter(id=item_id, sale_id=item.sale_id).first()
        if sale is None or item is None:
            return Response({"error": "Not found."}, status=404)
        return delete_item_of_locked_sale(item, sale)


def delete_item_of_locked_sale(item, sale):
    """The work of sale_item_delete, run while the sale's row is locked (see sale_item_delete)."""
    if sale.items.count() <= 1:
        return Response({"error": "Can't remove the last item. Delete the whole sale instead."}, status=400)

    new_subtotal = sale.subtotal - item.line_total
    if sale.discount_amount > new_subtotal:
        return Response({"error": "Removing this item would make the discount bigger than the subtotal. Lower the discount first."}, status=400)

    with transaction.atomic():
        # F3a: the database puts the quantity back (no product.save()).
        if item.product_id is not None:                   # the product might have been deleted
            add_stock(item.product_id, item.quantity)
        item.delete()
        recalculate_sale_totals(sale)

    return Response(sale_with_items_to_json(sale))


# ═══════════════════════════════════════════════════════════════
#  Auth — Signup / current user
# ═══════════════════════════════════════════════════════════════

SIGNUP_NOTICE_SENT = "signup_attempt_notice_sent"   # F8d: AuthEvent row = "the someone-tried-to-sign-up email went out"


@sensitive_variables("password", "challenge")   # F1: hidden on Django's error page
def signup_existing_email_reply(request, existing_account, email, password):
    """
    F8d (audit A-5, decisions X10, X13): signup with an email that already has an account.
    Gives back EXACTLY what a successful signup gives (status, keys, the typed email's hint), with a decoy challenge, so the
    reply can't tell anyone the email is taken. No account is made and no code is sent. The owner gets a notice instead.
    """
    # Step 1 (X13): hash the password once and throw the result away. Hashing is the slow part of creating an account
    # (on purpose, so stolen hashes are slow to crack); without it this reply would come back noticeably faster than a
    # real signup, and the speed would give the secret away.
    make_password(password)

    # Step 2: a decoy that acts like a real code on the code page (wrong codes count down, resend waits, it expires)
    challenge = start_decoy_challenge("verify_email")

    # Step 3: log it for the admin, and tell the owner (at most once a day)
    log_auth_event(request, "signup_existing_email", user=existing_account)   # A10c
    send_signup_attempt_notice(request, existing_account)

    # Step 4: word for word the same reply as the end of api_signup
    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(email),
        "resend_in": RESEND_WAIT_SECONDS,
        "verify_email": True,
    }, status=201)


def send_signup_attempt_notice(request, owner):
    """
    F8d (X14): emails the owner "someone tried to sign up with your email", at most once per 24 hours per account.
    Why a limit: anyone can type this email into signup as often as the rate limit allows; without it, the owner's inbox
    could be flooded. Counted from an AuthEvent row, the same way user_limits counts the F7b emails.
    """
    if not owner.email:
        return
    one_day_ago = timezone.now() - timedelta(hours=24)

    with transaction.atomic():
        # One request per user at a time from here (the F7b lock), so two signups at the same moment can't both send it
        user_limits.lock_user_row(owner)
        if AuthEvent.objects.filter(user=owner, event=SIGNUP_NOTICE_SENT, created_at__gte=one_day_ago).exists():
            return
        log_auth_event(request, SIGNUP_NOTICE_SENT, user=owner)

    # Sent in the background (A10f) AFTER the lock is let go: the reply must not wait for the mail server (timing, X13)
    send_in_background(
        send_mail,
        subject=f"Someone tried to sign up with your {settings.APP_NAME} email",
        message=(
            f"Hi {owner.username},\n\n"
            f"Someone tried to create a new {settings.APP_NAME} account with this email address. You already have an "
            f"account, so nothing was created.\n\n"
            f"If it was you: sign in with your username ({owner.username}) or this email address. "
            f"Forgot your password? Tap \"Forgot password?\" on the sign-in screen.\n\n"
            f"If it wasn't you, you can ignore this email: nothing changed on your account."
        ),
        from_email=settings.DEFAULT_FROM_EMAIL,
        recipient_list=[owner.email],
    )


@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
@throttle_classes([SignupThrottle])          # A10a
@sensitive_variables("password", "password_confirm")   # F1: hidden on Django's error page
def api_signup(request):
    """
    POST /api/signup/
    Body: {"username", "email", "password", "password_confirm", "accept_terms": true, "confirm_18_plus": true}
    Returns 201: {"status": "code_required", "challenge_token", "email_hint": "j•••@gmail.com", "resend_in": 60,
                  "verify_email": true}

    F9a: creates the account as NOT activated and emails a 6-digit "verify your email" code (it replaces the activation link).
    The app opens its code page; the right code at login/verify/ activates the account AND signs in.
    """
    # F9a: these three can arrive as a list or a number from someone going around the app. Before, that crashed signup
    # with a 500 (same kind of bug F8c fixed in api_login). A non-text email is "not an email"; a non-text password is
    # treated as empty, so the normal password-rule sentence explains it.
    email = request.data.get('email')
    password = request.data.get('password')
    password_confirm = request.data.get('password_confirm')
    if not isinstance(password, str):
        password = ""
    if not isinstance(password_confirm, str):
        password_confirm = ""
    accept_terms = request.data.get('accept_terms') is True        # must be exactly true, not just "something"
    confirm_18_plus = request.data.get('confirm_18_plus') is True

    # ── Validation ──
    # F9a (decision X2): every check that DOESN'T depend on whether the email already has an account comes first, and
    # "email already has an account" comes LAST. Why: F8d will answer an existing email with the same reply as a new one.
    # If the email check came before the password check, "existing email + weak password" would get that reply while
    # "new email + weak password" got "password too short", and the difference would tell a stranger the email is taken.

    # F8a (audit A-4): the username rules: 3-30 characters, letters / numbers / . _ -, starting with a letter or number.
    # check_username also trims it and refuses anything that isn't text (a 300-character name used to crash with a 500).
    username, error = account_rules.check_username(request.data.get('username'))
    if error:
        return Response({"error": error}, status=400)
    if User.objects.filter(username__iexact=username).exists():
        return Response({"error": "That username is already taken."}, status=400)

    if email is None or email == "":
        return Response({"error": "Email is required."}, status=400)
    if not isinstance(email, str):
        return Response({"error": "That doesn't look like an email address."}, status=400)
    email = email.strip()
    if not email:
        return Response({"error": "Email is required."}, status=400)
    try:
        validate_email(email)          # Django's own "does this look like an email" check
    except ValidationError:
        return Response({"error": "That doesn't look like an email address."}, status=400)

    # A10e: the same password rules as change / set / reset (settings.AUTH_PASSWORD_VALIDATORS).
    # The user isn't saved yet, so give the rules an unsaved User: the "too similar to your username/email" check needs it.
    error = check_new_password(User(username=username, email=email), password, password_confirm)
    if error:
        return Response({"error": error}, status=400)

    if not accept_terms:
        return Response({"error": "Please accept the Terms and Privacy Policy."}, status=400)
    if not confirm_18_plus:
        return Response({"error": f"You must be 18 or older to use {settings.APP_NAME}."}, status=400)

    # One account per email (F8b: the one email finder; it ignores capitals and spaces).
    # F8d (audit A-5): an email that already has an account gets THE SAME reply as a new one (a decoy challenge, no account
    # made), so signup can't be used to find out who has an account. The owner gets a notice instead (at most once a day).
    email_key = email.lower()
    existing_account = account_rules.find_user_by_email(email)
    if existing_account is not None:
        return signup_existing_email_reply(request, existing_account, email, password)

    # ── Create the user + their security row together (both happen, or neither does) ──
    # F8a (audit A-15): the DATABASE has the final say on "taken": usernames are unique ignoring capitals (migration 0038)
    # and emails are unique (email_key). Two signups at the same moment can both pass the checks above; the database
    # then refuses the second one (IntegrityError) and nothing of it is saved. Instead of a 500, look again and give the
    # same sentence the checks above would have given.
    # F11: worked out once, so the security row and the history row record exactly the same moment and IP
    accepted_at = timezone.now()
    accepted_ip = get_client_ip(request)   # consent record: where they agreed from
    try:
        with transaction.atomic():
            user = User.objects.create_user(username=username, email=email, password=password)
            UserSecurity.objects.create(
                user=user,
                email_key=email_key,
                activated=False,
                terms_version=settings.TERMS_VERSION,
                terms_accepted_at=accepted_at,
                terms_accepted_ip=accepted_ip,
                confirmed_18_plus=True,
            )
            # F11: the first row of this account's Terms history (inside the same atomic block: all three rows are
            # saved, or none are)
            TermsAcceptance.objects.create(
                user=user,
                version=settings.TERMS_VERSION,
                accepted_at=accepted_at,
                ip_address=accepted_ip,
                confirmed_18_plus=True,
                how="signup",
            )
    except IntegrityError:
        if User.objects.filter(username__iexact=username).exists():
            return Response({"error": "That username is already taken."}, status=400)
        # F8d: the same email signed up at the same moment and the other request won: the same decoy reply as above
        existing_account = account_rules.find_user_by_email(email)
        if existing_account is not None:
            return signup_existing_email_reply(request, existing_account, email, password)
        raise   # some other rule refused it: not a "taken" case, so let the normal error handling deal with it
    log_auth_event(request, "signup", user=user, metadata={"method": "password"}, needs_attention=True)   # A10c

    # ── Email the "verify your email" code (F9a) ──
    # Counted in the account's daily budget of codes (F7b, decision X8). A brand-new account always has room.
    user_limits.reserve_code_email(request, user, "verify_email")
    # in_background (A10f): the reply doesn't wait for the mail server. That matters for F8d: its reply for an existing
    # email sends nothing, so a real reply that waited for an email would be slower and give the secret away.
    # If sending fails, the account still exists: the code page has "Resend code", and signing in later sends a new one.
    challenge = start_login_code(user, purpose="verify_email", in_background=True)

    # The same reply shape as a sign-in that needs a code, so the app opens the same code page
    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(email),
        "resend_in": RESEND_WAIT_SECONDS,
        "verify_email": True,
    }, status=201)

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def current_user(request):
    """
    GET /api/me/
    Returns the authenticated user's basic account info.
    """
    user = request.user
    google = SocialIdentity.objects.filter(user=user, provider="google").first()   # A8
    security = get_user_security(user)
    return Response({
        "user_id": user.id,
        "username": user.username,
        "email": user.email,
        "has_password": user.has_usable_password(),                   # A8: False for Google-only accounts
        "google_connected": google is not None,                       # A8
        "google_email": google.email_at_link if google else "",       # A8: shown in Settings
        # A9f: False = the Terms/Privacy Policy changed since this user last agreed -> the app shows the re-accept screen
        "terms_ok": security.terms_version == settings.TERMS_VERSION,
        # G-g: True = this user has never agreed to any version (a brand-new Google account), so the app says
        # "one last step" instead of "we've updated our terms"
        "terms_never_accepted": security.terms_version == "",
        "terms_version_required": settings.TERMS_VERSION,
        "terms_changes": settings.TERMS_CHANGES,   # what's new in this version (shown on "We've updated our terms")
        # K2: for the Account page's "84 MB of 1 GB used"
        "storage_used_bytes": storage_used_bytes(user),
        "storage_limit_bytes": STORAGE_QUOTA_BYTES,
    })

# ═══════════════════════════════════════════════════════════════
#  DATA-4 (app v2): account settings, business profile, layout profiles
# ═══════════════════════════════════════════════════════════════
# Same rules as market mode: one GET per model with only its fields, one xxx_to_json helper used by the GET and the
# writes (so the app can drop any reply straight into its cache), every write checks everything before saving.
# Account settings + profile are changed online only (AD-2); layout profiles also come through the app's outbox.
from .models import AccountSettings, BusinessProfile, LayoutProfile   # DATA-4
from .layout_settings import clean_layout_settings                    # DATA-4: what may go in a layout's settings JSON


def account_settings_to_json(row):
    return {
        "use_categories": row.use_categories,
        "use_subcategories": row.use_subcategories,
        "low_stock_default": row.low_stock_default,   # None = no low-stock warnings
        "updated_at": row.updated_at,
    }


def business_profile_to_json(profile):
    return {
        "display_name": profile.display_name,
        "business_name": profile.business_name,
        "business_type": profile.business_type,
        "logo_url": logo_address(profile),   # the private download address, or None
        "updated_at": profile.updated_at,
    }


def layout_profile_to_json(profile):
    return {
        "id": profile.id,
        "name": profile.name,
        "settings": profile.settings,
        "updated_at": profile.updated_at,
    }


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
def account_settings_get(request):
    """GET /api/account/settings/ : this account's settings (made with the defaults the first time)."""
    return Response(account_settings_to_json(AccountSettings.for_user(request.user)))


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def account_settings_update(request):
    """
    PUT /api/account/settings/update/
    Body (send any of them): {"use_categories": true, "use_subcategories": false, "low_stock_default": 3 or null}
    Returns the settings.
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body
    row = AccountSettings.for_user(request.user)

    # Partial update: a field is only read if it was sent. Everything is read BEFORE saving: one bad field = no change.
    changed_fields = []
    for field, label in [("use_categories", "Use categories"), ("use_subcategories", "Use subcategories")]:
        if field in data:
            value, problem = readers.read_yes_no(data.get(field), label)
            if problem is not None:
                return Response({"error": problem}, status=400)
            setattr(row, field, value)
            changed_fields.append(field)

    if "low_stock_default" in data:
        value = data.get("low_stock_default")
        if value is not None:   # null = "no low-stock warnings", which is allowed
            value, problem = readers.read_whole_number(value, "Low stock level", limits.LOW_STOCK_MIN, limits.LOW_STOCK_MAX)
            if problem is not None:
                return Response({"error": problem}, status=400)
        row.low_stock_default = value
        changed_fields.append("low_stock_default")

    # Only the fields that were sent: two devices changing different settings at the same moment don't undo each other.
    # updated_at must be listed too, or auto_now doesn't write it.
    row.save(update_fields=changed_fields + ["updated_at"])
    return Response(account_settings_to_json(row))


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
def business_profile_get(request):
    """GET /api/account/profile/ : the business profile (display name starts as the username)."""
    return Response(business_profile_to_json(BusinessProfile.for_user(request.user)))


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def business_profile_update(request):
    """
    PUT /api/account/profile/update/
    Body (send any of them): {"display_name": "Jay", "business_name": "Jay's Knits", "business_type": "clothing"}
    Returns the profile. (The logo has its own upload, because it's a file.)
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body
    profile = BusinessProfile.for_user(request.user)

    changed_fields = []
    if "display_name" in data:
        value, problem = readers.read_text(data.get("display_name"), "Display name", limits.DISPLAY_NAME_MIN, limits.DISPLAY_NAME_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        profile.display_name = value
        changed_fields.append("display_name")

    if "business_name" in data:
        value, problem = readers.read_text(data.get("business_name"), "Business name", limits.BUSINESS_NAME_MIN, limits.BUSINESS_NAME_MAX)
        if problem is not None:
            return Response({"error": problem}, status=400)
        profile.business_name = value
        changed_fields.append("business_name")

    if "business_type" in data:
        value = data.get("business_type")
        if value not in limits.BUSINESS_TYPES:
            return Response({"error": "Pick a business type from the list."}, status=400)
        profile.business_type = value
        changed_fields.append("business_type")

    profile.save(update_fields=changed_fields + ["updated_at"])
    return Response(business_profile_to_json(profile))


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
def layout_profile_list(request):
    """GET /api/layout-profiles/ : every layout profile of this account, ordered by id."""
    profiles = LayoutProfile.objects.filter(user=request.user).order_by("id")
    return Response([layout_profile_to_json(profile) for profile in profiles])


def layout_name_taken(user, name, except_id=None):
    """Is this name already used by another of this account's layout profiles? Capitals ignored ("Phone" = "phone")."""
    others = LayoutProfile.objects.filter(user=user, name__iexact=name)
    if except_id is not None:
        others = others.exclude(id=except_id)
    return others.exists()


def name_taken_response(name):
    return Response({"error": f"A layout profile called {name} already exists."}, status=400)


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def layout_profile_create(request):
    """
    POST /api/layout-profiles/create/
    Body: {"name": "Phone", "settings": {...}}   (settings may be left out: the app then uses its defaults)
    Returns the new profile (201).
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    name, problem = readers.read_text(data.get("name"), "Layout profile name", limits.LAYOUT_NAME_MIN, limits.LAYOUT_NAME_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)
    settings_json, problem = clean_layout_settings(data.get("settings", {}))
    if problem is not None:
        return Response({"error": problem}, status=400)

    with transaction.atomic():
        # Lock this account's user row: two creates at the same moment can't both see "9 profiles" and both make a 10th + 11th.
        user_limits.lock_user_row(request.user)
        if LayoutProfile.objects.filter(user=request.user).count() >= limits.LAYOUT_PROFILES_MAX:
            return Response({"error": f"You can have at most {limits.LAYOUT_PROFILES_MAX} layout profiles."}, status=400)
        if layout_name_taken(request.user, name):
            return name_taken_response(name)
        profile = LayoutProfile.objects.create(user=request.user, name=name, settings=settings_json)

    return Response(layout_profile_to_json(profile), status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def layout_profile_update(request, profile_id):
    """
    PUT /api/layout-profiles/<profile_id>/update/
    Body (send one or both): {"name": "Desktop", "settings": {...}}
    settings REPLACES the whole JSON (the app always sends all of it): the last change wins.
    Returns the profile.
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    with transaction.atomic():
        # Lock the user row, the same lock create uses: a rename can't race a create into the same name.
        user_limits.lock_user_row(request.user)
        profile = get_object_or_404(LayoutProfile, id=profile_id, user=request.user)   # someone else's → 404

        changed_fields = []
        if "name" in data:
            name, problem = readers.read_text(data.get("name"), "Layout profile name", limits.LAYOUT_NAME_MIN, limits.LAYOUT_NAME_MAX)
            if problem is not None:
                return Response({"error": problem}, status=400)
            if layout_name_taken(request.user, name, except_id=profile.id):
                return name_taken_response(name)
            profile.name = name
            changed_fields.append("name")

        if "settings" in data:
            settings_json, problem = clean_layout_settings(data.get("settings"))
            if problem is not None:
                return Response({"error": problem}, status=400)
            profile.settings = settings_json
            changed_fields.append("settings")

        profile.save(update_fields=changed_fields + ["updated_at"])

    return Response(layout_profile_to_json(profile))


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def layout_profile_delete(request, profile_id):
    """
    DELETE /api/layout-profiles/<profile_id>/delete/
    Refused for the account's last profile: every device needs one to show its pages.
    (A device that used the deleted profile moves to the first one left at its next refresh: the app does that, D5.)
    """
    with transaction.atomic():
        # Lock the user row: two devices deleting the last two profiles at the same moment can't leave none.
        user_limits.lock_user_row(request.user)
        profile = get_object_or_404(LayoutProfile, id=profile_id, user=request.user)
        if LayoutProfile.objects.filter(user=request.user).count() <= 1:
            return Response({"error": "You need at least one layout profile."}, status=400)
        profile.delete()

    return Response({"success": True})


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@throttle_classes([UserRateThrottle, UploadThrottle])   # uploads have their own hourly limit (F10c)
@idempotent   # a retried upload (reply lost) must not store the logo twice
def business_logo_upload(request):
    """
    POST /api/account/profile/logo/
    Content-Type: multipart/form-data, form field: image
    Replaces any logo. Returns the profile. (The same steps as upload_product_image.)
    """
    profile = BusinessProfile.for_user(request.user)

    image_file = request.FILES.get("image")
    if not image_file:
        return Response({"error": "No image provided"}, status=400)

    # K1: a real JPEG/PNG/WebP, 15 MB at most. Checked BEFORE the old logo is deleted, so a bad file changes nothing.
    error = check_image_upload(image_file)
    if error:
        return Response({"error": error}, status=400)

    # A 512 px WebP, upright, with the hidden data removed
    logo = process_logo(image_file)

    # Does it fit in the 1 GB? The old logo's space comes back, so it doesn't count.
    error = quota_error(request.user, logo.size, freed_bytes=profile.logo_bytes)
    if error:
        return Response({"error": error}, status=400)

    if profile.logo:
        profile.logo.delete(save=False)
    profile.logo = logo
    profile.logo_bytes = logo.size
    # Only the logo columns: a full save could undo a name change made while the picture was being shrunk
    profile.save(update_fields=["logo", "logo_bytes", "updated_at"])
    return Response(business_profile_to_json(profile))


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def business_logo_remove(request):
    """DELETE /api/account/profile/logo/remove/ : removes the logo (its space is free again). Returns the profile."""
    profile = BusinessProfile.for_user(request.user)
    if profile.logo:
        profile.logo.delete(save=False)
        profile.logo = None
    profile.logo_bytes = 0
    profile.save(update_fields=["logo", "logo_bytes", "updated_at"])
    return Response(business_profile_to_json(profile))


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@throttle_classes([FileDownloadThrottle])
def download_business_logo(request, file_label):
    """GET /api/files/logo/<fingerprint>.webp : the signed-in account's OWN logo (there's no way to ask for someone else's)."""
    profile = BusinessProfile.objects.filter(user=request.user).first()
    if profile is None or not profile.logo:
        raise Http404
    return send_stored_file(profile.logo)


# ═══════════════════════════════════════════════════════════════
#  DATA-2 (app v2): the product field list ("the menu")
#  Built-in fields: turn on/off, rename, move. Custom fields: also make, change the pick list, delete.
#  All of these need internet (AD-2); the app caches the list and works out everything else itself.
# ═══════════════════════════════════════════════════════════════

from .models import FieldDefinition   # DATA-2


def field_to_json(field):
    return {
        "id": field.id,
        "key": field.key,               # "sku", "cost"... for built-ins; "" for custom fields
        "label": field.label,
        "kind": field.kind,
        "choices": field.choices,       # the pick-list options ([] for other kinds)
        "enabled": field.enabled,
        "position": field.position,
        "is_builtin": field.is_builtin,
        "updated_at": field.updated_at,
    }


def field_label_taken(user, label, except_id=None):
    """Is this name already used by another of this account's fields (built-in or custom)? Capitals ignored (D14)."""
    others = FieldDefinition.objects.filter(user=user, label__iexact=label)
    if except_id is not None:
        others = others.exclude(id=except_id)
    return others.exists()


def field_label_taken_response(label):
    return Response({"error": f"A field called {label} already exists."}, status=400)


def read_field_options(value):
    """The options of a pick-list field: the shared reader, plus "at least one" (a pick list with nothing to pick is useless)."""
    options, problem = readers.read_choice_list(value)
    if problem is not None:
        return None, problem
    if len(options) == 0:
        return None, "A pick list needs at least one option."
    return options, None


@api_view(['GET'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
def field_list(request):
    """
    GET /api/fields/ : every product field of this account, in form order (position, then id).
    The built-in rows are made the first time (a brand-new account has none yet), so there's no sign-up step.
    """
    FieldDefinition.ensure_builtins(request.user)
    fields = FieldDefinition.objects.filter(user=request.user).order_by("position", "id")
    return Response([field_to_json(field) for field in fields])


@api_view(['POST'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def field_create(request):
    """
    POST /api/fields/create/
    Body: {"label": "Yarn weight", "kind": "choice", "choices": ["DK", "Chunky"]}   (choices only for kind "choice")
    Makes a CUSTOM field, switched on and put last on the form. Returns it (201).
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    # Review fix: make sure the built-ins exist FIRST (a new account may create before it ever asked for the list).
    # Otherwise a custom field called "Cost" would take that name, and the built-in Cost could never be added.
    FieldDefinition.ensure_builtins(request.user)

    label, problem = readers.read_text(data.get("label"), "Field name", limits.FIELD_LABEL_MIN, limits.FIELD_LABEL_MAX)
    if problem is not None:
        return Response({"error": problem}, status=400)

    kind = data.get("kind")
    if kind not in limits.FIELD_KINDS:
        return Response({"error": "Kind must be one of: " + ", ".join(limits.FIELD_KINDS) + "."}, status=400)

    # Only a pick list has options; for any other kind "choices" is ignored
    choices = []
    if kind == "choice":
        choices, problem = read_field_options(data.get("choices"))
        if problem is not None:
            return Response({"error": problem}, status=400)

    with transaction.atomic():
        # Lock this account's user row: two creates at the same moment can't both see "29 fields" and both make a 30th + 31st,
        # and can't both take the same name.
        user_limits.lock_user_row(request.user)
        if FieldDefinition.objects.filter(user=request.user, is_builtin=False).count() >= limits.CUSTOM_FIELDS_MAX:
            return Response({"error": f"You can have at most {limits.CUSTOM_FIELDS_MAX} custom fields."}, status=400)
        if field_label_taken(request.user, label):
            return field_label_taken_response(label)

        # Last on the form: one more than the biggest position so far
        biggest = FieldDefinition.objects.filter(user=request.user).aggregate(Max("position"))["position__max"]
        if biggest is None:
            biggest = 0
        field = FieldDefinition.objects.create(user=request.user, key="", label=label, kind=kind, choices=choices,
                                               enabled=True, position=biggest + 1, is_builtin=False)

    return Response(field_to_json(field), status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def field_update(request, field_id):
    """
    PUT /api/fields/<field_id>/update/
    Body (send any of them): {"label": "Yarn colour", "enabled": false, "choices": ["DK", "Aran"], "position": 3}
    - Turning a field off keeps every product's value for it (hidden, not deleted).
    - "choices" only for a custom pick list. Removing an option leaves products that use it alone (Q-F4).
    - The kind never changes (delete + make a new field instead), so "kind" is ignored.
    - Moving: the app sends the new position of each field that moved (two calls for a swap).
    Returns the field.
    """
    data, bad_body = readers.body_as_dict(request)
    if bad_body is not None:
        return bad_body

    with transaction.atomic():
        # The same lock as create: a rename can't race a create into the same name
        user_limits.lock_user_row(request.user)
        field = get_object_or_404(FieldDefinition, id=field_id, user=request.user)   # someone else's → 404

        # Step 1: read everything that was sent; nothing is saved until all of it is fine
        changed_fields = []
        if "label" in data:
            label, problem = readers.read_text(data.get("label"), "Field name", limits.FIELD_LABEL_MIN, limits.FIELD_LABEL_MAX)
            if problem is not None:
                return Response({"error": problem}, status=400)
            if field_label_taken(request.user, label, except_id=field.id):
                return field_label_taken_response(label)
            field.label = label
            changed_fields.append("label")

        if "enabled" in data:
            enabled, problem = readers.read_yes_no(data.get("enabled"), "Enabled")
            if problem is not None:
                return Response({"error": problem}, status=400)
            field.enabled = enabled
            changed_fields.append("enabled")

        if "choices" in data:
            if field.kind != "choice":
                return Response({"error": "Only pick-list fields have options."}, status=400)
            choices, problem = read_field_options(data.get("choices"))
            if problem is not None:
                return Response({"error": problem}, status=400)
            field.choices = choices
            changed_fields.append("choices")

        if "position" in data:
            position, problem = readers.read_whole_number(data.get("position"), "Position", 0, limits.FIELD_POSITION_MAX)
            if problem is not None:
                return Response({"error": problem}, status=400)
            field.position = position
            changed_fields.append("position")

        # Step 2: save only what changed
        field.save(update_fields=changed_fields + ["updated_at"])

    return Response(field_to_json(field))


@api_view(['DELETE'])
@permission_classes([IsAuthenticated, HasAcceptedTerms])
@idempotent
def field_delete(request, field_id):
    """
    DELETE /api/fields/<field_id>/delete/
    Deletes a CUSTOM field and removes its value from every product of this account, in one transaction (all or nothing).
    Built-in fields can't be deleted, only turned off.
    Returns {"success": true, "values_removed": <how many products had a value>}.
    """
    with transaction.atomic():
        user_limits.lock_user_row(request.user)
        field = get_object_or_404(FieldDefinition, id=field_id, user=request.user)
        if field.is_builtin:
            return Response({"error": "Built-in fields can be turned off, not deleted."}, status=400)

        # The value is stored under the field's id, as text (field_values.py)
        key = str(field.id)
        values_removed = 0
        # has_key = only products whose custom_values contains this key (PostgreSQL looks inside the JSON for us)
        for product in Product.objects.filter(user=request.user, custom_values__has_key=key):
            product.custom_values.pop(key, None)
            # Only this column: a full save could undo a stock change made at the same moment
            product.save(update_fields=["custom_values"])
            values_removed += 1

        field.delete()

    return Response({"success": True, "values_removed": values_removed})
