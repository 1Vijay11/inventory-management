"""
ACC-6 (app v2, P1-prep Task 1): python manage.py seed_demo --password "<a strong password>"

Builds ONE realistic demo account on your LOCAL database, so every page and stat in the app has something to show:
  - 6 categories, 8 subcategories (30 products inside them) + 120 standalone products = 150 products
  - 14 ended markets over the last ~10 months, each with stock snapshots, sales, sale lines and expenses
  - market number 7 runs 6 PM -> 1 AM (it crosses midnight on purpose: bug log B-1 / FIX-12 shows up with it)
  - --running-market adds one market that is running right now, with 5 sales

Why a command and not a script: it uses the real models, so the data has exactly the shape the API sends to the app.
Why fixed random numbers (Random(2026)): every run builds the same data, so stats can be compared before / after a change.

Safety:
  - it refuses to run unless the database is on this computer (localhost). The production database is never local.
  - it refuses to touch an existing account unless you add --replace (which deletes that ONE account, like "Delete my account").

Sign in with the username + password; the sign-in code is printed in the runserver terminal (console email), like any account.
The password can also come from the SEED_DEMO_PASSWORD environment variable, so it doesn't end up in your shell history.
"""
import os
import random
from datetime import datetime, time, timedelta
from decimal import Decimal
from zoneinfo import ZoneInfo

from django.conf import settings
from django.contrib.auth.models import User
from django.contrib.auth.password_validation import validate_password
from django.core.exceptions import ValidationError
from django.core.management.base import BaseCommand, CommandError
from django.db import transaction
from django.utils import timezone

from inventory.account_rules import check_username, delete_user_account
from inventory.api_views import recalculate_sale_totals   # the API's own total maths, so seeded sales add up exactly like real ones
from inventory.models import (
    Category, SubCategory, Product, Market, Sale, SaleItem, StockSnapshot, MarketExpense, UserSecurity, TermsAcceptance,
    FieldDefinition,   # DATA-2
)


# A database "host" that means "this computer". Anything else (e.g. a Neon address) is refused.
LOCAL_HOSTS = ["localhost", "127.0.0.1", ""]

CATEGORY_NAMES = ["Plushies", "Hats", "Bags", "Keychains", "Home Decor", "Baby"]

# Each subcategory: (its name, the category its products go in, the products inside it). 30 products in total.
SUBCATEGORIES = [
    ("Bunny", "Plushies", ["Small Bunny", "Medium Bunny", "Large Bunny"]),
    ("Frog", "Plushies", ["Small Frog", "Medium Frog", "Large Frog", "Giant Frog"]),
    ("Beanie", "Hats", ["Pink Beanie", "Blue Beanie", "Cream Beanie", "Sage Beanie"]),
    ("Tote Bag", "Bags", ["Daisy Tote", "Striped Tote", "Plain Tote"]),
    ("Octopus", "Plushies", ["Mini Octopus", "Small Octopus", "Medium Octopus", "Large Octopus"]),
    ("Bee Keychain", "Keychains", ["Classic Bee", "Sleepy Bee", "Bumble Bee", "Queen Bee", "Baby Bee"]),
    ("Coaster Set", "Home Decor", ["Flower Coasters", "Fruit Coasters", "Rainbow Coasters"]),
    ("Baby Blanket", "Baby", ["Cloud Blanket", "Star Blanket", "Moon Blanket", "Heart Blanket"]),
]

# 12 adjectives x 10 things = exactly 120 standalone product names ("Cozy Bear", "Tiny Whale", ...)
ADJECTIVES = ["Cozy", "Tiny", "Chunky", "Fluffy", "Sleepy", "Happy", "Pastel", "Mini", "Giant", "Soft", "Lucky", "Starry"]
THINGS = ["Bear", "Cat", "Whale", "Mushroom", "Strawberry", "Dino", "Penguin", "Fox", "Axolotl", "Turtle"]

DESCRIPTIONS = [
    "Handmade with soft acrylic yarn.",
    "Made with cotton yarn, machine washable on cold.",
    "Safety eyes, suitable for ages 3 and up.",
    "A customer favourite at every market.",
]

