import csv                                     # CSV export
from decimal import Decimal, InvalidOperation  # exact money maths (market mode)

from django.contrib.auth import authenticate
from django.contrib.auth.models import User
from django.db import transaction              # "all of these DB changes happen, or none of them"
from django.db.models import Max, Prefetch
from django.http import HttpResponse
from django.shortcuts import get_object_or_404
from django.utils import timezone

from rest_framework.authtoken.models import Token
from rest_framework.decorators import api_view, permission_classes, authentication_classes
from rest_framework.permissions import IsAuthenticated, AllowAny
from rest_framework.response import Response
import hmac   # compare_digest: compares two secrets safely (always takes the same time, so it leaks nothing)
from .idempotency import idempotent
from .models import Product, Category, SubCategory, PatternFile, Market, Sale, SaleItem, StockSnapshot, MarketExpense, DeviceSession,ActivationLink,EmailCode
from .serializers import ProductDetailSerializer, CategorySerializer, SubCategorySerializer
from .services import create_pattern_files, process_csv_upload
from knox.models import AuthToken   # knox's token table (stores a hash, not the real token)
from .models import Product, Category, SubCategory, DeviceSession, UserSecurity

import hashlib    # sha256: turn a secret into a hash we can safely store
import secrets    # cryptographically strong random strings (the secret in the activation link)
from datetime import timedelta

from django.conf import settings
from django.core.mail import send_mail
from django.core.validators import validate_email
from django.core.exceptions import ValidationError
# ═══════════════════════════════════════════════════════════════
#  Auth — Login endpoint (token-based)
# ═══════════════════════════════════════════════════════════════
MAX_DEVICES_PER_USER = 10   # signing in on an 11th device signs out the oldest one

def get_user_security(user):
    """
    Returns this user's UserSecurity row, creating it if it doesn't exist yet.
    Old accounts made before this table existed get their row the first time this runs (not activated).
    """
    # get_or_create = "find the row for this user, or make one with these starting values"
    security, created = UserSecurity.objects.get_or_create(
        user=user,
        defaults={'email_key': user.email.lower() if user.email else None},
    )
    return security

def hash_secret(raw_secret):
    """sha256 of a secret. The same secret always gives the same hash, but the hash can't be turned back into the secret."""
    return hashlib.sha256(raw_secret.encode()).hexdigest()

def hide_email(email):
    """'jayden@gmail.com' -> 'j•••@gmail.com', so replies can mention the address without showing all of it."""
    name, _, domain = email.partition("@")
    return f"{name[:1]}•••@{domain}"


def send_activation_email(user):
    """Makes a fresh one-time activation link for this user and emails it."""
    # Step 1: any older unused links stop working, so only the newest email's button works
    ActivationLink.objects.filter(user=user, used_at__isnull=True).delete()

    # Step 2: a new random secret. Only its hash is saved; the secret itself only exists in the email.
    raw_secret = secrets.token_urlsafe(32)
    ActivationLink.objects.create(
        user=user,
        token_hash=hash_secret(raw_secret),
        expires_at=timezone.now() + timedelta(hours=24),
    )

    # Step 3: the link the button opens
    link = f"{settings.PUBLIC_API_BASE}/api/activate/{raw_secret}/"

    # Step 4: send it. Plain text for simple email apps, plus an HTML version with a real button.
    text_body = (
        f"Hi {user.username},\n\n"
        f"Welcome to UNNAMEDAPP! Activate your account by opening this link:\n{link}\n\n"
        f"The link works once and expires in 24 hours.\n"
        f"Didn't sign up? You can ignore this email."
    )
    html_body = (
        f"<p>Hi {user.username},</p>"
        f"<p>Welcome to UNNAMEDAPP! Tap the button to activate your account.</p>"
        f'<p><a href="{link}" style="background:#7c3aed;color:#fff;padding:12px 20px;'
        f'border-radius:8px;text-decoration:none;display:inline-block;">Activate my account</a></p>'
        f"<p>The link works once and expires in 24 hours.<br>Didn't sign up? You can ignore this email.</p>"
    )
    send_mail(
        subject="Activate your Vividly Hooked account",
        message=text_body,
        html_message=html_body,
        from_email=settings.DEFAULT_FROM_EMAIL,
        recipient_list=[user.email],
    )
CODE_LIFETIME_MINUTES = 10
MAX_CODE_ATTEMPTS = 5
MAX_CODE_EMAILS = 5        # per sign-in attempt
RESEND_WAIT_SECONDS = 60


def make_six_digit_code():
    """A random number from 000000 to 999999, as text. secrets = truly unpredictable (unlike random)."""
    return f"{secrets.randbelow(1_000_000):06d}"


def hash_code(code):
    """Hash the code TOGETHER with SECRET_KEY. Even with a copy of the database, nobody can try all
    million codes against the hash without also knowing the secret key."""
    return hash_secret(settings.SECRET_KEY + ":" + code)


