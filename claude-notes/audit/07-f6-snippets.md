# F6 snippets: every piece of code Claude wrote for Stage 6 (Google), with where and why

*Made 2026-12-01 straight from the files (so it matches the code exactly). Working rule 8: Claude applies the change AND sends
every snippet. Plan + rulings G1–G12: `06-fix-plan.md` → "F6 REVISED". Plain-English flow: `auth/03-auth-flow-explained.md` §12–§13.*

## 1. `inventory/models.py`

**What changed:** `SocialIdentity` gets a database rule "one Google account per user" (F6a, T-GOOG-12). `OAuthAttempt.link_user`
is deleted (the browser trip no longer knows who it is for). `AppLoginCode` loses `result` and `user` (the code only carries which
Google account came back). `LinkTicket` loses `user` (only the deleted "connect" kind used it, F6c).

```python
class SocialIdentity(models.Model):
    # "This Google account belongs to this user". Matched by Google's permanent id (sub), NEVER by email.
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="identities")
    provider = models.CharField(max_length=20)          # "google" now, "apple" later
    subject = models.CharField(max_length=255)          # the provider's permanent user id ("sub")
    email_at_link = models.EmailField(blank=True)       # just for showing in Settings
    created_at = models.DateTimeField(auto_now_add=True)

    class Meta:
        # One Google account can belong to only ONE user
        unique_together = ('provider', 'subject')
        constraints = [
            # F6a: and one user can have only ONE Google account. The views already check this, but the database is the
            # one place two requests at the same moment can't both get past (audit T-GOOG-12).
            models.UniqueConstraint(fields=["user", "provider"], name="one_identity_per_provider_per_user"),
        ]

    def __str__(self):
        return f"{self.user.username} - {self.provider} ({self.email_at_link})"


class OAuthAttempt(models.Model):
    # One trip to Google and back. Lives 10 minutes and works once.
    state_hash = models.CharField(max_length=64, unique=True)   # hash of the "state" we gave Google
    nonce = models.CharField(max_length=64)                     # must come back inside Google's signed ID token
    google_verifier = models.CharField(max_length=128)          # our PKCE secret with Google (raw: Google needs it back)
    app_challenge = models.CharField(max_length=128)            # the app's PKCE fingerprint (checked in A7c)
    app_state = models.CharField(max_length=128)                # handed back to the app unchanged (as "app_state")
    windows_state = models.CharField(max_length=255, blank=True, default="")   # WinUIEx's own "state" (Windows only), handed back unchanged as "state"
    # (F6a: the A8 "link_user" field is gone. Who the trip is for is decided in google_exchange, AFTER the app's PKCE proof.)
    expires_at = models.DateTimeField()
    used_at = models.DateTimeField(null=True, blank=True)


class AppLoginCode(models.Model):
    # The one-time code the browser hands to the app at the end. 60 seconds, works once, only with the app's verifier.
    # F6a: it only carries WHICH Google account came back. No user and no decision: google_exchange decides who it is,
    # once the app has proved (PKCE) that it started this trip.
    code_hash = models.CharField(max_length=64, unique=True)
    google_sub = models.CharField(max_length=255, blank=True)   # Google's permanent id for the person (always filled)
    google_email = models.EmailField(blank=True)                # the email Google vouched for (always filled)
    app_challenge = models.CharField(max_length=128)
    expires_at = models.DateTimeField()
    used_at = models.DateTimeField(null=True, blank=True)


class LinkTicket(models.Model):
    # A8: a short-lived (10 min) one-time pass for connecting Google to an account.
    #   "confirm" - made when Google sign-in found an existing account with the same email. Holds the Google account
    #               details until the owner proves it's them with the account's password.
    # (F6c: the "connect" kind and its "user" field are gone. Settings → Connect Google sends the app's token to
    #  google/exchange/ instead, so no ticket has to say WHO is connecting.)
    ticket_hash = models.CharField(max_length=64, unique=True)       # hash of the ticket (the app holds the real one)
    kind = models.CharField(max_length=10)                           # "confirm" (the only kind left, still checked)
    google_sub = models.CharField(max_length=255, blank=True)        # "confirm": the Google account waiting to be connected
    google_email = models.EmailField(blank=True)
    attempts = models.PositiveSmallIntegerField(default=0)           # "confirm": wrong passwords so far (5 = dead)
    expires_at = models.DateTimeField()
```

## 2. Migrations `0036_google_decide_after_proof.py` and `0037_link_ticket_no_connect.py` (new files)

