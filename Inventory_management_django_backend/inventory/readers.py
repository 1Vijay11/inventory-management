"""
F5a (audit W4): "readers" that check ONE value from a request body before a view uses it.

The problem these fix (audit B-3, test T-IN-1):
  22 of 25 broken request bodies crashed the server with a 500: text where a number belongs ("sku": "abc"), numbers too big
  for the database (2**40), names longer than the column, a list as a name. A 500 tells the app "the server broke", so the app
  retried the change forever (B-2). The right answer is a 400 with a sentence saying what's wrong.

How every reader works (the same idea as the app's FieldLimits checkers and its (bool Success, X? Result, string? Error)):
  value, error = readers.read_text(data.get("name"), "Category name", limits.CATEGORY_NAME_MIN, limits.CATEGORY_NAME_MAX)
  if error is not None:
      return Response({"error": error}, status=400)
  - error is None  -> value is the clean value (trimmed text, an int, a Decimal with 2 decimals...).
  - error is text  -> value is None and error is the sentence to show. A reader never raises.

The sentences are word for word the app's (claude-notes/audit/limits-table.md), so a refusal reads the same wherever it happens.
For a value of the wrong KIND (decision R1, e.g. "price": "free"), money and whole numbers give the same sentence as
"out of range": it already says what IS allowed, and only someone going around the app can send the wrong kind.
"""
import logging
import re   # DATA-2: the plain forms a decimal and a date must have
from datetime import date, timedelta
from datetime import timezone as datetime_timezone   # F3d: datetime_timezone.utc for times sent without a time zone
from decimal import Decimal, InvalidOperation, ROUND_HALF_EVEN

from django.utils import timezone
from django.utils.dateparse import parse_datetime   # F3d: "2026-12-01T05:10:00.1234567Z" (what the app sends) -> datetime
from rest_framework.response import Response

from . import limits

logger = logging.getLogger(__name__)   # its name shows up as "inventory.readers" (used by the F3d time readers at the bottom)


# ── Writing numbers in sentences the same way as the app ──

def format_whole_number(number):
    """1000000 -> "1,000,000" (the app's FormatWholeNumber)."""
    return f"{number:,}"


def format_money(amount):
    """Decimal("9999.99") -> "9,999.99" and Decimal("0") -> "0.00" (the app's FormatMoney)."""
    return f"{amount:,.2f}"


# ── The readers ──

def read_text(value, label, min_length, max_length):
    """
    Text, e.g. a name or notes. min_length = 0 means it may be left empty.
    Spaces before and after are never saved (user rule), so both limits count the TRIMMED text: "  Bunny  " is 5 characters.
    """
    # Step 1: a field that was left out counts as empty
    if value is None:
        value = ""

    # Step 2: a number, list, dict or true/false is not text
    if not isinstance(value, str):
        return None, f"{label} must be text."

    # Step 3: spaces before/after are never saved
    text = value.strip()

    # Step 4 (decision R2): the database can't store the NUL character, it crashed with a 500 before.
    # Every other character is allowed, including line breaks and tabs (notes and descriptions have them).
    if "\x00" in text:
        return None, f"{label} contains a character that can't be saved."

    # Step 5: too short. "at least 1 characters" reads oddly, so an empty required field gets its own sentence.
    if len(text) < min_length:
        if min_length == 1:
            return None, f"{label} can't be empty."
        return None, f"{label} must be at least {min_length} characters."

    # Step 6: too long
    if len(text) > max_length:
        return None, f"{label} must be {max_length} characters or fewer."

    return text, None


def read_whole_number(value, label, minimum, maximum):
    """
    A whole number, e.g. SKU, stock or a quantity. Accepts 12, 12.0 and "12" (old app versions sent numbers as text).
    Refuses true/false, decimals like 12.7 and anything else.
    """
    problem = f"{label} must be a whole number from {format_whole_number(minimum)} to {format_whole_number(maximum)}."

    # Step 1: Python treats true/false as the numbers 1/0, so they need their own check (it must come before the int check)
    if isinstance(value, bool):
        return None, problem

    # Step 2: turn what was sent into an int, if it is one
    number = None
    if isinstance(value, int):
        number = value
    elif isinstance(value, float):
        # 12.0 or 1e12 are whole numbers; 12.7 is not (the old int(12.7) quietly made it 12).
        # is_integer() is False for NaN and Infinity too.
        if value.is_integer():
            number = int(value)
    elif isinstance(value, str):
        try:
            number = int(value)        # "12" and " 12 " work; "12.5", "abc" and a 5,000-digit string don't
        except ValueError:
            number = None

    if number is None:
        return None, problem

    # Step 3: inside the limits?
    if number < minimum or number > maximum:
        return None, problem

    return number, None