def send_login_code_email(user, code):
    send_mail(
        subject=f"Your UNNAMEDAPP sign-in code: {code}",
        message=(
            f"Hi {user.username},\n\n"
            f"Your sign-in code is: {code}\n\n"
            f"It expires in {CODE_LIFETIME_MINUTES} minutes.\n"
            f"If you didn't just try to sign in, someone may know your password. Please change it."
        ),
        from_email=settings.DEFAULT_FROM_EMAIL,
        recipient_list=[user.email],
    )


def start_login_code(user):
    """Emails a fresh sign-in code and returns the raw challenge secret for the app."""
    # Step 1: older unused sign-in codes for this user stop working
    EmailCode.objects.filter(user=user, purpose="login", used_at__isnull=True).delete()

    # Step 2: the two secrets
    raw_challenge = secrets.token_urlsafe(32)
    code = make_six_digit_code()

    # Step 3: save only their hashes
    now = timezone.now()
    EmailCode.objects.create(
        user=user,
        purpose="login",
        challenge_hash=hash_secret(raw_challenge),
        code_hash=hash_code(code),
        last_sent_at=now,
        expires_at=now + timedelta(minutes=CODE_LIFETIME_MINUTES),
    )

    # Step 4: email the code (the challenge goes back to the app in the reply, never by email)
    send_login_code_email(user, code)
    return raw_challenge


def find_open_login_code(raw_challenge):
    """The EmailCode row for this challenge, or None if it's unknown, used, expired or out of tries."""
    row = (EmailCode.objects
           .filter(challenge_hash=hash_secret(raw_challenge), purpose="login")
           .select_related('user')
           .first())
    if row is None:
        return None
    if row.used_at is not None or row.expires_at < timezone.now() or row.attempts >= MAX_CODE_ATTEMPTS:
        return None
    return row

def simple_page(title, message):
    """A tiny HTML page for the browser (used by the activation link). No template file needed."""
    html = (
        "<!DOCTYPE html><html><head><meta name='viewport' content='width=device-width, initial-scale=1'>"
        f"<title>{title}</title></head>"
        "<body style='font-family:sans-serif;max-width:420px;margin:60px auto;padding:0 20px;text-align:center;'>"
        f"<h2>{title}</h2><p>{message}</p></body></html>"
    )
    return HttpResponse(html)
def create_device_token(request, user):
    """
    Every successful sign-in ends here (login and signup now, Google later), so the rules live in ONE place.
    Returns (token_row, raw_token), the same two things AuthToken.objects.create gives back.
    """
    # Step 1: tidy up. Delete this user's tokens that have already expired (their DeviceSession rows go with them).
    AuthToken.objects.filter(user=user, expiry__lt=timezone.now()).delete()

    # Step 2: at most MAX_DEVICES_PER_USER devices. If full, sign out the OLDEST until there's room for this one.
    tokens = AuthToken.objects.filter(user=user).order_by('created')
    while tokens.count() >= MAX_DEVICES_PER_USER:
        tokens.first().delete()

    # Step 3: make the new token (knox only stores its hash)
    token_row, raw_token = AuthToken.objects.create(user=user)

    # Step 4: remember which device it is. The app sends these; [:100] / [:30] cut off anything too long.
    DeviceSession.objects.create(
        user=user,
        token=token_row,
        device_name=(request.data.get('device_name') or '')[:100],
        platform=(request.data.get('platform') or '')[:30],
    )

    return token_row, raw_token
def activate_account(request, secret):
    """
    GET /api/activate/<secret>/   (opened from the email, in a browser)
    Marks the account as activated. Never gives out a login token: the user signs in from the app afterwards.
    """
    # Step 1: find the link by the HASH of the secret (we never stored the secret itself)
    link = ActivationLink.objects.filter(token_hash=hash_secret(secret)).select_related('user').first()

    # Step 2: unknown, already used, or too old? Say so plainly.
    if link is None:
        return simple_page("Link not valid", "This activation link isn't valid. Request a new one from the app.")
    if link.used_at is not None:
        return simple_page("Already used", "This link was already used. If your account is activated, just sign in.")
    if link.expires_at < timezone.now():
        return simple_page("Link expired", "This link has expired. Request a new one from the app.")

    # Step 3: use up the link and activate the account
    link.used_at = timezone.now()
    link.save()

    security = get_user_security(link.user)
    security.activated = True
    security.activated_at = timezone.now()
    security.save()

    return simple_page("Account activated", "You can go back to the Vividly Hooked app and sign in.")

@api_view(['POST'])
@authentication_classes([])          # no token: the user can't sign in yet
@permission_classes([AllowAny])
def resend_activation(request):
    """
    POST /api/activate/resend/
    Body: {"username": "..."}   (a username OR an email both work)
    Always replies {"status": "sent_if_needed"}, so it never reveals whether an account exists.
    """
    same_reply = Response({"status": "sent_if_needed"})
    value = (request.data.get('username') or '').strip()
    if not value:
        return same_reply

    # Step 1: find the account by username, or else by email
    user = User.objects.filter(username__iexact=value).first()
    if user is None:
        user = User.objects.filter(email__iexact=value).first()

    # Step 2: nothing to send? (no such account, no email on it, or already activated). Same reply, no email.
    if user is None or not user.email:
        return same_reply
    if get_user_security(user).activated:
        return same_reply

    # Step 3: basic limit: at most one email a minute per account (stops someone flooding an inbox)
    newest_link = ActivationLink.objects.filter(user=user).order_by('-created_at').first()
    if newest_link is not None and newest_link.created_at > timezone.now() - timedelta(seconds=60):
        return same_reply

    # Step 4: send a fresh link (send_activation_email also kills the older unused link)
    try:
        send_activation_email(user)
    except Exception as error:
        print(f"Resend activation email failed for user {user.id}: {error}")

    return same_reply