# 14 market names, oldest first. No seasons in the names: the dates move with the day you run the command.
MARKET_NAMES = [
    "Makers Market", "Riverside Farmers Market", "Artisan Fair", "Downtown Craft Show", "Lakeside Market",
    "Community Market", "Night Market", "Handmade Fair", "Old Town Market", "Craft & Coffee Market",
    "Library Craft Fair", "Park Pop-Up Market", "Indie Makers Fair", "Neighbourhood Market",
]
PAST_MIDNIGHT_MARKET_INDEX = 6   # the 7th market, "Night Market" (counting from 0): 18:00 -> 01:00 the next day

CUSTOMER_TYPES = ["child", "teen", "young_adult", "adult"]   # the keys of Sale.CUSTOMER_CHOICES

EXPENSES = [("Table fee", 25, 80), ("Parking", 5, 15), ("Supplies", 10, 40)]   # (description, lowest $, highest $)


def sku_for(number):
    """
    DATA-1: a mix of SKU styles, so every case shows up in the app (number n = the n-th product made, 1..150):
      1-60 plain numbers ("1".."60"), 61-120 like "SKU-0001".."SKU-0060", 121-150 no SKU at all ("").
    Only the SKU text changes; the random numbers are drawn exactly as before, so the sales and totals stay the same.
    """
    if number <= 60:
        return str(number)
    if number <= 120:
        return f"SKU-{number - 60:04d}"
    return ""