def read_money(value, label, minimum, maximum):
    """
    Money, e.g. price, amount, discount or tip. Comes back as a Decimal with 2 decimal places: 12.5 -> Decimal("12.50").
    Decimal instead of float so money adds up exactly. minimum and maximum are Decimals too (limits.py).
    """
    problem = f"{label} must be from {format_money(minimum)} to {format_money(maximum)}."

    # Step 1: true/false are not money (Decimal(str(True)) would fail anyway, this just says it plainly)
    if isinstance(value, bool):
        return None, problem

    # Step 2: is it a number at all? str() first, so 0.1 becomes Decimal("0.1") and not 0.1000000000000000055...
    try:
        number = Decimal(str(value))
    except (InvalidOperation, ValueError, TypeError):
        return None, problem

    # Step 3: Decimal accepts "NaN" and "Infinity", we don't
    if not number.is_finite():
        return None, problem

    # Step 4: round to cents, halves to the even cent: the same as the app's Math.Round, so both sides get the same number.
    # A giant number (1e400) can't be rounded and raises InvalidOperation: that's a refusal, not a 500.
    try:
        number = number.quantize(Decimal("0.01"), rounding=ROUND_HALF_EVEN)
    except InvalidOperation:
        return None, problem

    # Step 5: inside the limits? Checked AFTER rounding, in the same order as the app (it rounds, then checks).
    if number < minimum or number > maximum:
        return None, problem

    return number, None


def read_yes_no(value, label):
    """Only a real true or false. "banana", 1 and "true" (text) are refused. A missing field keeps its default in the view."""
    if isinstance(value, bool):
        return value, None
    return None, f"{label} must be true or false."


def read_id_list(value, label, max_items, too_many_sentence):
    """
    A list of ids, e.g. a product's categories: [3, 7, 12].
    too_many_sentence is passed in so the view can use the app's exact words ("A product can have at most 100 categories.").
    """
    not_a_list = f"{label} must be a list of ids."

    # Step 1: it must be a list ("abc" or 5 is not)
    if not isinstance(value, list):
        return None, not_a_list

    # Step 2: not too many
    if len(value) > max_items:
        return None, too_many_sentence

    # Step 3: every item must be a real id (a whole number, 1 or more, small enough for the database)
    ids = []
    for item in value:
        number, problem = read_whole_number(item, label, limits.ID_MIN, limits.ID_MAX)
        if problem is not None:
            return None, not_a_list
        ids.append(number)

    return ids, None


def read_web_link(value):
    """
    A pattern link. Only http:// or https:// (any capitals), so a stored "javascript:..." link can never run (audit B-4).
    Same order and words as the app: empty, then too long, then the start.
    """
    link, problem = read_text(value, "Link", 1, limits.WEB_LINK_MAX)
    if problem is not None:
        return None, problem

    lowered = link.lower()
    if not lowered.startswith("http://") and not lowered.startswith("https://"):
        return None, "Link must start with http:// or https://."

    return link, None


# ── DATA-2: readers for the custom field kinds that had none yet ──

# "4", "-4", "4.5", "-0.125". Nothing else: no "4.", ".5", "+4", "1e3", "NaN" or spaces in the middle.
PLAIN_DECIMAL = re.compile(r"^-?[0-9]+(\.[0-9]+)?$")

# "2026-12-31" exactly: 4 digits, dash, 2 digits, dash, 2 digits
PLAIN_DATE = re.compile(r"^[0-9]{4}-[0-9]{2}-[0-9]{2}$")


def read_decimal(value, label, minimum, maximum, places):
    """
    A number that may have decimals, e.g. a hook size: "4.5". Comes back as a Decimal.
    Unlike money it is NOT rounded: more than `places` decimals is refused, so nothing the person typed is changed silently.
    """
    problem = (f"{label} must be a number from {format_whole_number(minimum)} to {format_whole_number(maximum)} "
               f"with at most {places} decimal places.")

    # Step 1: true/false are not numbers
    if isinstance(value, bool):
        return None, problem

    # Step 2: only the plain written form (the regex), so odd forms like "1e3" never sneak in
    text = str(value).strip()
    if not PLAIN_DECIMAL.match(text):
        return None, problem

    # Step 3: count the digits after the point
    if "." in text:
        digits_after_point = len(text.split(".")[1])
        if digits_after_point > places:
            return None, problem

    # Step 4: inside the limits? (the regex already made sure Decimal() can read it)
    number = Decimal(text)
    if number < minimum or number > maximum:
        return None, problem

    return number, None


def read_date(value, label):
    """
    A date written as "2026-12-31", years 1900-2100. Comes back as a date.
    Only that one form, so "12/11/2026" can never mean two different days.
    """
    problem = f"{label} must be a date like 2026-12-31, from {limits.FIELD_DATE_MIN_YEAR} to {limits.FIELD_DATE_MAX_YEAR}."

    if not isinstance(value, str):
        return None, problem
    text = value.strip()
    if not PLAIN_DATE.match(text):
        return None, problem

    # fromisoformat refuses dates that don't exist (2026-02-30, month 13)
    try:
        the_date = date.fromisoformat(text)
    except ValueError:
        return None, problem

    if the_date.year < limits.FIELD_DATE_MIN_YEAR or the_date.year > limits.FIELD_DATE_MAX_YEAR:
        return None, problem

    return the_date, None


