"""
DATA-2: checking and storing the values of CUSTOM product fields (design: claude-notes/app-v2/features/DATA-2-product-fields.md).

How custom values are kept (decision D2):
  Product.custom_values = {"17": "Chunky", "18": "4.5", "19": "true", "20": "2026-12-12"}
  - the key is the field's id (as text, because JSON keys are always text);
  - the value is ALWAYS text. The field's kind (FieldDefinition.kind) says how to read it.
  Why text: the phone keeps them in a plain Dictionary<string, string>, and money stays exact ("4.50", never 4.4999).

The two jobs here:
  clean_custom_value(field, value)                  -> check ONE value against its field's kind
  merge_custom_values(stored, sent, fields_by_id)   -> check everything that was sent, then mix it into what's stored

Like the readers, nothing here raises: every function answers (result, problem).
"""
from . import limits, readers
from .models import FieldDefinition


def custom_fields_by_id(user):
    """
    This account's CUSTOM fields, looked up by id as text: {"17": <Yarn weight>, "18": <Hook size>}.
    Built-in fields are left out on purpose: their values live in real Product columns, never in custom_values.
    """
    fields_by_id = {}
    for field in FieldDefinition.objects.filter(user=user, is_builtin=False):
        fields_by_id[str(field.id)] = field
    return fields_by_id


def clean_custom_value(field, value):
    """
    Checks one value for one custom field. Returns:
      (text, None)  -> the cleaned text to store
      (None, None)  -> the value was empty: REMOVE it from the product (D4)
      (None, problem) -> refused; problem is the sentence for the 400
    """
    label = field.label

    # Step 1: empty means "no value" (None, "" or only spaces)
    if value is None:
        return None, None
    if not isinstance(value, str):
        return None, f"{label} must be sent as text."   # D2: every value travels as text
    text = value.strip()
    if text == "":
        return None, None

    # Step 2: one plain check per kind. Each one turns the clean value back into text.
    if field.kind == "text":
        return readers.read_text(text, label, 0, limits.FIELD_TEXT_MAX)

    if field.kind == "long_text":
        return readers.read_text(text, label, 0, limits.FIELD_LONG_TEXT_MAX)

    if field.kind == "choice":
        # D7 / Q-F4: NOT checked against the pick list. An option removed while an edit waited offline must not block
        # the outbox; the product keeps the old text and the app shows it as "not in the list any more".
        return readers.read_text(text, label, limits.CHOICE_MIN, limits.CHOICE_MAX)

    if field.kind == "whole_number":
        number, problem = readers.read_whole_number(text, label, limits.FIELD_NUMBER_MIN, limits.FIELD_NUMBER_MAX)
        if problem is not None:
            return None, problem
        return str(number), None

    if field.kind == "decimal":
        number, problem = readers.read_decimal(text, label, limits.FIELD_NUMBER_MIN, limits.FIELD_NUMBER_MAX,
                                               limits.FIELD_DECIMAL_PLACES)
        if problem is not None:
            return None, problem
        return decimal_as_text(number), None

    if field.kind == "money":
        amount, problem = readers.read_money(text, label, limits.FIELD_MONEY_MIN, limits.FIELD_MONEY_MAX)
        if problem is not None:
            return None, problem
        return f"{amount:.2f}", None   # always 2 decimals: "4.50"

    if field.kind == "yes_no":
        lowered = text.lower()
        if lowered == "true" or lowered == "false":
            return lowered, None
        return None, f"{label} must be true or false."

    if field.kind == "date":
        the_date, problem = readers.read_date(text, label)
        if problem is not None:
            return None, problem
        return the_date.isoformat(), None   # "2026-12-12"

    # A kind we don't know (shouldn't happen: the field list only allows limits.FIELD_KINDS for custom fields)
    return None, f"{label} can't hold a value."


def decimal_as_text(number):
    """
    Decimal -> the shortest plain text: 4.50 -> "4.5", 100 -> "100", -0.0 -> "0".
    The same number always gives the same text, so the phone and the server never disagree about "4.5" and "4.50".
    """
    if number == 0:
        return "0"
    # normalize() drops trailing zeros (4.50 -> 4.5), but writes 100 as 1E+2; format "f" writes it out plainly again
    return format(number.normalize(), "f")


def merge_custom_values(stored, sent, fields_by_id):
    """
    Mixes the values sent with a product create / update into the ones already stored (D6).
      stored        = the product's custom_values now ({} for a new product); never changed by this function
      sent          = what the app sent, e.g. {"18": "5"} (only the values that changed)
      fields_by_id  = custom_fields_by_id(user)
    Returns (merged, None, ignored_ids) or (None, problem, []).

    Every sent value is checked FIRST; one bad value means nothing is merged (the same rule as the other product fields).
    A value for a field id this account doesn't have (deleted meanwhile) is skipped and listed in ignored_ids, never
    refused (D7): one stale value queued offline must not block the whole outbox (audit B-2).
    """
    if not isinstance(sent, dict):
        return None, "Custom values must be an object.", []

    # Step 1: check every value, remember what to do with each
    cleaned = {}          # field id -> clean text, or None for "remove"
    ignored_ids = []
    for field_id, value in sent.items():
        field = fields_by_id.get(field_id)
        if field is None:
            ignored_ids.append(field_id)
            continue
        text, problem = clean_custom_value(field, value)
        if problem is not None:
            return None, problem, []
        cleaned[field_id] = text

    # Step 2: everything was fine, start from a COPY of what's stored and apply the changes
    merged = dict(stored)
    for field_id, text in cleaned.items():
        if text is None:
            merged.pop(field_id, None)   # empty box = remove the value
        else:
            merged[field_id] = text

    return merged, None, ignored_ids
