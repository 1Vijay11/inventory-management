from django.db import models
from django.db.models import CheckConstraint, Q
from django.db.models import Q, Max, Min, Sum, F  # advanced queries, aggregations, and field operations
from django.contrib.auth.models import User
from django.utils import timezone   # F3d: timezone.now as a default ("now, unless the phone told us when")
from django.core.serializers.json import DjangoJSONEncoder
from knox.models import AuthToken   # knox's token table (one row per signed-in device)
from django.db.models.functions import Lower   # DATA-4: "Phone" and "phone" count as the same layout profile name
from inventory.files import stored_image_name, stored_pattern_name, stored_thumbnail_name, stored_logo_name   # K1/K2: random file names
# Create your models here.

class Category(models.Model):
    name = models.CharField(max_length=100)
    user = models.ForeignKey(User, on_delete=models.CASCADE, null=True)
    class Meta:
        unique_together = ('user', 'name')
        ordering = ['name']  
    def __str__(self):
        return self.name 
class SubCategory(models.Model):
    name = models.CharField(max_length=100)
    user = models.ForeignKey(User, on_delete=models.CASCADE, null=True)
    class Meta:
        unique_together = ('user', 'name')
    @property 
    def total_value(self):
        from django.db.models import Sum, F
        result = self.products.filter(
            user=self.user, 
            discontinued=False
        ).aggregate(
            total=Sum(F('price') * F('stock_quantity'))
        )['total']
        return result or 0

    @property
    def price(self):
        return self.products.filter(user=self.user).aggregate(
            min_price=Min("price")
        )["min_price"]

    @property
    def sku(self):
        return self.products.filter(user=self.user).aggregate(
            sku=Min("sku")
        )["sku"] or ""   # DATA-1: SKUs are text now (Min = first in alphabetical order; the app sorts properly itself)

    @property
    def total_stock(self):
        return self.products.filter(
            user=self.user,
            discontinued=False
        ).aggregate(
            total=Sum('stock_quantity')
        )['total'] or 0

    @property
    def price_display(self):
        prices = self.products.filter(user=self.user).aggregate(
            min_price=Min("price"),
            max_price=Max("price")
        )

        min_price = prices["min_price"]
        max_price = prices["max_price"]

        if min_price is None:
            return None

        if min_price == max_price:
            return min_price

        return f"{min_price} - {max_price}"
    def __str__(self):
        return self.name
    
# K1: new uploads get a random, unguessable name (inventory/files.py). Files uploaded before K1 keep their old names;
# they're private now anyway, because the API never hands out /media/ links any more.
# (Changing what these functions return needs no migration: Django only stores the resulting name.)
def product_image_path(instance, filename):
    return stored_image_name(instance.user.id, filename)

def product_pattern_path(instance, filename):
    return stored_pattern_name(instance.product.user.id, filename)

def product_thumbnail_path(instance, filename):   # K2
    return stored_thumbnail_name(instance.user.id, filename)