def read_choice_list(value):
    """
    The options of a pick-list field: ["DK", "Chunky", "Aran"]. Each option is trimmed text, 1-50 characters.
    The same option twice (capitals ignored) is refused: the person couldn't tell them apart.
    An empty list is allowed here; the view decides whether a pick list needs at least one option.
    """
    # Step 1: it must be a list
    if not isinstance(value, list):
        return None, "Options must be a list."

    # Step 2: not too many
    if len(value) > limits.CHOICES_MAX:
        return None, f"A pick list can have at most {limits.CHOICES_MAX} options."

    # Step 3: every option is short text, and no option twice
    options = []
    seen_lowercase = []
    for item in value:
        option, problem = read_text(item, "Option", limits.CHOICE_MIN, limits.CHOICE_MAX)
        if problem is not None:
            return None, problem
        if option.lower() in seen_lowercase:
            return None, f'The option "{option}" is in the list twice.'
        seen_lowercase.append(option.lower())
        options.append(option)

    return options, None


def body_as_dict(request):
    """
    The whole request body must be a JSON object ({...}). A list, a number or a string is refused with a 400.
    Returns (data, None), or (None, the 400 reply) for the view to send back straight away.
    A file upload (multipart form) also counts as a dict, so the pattern upload passes. Broken JSON is already a 400 from DRF.
    """
    data = request.data
    if not isinstance(data, dict):
        return None, Response({"error": "The request body must be a JSON object."}, status=400)
    return data, None


# F5a: the three readers below moved here unchanged from api_views.py (they were written in F3d).
# ── F3d: times sent by the phone (when a market started / a sale happened) ──
# The phone may have been offline, so the server can't just use "now". But a phone's clock can be wrong (year 2019, 2031),
# so every time is checked against limits. A bad time is NEVER refused (a real sale must not be lost): it's replaced.

def read_device_time(value):
    """
    Turns what the phone sent ("2026-12-01T05:10:00.1234567Z") into a datetime with a time zone.
    Returns None if nothing was sent or it isn't a real date and time (the caller then uses the server's time).
    """
    if not isinstance(value, str):
        return None
    try:
        when = parse_datetime(value)
    except ValueError:            # looks like a date but isn't one, e.g. month 13
        return None
    if when is None:              # not a date and time at all
        return None
    if when.tzinfo is None:       # no time zone given: the app always sends UTC
        when = when.replace(tzinfo=datetime_timezone.utc)
    # Always hand back UTC (e.g. "+02:00" -> the same moment in UTC), so every reply looks the same to the app.
    return when.astimezone(datetime_timezone.utc)


def read_market_started_at(value):
    """
    When a market started, as the phone recorded it (it may have been started offline and synced later).
    Allowed: from 7 days ago up to 5 minutes in the future (a little room for a phone clock that runs fast).
    Anything else (missing, not a date, a wrong clock) -> the server's time now.
    """
    now = timezone.now()
    started_at = read_device_time(value)
    if started_at is None:
        return now

    earliest = now - timedelta(days=7)
    latest = now + timedelta(minutes=5)
    if started_at < earliest or started_at > latest:
        logger.info("Market start time %s from the phone is outside %s .. %s; using the server's time.", started_at, earliest, latest)
        return now
    return started_at


def read_product_created_at(value):
    """
    DATA-2 (D8): when a product was made, as the phone recorded it (it may have been made offline and synced later).
    The same window as a market's start: 7 days back up to 5 minutes ahead, anything else -> the server's time now.
    """
    now = timezone.now()
    created_at = read_device_time(value)
    if created_at is None:
        return now

    earliest = now - timedelta(days=7)
    latest = now + timedelta(minutes=5)
    if created_at < earliest or created_at > latest:
        logger.info("Product created time %s from the phone is outside %s .. %s; using the server's time.", created_at, earliest, latest)
        return now
    return created_at


def read_sold_at(value, market):
    """
    When a sale happened, as the phone recorded it (decision D2).
    Missing or not a date -> the server's time now (an old app version sends nothing).
    Allowed window: from 5 minutes before the market started, up to 5 minutes from now
    (and, for an ended market, at most 24 hours after it ended).
    Outside the window -> moved to the nearest edge of it, and logged. Never an error.
    """
    now = timezone.now()
    sold_at = read_device_time(value)
    if sold_at is None:
        return now

    earliest = market.started_at - timedelta(minutes=5)
    latest = now + timedelta(minutes=5)
    if market.ended_at is not None and market.ended_at + timedelta(hours=24) < latest:
        latest = market.ended_at + timedelta(hours=24)

    if sold_at < earliest:
        logger.info("Sale time %s from the phone is before market %s started; using %s.", sold_at, market.id, earliest)
        return earliest
    if sold_at > latest:
        logger.info("Sale time %s from the phone is too late for market %s; using %s.", sold_at, market.id, latest)
        return latest
    return sold_at