class Command(BaseCommand):
    help = "Builds one realistic demo account (products, markets, sales) on the LOCAL database."

    def add_arguments(self, parser):
        parser.add_argument("--username", default="DemoShop")
        parser.add_argument("--email", default="demo@example.com")
        parser.add_argument("--password", default=None, help="Or set SEED_DEMO_PASSWORD instead.")
        parser.add_argument("--replace", action="store_true", help="Delete the existing account with this username first.")
        parser.add_argument("--running-market", action="store_true", help="Also add a market that is running right now.")

    def handle(self, *args, **options):
        # ── Step 1: safety checks, BEFORE anything is written ──
        self.refuse_unless_local_database()

        username, problem = check_username(options["username"])
        if problem is not None:
            raise CommandError(problem)

        email = options["email"].strip()
        password = options["password"] or os.getenv("SEED_DEMO_PASSWORD")
        if not password:
            raise CommandError("Give a password with --password or the SEED_DEMO_PASSWORD environment variable.")
        try:
            validate_password(password)   # the same password rules as signup
        except ValidationError as error:
            raise CommandError(" ".join(error.messages))

        existing = User.objects.filter(username__iexact=username).first()   # usernames ignore capitals (F8a)
        if existing is not None and not options["replace"]:
            raise CommandError(f"{username} already exists. Run again with --replace to rebuild it.")

        # The email must not belong to a DIFFERENT account (emails are unique, the database would refuse it halfway)
        email_owner = UserSecurity.objects.filter(email_key=email.lower()).first()
        if email_owner is not None and (existing is None or email_owner.user_id != existing.id):
            raise CommandError(f"{email} belongs to another account. Pick another email with --email.")

        if existing is not None:
            delete_user_account(existing)   # the same steps as "Delete my account": files first, then everything (CASCADE)
            self.stdout.write(f"Deleted the old {username} account.")

        # ── Step 2 + 3: the account and its data, all or nothing ──
        rng = random.Random(2026)   # fixed numbers: every run builds the same data
        with transaction.atomic():
            user = self.create_account(username, email, password)
            products = self.create_products(user, rng)
            self.add_product_fields(user, products)   # DATA-2: cost, low stock and 2 custom fields to test with
            counts = self.create_markets(user, products, rng, options["running_market"])

        self.stdout.write(self.style.SUCCESS(
            f"Seeded {username}: {len(CATEGORY_NAMES)} categories, {len(SUBCATEGORIES)} subcategories, {len(products)} products, "
            f"{counts['markets']} markets (1 past midnight), {counts['sales']} sales, {counts['lines']} sale lines, "
            f"{counts['expenses']} expenses."
        ))

    def add_product_fields(self, user, products):
        """
        DATA-2: switches on Patterns, Low stock level and Cost, makes 2 custom fields ("Yarn weight" pick list and
        "Hook size" decimal) and fills some values in, so the app test has field data.
        Uses its OWN random numbers (not the main rng): the markets and sales made after this stay exactly the same.
        """
        field_rng = random.Random(2027)
        FieldDefinition.ensure_builtins(user)
        FieldDefinition.objects.filter(user=user, key__in=["patterns", "low_stock_level", "cost"]).update(enabled=True)
        yarn = FieldDefinition.objects.create(user=user, label="Yarn weight", kind="choice", choices=["DK", "Aran", "Chunky"],
                                              enabled=True, position=10)
        hook = FieldDefinition.objects.create(user=user, label="Hook size", kind="decimal", enabled=True, position=11)

        for product in products:
            # Cost: about a third of the price, for ~70 % of products (the rest have none, like a real account)
            if field_rng.random() < 0.7:
                product.cost = (product.price * Decimal("0.3")).quantize(Decimal("0.01"))
            if field_rng.random() < 0.3:
                product.low_stock_level = field_rng.randint(2, 5)
            values = {}
            if field_rng.random() < 0.6:
                values[str(yarn.id)] = field_rng.choice(["DK", "Aran", "Chunky"])
            if field_rng.random() < 0.4:
                values[str(hook.id)] = field_rng.choice(["3.5", "4", "4.5", "5", "6"])
            product.custom_values = values
            product.save(update_fields=["cost", "low_stock_level", "custom_values"])

    # ───────────────────────────────────────────────────────────────────────────────────────

    def refuse_unless_local_database(self):
        host = settings.DATABASES["default"].get("HOST") or ""
        if host not in LOCAL_HOSTS:
            raise CommandError(f"Refusing: seed_demo only runs on a local database (host is {host}).")

    def create_account(self, username, email, password):
        """The user + the rows signup would make, already activated and with the current terms accepted, so sign-in works."""
        now = timezone.now()
        user = User.objects.create_user(username=username, email=email, password=password)
        UserSecurity.objects.create(
            user=user,
            email_key=email.lower(),
            activated=True,
            activated_at=now,
            terms_version=settings.TERMS_VERSION,
            terms_accepted_at=now,
            confirmed_18_plus=True,
        )
        TermsAcceptance.objects.create(user=user, version=settings.TERMS_VERSION, accepted_at=now, confirmed_18_plus=True, how="signup")
        return user

    def create_products(self, user, rng):
        """150 products: 30 inside subcategories, 120 standalone. SKUs 1..150 for now (DATA-1 changes this to a mix)."""
        categories = {}
        for name in CATEGORY_NAMES:
            categories[name] = Category.objects.create(user=user, name=name)

        products = []
        next_sku = 1

        # Products that belong to a subcategory: each goes in its subcategory's category
        for sub_name, category_name, child_names in SUBCATEGORIES:
            sub = SubCategory.objects.create(user=user, name=sub_name)
            for child_name in child_names:
                product = self.create_one_product(user, child_name, sku_for(next_sku), rng, sub)
                product.categories.set([categories[category_name]])
                products.append(product)
                next_sku += 1

        # Standalone products: Plushies, and sometimes one more category
        for adjective in ADJECTIVES:
            for thing in THINGS:
                product = self.create_one_product(user, f"{adjective} {thing}", sku_for(next_sku), rng, None)
                product_categories = [categories["Plushies"]]
                if rng.random() < 0.3:
                    extra = categories[rng.choice(CATEGORY_NAMES)]
                    if extra not in product_categories:
                        product_categories.append(extra)
                product.categories.set(product_categories)
                products.append(product)
                next_sku += 1

        return products

    def create_one_product(self, user, name, sku, rng, sub_category):
        price = Decimal(rng.randint(10, 160)) / 2   # 5.00 .. 80.00 in steps of 0.50

        stock = rng.randint(1, 25)
        if rng.random() < 0.10:
            stock = 0   # ~10 % out of stock, so the out-of-stock filter has something to show

        description = None
        if rng.random() < 0.33:
            description = rng.choice(DESCRIPTIONS)

        return Product.objects.create(
            user=user,
            sku=sku,
            name=name,
            price=price.quantize(Decimal("0.01")),
            stock_quantity=stock,
            discontinued=rng.random() < 0.05,   # ~5 % discontinued
            description=description,
            subCategory=sub_category,
        )

    def create_markets(self, user, products, rng, add_running_market):
        counts = {"markets": 0, "sales": 0, "lines": 0, "expenses": 0}
        local_zone = ZoneInfo(settings.TIME_ZONE)

        # Market days, worked out BACKWARDS so the newest market is recent: the last Saturday at least a week ago, then
        # 2-3 weeks further back for each older market (14 markets ≈ 8-10 months). Then flipped to oldest first.
        a_week_ago = timezone.localdate() - timedelta(days=7)
        saturday = a_week_ago - timedelta(days=(a_week_ago.weekday() - 5) % 7)   # weekday 5 = Saturday (go back to the last one)
        market_days = []
        for _ in MARKET_NAMES:
            market_days.append(saturday)
            saturday = saturday - timedelta(weeks=rng.randint(2, 3))
        market_days.reverse()

        for index, market_name in enumerate(MARKET_NAMES):
            saturday = market_days[index]

            if index == PAST_MIDNIGHT_MARKET_INDEX:
                starts = datetime.combine(saturday, time(18, 0), tzinfo=local_zone)
                ends = starts + timedelta(hours=7)   # 01:00 the next day
            else:
                starts = datetime.combine(saturday, time(10, 0), tzinfo=local_zone)
                ends = starts + timedelta(hours=6)   # 16:00

            market = Market.objects.create(user=user, name=market_name, started_at=starts, ended_at=ends, is_active=False)
            self.fill_market(market, products, rng, rng.randint(15, 60), counts)
            counts["markets"] += 1

        if add_running_market:
            starts = timezone.now() - timedelta(hours=2)
            market = Market.objects.create(user=user, name="Today's Market", started_at=starts, is_active=True)
            self.fill_market(market, products, rng, 5, counts)
            counts["markets"] += 1

        return counts

    def fill_market(self, market, products, rng, sale_count, counts):
        """Sales first (so we know how much of each product sold), then the start-of-market stock, then expenses."""
        on_the_table = rng.sample(products, 40)   # the products brought to this market
        sold_by_product_id = {}

        ends = market.ended_at or timezone.now()
        open_seconds = int((ends - market.started_at).total_seconds())

        for _ in range(sale_count):
            sold_at = market.started_at + timedelta(seconds=rng.randint(0, open_seconds - 1))

            # Work out the lines in Python first: the discount must never be bigger than the subtotal
            lines = []
            subtotal = Decimal("0.00")
            for product in rng.sample(on_the_table, rng.randint(1, 4)):
                quantity = rng.randint(1, 3)
                line_total = product.price * quantity
                lines.append((product, quantity, line_total))
                subtotal += line_total

            discount = Decimal("0.00")
            if rng.random() < 0.10:
                discount = min(subtotal, Decimal(rng.choice([1, 2, 5])))
            tip = Decimal("0.00")
            if rng.random() < 0.15:
                tip = Decimal(rng.choice([1, 2, 3, 5]))

            sale = Sale.objects.create(
                market=market,
                sold_at=sold_at,
                payment_method="cash" if rng.random() < 0.4 else "card",
                customer_type=rng.choice(CUSTOMER_TYPES),
                subtotal=Decimal("0.00"),   # placeholders: recalculate_sale_totals fills both from the lines below
                total=Decimal("0.00"),
                discount_amount=discount,
                tip_amount=tip,
            )
            for product, quantity, line_total in lines:
                SaleItem.objects.create(
                    sale=sale,
                    product=product,
                    product_name_snapshot=product.name,
                    product_sku_snapshot=product.sku,
                    unit_price_snapshot=product.price,
                    unit_cost_snapshot=product.cost,   # DATA-2: like a real sale (empty when the product has no cost)
                    quantity=quantity,
                    line_total=line_total,
                )
                sold_by_product_id[product.id] = sold_by_product_id.get(product.id, 0) + quantity
                counts["lines"] += 1
            recalculate_sale_totals(sale)
            counts["sales"] += 1

        # Stock at the start = what sold + a few left over, so "% sold" stats look real
        for product in on_the_table:
            StockSnapshot.objects.create(
                market=market,
                product=product,
                product_name_snapshot=product.name,
                product_sku_snapshot=product.sku,
                stock_at_start=sold_by_product_id.get(product.id, 0) + rng.randint(0, 8),
            )

        for description, lowest, highest in rng.sample(EXPENSES, rng.randint(1, 3)):
            MarketExpense.objects.create(market=market, description=description, amount=Decimal(rng.randint(lowest, highest)))
            counts["expenses"] += 1