class Product(models.Model):
    user = models.ForeignKey(User, on_delete=models.CASCADE, null=True)

    # DATA-1 (app v2): optional text, e.g. "sku00001", "HAT-3", "0009" or "" (no SKU). Was a whole number.
    # Unique per account only when filled in (product_sku_unique_when_set below), so any number of products can have none.
    sku = models.CharField(max_length=50, blank=True, default="")
    name = models.CharField(max_length=255)
    price = models.DecimalField(max_digits=6, decimal_places=2)
    stock_quantity = models.IntegerField(default=0)
    discontinued = models.BooleanField(default=False) # items just being added are normally not discontinued

    #for the editpage info
    image = models.ImageField(upload_to=product_image_path, null=True, blank=True)
    # K2: a 400 px copy of the photo for lists, and the size in bytes of each stored file (for the 1 GB quota:
    # adding up saved numbers is quick; measuring every file in storage would be slow)
    thumbnail = models.ImageField(upload_to=product_thumbnail_path, null=True, blank=True)
    image_bytes = models.PositiveIntegerField(default=0)
    thumbnail_bytes = models.PositiveIntegerField(default=0)
    description = models.TextField(null=True, blank=True)
    patternDescription = models.TextField(null=True, blank=True)

    # DATA-2: the built-in "suggested" fields. Real typed columns (not custom_values) because the app gives them special jobs
    # later: low stock → the stock marker and alerts, cost → profit, created at → sorting. Empty = not filled in.
    low_stock_level = models.PositiveIntegerField(null=True, blank=True)   # empty = use the account's low_stock_default
    cost = models.DecimalField(max_digits=6, decimal_places=2, null=True, blank=True)   # what it costs to make; same size as price
    colour = models.CharField(max_length=50, blank=True, default="")
    size = models.CharField(max_length=50, blank=True, default="")
    # Filled in when the product is made (Task 4). Products made before DATA-2 stay empty = "unknown" (Q-F9: never typed in).
    created_at = models.DateTimeField(null=True, blank=True)

    # DATA-2: the values of the account's CUSTOM fields, keyed by the field's id as text: {"17": "Chunky", "18": "4.5"}.
    # Every value is text; the field's kind (FieldDefinition) says how to read it (D2). One JSON column, so making a new
    # field never needs a database change.
    custom_values = models.JSONField(default=dict, blank=True)

    # creating a many to many relationship, blank = true => alows products to have no category
    categories = models.ManyToManyField(Category, blank=True, related_name="products")

    #creating many to 1 relationship with sub category
    subCategory = models.ForeignKey(SubCategory, on_delete=models.CASCADE, related_name="products", blank=True, null=True)

    #adding derived values below
    @property 
    def total_value(self):
        return self.price * self.stock_quantity

    def __str__(self): # here for when your trying to treat product like a string, {{ product }} would return { name sku }
        return f"{self.name} ({self.sku})"
    
    class Meta :
        constraints = [
            CheckConstraint(condition=Q(price__gte=0), name="price_must_be_gte_0"),
            CheckConstraint(condition=Q(stock_quantity__gte=0), name="stock_must_be_gte_0"),
            # DATA-1: the old "sku >= 0" check and unique_together (user, sku) are gone. Same text twice is refused, but
            # empty SKUs don't count, so many products can have no SKU.
            models.UniqueConstraint(fields=["user", "sku"], condition=~Q(sku=""), name="product_sku_unique_when_set"),
            # DATA-2: a cost can be left empty, but never below 0
            CheckConstraint(condition=Q(cost__isnull=True) | Q(cost__gte=0), name="product_cost_must_be_gte_0"),
        ]

class PatternFile(models.Model):
    product = models.ForeignKey(Product, on_delete=models.CASCADE, related_name='patterns')
    file = models.FileField(upload_to=product_pattern_path, null=True, blank=True)
    file_bytes = models.PositiveIntegerField(default=0)   # K2: size of the stored file (0 for links), for the quota
    url = models.URLField(max_length=500, null=True, blank=True)
    name = models.CharField(max_length=255)
    uploaded_at = models.DateTimeField(auto_now_add=True)

    @property
    def is_link(self):
        return bool(self.url)

    def __str__(self):
        return self.name


# ===============================================================
#           Phase 2 - Market Mode Backend Models
# ===============================================================
class Market(models.Model):
    user = models.ForeignKey(User, on_delete=models.CASCADE)
    name = models.CharField(max_length=255)
    # F3d: was auto_now_add=True, which ALWAYS writes "now" and ignores any value we give it. A market started offline
    # reaches the server later, and the phone sends when it really started (market_create checks that time first).
    started_at = models.DateTimeField(default=timezone.now)
    ended_at = models.DateTimeField(null=True, blank=True)
    is_active = models.BooleanField(default=True)
    notes = models.TextField(null=True, blank=True)

    def __str__(self):
        return f"{self.name} ({'Active' if self.is_active else 'Ended'})"

    class Meta:
        ordering = ['-started_at']
        constraints = [
            # F3c: at most ONE running market per user, enforced by the database. market_create checks this in Python
            # too, but two "start market" taps at the same moment could both pass that check; the database refuses the
            # second one. ("unique user, but only among rows where is_active is true", a so-called partial unique index.)
            models.UniqueConstraint(fields=["user"], condition=Q(is_active=True), name="one_running_market_per_user"),
        ]


