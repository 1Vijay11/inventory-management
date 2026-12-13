"""
DATA-2 Task 2 mini test: the value rules for each field kind (field_values.py + the new readers).
No database needed (the fields are unsaved FieldDefinition objects), but it runs in the Django shell for the imports:
    venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/data-2/t_field_values.py', encoding='utf-8').read())"
The sentences here are the ones the phone's FieldValueRules must give too (Task 5 copies this list).
"""
from inventory import field_values, readers
from inventory.models import FieldDefinition

results = []


def check(name, condition):
    results.append(condition)
    print(("PASS " if condition else "FAIL ") + name)


def field(field_id, label, kind, choices=None):
    return FieldDefinition(id=field_id, label=label, kind=kind, choices=choices or [])


def expect_value(name, the_field, sent, wanted):
    text, problem = field_values.clean_custom_value(the_field, sent)
    check(f"{name}: {sent!r} -> {wanted!r} [{text!r}, {problem!r}]", problem is None and text == wanted)


def expect_problem(name, the_field, sent, wanted_sentence):
    text, problem = field_values.clean_custom_value(the_field, sent)
    check(f"{name}: {str(sent)[:30]!r} -> refused [{problem!r}]", text is None and problem == wanted_sentence)


notes = field(1, "Notes", "text")
story = field(2, "Story", "long_text")
rows = field(3, "Rows", "whole_number")
hook = field(4, "Hook size", "decimal")
extra = field(5, "Extra cost", "money")
gift = field(6, "Gift wrapped", "yes_no")
made = field(7, "Made on", "date")
yarn = field(8, "Yarn weight", "choice", ["DK", "Chunky"])

# ── Empty = remove the value (D4) ──
expect_value("None removes", notes, None, None)
expect_value("'' removes", rows, "", None)
expect_value("spaces only removes", gift, "   ", None)

# ── Values must travel as text (D2) ──
expect_problem("a number instead of text", rows, 5, "Rows must be sent as text.")
expect_problem("true instead of text", gift, True, "Gift wrapped must be sent as text.")
expect_problem("a list instead of text", notes, ["a"], "Notes must be sent as text.")

# ── text / long_text ──
expect_value("text trimmed", notes, "  soft  ", "soft")
expect_value("text 500", notes, "a" * 500, "a" * 500)
expect_problem("text 501", notes, "a" * 501, "Notes must be 500 characters or fewer.")
expect_value("long text 5000", story, "b" * 5000, "b" * 5000)
expect_problem("long text 5001", story, "b" * 5001, "Story must be 5000 characters or fewer.")
expect_problem("text with NUL", notes, "a\x00b", "Notes contains a character that can't be saved.")

# ── whole_number ──
whole_sentence = "Rows must be a whole number from -1,000,000 to 1,000,000."
expect_value("whole number", rows, "12", "12")
expect_value("whole number trimmed", rows, " 12 ", "12")
expect_value("whole number min", rows, "-1000000", "-1000000")
expect_value("whole number max", rows, "1000000", "1000000")
expect_problem("whole number max + 1", rows, "1000001", whole_sentence)
expect_problem("whole number 'abc'", rows, "abc", whole_sentence)
expect_problem("whole number 12.5", rows, "12.5", whole_sentence)

# ── decimal ──
decimal_sentence = "Hook size must be a number from -1,000,000 to 1,000,000 with at most 3 decimal places."
expect_value("decimal", hook, "4.5", "4.5")
expect_value("decimal trailing zeros dropped", hook, "4.50", "4.5")
expect_value("decimal 3 places", hook, "0.125", "0.125")
expect_value("decimal whole", hook, "100", "100")
expect_value("decimal negative", hook, "-2.25", "-2.25")
expect_value("decimal -0 is 0", hook, "-0.0", "0")
expect_problem("decimal 4 places", hook, "0.1255", decimal_sentence)
expect_problem("decimal over max", hook, "1000000.001", decimal_sentence)
expect_problem("decimal 'abc'", hook, "abc", decimal_sentence)
expect_problem("decimal '1e3'", hook, "1e3", decimal_sentence)
expect_problem("decimal 'NaN'", hook, "NaN", decimal_sentence)
expect_problem("decimal '4.'", hook, "4.", decimal_sentence)