@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])  # no token needed — this IS the login
def api_login(request):
    """
    POST /api/login/
    Body: {"username": "...", "password": "..."}
    Returns: {"token": "abc123...", "user_id": 1, "username": "jayden"}

    The mobile app stores this token and sends it with every future request
    as the header: Authorization: Token abc123...
    """
    # Step 1: read credentials from the request body
    username = request.data.get('username')
    password = request.data.get('password')

    # Step 2: verify using Django's built-in authentication
    user = authenticate(username=username, password=password)

    # Step 3: reject if credentials are wrong
    if user is None:
        return Response({'error': 'Invalid credentials'}, status=401)
    # Step 3b: right password, but has the account been activated (email button tapped)?
    # This check comes AFTER the password check on purpose: someone without the password can't learn anything here.
    security = get_user_security(user)
    if not security.activated:
        return Response({
            "status": "not_activated",
            "error": "Please activate your account first. Check your email for the activation link.",
            "email_hint": hide_email(user.email) if user.email else "",
        }, status=403)
    # Step 4: right password + activated → email a 6-digit code. Still NO token: that comes from login/verify/.
    if not user.email:
        return Response({"error": "This account has no email address, so a sign-in code can't be sent."}, status=400)
    try:
        challenge = start_login_code(user)
    except Exception as error:
        print(f"Sign-in code email failed for user {user.id}: {error}")
        return Response({"error": "Couldn't send your sign-in code. Please try again."}, status=503)

    # Step 5: tell the app to show the code screen. It keeps challenge_token in memory and sends it back with the code.
    return Response({
        "status": "code_required",
        "challenge_token": challenge,
        "email_hint": hide_email(user.email),
        "resend_in": RESEND_WAIT_SECONDS,
    })
@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
def login_verify(request):
    """
    POST /api/login/verify/
    Body: {"challenge_token": "...", "code": "123456", "device_name": "...", "platform": "..."}
    Right code → the token (same reply shape as login used to give).
    """
    raw_challenge = (request.data.get('challenge_token') or '').strip()
    code = (request.data.get('code') or '').strip()

    # Step 1: find this sign-in attempt (unknown / used / expired / out of tries → start again)
    row = find_open_login_code(raw_challenge)
    if row is None:
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 2: wrong code? Count it and say how many tries are left.
    if not hmac.compare_digest(row.code_hash, hash_code(code)):
        row.attempts += 1
        row.save()
        attempts_left = MAX_CODE_ATTEMPTS - row.attempts
        if attempts_left <= 0:
            return Response({"status": "start_again", "error": "Too many wrong codes. Please sign in again."}, status=400)
        return Response({"error": "That code isn't right.", "attempts_left": attempts_left}, status=400)

    # Step 3: right code → use it up (it can never work twice), then sign this device in
    row.used_at = timezone.now()
    row.save()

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
def login_resend(request):
    """
    POST /api/login/resend/
    Body: {"challenge_token": "..."}
    Emails a NEW code for the same sign-in attempt (the old code stops working).
    """
    raw_challenge = (request.data.get('challenge_token') or '').strip()

    # Step 1: same lookup as verify
    row = find_open_login_code(raw_challenge)
    if row is None:
        return Response({"status": "start_again", "error": "This code has expired. Please sign in again."}, status=400)

    # Step 2: one email a minute
    seconds_since_last = (timezone.now() - row.last_sent_at).total_seconds()
    if seconds_since_last < RESEND_WAIT_SECONDS:
        wait = int(RESEND_WAIT_SECONDS - seconds_since_last) + 1
        return Response({"error": "Please wait before asking for another code.", "resend_in": wait}, status=429)

    # Step 3: at most MAX_CODE_EMAILS per sign-in
    if row.send_count >= MAX_CODE_EMAILS:
        return Response({"status": "start_again", "error": "Too many codes sent. Please sign in again later."}, status=429)

    # Step 4: new code, fresh 10 minutes, tries reset
    code = make_six_digit_code()
    now = timezone.now()
    row.code_hash = hash_code(code)
    row.attempts = 0
    row.send_count += 1
    row.last_sent_at = now
    row.expires_at = now + timedelta(minutes=CODE_LIFETIME_MINUTES)
    row.save()

    try:
        send_login_code_email(row.user, code)
    except Exception as error:
        print(f"Resend sign-in code failed for user {row.user.id}: {error}")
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

    return Response(status=204)   # 204 = "done, nothing to send back"


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def api_logout_all(request):
    """
    POST /api/logout-all/
    Signs out EVERY phone this user is signed in on (e.g. a phone was lost or stolen).
    """
    # Delete every token that belongs to this user, and count how many there were
    deleted_count, _ = AuthToken.objects.filter(user=request.user).delete()

    return Response({"signed_out_devices": deleted_count})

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

    session.token.delete()   # the device can't use its token anymore; this row is deleted with it (CASCADE)
    return Response(status=204)