class Sale(models.Model):
    PAYMENT_CHOICES = [
        ('cash', 'Cash'),
        ('card', 'Card'),
    ]
    CUSTOMER_CHOICES = [
        ('child', 'Child'),
        ('teen', 'Teen'),
        ('young_adult', 'Young Adult'),
        ('adult', 'Adult'),
    ]
    market = models.ForeignKey(Market, on_delete=models.CASCADE, related_name='sales')
    created_at = models.DateTimeField(auto_now_add=True)   # when the SERVER saved it (for an offline sale: when it synced)
    # F3d: when the sale really happened, as the phone recorded it (checked + clamped by read_sold_at). Stats use this.
    # Required, with "now" as the default so any code that makes a Sale without one still works.
    sold_at = models.DateTimeField(default=timezone.now)
    payment_method = models.CharField(max_length=10, choices=PAYMENT_CHOICES)
    subtotal = models.DecimalField(max_digits=8, decimal_places=2)
    discount_amount = models.DecimalField(max_digits=8, decimal_places=2, default=0)
    tip_amount = models.DecimalField(max_digits=8, decimal_places=2, default=0)
    total = models.DecimalField(max_digits=8, decimal_places=2)
    customer_type = models.CharField(max_length=15, choices=CUSTOMER_CHOICES, default='young_adult')
    def __str__(self):
        return f"Sale #{self.id} — {self.market.name} (${self.total})"

    class Meta:
        ordering = ['-created_at']
        constraints = [
            # F3c: money is never negative. The views already check this; these are the safety net if a view ever forgets.
            CheckConstraint(condition=Q(subtotal__gte=0), name="sale_subtotal_gte_0"),
            CheckConstraint(condition=Q(discount_amount__gte=0), name="sale_discount_gte_0"),
            CheckConstraint(condition=Q(tip_amount__gte=0), name="sale_tip_gte_0"),
            CheckConstraint(condition=Q(total__gte=0), name="sale_total_gte_0"),
        ]


class SaleItem(models.Model):
    sale = models.ForeignKey(Sale, on_delete=models.CASCADE, related_name='items')
    product = models.ForeignKey(Product, null=True, blank=True, on_delete=models.SET_NULL, related_name='sale_items')

    # Historical snapshots — these never change after the sale is recorded
    product_name_snapshot = models.CharField(max_length=255)
    product_sku_snapshot = models.CharField(max_length=50, blank=True, default="")   # DATA-1: text, like Product.sku
    unit_price_snapshot = models.DecimalField(max_digits=6, decimal_places=2)
    # DATA-2 (Q26): the product's cost when the sale was saved, so old profit never changes when the cost is edited later.
    # Empty for sales made before DATA-2 and for products with no cost.
    unit_cost_snapshot = models.DecimalField(max_digits=6, decimal_places=2, null=True, blank=True)

    quantity = models.IntegerField()
    line_total = models.DecimalField(max_digits=8, decimal_places=2)  # stored, not computed

    def __str__(self):
        return f"{self.product_name_snapshot} x{self.quantity} @ ${self.unit_price_snapshot}"

    class Meta:
        constraints = [
            # F3c: a sale line sells at least 1, and its prices are never negative (safety net behind the views' checks).
            CheckConstraint(condition=Q(quantity__gte=1), name="saleitem_quantity_gte_1"),
            CheckConstraint(condition=Q(unit_price_snapshot__gte=0), name="saleitem_unit_price_gte_0"),
            CheckConstraint(condition=Q(line_total__gte=0), name="saleitem_line_total_gte_0"),
        ]

class Cart(models.Model):
    market = models.ForeignKey(Market, on_delete=models.CASCADE, related_name='cart')
    user = models.ForeignKey( User, on_delete=models.CASCADE )
    created_at = models.DateTimeField(auto_now_add=True)

    def __str__(self):
        return f"Cart For {self.market.name}"
    
    @property
    def subtotal(self):
        return sum(item.line_total for item in self.cart_items.all())
    
class CartItem(models.Model):
    cart = models.ForeignKey(Cart, on_delete=models.CASCADE, related_name='cart_items')
    product = models.ForeignKey(Product, on_delete=models.CASCADE)
    quantity = models.IntegerField(default=1)

    @property
    def line_total(self):
        return self.product.price * self.quantity
    
    def __str__(self):
        return f"{self.product.name} x {self.quantity}"
