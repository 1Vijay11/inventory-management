"""
F8 (audit W7, findings A-4, A-6, A-14, A-15): the rules about WHO an account is, in one place.
  - what a username may look like (check_username)
  - the username a new Google account gets (username_from_email)
  - the ONE way to find an account by its email (find_user_by_email, F8b)
  - turning what was typed at sign-in (username OR email) into the real username (username_for_sign_in, F8c)
  - which never-activated accounts hold nothing and may be deleted, and deleting an account (F8e)

Decisions V1-V13 (and C1-C7 for F8f) in claude-notes/audit/06-fix-plan.md, "F8 REVISED".

Why usernames need rules (test T-AUTH-4): before F8a ANY text was accepted, e.g. `<a href="https://evil.example">...`
became a working link inside an email, and a 300-character username crashed the server with a 500.
"""
from django.contrib.auth.models import User

from . import limits
from .files import delete_product_files   # F8e: delete_user_account removes photos + pattern files first
from .models import BusinessProfile, Market, Product, SocialIdentity, UserSecurity   # DATA-4: BusinessProfile (the logo)


# The characters a username may use (V1). Plain a-z on purpose: accented and look-alike letters (é, or the Cyrillic "а"
# that looks exactly like "a") would let two usernames LOOK the same, and they lowercase differently in Python and
# Postgres, which would break "unique ignoring capitals" (F8a Step 3).
# No "@" ever: that's how sign-in tells an email from a username (F8c).
LETTERS_AND_NUMBERS = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"
USERNAME_CHARACTERS = LETTERS_AND_NUMBERS + "._-"

# The sentences are shown to the user as they are. The app (FieldLimits.CheckUsername) has the SAME sentences, so the
# message is the same whether the phone or the server spots the problem.
USERNAME_REQUIRED = "Username is required."
USERNAME_NOT_TEXT = "Username must be text."
USERNAME_TOO_SHORT = f"Username must be at least {limits.USERNAME_MIN} characters."
USERNAME_TOO_LONG = f"Username must be {limits.USERNAME_MAX} characters or fewer."
USERNAME_BAD_CHARACTERS = ("Username can only use letters, numbers, dots, underscores and dashes, "
                           "and must start with a letter or number.")

# Google auto-usernames (V4): the part taken from the email is cut to this many characters, which leaves room for a
# number on the end ("jayden.b2") while staying inside USERNAME_MAX.
GOOGLE_USERNAME_BASE_MAX = 25


def check_username(value):
    """
    Checks a username typed at signup. Returns (username, None) when it's fine, or (None, "sentence") when it isn't.
    Same shape as the readers (readers.read_text): spaces before/after are removed and never saved.
    The checks run in this order, so the user always gets the most useful sentence first.
    """
    # Step 1: left out or empty
    if value is None or value == "":
        return None, USERNAME_REQUIRED

    # Step 2: a number, list, dict or true/false is not text
    if not isinstance(value, str):
        return None, USERNAME_NOT_TEXT

    # Step 3: spaces before/after are never saved
    username = value.strip()
    if username == "":
        return None, USERNAME_REQUIRED

    # Step 4: the length
    if len(username) < limits.USERNAME_MIN:
        return None, USERNAME_TOO_SHORT
    if len(username) > limits.USERNAME_MAX:
        return None, USERNAME_TOO_LONG

    # Step 5: only the allowed characters
    for character in username:
        if character not in USERNAME_CHARACTERS:
            return None, USERNAME_BAD_CHARACTERS

    # Step 6: starts with a letter or number (so no ".hidden", "-x" or "___")
    if username[0] not in LETTERS_AND_NUMBERS:
        return None, USERNAME_BAD_CHARACTERS

    return username, None


def username_from_email(email):
    """
    V4: the username a brand-new Google account gets, made from its email. Always passes check_username.
      'jayden.b@gmail.com'          -> 'jayden.b'   (or 'jayden.b2', 'jayden.b3'... if taken, ignoring capitals)
      "O'Brien+shop@example.com"    -> 'obrienshop' (characters a username can't have are left out)
      'a@example.com'               -> 'user'       (fewer than 3 characters left)
    The person can't choose it (Google sign-up has no username box), so it's made tidy here.
    """
    # Step 1: the part before the "@", in lowercase
    name = email.split("@")[0].lower()

    # Step 2: keep only the characters a username may have
    kept = ""
    for character in name:
        if character in USERNAME_CHARACTERS:
            kept += character

    # Step 3: a username must start with a letter or number, so drop any "." "_" "-" at the front
    while kept != "" and kept[0] not in LETTERS_AND_NUMBERS:
        kept = kept[1:]

    # Step 4: short enough to leave room for a number on the end; too little left → a plain "user"
    base = kept[:GOOGLE_USERNAME_BASE_MAX]
    if len(base) < limits.USERNAME_MIN:
        base = "user"

    # Step 5: taken (ignoring capitals)? Add 2, 3, 4... until it's free.
    # (Two sign-ups racing for the same name: the database refuses the second one, and decide_google_account
    #  already answers "try again" for that.)
    username = base
    number = 1
    while User.objects.filter(username__iexact=username).exists():
        number += 1
        username = f"{base}{number}"
    return username


