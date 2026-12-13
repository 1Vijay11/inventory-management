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


# ── DATA-2: product fields (built-in + custom) ─────────────────────────────────────
FIELD_LABEL_MIN = 1
FIELD_LABEL_MAX = 40
CUSTOM_FIELDS_MAX = 30                     # custom fields per account (built-ins don't count)
FIELD_TEXT_MAX = 500                       # kind "text"
FIELD_LONG_TEXT_MAX = 5000                 # kind "long_text"
FIELD_NUMBER_MIN = -1_000_000              # kinds "whole_number" and "decimal"
FIELD_NUMBER_MAX = 1_000_000
FIELD_DECIMAL_PLACES = 3                   # kind "decimal": at most 3 digits after the point
FIELD_MONEY_MIN = Decimal("0.00")          # kind "money"
FIELD_MONEY_MAX = Decimal("999999.99")
FIELD_DATE_MIN_YEAR = 1900                 # kind "date"
FIELD_DATE_MAX_YEAR = 2100
CHOICES_MAX = 50                           # kind "choice": options in the pick list
CHOICE_MIN = 1                             # characters in one option
CHOICE_MAX = 50
FIELD_POSITION_MAX = 10_000                # a field's place on the form (0 = first)

# The kinds a person can pick for a CUSTOM field. (Built-ins also use "photo" and "patterns", which can't be picked.)
FIELD_KINDS = ["text", "long_text", "whole_number", "decimal", "money", "yes_no", "date", "choice"]

# The built-in product fields, in their starting order. "new_account_on" = switched on for a brand-new account.
# (Existing accounts got SKU, description, photo AND patterns on in migration 0045, so nothing disappeared for them.)
BUILTIN_FIELDS = [
    {"key": "sku",             "label": "SKU",             "kind": "text",         "new_account_on": True},
    {"key": "description",     "label": "Description",     "kind": "long_text",    "new_account_on": True},
    {"key": "photo",           "label": "Photo",           "kind": "photo",        "new_account_on": True},
    {"key": "patterns",        "label": "Patterns",        "kind": "patterns",     "new_account_on": False},
    {"key": "low_stock_level", "label": "Low stock level", "kind": "whole_number", "new_account_on": False},
    {"key": "cost",            "label": "Cost",            "kind": "money",        "new_account_on": False},
    {"key": "colour",          "label": "Colour",          "kind": "text",         "new_account_on": False},
    {"key": "size",            "label": "Size",            "kind": "text",         "new_account_on": False},
    {"key": "created_at",      "label": "Created at",      "kind": "date",         "new_account_on": False},
]

# The built-in columns on Product
COLOUR_SIZE_MAX = 50                       # Product.colour and Product.size
COST_MIN = Decimal("0.00")
COST_MAX = Decimal("9999.99")              # the same column size as price