class StockSnapshot(models.Model):
    # must use a stocksnap shot at the start of the market so we can cross reference stock sold to intial stock - display populat items sold by percentage
    market = models.ForeignKey(Market, on_delete=models.CASCADE, related_name='stock_snapshots')
    product = models.ForeignKey(Product, null=True, blank=True, on_delete=models.SET_NULL)
    product_name_snapshot = models.CharField(max_length=255)
    product_sku_snapshot = models.CharField(max_length=50, blank=True, default="")   # DATA-1: text, like Product.sku
    stock_at_start = models.IntegerField()

    def __str__(self):
        return f"{self.product_name_snapshot} — {self.stock_at_start} at start"

    class Meta:
        unique_together = ('market', 'product')


class MarketExpense(models.Model):
    market = models.ForeignKey(Market, on_delete=models.CASCADE, related_name='expenses')
    description = models.CharField(max_length=255)
    amount = models.DecimalField(max_digits=8, decimal_places=2)
    created_at = models.DateTimeField(auto_now_add=True)

    def __str__(self):
        return f"{self.description} — ${self.amount}"

    class Meta:
        ordering = ['created_at']
        constraints = [
            # F3c: an expense is never negative (safety net behind the view's check).
            CheckConstraint(condition=Q(amount__gte=0), name="expense_amount_gte_0"),
        ]

class ProcessedRequest(models.Model):
    # One row per request the server has already handled successfully
    user = models.ForeignKey(User, on_delete=models.CASCADE)
    key = models.CharField(max_length=64)       # the Idempotency-Key header sent by the app
    path = models.CharField(max_length=200)     # which endpoint it was for (handy when debugging)
    status_code = models.PositiveSmallIntegerField()
    response_body = models.JSONField(encoder=DjangoJSONEncoder, null=True)   # the reply we gave
    created_at = models.DateTimeField(auto_now_add=True)

    class Meta:
        constraints = [
            # The same user can never have the same key twice
            models.UniqueConstraint(fields=['user', 'key'], name='unique_request_key_per_user'),
        ]

class DeviceSession(models.Model):
    # One row per signed-in device. Knox's token table doesn't store a device name, so this sits next to it.
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="device_sessions")

    # The knox token this device signed in with. CASCADE = when the token is deleted
    # (logout, logout-all, revoke, too many devices) this row is deleted automatically too.
    token = models.OneToOneField(AuthToken, on_delete=models.CASCADE, related_name="device")

    device_name = models.CharField(max_length=100, blank=True)   # e.g. "Pixel 7" (sent by the app)
    platform = models.CharField(max_length=30, blank=True)       # e.g. "Android", "WinUI"
    created_at = models.DateTimeField(auto_now_add=True)          # when this device signed in

    def __str__(self):
        return f"{self.user.username} - {self.device_name or 'Unknown device'}"

class UserSecurity(models.Model):
    # Extra account facts Django's User table doesn't have. One row per user.
    user = models.OneToOneField(User, on_delete=models.CASCADE, related_name="security")

    # The email in lowercase. unique=True: the database refuses a second account with the same email.
    # null=True so old test accounts without an email don't clash with each other (NULLs aren't compared).
    email_key = models.CharField(max_length=254, unique=True, null=True, blank=True)

    # Has the user proved they read this email? Set by the right "verify your email" code (F9a), a password reset code,
    # or Google (Google sign-ups start as True).
    activated = models.BooleanField(default=False)
    activated_at = models.DateTimeField(null=True, blank=True)

    # Proof of what the user agreed to at signup
    terms_version = models.CharField(max_length=20, blank=True)
    terms_accepted_at = models.DateTimeField(null=True, blank=True)
    terms_accepted_ip = models.GenericIPAddressField(null=True, blank=True)   # consent record: the IP they agreed from (kept as long as the account)
    confirmed_18_plus = models.BooleanField(default=False)

    class Meta:
        verbose_name_plural = "User security"   # so admin doesn't say "User securitys"

    def __str__(self):
        return f"{self.user.username} ({'activated' if self.activated else 'not activated'})"

