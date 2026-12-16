"""
DATA-4: checks a layout profile's settings JSON before it's saved.

The rules (plan decision D7):
- Only the keys below are kept. Anything else is DROPPED quietly, so an old or newer app can never break what's stored.
- A known key with the wrong type is REFUSED, with a message naming the key ("home.sort must be text.").
- Lists hold any short text (not a fixed list of column names), so a new column in a later app version needs no server change.
- The whole settings, as sent, must be 20 KB or less.

Called as: clean, problem = clean_layout_settings(raw). Exactly one of the two is None.
"""
import json
import re

from . import limits

TEXT_MAX = 40          # a sort key, a column name, a stat card name
LIST_MAX_ITEMS = 60     # home.columns: 14 built-in columns + up to 30 own fields, with room to spare (Phase 3.3 review)
PAGE_SIZE_MIN = 10
PAGE_SIZE_MAX = 500
THEME_MODES = ["system", "light", "dark"]
COLOUR = re.compile(r"^#[0-9A-Fa-f]{6}$")   # "#E8927C"

# Which keys each section keeps, and what kind of value each one is.
# "text" = short text, "list" = list of short texts, "yes_no" = true/false, "page_size" / "mode" / "colour" = their own rule.
SECTIONS = {
    # reduce_motion (Phase 2): the app's own "reduce motion" switch, on top of the phone / computer setting
    "theme": {"brand": "colour", "mode": "mode", "reduce_motion": "yes_no"},
    # mark_stock (Phase 3.3, HOME-8): colour low / out-of-stock numbers on Home (the app's table columns sheet)
    "home": {"columns": "list", "stat_cards": "list", "sort": "text", "page_size": "page_size",
             "show_out_of_stock": "yes_no", "show_discontinued": "yes_no", "mark_stock": "yes_no"},
    "market": {"stat_cards": "list"},
}


def clean_layout_settings(raw):
    # Step 1: it must be a JSON object ({...})
    if not isinstance(raw, dict):
        return None, "Layout settings must be a JSON object."

    # Step 2: size, measured as JSON text in bytes (é counts as 2, like it does on the wire)
    size = len(json.dumps(raw, ensure_ascii=False).encode("utf-8"))
    if size > limits.LAYOUT_SETTINGS_MAX_BYTES:
        return None, "Layout settings are too big (20 KB at most)."

    # Step 3: the version. Missing = 1 (the only version so far).
    clean = {"version": 1}
    if "version" in raw:
        version = raw["version"]
        if isinstance(version, bool) or not isinstance(version, int) or version < 1 or version > 1000:
            return None, "version must be a whole number from 1 to 1,000."
        clean["version"] = version

    # Step 4: each known section, each known key in it
    for section_name, keys in SECTIONS.items():
        if section_name not in raw:
            continue
        section = raw[section_name]
        if not isinstance(section, dict):
            return None, f"{section_name} must be a JSON object."

        clean_section = {}
        for key, kind in keys.items():
            if key not in section:
                continue
            value, problem = check_value(section[key], kind, f"{section_name}.{key}")
            if problem is not None:
                return None, problem
            clean_section[key] = value
        clean[section_name] = clean_section

    return clean, None


def check_value(value, kind, label):
    """One value. Returns (value, None) or (None, the message)."""
    if kind == "text":
        if not isinstance(value, str):
            return None, f"{label} must be text."
        if not is_short_text(value):
            return None, f"{label} must be {TEXT_MAX} characters or fewer, with no unusual characters."
        return value.strip(), None

    if kind == "list":
        if not isinstance(value, list) or len(value) > LIST_MAX_ITEMS:
            return None, f"{label} must be a list of at most {LIST_MAX_ITEMS} items."
        for item in value:
            if not is_short_text(item):
                return None, f"Each item in {label} must be text of {TEXT_MAX} characters or fewer."
        return [item.strip() for item in value], None

    if kind == "yes_no":
        if not isinstance(value, bool):
            return None, f"{label} must be true or false."
        return value, None

    if kind == "page_size":
        # bool is checked first: Python counts true/false as the numbers 1/0
        if isinstance(value, bool) or not isinstance(value, int) or value < PAGE_SIZE_MIN or value > PAGE_SIZE_MAX:
            return None, f"{label} must be a whole number from {PAGE_SIZE_MIN} to {PAGE_SIZE_MAX}."
        return value, None

    if kind == "mode":
        if value not in THEME_MODES:
            return None, f"{label} must be one of: {', '.join(THEME_MODES)}."
        return value, None

    if kind == "colour":
        if not isinstance(value, str) or not COLOUR.match(value):
            return None, f"{label} must be a colour like #E8927C."
        return value, None

    raise ValueError(f"Unknown kind {kind}")   # a typo in SECTIONS above: a programming mistake, not a user's


def is_short_text(value):
    """Text of at most TEXT_MAX characters (after trimming), with no NUL character (the database can't store it)."""
    return isinstance(value, str) and len(value.strip()) <= TEXT_MAX and "\x00" not in value