def find_user_by_email(email):
    """
    F8b (audit A-14, decision V9): the account that owns this email (any capitals, spaces around ignored), or None.
    The ONE way the API finds an account by its email: signup, forgot password, Google sign-in and linking all use it.

    It only looks at UserSecurity.email_key: the email in lowercase, which the database keeps UNIQUE, so it can never
    find two accounts. User.email (Django's own column) is never searched: Django lets two users share one, which is how
    old accounts ended up with the same email and crashed sign-in (test T-AUTH-15). User.email is still where emails are
    SENT; it just isn't used to look anyone up.
    """
    # Step 1: anything that isn't text (a list, a number...) can't be an email
    if not isinstance(email, str):
        return None

    # Step 2: the same form email_key is saved in: no spaces around, lowercase
    email_key = email.strip().lower()
    if email_key == "":
        return None

    # Step 3: look it up
    security = UserSecurity.objects.filter(email_key=email_key).select_related('user').first()
    if security is None:
        return None
    return security.user


def username_for_sign_in(typed):
    """
    F8c (audit A-6, decisions V3 + V10): sign-in accepts a username OR an email. This turns what was typed into the
    account's REAL username, and that one name is then used for the password check, the lockout counter and the security log.
      'jayden@gmail.com' -> 'Jayden'   (found by email, any capitals)
      'jayden'           -> 'Jayden'   (found by username ignoring capitals: no two usernames differ only in capitals, F8a)
      'nobody'           -> 'nobody'   (not found: the typed text goes on unchanged)

    Why "not found" passes the typed text on instead of stopping here: the normal password check then fails in the normal
    way, including Django's fake password check that takes as long as a real one. So a stranger can't tell from the reply,
    or from how long it took, whether an account exists.
    Why the REAL username for the lockout (V10): otherwise typing the email instead of the username (or other capitals)
    would count as a different name and give a second set of 5 password tries.
    """
    # Step 1: anything that isn't text counts as nothing typed
    if not isinstance(typed, str):
        return ""
    typed = typed.strip()
    if typed == "":
        return ""

    # Step 2: an "@" means an email (a username can't contain one since F8a), otherwise a username
    if "@" in typed:
        user = find_user_by_email(typed)
    else:
        user = User.objects.filter(username__iexact=typed).first()

    # Step 3: not found → the typed text, unchanged
    if user is None:
        return typed
    return user.username


def is_unused_unactivated_account(user):
    """
    Was this account never activated and never used, so it holds nothing of value? Every rule must pass.
    (F8e: moved here from api_views.can_replace_squatter (F6b, decision D8) and renamed, because TWO places use it now and
    must agree (decision V12):
      - Google sign-in: such an account holding the email of the person signing in is replaced (audit A-7)
      - the daily clean-up: such an account older than 7 days is deleted (audit B-15, cleanup.py))
    Why such accounts exist: anyone can sign up with ANY email address and then never activate (the activation email went
    to someone else's inbox). The account then blocks the email's real owner and just sits there.
    """
    # 1. Never an admin account
    if user.is_staff or user.is_superuser:
        return False

    # 2. It must be KNOWN to be not activated. An account with no security row: we can't tell, so leave it alone.
    security = UserSecurity.objects.filter(user=user).first()
    if security is None or security.activated:
        return False

    # 3. Never signed in. (An unactivated account can't sign in anyway: this is belt and braces.)
    if user.last_login is not None:
        return False

    # 4. Nothing in it: no products, no markets, no Google link
    if Product.objects.filter(user=user).exists():
        return False
    if Market.objects.filter(user=user).exists():
        return False
    if SocialIdentity.objects.filter(user=user).exists():
        return False

    return True


def delete_user_account(user):
    """Deletes the account and EVERYTHING that belongs to it. Can't be undone.
    The steps are spelled out so it's clear nothing is left behind.
    (F8e: moved here unchanged from api_views.py, so the clean-up can use the same steps as "Delete my account".)"""
    # Step 1: the uploaded FILES. Deleting database rows doesn't delete files from storage,
    # so remove every product photo and pattern file first (K1: the same helper delete_product uses).
    for product in Product.objects.filter(user=user):
        delete_product_files(product)
    # DATA-4: the business logo too
    for profile in BusinessProfile.objects.filter(user=user):
        if profile.logo:
            profile.logo.delete(save=False)

    # Step 2: the account itself. Every table that points at the user uses on_delete=CASCADE, so this also deletes
    # products, categories, markets (and their sales, expenses, snapshots), tokens, device rows, codes, Google links...
    user.delete()

    # (Later, for Apple sign-in: Apple's tokens must be revoked here too. Google needs nothing: we never kept its tokens.)
