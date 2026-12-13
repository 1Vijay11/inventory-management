using Blazor_Maui_Inventory_webapp.Services.Products;
using Blazor_Maui_Inventory_webapp.Services.Offline;

// DATA-2 Task 5: the phone's value rules must give the SAME answers and sentences as the server (t_field_values.py).
var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
}

// wanted = null means "empty: remove the value"
void ExpectValue(string name, string kind, string label, string? sent, string? wanted)
{
	var (value, problem) = FieldValueRules.Clean(kind, sent, label);
	Check($"{name}: '{sent}' -> '{wanted}' [got '{value}', {problem}]", problem == null && value == wanted);
}

void ExpectProblem(string name, string kind, string label, string? sent, string wantedSentence)
{
	var (value, problem) = FieldValueRules.Clean(kind, sent, label);
	var shortSent = (sent ?? "").Length > 30 ? sent!.Substring(0, 30) : sent;
	Check($"{name}: '{shortSent}' -> refused [{problem}]", value == null && problem == wantedSentence);
}

// ── Empty = remove the value (D4) ──
ExpectValue("null removes", "text", "Notes", null, null);
ExpectValue("'' removes", "whole_number", "Rows", "", null);
ExpectValue("spaces only removes", "yes_no", "Gift wrapped", "   ", null);

// ── text / long_text ──
ExpectValue("text trimmed", "text", "Notes", "  soft  ", "soft");
ExpectValue("text 500", "text", "Notes", new string('a', 500), new string('a', 500));
ExpectProblem("text 501", "text", "Notes", new string('a', 501), "Notes must be 500 characters or fewer.");
ExpectValue("long text 5000", "long_text", "Story", new string('b', 5000), new string('b', 5000));
ExpectProblem("long text 5001", "long_text", "Story", new string('b', 5001), "Story must be 5000 characters or fewer.");
ExpectProblem("text with NUL", "text", "Notes", "a\0b", "Notes contains a character that can't be saved.");

// ── whole_number ──
var wholeSentence = "Rows must be a whole number from -1,000,000 to 1,000,000.";
ExpectValue("whole number", "whole_number", "Rows", "12", "12");
ExpectValue("whole number trimmed", "whole_number", "Rows", " 12 ", "12");
ExpectValue("whole number min", "whole_number", "Rows", "-1000000", "-1000000");
ExpectValue("whole number max", "whole_number", "Rows", "1000000", "1000000");
ExpectProblem("whole number max + 1", "whole_number", "Rows", "1000001", wholeSentence);
ExpectProblem("whole number 'abc'", "whole_number", "Rows", "abc", wholeSentence);
ExpectProblem("whole number 12.5", "whole_number", "Rows", "12.5", wholeSentence);
ExpectProblem("whole number 1,000 (no thousands commas)", "whole_number", "Rows", "1,000", wholeSentence);

// ── decimal ──
var decimalSentence = "Hook size must be a number from -1,000,000 to 1,000,000 with at most 3 decimal places.";
ExpectValue("decimal", "decimal", "Hook size", "4.5", "4.5");
ExpectValue("decimal trailing zeros dropped", "decimal", "Hook size", "4.50", "4.5");
ExpectValue("decimal 3 places", "decimal", "Hook size", "0.125", "0.125");
ExpectValue("decimal whole", "decimal", "Hook size", "100", "100");
ExpectValue("decimal negative", "decimal", "Hook size", "-2.25", "-2.25");
ExpectValue("decimal -0 is 0", "decimal", "Hook size", "-0.0", "0");
ExpectProblem("decimal 4 places", "decimal", "Hook size", "0.1255", decimalSentence);
ExpectProblem("decimal over max", "decimal", "Hook size", "1000000.001", decimalSentence);
ExpectProblem("decimal 'abc'", "decimal", "Hook size", "abc", decimalSentence);
ExpectProblem("decimal '1e3'", "decimal", "Hook size", "1e3", decimalSentence);
ExpectProblem("decimal 'NaN'", "decimal", "Hook size", "NaN", decimalSentence);
ExpectProblem("decimal '4.'", "decimal", "Hook size", "4.", decimalSentence);