class TermsAcceptance(models.Model):
    """
    F11 (audit W11): the HISTORY of every time this user agreed to the Terms + Privacy Policy. One new row per acceptance,
    and a row is never changed afterwards (append-only), so we can always show what someone agreed to and when, even after
    they accept a newer version.
    UserSecurity.terms_version still holds the LATEST version: that's the quick "is it current?" check every request makes
    (HasAcceptedTerms), so it stays one lookup. This table is only read by the data export and admin.
    """
    # CASCADE: deleted together with the account, like every other consent record (Privacy Policy: "until you delete your account")
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="terms_acceptances")
    version = models.CharField(max_length=20)                       # settings.TERMS_VERSION they agreed to, e.g. "2026-11-28"
    # Set by our code (not auto_now_add) so it's the exact same moment as UserSecurity.terms_accepted_at, and so the
    # backfill in migration 0041 could copy the old times.
    accepted_at = models.DateTimeField()
    ip_address = models.GenericIPAddressField(null=True, blank=True)   # where they agreed from
    confirmed_18_plus = models.BooleanField(default=False)
    # How it happened:
    #   "signup"         - ticked the boxes on the signup page
    #   "first_time"     - an account that had never agreed yet (a new Google account on "One last step", or one made in admin)
    #   "re_accept"      - agreed to a NEWER version after we changed the Terms
    #   "before_history" - copied from UserSecurity when this table was made (0041): we don't know which of the above it was
    how = models.CharField(max_length=20)

    def __str__(self):
        return f"{self.user.username} accepted {self.version} ({self.how})"

class EmailCode(models.Model):
    # One "we emailed you a 6-digit code" event. purpose: "login", "verify_email" (F9a), "set_password",
    # "password_reset" or "delete_account".
    user = models.ForeignKey(User, on_delete=models.CASCADE)
    purpose = models.CharField(max_length=20, default="login")
    challenge_hash = models.CharField(max_length=64, unique=True)   # hash of the challenge secret the app holds
    code_hash = models.CharField(max_length=64)                     # hash of SECRET_KEY + the code (never the code itself)
    attempts = models.PositiveSmallIntegerField(default=0)          # wrong guesses so far
    send_count = models.PositiveSmallIntegerField(default=1)        # how many emails this sign-in has sent
    last_sent_at = models.DateTimeField()
    expires_at = models.DateTimeField()                             # 10 minutes after the last email
    used_at = models.DateTimeField(null=True, blank=True)           # set when the right code is entered: works once

class DecoyChallenge(models.Model):
    # F8d (audit A-5): a PRETEND code challenge, handed out when there's no real one to give: signup with an email that
    # already has an account, or forgot-password for an email with no account. Its job is to behave exactly like a real
    # one (wrong codes count down 4, 3, 2, 1 tries left, resend waits 60 seconds, it expires after 10 minutes), so nobody
    # can tell from the code page whether an email has an account. There is NO right code and NO user: it can never
    # verify anything. Before F8d a decoy matched nothing, so the first code typed said "expired" at once and gave it away.
    challenge_hash = models.CharField(max_length=64, unique=True)   # hash of the challenge secret the app holds
    attempts = models.PositiveSmallIntegerField(default=0)          # wrong guesses so far (the same 5 as a real code)
    send_count = models.PositiveSmallIntegerField(default=1)        # pretend emails "sent" (the same 5 as a real code)
    last_sent_at = models.DateTimeField()
    expires_at = models.DateTimeField()                             # 10 minutes after the last pretend email
    # Never set: a decoy can't be used. It's only here so the shared use_attempt() helper (one_time.py) works on this table.
    used_at = models.DateTimeField(null=True, blank=True)
    # Review fix (2026-12-12): which screen this decoy pretends to be, the same kinds as EmailCode.purpose ("verify_email" from
    # signup, "password_reset" from forgot-password). A real code is only found on its own screen, so a decoy must be too;
    # otherwise trying a challenge on the "wrong" screen showed whether it was real or a decoy (= whether the email exists).
    purpose = models.CharField(max_length=20, default="verify_email")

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
    used_at = models.DateTimeField(null=True, blank=True)