# ═══════════════════════════════════════════════════════════════
#  Inventory — Product endpoints
# ═══════════════════════════════════════════════════════════════


@api_view(['GET'])
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
def product_detail(request, product_id):
    """
    GET /api/products/<product_id>/
    Returns full product detail — same shape as create/update product responses.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def category_list(request):
    """
    GET /api/categories/
    Returns: [{"id": 1, "name": "Yarn"}, ...]
    """
    categories = Category.objects.filter(user=request.user)
    return Response([{"id": c.id, "name": c.name} for c in categories])


@api_view(['GET'])
@permission_classes([IsAuthenticated])
def subcategory_list(request):
    """
    GET /api/subcategories/
    Returns: [{"id": 1, "name": "Hats"}, ...]
    """
    subcategories = SubCategory.objects.filter(user=request.user)
    return Response([{"id": s.id, "name": s.name} for s in subcategories])

@api_view(['POST'])
@permission_classes([IsAuthenticated])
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
    action = request.data.get("action")
    active_market = Market.objects.filter(user=request.user, is_active=True).first()

    if action == "add":
        product.stock_quantity += 1
        if active_market:
            snapshot, _ = StockSnapshot.objects.get_or_create(
                market=active_market,
                product=product,
                defaults={
                    'product_name_snapshot': product.name,
                    'product_sku_snapshot': product.sku,
                    'stock_at_start': 0,
                }
            )
            snapshot.stock_at_start += 1
            snapshot.save()
    elif action == "minus":
        if product.stock_quantity <= 0:
            return Response({"error": "Cannot go below 0"}, status=400)
        product.stock_quantity -= 1

    product.save()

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
@permission_classes([IsAuthenticated])
def edit_category(request, category_id):
    """
    PUT /api/categories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 3, "name": "New Name"}

    Validation mirrors CategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check (excluding self)
    - Name gets title-cased for prettiness
    """
    category = get_object_or_404(Category, id=category_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=category_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    category.name = new_name.title()
    category.save()
    return Response({"id": category.id, "name": category.name})


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def edit_subcategory(request, subcategory_id):
    """
    PUT /api/subcategories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 1, "name": "New Name"}
    """
    sub = get_object_or_404(SubCategory, id=subcategory_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=subcategory_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    sub.name = new_name.title()
    sub.save()
    return Response({"id": sub.id, "name": sub.name})
# ═══════════════════════════════════════════════════════════════
#  Create Product
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def create_product(request):
    data = request.data

    # ── Validation (same rules as ProductForm.clean methods) ──
    name = (data.get('name') or '').strip()
    if len(name) < 3:
        return Response({"error": "Product name must be at least 3 characters."}, status=400)
    if len(name) > 255:
        return Response({"error": "Product name must be under 255 characters."}, status=400)

    sku = data.get('sku')
    if sku is None or sku < 0:
        return Response({"error": "SKU is required and must be 0 or greater."}, status=400)
    if Product.objects.filter(sku=sku, user=request.user).exists():
        max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
        return Response({"error": f"SKU {sku} is already taken. Next available: {max_sku + 1}"}, status=400)

    price = data.get('price')
    if price is None or price < 0:
        return Response({"error": "Price is required and must be 0 or greater."}, status=400)
    if price > 9999.99:
        return Response({"error": "Price cannot exceed $9,999.99."}, status=400)

    stock = data.get('stock_quantity')
    if stock is None or stock < 0:
        return Response({"error": "Stock quantity is required and must be 0 or greater."}, status=400)

    # ── Create the product ──
    product = Product.objects.create(
        user=request.user,
        sku=sku,
        name=name,
        price=price,
        stock_quantity=stock,
        discontinued=data.get('discontinued', False),
        description=data.get('description', ''),
        patternDescription=data.get('patternDescription', ''),
    )

    # ── Set categories (many-to-many) ──
    category_ids = data.get('categories', [])
    if category_ids:
        # Only allow categories that belong to this user
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    sub_category_id = data.get('sub_category')
    if sub_category_id:
        product.subCategory = SubCategory.objects.filter(id=sub_category_id, user=request.user).first()
        product.save()

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data, status=201)


# ═══════════════════════════════════════════════════════════════
#  Add Pattern Files to a Product (separate endpoint for file uploads)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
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

    # ── Pull the same lists the HTML form submits ──
    pattern_names = request.POST.getlist('pattern_name')
    pattern_types = request.POST.getlist('pattern_type')
    pattern_urls = request.POST.getlist('pattern_url')
    pattern_files = request.FILES.getlist('pattern_file')

    # ── Shared logic from services.py ──
    create_pattern_files(product, pattern_names, pattern_types, pattern_urls, pattern_files)

    # Return the updated product with its patterns
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Suggested SKU — returns the next available SKU number
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def suggested_sku(request):
    """
    GET /api/products/suggested-sku/
    Returns: {"suggested_sku": 106}

    Same logic as the create view: max existing SKU + 1.
    """
    max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
    return Response({"suggested_sku": int(max_sku) + 1})


# ═══════════════════════════════════════════════════════════════
#  Create / Delete Category
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
def create_category(request):
    """
    POST /api/categories/create/
    Body: {"name": "Animals"}
    Returns the created category as JSON.

    Validation mirrors CategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check
    - Name gets title-cased for prettiness
    """
    name = (request.data.get('name') or '').strip()

    if len(name) < 3:
        return Response({"error": "Category name must be at least 3 characters."}, status=400)

    # Case insensitive duplicate check
    if Category.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a category.'}, status=400)

    category = Category.objects.create(name=name.title(), user=request.user)
    serializer = CategorySerializer(category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
def create_subcategory(request):
    """
    POST /api/subcategories/create/
    Body: {"name": "Whales"}
    Returns the created subcategory as JSON.

    Validation mirrors SubCategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check
    - Name gets title-cased for prettiness
    """
    name = (request.data.get('name') or '').strip()

    if len(name) < 3:
        return Response({"error": "Subcategory name must be at least 3 characters."}, status=400)

    if SubCategory.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a subcategory.'}, status=400)

    sub_category = SubCategory.objects.create(name=name.title(), user=request.user)
    serializer = SubCategorySerializer(sub_category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_subcategory(request, subcategory_id):
    """
    DELETE /api/subcategories/<id>/
    Deletes a subcategory. Returns 204 No Content on success.
    """
    deleted_count, _ = SubCategory.objects.filter(id=subcategory_id, user=request.user).delete()
    if deleted_count == 0:
        return Response({"error": "Subcategory not found."}, status=404)
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  CSV Upload
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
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

    Updates an existing product's core fields.
    Returns the updated product as JSON.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    data = request.data

    # ── Validation (same rules as ProductEditForm.clean methods) ──
    name = (data.get('name') or '').strip()
    if name:
        if len(name) < 3:
            return Response({"error": "Product name must be at least 3 characters."}, status=400)
        if len(name) > 255:
            return Response({"error": "Product name must be under 255 characters."}, status=400)
        product.name = name

    if 'price' in data:
        price = data['price']
        if price is None or price < 0:
            return Response({"error": "Price must be 0 or greater."}, status=400)
        if price > 9999.99:
            return Response({"error": "Price cannot exceed $9,999.99."}, status=400)
        product.price = price

    if 'stock_quantity' in data:
        stock = data['stock_quantity']
        if stock is None or stock < 0:
            return Response({"error": "Stock quantity must be 0 or greater."}, status=400)
        product.stock_quantity = stock

    # SKU change — check for duplicates (excluding self)
    # (compare to the product's own current SKU — the URL now carries the id, not the SKU)
    if 'sku' in data and data['sku'] != product.sku:
        new_sku = data['sku']
        if new_sku is None or new_sku < 0:
            return Response({"error": "SKU must be 0 or greater."}, status=400)
        if Product.objects.filter(sku=new_sku, user=request.user).exclude(pk=product.pk).exists():
            max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
            return Response({"error": f"SKU {new_sku} is already taken. Next available: {max_sku + 1}"}, status=400)
        product.sku = new_sku

    if 'discontinued' in data:
        product.discontinued = data['discontinued']

    if 'description' in data:
        product.description = data['description']

    if 'patternDescription' in data:
        product.patternDescription = data['patternDescription']

    product.save()

    # ── Set categories (many-to-many) ──
    if 'categories' in data:
        category_ids = data['categories']
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    if 'sub_category' in data:
        sub_id = data['sub_category']
        if sub_id:
            product.subCategory = SubCategory.objects.filter(id=sub_id, user=request.user).first()
        else:
            product.subCategory = None
        product.save()

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Delete
# ═══════════════════════════════════════════════════════════════

@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def delete_product(request, product_id):
    """
    DELETE /api/products/<product_id>/delete/
    Deletes a product. Returns 204 No Content on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    product.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Image upload / remove
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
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

    # Delete old image if one exists
    if product.image:
        product.image.delete(save=False)

    product.image = image_file
    product.save()
    return Response({"success": True, "image_url": product.image.url})


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def remove_product_image(request, product_id):
    """
    DELETE /api/products/<product_id>/image/remove/
    Removes the product's image. Returns 200 on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    if product.image:
        product.image.delete(save=False)
        product.image = None
        product.save()

    return Response({"success": True})


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Pattern file add / delete
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent   # a retried pattern upload (reply lost) must not create it twice
def add_pattern(request, product_id):
    """
    POST /api/products/<product_id>/patterns/add/
    For links — JSON body: {"name": "Main", "type": "link", "url": "https://..."}
    For files — multipart/form-data: name, type="file", pattern_file

    Returns the created pattern as JSON.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

    # request.data handles both JSON and multipart
    name = (request.data.get("name") or "").strip()
    pattern_type = request.data.get("type", "file")

    if not name:
        return Response({"error": "Name is required"}, status=400)

    if pattern_type == "link":
        url = (request.data.get("url") or "").strip()
        if not url:
            return Response({"error": "URL is required"}, status=400)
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
        pattern = PatternFile.objects.create(product=product, name=name, file=pattern_file)
        return Response({
            "success": True,
            "pattern": {
                "id": pattern.id,
                "name": pattern.name,
                "url": pattern.file.url,
                "is_link": False,
            },
        }, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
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
        "created_at": sale.created_at,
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


# ── Small reading helpers (the app might send "12.5", 12.5 or 12) ──

def read_money(value):
    """
    Turns what the app sent into a Decimal with 2 decimal places (12.5 -> Decimal("12.50")).
    Returns None if it isn't a real number. Decimal instead of float so money adds up exactly.
    """
    try:
        number = Decimal(str(value))
    except (InvalidOperation, ValueError, TypeError):
        return None
    if not number.is_finite():     # Decimal accepts "NaN" and "Infinity", we don't
        return None
    return number.quantize(Decimal("0.01"))


def read_whole_number(value):
    """Turns what the app sent into an int. Returns None if it isn't one."""
    try:
        return int(value)
    except (ValueError, TypeError):
        return None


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
@permission_classes([IsAuthenticated])
def market_list(request):
    """
    GET /api/markets/
    Every market this user has (running and ended).
    """
    markets = Market.objects.filter(user=request.user).order_by('id')
    return Response([market_to_json(m) for m in markets])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def market_create(request):
    """
    POST /api/markets/create/
    Body: {"name": "Saturday Market", "notes": "Downtown pavilion"}     (notes is optional)

    Starts a market. Only one market can be running at a time.
    Also saves how much stock every (not discontinued) product has right now,
    so the app can work out "% sold" later.

    Returns: {"market": {...}, "stock_snapshots": [{...}, ...]}
    """
    name = (request.data.get('name') or '').strip()
    notes = (request.data.get('notes') or '').strip()

    # ── Check everything first ──
    if not name:
        return Response({"error": "Market name is required."}, status=400)
    if len(name) > 255:
        return Response({"error": "Market name must be under 255 characters."}, status=400)
    if Market.objects.filter(user=request.user, is_active=True).exists():
        return Response({"error": "You already have a running market. End it before starting a new one."}, status=400)

    # ── Save ──
    with transaction.atomic():
        market = Market.objects.create(user=request.user, name=name, notes=notes, is_active=True)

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

    # Read them back so every snapshot has its id
    saved_snapshots = StockSnapshot.objects.filter(market=market).order_by('id')
    return Response({
        "market": market_to_json(market),
        "stock_snapshots": [stock_snapshot_to_json(s) for s in saved_snapshots],
    }, status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
@idempotent
def market_update(request, market_id):
    """
    PUT /api/markets/<market_id>/update/
    Body: {"name": "New name", "notes": "New notes"}     (send one or both)

    Works on running and ended markets. Returns the market.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    data = request.data

    if 'name' in data:
        name = (data.get('name') or '').strip()
        if not name:
            return Response({"error": "Market name can't be empty."}, status=400)
        if len(name) > 255:
            return Response({"error": "Market name must be under 255 characters."}, status=400)
        market.name = name

    if 'notes' in data:
        market.notes = (data.get('notes') or '').strip()

    market.save()
    return Response(market_to_json(market))


@api_view(['POST'])
@permission_classes([IsAuthenticated])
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
    market.save()
    return Response(market_to_json(market))


# ═══════════════════════════════════════════════════════════════
#  Stock snapshots (read only — made by market_create)
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
def market_expense_list(request):
    """
    GET /api/market-expenses/
    Every expense from every one of this user's markets.
    """
    expenses = MarketExpense.objects.filter(market__user=request.user).order_by('id')
    return Response([expense_to_json(e) for e in expenses])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def market_expense_create(request):
    """
    POST /api/market-expenses/create/
    Body: {"market_id": 7, "description": "Booth fee", "amount": 25.00}

    Works on running and ended markets. Returns the expense.
    """
    data = request.data
    market = get_object_or_404(Market, id=read_whole_number(data.get('market_id')), user=request.user)
    description = (data.get('description') or '').strip()
    amount = read_money(data.get('amount'))

    if not description:
        return Response({"error": "Description is required."}, status=400)
    if len(description) > 255:
        return Response({"error": "Description must be under 255 characters."}, status=400)
    if amount is None or amount < 0:
        return Response({"error": "Amount must be a number, 0 or more."}, status=400)

    expense = MarketExpense.objects.create(market=market, description=description, amount=amount)
    return Response(expense_to_json(expense), status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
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
@permission_classes([IsAuthenticated])
def sale_list(request):
    """
    GET /api/sales/
    Every sale from every one of this user's markets. The lines come from /api/sale-items/.
    """
    sales = Sale.objects.filter(market__user=request.user).order_by('id')
    return Response([sale_to_json(s) for s in sales])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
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
        "items": [ {"product_id": 41, "quantity": 2}, {"product_id": 12, "quantity": 1} ]
    }

    The phone keeps the cart. When the user presses "Add sale", the whole sale arrives here at once.
    Prices come from the SERVER's products (never trusted from the phone) and are copied into the
    snapshot fields, so the sale never changes even if the product does later.
    Takes the sold quantity off each product's stock (never below 0).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    data = request.data

    # ── 1. The market: must be this user's, and still running ──
    market = get_object_or_404(Market, id=read_whole_number(data.get('market_id')), user=request.user)
    if not market.is_active:
        return Response({"error": "This market has ended. Sales can only be added to a running market."}, status=400)

    # ── 2. Payment, customer, discount, tip ──
    payment_method = data.get('payment_method')
    if payment_method not in PAYMENT_METHODS:
        return Response({"error": "Payment method must be 'cash' or 'card'."}, status=400)

    customer_type = data.get('customer_type')
    if customer_type not in CUSTOMER_TYPES:
        return Response({"error": "Invalid customer type."}, status=400)

    discount_amount = read_money(data.get('discount_amount', 0))
    if discount_amount is None or discount_amount < 0:
        return Response({"error": "Discount must be a number, 0 or more."}, status=400)

    tip_amount = read_money(data.get('tip_amount', 0))
    if tip_amount is None or tip_amount < 0:
        return Response({"error": "Tip must be a number, 0 or more."}, status=400)

    # ── 3. The lines. Same product sent twice? Add the quantities together. ──
    items = data.get('items')
    if not isinstance(items, list) or len(items) == 0:
        return Response({"error": "A sale needs at least one item."}, status=400)

    quantity_by_product_id = {}
    for item in items:
        if not isinstance(item, dict):
            return Response({"error": "Each item must look like {\"product_id\": 1, \"quantity\": 1}."}, status=400)
        product_id = read_whole_number(item.get('product_id'))
        quantity = read_whole_number(item.get('quantity'))
        if product_id is None:
            return Response({"error": "Each item needs a product_id."}, status=400)
        if quantity is None or quantity < 1:
            return Response({"error": "Each item's quantity must be 1 or more."}, status=400)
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

    # ── 5. Discount can't make the total negative ──
    subtotal = Decimal("0.00")
    for product_id, quantity in quantity_by_product_id.items():
        subtotal += product_by_id[product_id].price * quantity
    if discount_amount > subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)

    # ── 6. Everything checked: save the sale, its lines and the new stock together ──
    with transaction.atomic():
        sale = Sale.objects.create(
            market=market,
            payment_method=payment_method,
            customer_type=customer_type,
            subtotal=subtotal,
            discount_amount=discount_amount,
            tip_amount=tip_amount,
            total=subtotal - discount_amount + tip_amount,
        )

        for product_id, quantity in quantity_by_product_id.items():
            product = product_by_id[product_id]
            SaleItem.objects.create(
                sale=sale,
                product=product,
                product_name_snapshot=product.name,
                product_sku_snapshot=product.sku,
                unit_price_snapshot=product.price,
                quantity=quantity,
                line_total=product.price * quantity,
            )
            product.stock_quantity = max(0, product.stock_quantity - quantity)
            product.save()

    return Response(sale_with_items_to_json(sale), status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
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
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    data = request.data

    # ── Check everything first, keep the new values in local variables ──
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
        discount_amount = read_money(data.get('discount_amount'))
        if discount_amount is None or discount_amount < 0:
            return Response({"error": "Discount must be a number, 0 or more."}, status=400)

    tip_amount = sale.tip_amount
    if 'tip_amount' in data:
        tip_amount = read_money(data.get('tip_amount'))
        if tip_amount is None or tip_amount < 0:
            return Response({"error": "Tip must be a number, 0 or more."}, status=400)

    # New quantity for each of this sale's lines (anything not sent keeps its old quantity)
    items = list(sale.items.select_related('product').order_by('id'))
    new_quantity_by_item_id = {}
    for item in items:
        new_quantity_by_item_id[item.id] = item.quantity

    quantities = data.get('quantities', {})
    if not isinstance(quantities, dict):
        return Response({"error": "quantities must look like {\"<item id>\": <quantity>}."}, status=400)
    for item_id_text, quantity_value in quantities.items():
        item_id = read_whole_number(item_id_text)
        if item_id not in new_quantity_by_item_id:
            return Response({"error": f"Item {item_id_text} isn't part of this sale."}, status=400)
        quantity = read_whole_number(quantity_value)
        if quantity is None or quantity < 1:
            return Response({"error": "Each quantity must be 1 or more. To remove a line, delete the item."}, status=400)
        new_quantity_by_item_id[item_id] = quantity

    new_subtotal = Decimal("0.00")
    for item in items:
        new_subtotal += item.unit_price_snapshot * new_quantity_by_item_id[item.id]
    if discount_amount > new_subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)

    # ── Everything checked: save ──
    with transaction.atomic():
        for item in items:
            new_quantity = new_quantity_by_item_id[item.id]
            difference = new_quantity - item.quantity     # +2 = sold 2 more, -1 = sold 1 fewer
            if difference == 0:
                continue

            if item.product is not None:                  # the product might have been deleted
                item.product.stock_quantity = max(0, item.product.stock_quantity - difference)
                item.product.save()

            item.quantity = new_quantity
            item.line_total = item.unit_price_snapshot * new_quantity
            item.save()

        sale.payment_method = payment_method
        sale.customer_type = customer_type
        sale.discount_amount = discount_amount
        sale.tip_amount = tip_amount
        recalculate_sale_totals(sale)                     # also saves the sale

    return Response(sale_with_items_to_json(sale))


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_delete(request, sale_id):
    """
    DELETE /api/sales/<sale_id>/delete/
    Deletes the sale and its lines, and puts each line's quantity back into stock.
    Returns 204 (no body).
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)

    with transaction.atomic():
        for item in sale.items.select_related('product'):
            if item.product is not None:
                item.product.stock_quantity += item.quantity
                item.product.save()
        sale.delete()     # its SaleItems are deleted with it (on_delete=CASCADE)

    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Sale items
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def sale_item_list(request):
    """
    GET /api/sale-items/
    Every sale line from every one of this user's sales.
    """
    items = SaleItem.objects.filter(sale__market__user=request.user).order_by('id')
    return Response([sale_item_to_json(i) for i in items])


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_item_delete(request, item_id):
    """
    DELETE /api/sale-items/<item_id>/delete/
    Removes one line from a sale, puts its quantity back into stock, and works out the sale's totals again.
    The last line can't be removed (delete the whole sale instead).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    item = get_object_or_404(SaleItem, id=item_id, sale__market__user=request.user)
    sale = item.sale

    if sale.items.count() <= 1:
        return Response({"error": "Can't remove the last item. Delete the whole sale instead."}, status=400)

    new_subtotal = sale.subtotal - item.line_total
    if sale.discount_amount > new_subtotal:
        return Response({"error": "Removing this item would make the discount bigger than the subtotal. Lower the discount first."}, status=400)

    with transaction.atomic():
        if item.product is not None:
            item.product.stock_quantity += item.quantity
            item.product.save()
        item.delete()
        recalculate_sale_totals(sale)

    return Response(sale_with_items_to_json(sale))


# ═══════════════════════════════════════════════════════════════
#  Auth — Signup / current user
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
def api_signup(request):
    """
    POST /api/signup/
    Body: {"username", "email", "password", "password_confirm", "accept_terms": true, "confirm_18_plus": true}
    Returns 201: {"status": "activation_sent", "email_hint": "j•••@gmail.com"}

    Creates the account as NOT activated and emails an activation link.
    No token here: the user signs in after tapping the link.
    """
    username = (request.data.get('username') or '').strip()
    email = (request.data.get('email') or '').strip()
    password = request.data.get('password')
    password_confirm = request.data.get('password_confirm')
    accept_terms = request.data.get('accept_terms') is True        # must be exactly true, not just "something"
    confirm_18_plus = request.data.get('confirm_18_plus') is True

    # ── Validation ──
    if not username:
        return Response({"error": "Username is required."}, status=400)
    if User.objects.filter(username__iexact=username).exists():
        return Response({"error": "That username is already taken."}, status=400)

    if not email:
        return Response({"error": "Email is required."}, status=400)
    try:
        validate_email(email)          # Django's own "does this look like an email" check
    except ValidationError:
        return Response({"error": "That doesn't look like an email address."}, status=400)
    # One account per email. Check both places: the new table, and old accounts that don't have a row yet.
    # The message doesn't say WHOSE account it is.
    email_key = email.lower()
    if UserSecurity.objects.filter(email_key=email_key).exists() or User.objects.filter(email__iexact=email).exists():
        return Response({"error": "That email can't be used. Try signing in instead."}, status=400)

    if not password:
        return Response({"error": "Password is required."}, status=400)
    if password != password_confirm:
        return Response({"error": "Passwords don't match."}, status=400)
    if len(password) < 8:
        return Response({"error": "Password must be at least 8 characters."}, status=400)
    if password.isdigit():
        return Response({"error": "Password can't be entirely numeric."}, status=400)

    if not accept_terms:
        return Response({"error": "Please accept the Terms and Privacy Policy."}, status=400)
    if not confirm_18_plus:
        return Response({"error": "You must be 18 or older to use Vividly Hooked."}, status=400)

    # ── Create the user + their security row together (both happen, or neither does) ──
    with transaction.atomic():
        user = User.objects.create_user(username=username, email=email, password=password)
        UserSecurity.objects.create(
            user=user,
            email_key=email_key,
            activated=False,
            terms_version=settings.TERMS_VERSION,
            terms_accepted_at=timezone.now(),
            confirmed_18_plus=True,
        )

    # ── Email the activation link ──
    # If sending fails, the account still exists; the user can ask for a new email (next step adds "resend").
    try:
        send_activation_email(user)
    except Exception as error:
        print(f"Activation email failed for user {user.id}: {error}")

    return Response({
        "status": "activation_sent",
        "email_hint": hide_email(email),
    }, status=201)

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def current_user(request):
    """
    GET /api/me/
    Returns the authenticated user's basic account info.
    """
    user = request.user
    return Response({
        "user_id": user.id,
        "username": user.username,
        "email": user.email,
    })