**Why 0036 has two hand-written steps:** step 1 stops with a list if a user already has 2 Google identities (same idea as 0033);
step 2 gives `result` a default just before removing it, so going backwards can put the column back on a table with rows (G8).
0037 deletes leftover "connect" tickets, then removes `LinkTicket.user`. Full files: `inventory/migrations/0036_…`, `0037_…`.

```python
def check_existing_rows(apps, schema_editor):
    """
    Looks for users who already have 2+ identities from one provider (e.g. two Google accounts), BEFORE adding the
    "one per provider per user" rule. Same idea as 0033: the database would refuse the rule with a confusing error,
    so this lists the rows instead. Nothing is guessed or changed: fix them by hand (in admin), then run migrate again.
    Postgres runs the whole migration in one transaction, so stopping here means nothing was applied.
    """
    SocialIdentity = apps.get_model('inventory', 'SocialIdentity')

    problems = []
    users_with_many = (SocialIdentity.objects
                       .values('user_id', 'provider')
                       .annotate(identities=Count('id'))
                       .filter(identities__gt=1))
    for row in users_with_many:
        identity_ids = list(SocialIdentity.objects
                            .filter(user_id=row['user_id'], provider=row['provider'])
                            .values_list('id', flat=True))
        problems.append(f"User {row['user_id']} has {row['identities']} {row['provider']} identities "
                        f"(SocialIdentity ids {identity_ids}): delete all but one.")

    if problems:
        message = ("Migration 0036 stopped: these rows break the new rule. Nothing was changed. "
                   "Fix them (e.g. in admin), then run migrate again.\n  - " + "\n  - ".join(problems))
        raise RuntimeError(message)


    operations = [
        # Step 1: stop with a list if existing rows break the new rule. Going backwards there's nothing to undo (noop).
        migrations.RunPython(check_existing_rows, migrations.RunPython.noop),

        # Step 2: give "result" a default just before removing it. Going backwards, Django has to put the column back
        # on a table that may already hold codes; a required column with no default can't be added to such a table.
        # (Going forwards this changes nothing that matters: the column is removed in the next step.)
        migrations.AlterField(
            model_name='applogincode',
            name='result',
            field=models.CharField(default='', max_length=20),
        ),

        # Step 3: the code no longer carries a decision or a user (google_exchange decides)
        migrations.RemoveField(
            model_name='applogincode',
            name='result',
        ),
        migrations.RemoveField(
            model_name='applogincode',
            name='user',
        ),

        # Step 4: the browser trip no longer knows who is connecting (no more "connect" tickets in the start URL)
        migrations.RemoveField(
            model_name='oauthattempt',
            name='link_user',
        ),

        # Step 5: one Google account per user, enforced by the database (audit T-GOOG-12)
        migrations.AddConstraint(
            model_name='socialidentity',
            constraint=models.UniqueConstraint(fields=('user', 'provider'), name='one_identity_per_provider_per_user'),
        ),
    ]
```

## 3. `api_views.py`: `make_link_ticket` / `find_open_link_ticket` (F6c)

**Replaced:** `make_link_ticket(kind, user=None, ...)` and a `.select_related("user")`. **Why:** tickets have no user any more.

```python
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

```

## 4. `api_views.py`: `can_replace_squatter` + `decide_google_account` (F6b, NEW: replaces `find_or_create_google_user`)