class AuthEvent(models.Model):
    """
    A10c: the audit log. One row per security-related thing that happened (sign-in, wrong password, lockout,
    password changed, account deleted...). Kept 90 days (python manage.py cleanup_auth_rows).
    Later the admin dashboard (A13) reads it: rows with needs_attention=True go in its notification box.
    NEVER put passwords, codes, tokens or tickets in here.
    """
    # SET_NULL: when an account is deleted its events stay (with the username kept below) instead of vanishing
    user = models.ForeignKey(User, null=True, blank=True, on_delete=models.SET_NULL, related_name="+")
    username = models.CharField(max_length=150, blank=True, db_index=True)   # what was typed / who it was (also for unknown usernames)
    event = models.CharField(max_length=40, db_index=True)                 # e.g. "signed_in", "password_failed", "locked_out"
    ip_address = models.GenericIPAddressField(null=True, blank=True)
    user_agent = models.CharField(max_length=300, blank=True)
    metadata = models.JSONField(default=dict, blank=True)                  # small extra details, e.g. {"device_name": "Pixel 7"}
    needs_attention = models.BooleanField(default=False, db_index=True)     # True = the admin should look at this
    created_at = models.DateTimeField(auto_now_add=True, db_index=True)

    def __str__(self):
        return f"{self.created_at:%Y-%m-%d %H:%M} {self.event} {self.username}"


class DeletedAccountToken(models.Model):
    """
    G26: "this sign-in key belonged to an account that was deleted". Saved by account_delete for each of the account's
    devices, just before the account (and its knox tokens) are deleted. When one of those devices calls the API later,
    knox says "invalid token" like it would for an expired one, and TokenAuthWithDeletedCheck (inventory/authentication.py)
    looks here to say "account_deleted" instead, so the app knows to wipe that account's data from the device.
    Holds NO personal information: only knox's token_key (the first 15 characters of a random token, which can't sign
    anyone in by itself) and a time. Not linked to any user. Swept after 31 days (inventory/cleanup.py).
    """
    token_key = models.CharField(max_length=25, db_index=True)   # knox's token_key is 15 characters
    deleted_at = models.DateTimeField(auto_now_add=True)


# ═══════════════════════════════════════════════════════════════
#  DATA-4 (app v2): settings, business profile, layout profiles
# ═══════════════════════════════════════════════════════════════

def get_or_create_one(model, user, defaults):
    """
    The one row of `model` for this user, made the first time. Two requests at the same moment (two devices starting up)
    can both try to make it: the second one's insert breaks the one-per-account rule. The savepoint (atomic) keeps that
    failure from spoiling a transaction around us (@idempotent), and then we simply read the row the other request made.
    """
    from django.db import IntegrityError, transaction
    try:
        with transaction.atomic():
            row, created = model.objects.get_or_create(user=user, defaults=defaults)
            return row
    except IntegrityError:
        return model.objects.get(user=user)


class AccountSettings(models.Model):
    """
    Settings about the DATA, one row per account, the same on every device (design: features/DATA-4-settings-and-profiles.md).
    Only changed online (AD-2), so two devices can never disagree about them.
    """
    user = models.OneToOneField(User, on_delete=models.CASCADE, related_name="account_settings")
    use_categories = models.BooleanField(default=True)
    use_subcategories = models.BooleanField(default=True)
    # The stock level that counts as "low" when a product doesn't set its own. Empty (null) = no low-stock warnings.
    low_stock_default = models.PositiveIntegerField(null=True, blank=True)
    updated_at = models.DateTimeField(auto_now=True)

    @classmethod
    def for_user(cls, user):
        """This account's row, made with the defaults the first time it's asked for (no sign-up step needed)."""
        return get_or_create_one(cls, user, {})


def business_logo_path(instance, filename):
    return stored_logo_name(instance.user.id, filename)


class BusinessProfile(models.Model):
    """Who the account is: the name shown top-left, the business name and type, the logo. One row per account."""
    user = models.OneToOneField(User, on_delete=models.CASCADE, related_name="business_profile")
    display_name = models.CharField(max_length=50)
    business_name = models.CharField(max_length=100, blank=True, default="")
    business_type = models.CharField(max_length=20, blank=True, default="")   # one of limits.BUSINESS_TYPES ("" = not picked)
    logo = models.ImageField(upload_to=business_logo_path, null=True, blank=True)
    logo_bytes = models.PositiveIntegerField(default=0)   # counts towards the 1 GB, like image_bytes on Product
    updated_at = models.DateTimeField(auto_now=True)

    @classmethod
    def for_user(cls, user):
        """This account's row. The first time, the display name starts as the username (cut to fit), so it's never empty."""
        return get_or_create_one(cls, user, {"display_name": user.username[:50]})