# ── money ──
money_sentence = "Extra cost must be from 0.00 to 999,999.99."
expect_value("money 4.5 -> 4.50", extra, "4.5", "4.50")
expect_value("money 0", extra, "0", "0.00")
expect_value("money max", extra, "999999.99", "999999.99")
expect_problem("money over max", extra, "1000000", money_sentence)
expect_problem("money negative", extra, "-1", money_sentence)
expect_problem("money 'free'", extra, "free", money_sentence)

# ── yes_no ──
yes_no_sentence = "Gift wrapped must be true or false."
expect_value("yes", gift, "true", "true")
expect_value("no", gift, "false", "false")
expect_value("capitals", gift, "TRUE", "true")
expect_problem("'yes' is not true/false", gift, "yes", yes_no_sentence)
expect_problem("'1' is not true/false", gift, "1", yes_no_sentence)

# ── date ──
date_sentence = "Made on must be a date like 2026-12-31, from 1900 to 2100."
expect_value("date", made, "2026-12-12", "2026-12-12")
expect_value("date first allowed", made, "1900-01-01", "1900-01-01")
expect_value("date last allowed", made, "2100-12-31", "2100-12-31")
expect_problem("date month 13", made, "2026-13-01", date_sentence)
expect_problem("date 30 February", made, "2026-02-30", date_sentence)
expect_problem("date 1899", made, "1899-12-31", date_sentence)
expect_problem("date 2101", made, "2101-01-01", date_sentence)
expect_problem("date other format", made, "12/12/2026", date_sentence)
expect_problem("date without dashes", made, "20261212", date_sentence)

# ── choice (D7: a value no longer in the list is kept) ──
expect_value("choice in the list", yarn, "Chunky", "Chunky")
expect_value("choice NOT in the list any more is kept", yarn, "Aran", "Aran")
expect_problem("choice 51 characters", yarn, "c" * 51, "Yarn weight must be 50 characters or fewer.")

# ── the pick-list reader ──
options, problem = readers.read_choice_list(["  DK ", "Chunky"])
check(f"pick list trimmed {options}", problem is None and options == ["DK", "Chunky"])
options, problem = readers.read_choice_list([])
check("empty pick list is fine for the reader (the view asks for at least 1)", problem is None and options == [])
options, problem = readers.read_choice_list("DK")
check(f"pick list not a list [{problem}]", problem == "Options must be a list.")
options, problem = readers.read_choice_list([f"o{i}" for i in range(51)])
check(f"51 options [{problem}]", problem == "A pick list can have at most 50 options.")
options, problem = readers.read_choice_list(["DK", "dk"])
check(f"the same option twice, capitals ignored [{problem}]", problem == 'The option "dk" is in the list twice.')
options, problem = readers.read_choice_list(["DK", ""])
check(f"an empty option [{problem}]", problem == "Option can't be empty.")
options, problem = readers.read_choice_list(["DK", 5])
check(f"an option that isn't text [{problem}]", problem == "Option must be text.")

# ── merge (D6 + D7) ──
fields_by_id = {"3": rows, "4": hook, "8": yarn}
stored = {"3": "12", "4": "4.5", "8": "DK"}

merged, problem, ignored = field_values.merge_custom_values(stored, {"4": "5"}, fields_by_id)
check(f"only the sent value changes {merged}", problem is None and merged == {"3": "12", "4": "5", "8": "DK"})
check("the stored dict itself isn't changed", stored == {"3": "12", "4": "4.5", "8": "DK"})

merged, problem, ignored = field_values.merge_custom_values(stored, {"8": ""}, fields_by_id)
check(f"'' removes that one value {merged}", problem is None and merged == {"3": "12", "4": "4.5"})

merged, problem, ignored = field_values.merge_custom_values(stored, {"99": "x", "4": "6"}, fields_by_id)
check(f"an unknown field id is ignored and listed {merged} {ignored}",
      problem is None and merged == {"3": "12", "4": "6", "8": "DK"} and ignored == ["99"])

merged, problem, ignored = field_values.merge_custom_values(stored, {"4": "6", "3": "abc"}, fields_by_id)
check(f"one bad value -> nothing merged [{problem}]", merged is None and problem == whole_sentence)

merged, problem, ignored = field_values.merge_custom_values({}, {"3": "7"}, fields_by_id)
check(f"a new product starts from nothing {merged}", problem is None and merged == {"3": "7"})

merged, problem, ignored = field_values.merge_custom_values(stored, ["3", "7"], fields_by_id)
check(f"custom values not an object [{problem}]", merged is None and problem == "Custom values must be an object.")

print(f"{sum(results)}/{len(results)} passed")