**Why:** the decision "who is this?" now runs in the exchange, AFTER the app proved it started the trip (audit A-1). The squatter
rule fixes A-7 (a stranger's never-activated account blocking the real owner). The two "look again" checks fix races (G5, G11).

```python
def can_replace_squatter(account):
    """
    F6b (audit A-7, decision D8): may this account be deleted, so the real owner of its email can sign up with Google?
    Anyone can sign up with ANY email address and then never activate (the activation email goes to someone else's
    inbox). That account then blocks the email's real owner. Google has just proved this person owns the email, so an
    account that was never activated may be replaced, but ONLY when it can't hold anything of value. Every rule must pass.
    """
    # 1. Never an admin account
    if account.is_staff or account.is_superuser:
        return False

    # 2. It must be KNOWN to be not activated. Very old accounts have no security row: we can't tell, so leave them alone.
    security = UserSecurity.objects.filter(user=account).first()
    if security is None or security.activated:
        return False

    # 3. Never signed in. (An unactivated account can't sign in anyway: this is belt and braces.)
    if account.last_login is not None:
        return False

    # 4. Nothing in it: no products, no markets, no Google link
    if Product.objects.filter(user=account).exists():
        return False
    if Market.objects.filter(user=account).exists():
        return False
    if SocialIdentity.objects.filter(user=account).exists():
        return False

    return True


def decide_google_account(request, google_sub, google_email):
    """
    F6b: decides who this Google account is. Called by google_exchange AFTER the app proved (PKCE) that it started this
    trip, so every account change happens for the app that asked for it (audit A-1). Returns (result, user):
       ("signed_in", user)     a known Google account, or a brand-new account was just made
       ("link_required", None) the email belongs to an existing account → its owner must type that password first (A8)
       ("try_again", None)     another request made the same account at the same moment (rare): ask to try again
    """
    # a. Seen this Google account before? Then it's that user. (Matched by Google's permanent id, NOT the email.)
    identity = SocialIdentity.objects.filter(provider="google", subject=google_sub).select_related('user').first()
    if identity is not None:
        return "signed_in", identity.user

    # b/c. Does an account already own this email?
    account = find_account_by_email(google_email)

    if account is not None and can_replace_squatter(account):
        # c. An account that was never activated or used holds this email (audit A-7). Google just proved THIS person owns
        #    the email, so the old empty account is deleted and they get their own account below (step d).
        old_user_id = account.id
        old_username = account.username
        delete_user_account(account)
        log_auth_event(request, "squatter_replaced", username=old_username,
                       metadata={"deleted_user_id": old_user_id, "method": "google"}, needs_attention=True)
        # Look again: until F8b, a second, older account can share the same email. Anyone still there → step b.
        account = find_account_by_email(google_email)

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
            user = User.objects.create_user(username=make_username_from_email(google_email), email=google_email)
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
    return "signed_in", user
```

## 5. `api_views.py`: `google_start` (F6a)

**Replaced:** the whole "A8: connecting Google from Settings? … link_user = ticket.user" block and `link_user=link_user` in the
`OAuthAttempt.objects.create(...)`. **Why:** a ticket in a link is what an attacker could send to someone else. Now any
`link_ticket` in the address is ignored. New docstring:

```python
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
```

## 6. `api_views.py`: `google_callback` step 5 (F6a)

**Replaced:** steps 5a (connect) + 5b (`find_or_create_google_user`) + the old step 6. **Why:** the browser step only learns.

```python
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

```

## 7. `api_views.py`: `google_exchange` (F6b + F6c)

**What changed:** no `@authentication_classes([])` (so the app's token is read for connect); the body is checked; `intent`;
the decision happens here; `connect` goes to its own function. **Why:** see sections 4 and 8.

```python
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

    # Step 5: signed in. The same token maker as every other sign-in (10-device cap, DeviceSession row).
    token_row, raw_token = create_device_token(request, user)
    return Response({
        'token': raw_token,
        'expiry': token_row.expiry,
        'user_id': user.id,
        'username': user.username,
    })


```

## 8. `api_views.py`: `connect_google_from_settings` (F6c, NEW: replaces the `google_link_ticket` view)

**Why:** Google is connected to whoever's token is on the exchange, so nobody can pre-load "connect to me" into a link.
Wrong password = 400, never 401 (the app signs itself out on a 401). Its own 20/hour limit (GoogleThrottle skips signed-in calls).

```python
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
```

## 9. `api_url.py` and `checks.py` (F6c)

- `api_url.py`: the line `path('google/link-ticket/', api_views.google_link_ticket, name='api_google_link_ticket'),` is replaced by a
  comment: `# (F6c: google/link-ticket/ is gone. Settings → Connect Google now sends its token + password to google/exchange/.)`
- `checks.py`: `"api_google_link_ticket", "api_google_disconnect",` → `"api_google_disconnect",` (the view no longer exists).

## 10. App: `Models/Account/GoogleExchangeRequest.cs` (F6c)

**Why:** connect sends `intent` + `password`; a sign-in leaves both out of the JSON (the server refuses any other intent).

```csharp
using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Account;

// Body for POST google/exchange/
public class GoogleExchangeRequest
{
	public string Code { get; set; } = "";          // the one-time code from the browser
	public string CodeVerifier { get; set; } = "";  // JSON "code_verifier": the secret only this app has
	public string DeviceName { get; set; } = "";
	public string Platform { get; set; } = "";

	// F6c: only for Settings → Connect Google. Intent = "connect" + the user's password; the app's token goes in the
	// Authorization header by itself (AuthHeaderHandler), and that token says WHICH account Google is connected to.
	// A normal sign-in leaves both null, and then the keys are left out of the JSON completely (WhenWritingNull),
	// because the server refuses any intent other than "connect" (and a sign-in has no password to send).
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Intent { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Password { get; set; }
}
```

## 11. App: `Services/Account/AuthService.cs` (F6c)

**Replaced:** in `ConnectGoogleAsync`, Step 1 (the `google/link-ticket/` call) is gone and the exchange gets `Intent` + `Password`;
`RunGoogleBrowserAsync(string? linkTicket)` → `RunGoogleBrowserAsync()` (no `&link_ticket=` in the start address, and the two
redirect errors `already_linked_elsewhere` / `already_connected` are removed: the exchange answers those now). `GoogleSignInAsync`
calls `RunGoogleBrowserAsync()` instead of `RunGoogleBrowserAsync(null)`.

```csharp
	// A8: Settings → Connect Google (signed in)
	// F6c: no "connect" ticket any more. The Google trip is the same as for signing in; then the exchange carries
	// our token (AuthHeaderHandler adds it), intent "connect" and the password. The server connects Google to the
	// account whose token sent the exchange, so nobody can pre-load "connect to me" into a link (audit A-1).
	// Heads-up: the password is checked AFTER the Google trip now, so a mistyped password means doing the trip again.
	public async Task<(bool Success, string? ErrorMessage)> ConnectGoogleAsync(string password)
	{
		_log.Info("Connect Google started.");

		// Step 1: Google in the browser (exactly like "Continue with Google")
		var (code, verifier, browserError) = await RunGoogleBrowserAsync();
		if (code is null || verifier is null)
			return (false, browserError);   // null = cancelled

		// Step 2: exchange with intent "connect" + the password → "linked". No new token: we're already signed in.
		// A wrong password, "already connected" or "used by another account" come back as 400 with a sentence in "error".
		try
		{
			var response = await _http.PostJsonAsync("google/exchange/", new GoogleExchangeRequest
			{
				Code = code,
				CodeVerifier = verifier,
				DeviceName = DeviceInfo.Current.Name,
				Platform = DeviceInfo.Current.Platform.ToString(),
				Intent = "connect",
				Password = password
			});
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (response.IsSuccessStatusCode && info?.Status == "linked")
			{
				_log.Info("Google connected.");
				await _appState.RefreshProfileAsync();   // so the Account page shows "Connected"
				return (true, null);
			}
			_log.Info("Connect Google refused ({0}).", (int)response.StatusCode);
			return (false, info?.Error ?? "Couldn't connect Google. Please try again.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Connect Google exchange failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}
	// …
	// Steps 1-4 of a trip to Google, shared by "Continue with Google" and "Connect Google" (A8). The trip is the same
	// for both (F6c): the browser never says who it's for; the exchange afterwards does.
	// Returns the one-time code and the verifier that redeems it.
	// Code null + ErrorMessage null = the user cancelled (show nothing). Code null + ErrorMessage = show that message.
	private async Task<(string? Code, string? Verifier, string? ErrorMessage)> RunGoogleBrowserAsync()
	{
	// … (unchanged trip) …
		// Step 4: did Django send back an error instead of a code?
		if (answer.TryGetValue("error", out string? error))
		{
			_log.Info("Google trip came back with error \"{0}\".", error);
			if (error == "cancelled")
				return (null, null, null);   // pressed Cancel on Google's page
			if (error == "email_not_verified")
				return (null, null, "Your Google account's email isn't verified, so it can't be used to sign in.");
			// (F6c: "already connected" / "used by another account" no longer come back here: the exchange answers them.)
			return (null, null, "Google sign-in failed. Please try again.");
```

## 12. Comments only

- `Models/Account/PasswordRequest.cs`: the comment no longer mentions `google/link-ticket/`.
- `Models/Account/AuthStatusResponse.cs`: `LinkTicket` comment = "the confirm pass from a 409 link_required".

## 13. Test tooling (not app code)

- `claude-notes/audit/retest/lib.py`: `BASE` reads `AUDIT_PORT` (default 8001).
- `claude-notes/audit/retest/t_google.py`: `exchange(..., intent=None, password=None)`, `new_google_account()` (unique ids),
  T-GOOG-8 / 9 / 11 / 12 rewritten, new T-GOOG-9b, 13, 14, 15. Expect 16 PASS.