class LayoutProfile(models.Model):
    """
    How a device looks (theme, Home columns, sort...). Several per account ("Phone", "Desktop"); devices that use the same
    profile stay matched (Q27). settings is JSON on purpose: these are preferences, not business data, so a new layout
    option never needs a database change. layout_settings.py checks what goes in.
    """
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="layout_profiles")
    name = models.CharField(max_length=40)
    settings = models.JSONField(default=dict)
    created_at = models.DateTimeField(auto_now_add=True)
    updated_at = models.DateTimeField(auto_now=True)

    class Meta:
        ordering = ["id"]
        constraints = [
            # One name per account, ignoring capitals: "Phone" and "phone" would be impossible to tell apart in a list
            models.UniqueConstraint(Lower("name"), "user", name="layout_profile_name_unique_per_user"),
        ]

    def __str__(self):
        return self.name


# ═══════════════════════════════════════════════════════════════
#  DATA-2 (app v2): product fields, the account's "menu" of fields
# ═══════════════════════════════════════════════════════════════

class FieldDefinition(models.Model):
    """
    One row = one product field this account can use (design: features/DATA-2-product-fields.md).
    - Built-in fields (is_builtin, key = "sku", "cost"...) have their values in real Product columns. They can be turned
      on/off, renamed and moved, never deleted.
    - Custom fields (key = "") are made by the person. Their values live in Product.custom_values, under this row's id.
    A field turned off keeps its values (hidden, not deleted), so turning it back on brings them back.
    """
    user = models.ForeignKey(User, on_delete=models.CASCADE, related_name="product_fields")
    key = models.CharField(max_length=30, blank=True, default="")    # built-ins: "sku", "cost"...; custom: "" (the id is the key)
    label = models.CharField(max_length=40)                            # what the person sees, e.g. "Yarn weight"
    kind = models.CharField(max_length=20)                             # one of limits.FIELD_KINDS (+ "photo", "patterns" for built-ins)
    choices = models.JSONField(default=list, blank=True)               # kind "choice": the pick-list options, e.g. ["DK", "Chunky"]
    enabled = models.BooleanField(default=True)                        # shown on Add / Edit Product
    position = models.PositiveIntegerField(default=0)                  # order on the product form (smallest first)
    is_builtin = models.BooleanField(default=False)
    created_at = models.DateTimeField(auto_now_add=True)
    updated_at = models.DateTimeField(auto_now=True)

    class Meta:
        ordering = ["position", "id"]
        constraints = [
            # One label per account, ignoring capitals, built-in and custom together (D14): two "Colour" boxes would be confusing
            models.UniqueConstraint(Lower("label"), "user", name="field_label_unique_per_user"),
            # Each built-in only once per account. Custom fields all have key "", so they don't count.
            models.UniqueConstraint(fields=["user", "key"], condition=~Q(key=""), name="field_builtin_once_per_user"),
        ]

    def __str__(self):
        return self.label

    @classmethod
    def ensure_builtins(cls, user):
        """
        Makes any built-in field row this account doesn't have yet, with the brand-new-account switches (D5).
        Called by GET fields/, so a new account needs no sign-up step. Rows that already exist are never changed
        (the person may have renamed or switched them).
        Two devices starting at the same moment can both try to make the same row: the second insert breaks the
        "each built-in once" rule. The savepoint (atomic) keeps that failure from spoiling the request, and the row exists anyway.
        """
        from django.db import IntegrityError, transaction
        from inventory import limits

        existing_keys = set(cls.objects.filter(user=user, is_builtin=True).values_list("key", flat=True))
        position = 1
        for builtin in limits.BUILTIN_FIELDS:
            if builtin["key"] not in existing_keys:
                try:
                    with transaction.atomic():
                        cls.objects.create(
                            user=user,
                            key=builtin["key"],
                            label=builtin["label"],
                            kind=builtin["kind"],
                            enabled=builtin["new_account_on"],
                            position=position,
                            is_builtin=True,
                        )
                except IntegrityError:
                    pass   # another request made it a moment ago
            position += 1
