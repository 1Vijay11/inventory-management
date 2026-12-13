"""
F5a (audit W4): the size limits for every field the app can save, in ONE place on the server.

Why: before this, most text fields had no maximum except the database column. A name that was too long crashed with a 500
instead of a clear 400 (audit B-3), and the app retried that change forever (B-2).

These numbers MUST match the app. The master list is claude-notes/audit/limits-table.md, and the app's copy is
Services/offline/FieldLimits.cs (same names, C# style). Change a number in all three places together, like files.py and the
app's UploadRules.cs:
  - if the app allowed MORE than the server, a saved change would bounce back later as a Sync Issue;
  - if it allowed LESS, the user would be blocked for no reason.

Only the limits the server checks are here. The app-only ones (search boxes, money typed in a text box) are not.
readers.py uses these numbers; the views pass them in, e.g. readers.read_text(value, "Category name", CATEGORY_NAME_MIN, CATEGORY_NAME_MAX).
"""
from decimal import Decimal   # money limits are Decimal, so they compare exactly with the money the readers return


# ── Products ────────────────────────────────────────────────────────────────────────
PRODUCT_NAME_MIN = 3
PRODUCT_NAME_MAX = 255             # the database column size

SKU_MAX_LENGTH = 50                # DATA-1: optional text, 0-50 characters (the database column size)

PRICE_MIN = Decimal("0.00")
PRICE_MAX = Decimal("9999.99")     # the column holds 4 digits + 2 decimals

STOCK_MIN = 0
STOCK_MAX = 1_000_000

DESCRIPTION_MAX = 5000             # product description AND pattern notes (patternDescription)

PRODUCT_CATEGORIES_MAX = 100       # categories ticked on one product


# ── Categories and subcategories (same rules for both) ──────────────────────────────
CATEGORY_NAME_MIN = 3
CATEGORY_NAME_MAX = 100            # the database column size


# ── Pattern links / files ───────────────────────────────────────────────────────────
PATTERN_NAME_MIN = 1
PATTERN_NAME_MAX = 255
WEB_LINK_MAX = 500                 # the database column size


# ── Markets ─────────────────────────────────────────────────────────────────────────
MARKET_NAME_MIN = 1
MARKET_NAME_MAX = 255
MARKET_NOTES_MAX = 5000

EXPENSE_DESCRIPTION_MIN = 1
EXPENSE_DESCRIPTION_MAX = 255
EXPENSE_AMOUNT_MIN = Decimal("0.00")
EXPENSE_AMOUNT_MAX = Decimal("999999.99")   # the column holds 6 digits + 2 decimals


# ── Sales ───────────────────────────────────────────────────────────────────────────
DISCOUNT_TIP_MIN = Decimal("0.00")
DISCOUNT_TIP_MAX = Decimal("99999.99")
SALE_TOTAL_MAX = Decimal("999999.99")       # subtotal - discount + tip must fit the total column

SALE_QUANTITY_MIN = 1
SALE_QUANTITY_MAX = 10_000
SALE_LINES_MAX = 200                        # different products in one sale


# ── Passwords ───────────────────────────────────────────────────────────────────────
PASSWORD_MAX = 128                 # new passwords only (password_rules.py); the app's boxes stop at the same number


# ── Usernames (F8a, decision D5 / V1; the character rule lives in account_rules.py) ─
USERNAME_MIN = 3
USERNAME_MAX = 30


# ── Ids (server only: the app never types an id) ────────────────────────────────────
ID_MIN = 1
ID_MAX = 9_223_372_036_854_775_807   # the biggest id the database can hold (every table uses BigAutoField)


# ── DATA-4: account settings, business profile, layout profiles ────────────────────
LOW_STOCK_MIN = 0
LOW_STOCK_MAX = 100_000
DISPLAY_NAME_MIN = 1
DISPLAY_NAME_MAX = 50
BUSINESS_NAME_MIN = 0
BUSINESS_NAME_MAX = 100
BUSINESS_TYPES = ["", "handmade", "clothing", "food", "art", "resale", "other"]   # Q23; "" = not picked
LAYOUT_NAME_MIN = 1
LAYOUT_NAME_MAX = 40
LAYOUT_PROFILES_MAX = 10                   # per account
LAYOUT_SETTINGS_MAX_BYTES = 20_000         # the settings JSON, as sent
LOGO_MAX_SIDE = 512                        # px, the stored WebP's longest side