// ── money ──
var moneySentence = "Extra cost must be from 0.00 to 999,999.99.";
ExpectValue("money 4.5 -> 4.50", "money", "Extra cost", "4.5", "4.50");
ExpectValue("money 0", "money", "Extra cost", "0", "0.00");
ExpectValue("money max", "money", "Extra cost", "999999.99", "999999.99");
ExpectProblem("money over max", "money", "Extra cost", "1000000", moneySentence);
ExpectProblem("money negative", "money", "Extra cost", "-1", moneySentence);
ExpectProblem("money 'free'", "money", "Extra cost", "free", moneySentence);

// ── yes_no ──
var yesNoSentence = "Gift wrapped must be true or false.";
ExpectValue("yes", "yes_no", "Gift wrapped", "true", "true");
ExpectValue("no", "yes_no", "Gift wrapped", "false", "false");
ExpectValue("capitals", "yes_no", "Gift wrapped", "TRUE", "true");
ExpectProblem("'yes' is not true/false", "yes_no", "Gift wrapped", "yes", yesNoSentence);
ExpectProblem("'1' is not true/false", "yes_no", "Gift wrapped", "1", yesNoSentence);

// ── date ──
var dateSentence = "Made on must be a date like 2026-12-31, from 1900 to 2100.";
ExpectValue("date", "date", "Made on", "2026-12-12", "2026-12-12");
ExpectValue("date first allowed", "date", "Made on", "1900-01-01", "1900-01-01");
ExpectValue("date last allowed", "date", "Made on", "2100-12-31", "2100-12-31");
ExpectProblem("date month 13", "date", "Made on", "2026-13-01", dateSentence);
ExpectProblem("date 30 February", "date", "Made on", "2026-02-30", dateSentence);
ExpectProblem("date 1899", "date", "Made on", "1899-12-31", dateSentence);
ExpectProblem("date 2101", "date", "Made on", "2101-01-01", dateSentence);
ExpectProblem("date other format", "date", "Made on", "12/12/2026", dateSentence);
ExpectProblem("date without dashes", "date", "Made on", "20261212", dateSentence);

// ── choice (D7: a value no longer in the list is kept) ──
ExpectValue("choice", "choice", "Yarn weight", "Chunky", "Chunky");
ExpectValue("choice NOT in the list any more is kept", "choice", "Yarn weight", "Aran", "Aran");
ExpectProblem("choice 51 characters", "choice", "Yarn weight", new string('c', 51), "Yarn weight must be 50 characters or fewer.");

// ── a kind the phone doesn't know (a newer server) ──
ExpectProblem("unknown kind", "colour_wheel", "Shade", "red", "Shade can't hold a value.");

// ── the pick-list options (same as readers.read_choice_list) ──
var (options, optionsProblem) = FieldValueRules.CleanOptions(new List<string> { "  DK ", "Chunky" });
Check($"pick list trimmed [{string.Join("|", options ?? new List<string>())}]",
	optionsProblem == null && options != null && options.Count == 2 && options[0] == "DK" && options[1] == "Chunky");
var tooMany = new List<string>();
for (var i = 0; i < 51; i++) tooMany.Add("o" + i);
(options, optionsProblem) = FieldValueRules.CleanOptions(tooMany);
Check($"51 options [{optionsProblem}]", optionsProblem == "A pick list can have at most 50 options.");
(options, optionsProblem) = FieldValueRules.CleanOptions(new List<string> { "DK", "dk" });
Check($"the same option twice, capitals ignored [{optionsProblem}]", optionsProblem == "The option \"dk\" is in the list twice.");
(options, optionsProblem) = FieldValueRules.CleanOptions(new List<string> { "DK", "" });
Check($"an empty option [{optionsProblem}]", optionsProblem == "Option can't be empty.");

// ── field names (the server's "Field name", 1-40) ──
Check("field name empty", FieldLimits.CheckText("  ", "Field name", FieldLimits.FieldLabelMin, FieldLimits.FieldLabelMax) == "Field name can't be empty.");
Check("field name 41", FieldLimits.CheckText(new string('n', 41), "Field name", FieldLimits.FieldLabelMin, FieldLimits.FieldLabelMax) == "Field name must be 40 characters or fewer.");

Console.WriteLine($"{passed}/{total} passed");
