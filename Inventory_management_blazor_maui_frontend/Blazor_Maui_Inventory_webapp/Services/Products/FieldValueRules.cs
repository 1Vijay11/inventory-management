using System.Globalization;
using System.Text.RegularExpressions;
using Blazor_Maui_Inventory_webapp.Services.Offline;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2 (app v2): the phone's copy of the server's value rules for CUSTOM product fields (inventory/field_values.py).
// Same rules, same sentences, so a value the phone lets through is never refused later as a Sync Issue.
// The minitest claude-notes/app-v2/minitests/data-2/fieldcheck checks the same cases as the server's t_field_values.py.
//
// Every custom value is TEXT (decision D2): "Chunky", "4.5", "true", "2026-12-12". The field's kind says how to read it.
// Like SkuRules, this file only needs FieldLimits, so the minitest can link it on its own.
public static class FieldValueRules
{
	// The kinds a custom field can have (the server's limits.FIELD_KINDS). Built-ins also use "photo" and "patterns".
	public const string KindText = "text";
	public const string KindLongText = "long_text";
	public const string KindWholeNumber = "whole_number";
	public const string KindDecimal = "decimal";
	public const string KindMoney = "money";
	public const string KindYesNo = "yes_no";
	public const string KindDate = "date";
	public const string KindChoice = "choice";

	// Only the plain written forms, the same patterns as readers.py: "4.5" or "-2" (never "1e3"), and "2026-12-31"
	private static readonly Regex PlainDecimal = new Regex(@"^-?[0-9]+(\.[0-9]+)?$");
	private static readonly Regex PlainDate = new Regex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}$");

	/// <summary>
	/// Checks one value for one custom field (the server's clean_custom_value). Returns:
	///   (text, null)    -> the cleaned text to save ("4.50" for money, "4.5" for a decimal, "true" for yes/no)
	///   (null, null)    -> the box was empty: REMOVE the value from the product (D4)
	///   (null, problem) -> refused; problem is the sentence to show under the box
	/// </summary>
	public static (string? Value, string? Problem) Clean(string kind, string? value, string label)
	{
		// Step 1: empty means "no value"
		var text = (value ?? "").Trim();
		if (text == "")
		{
			return (null, null);
		}

		// Step 2: one plain check per kind. Each one turns the clean value back into text.
		if (kind == KindText)
		{
			return TextOrProblem(text, label, 0, FieldLimits.FieldTextMax);
		}

		if (kind == KindLongText)
		{
			return TextOrProblem(text, label, 0, FieldLimits.FieldLongTextMax);
		}

		if (kind == KindChoice)
		{
			// D7: NOT checked against the pick list. An option removed while an edit waited offline must not block the outbox.
			return TextOrProblem(text, label, FieldLimits.ChoiceMin, FieldLimits.ChoiceMax);
		}

		if (kind == KindWholeNumber)
		{
			var wholeProblem = $"{label} must be a whole number from {FormatWholeNumber(FieldLimits.FieldNumberMin)} " +
				$"to {FormatWholeNumber(FieldLimits.FieldNumberMax)}.";
			// Only an optional sign and the digits 0-9 ("12.5", "1,000" and "abc" are refused, like the server's int())
			if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
			{
				return (null, wholeProblem);
			}
			if (number < FieldLimits.FieldNumberMin || number > FieldLimits.FieldNumberMax)
			{
				return (null, wholeProblem);
			}
			return (number.ToString(CultureInfo.InvariantCulture), null);
		}

		if (kind == KindDecimal)
		{
			return CleanDecimal(text, label);
		}

		if (kind == KindMoney)
		{
			var moneyProblem = $"{label} must be from {FormatMoney(FieldLimits.FieldMoneyMin)} to {FormatMoney(FieldLimits.FieldMoneyMax)}.";
			if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
				CultureInfo.InvariantCulture, out var amount))
			{
				return (null, moneyProblem);
			}
			// Round to cents first, then check, in the same order as the server. Math.Round rounds halves to the even
			// cent, like the server's ROUND_HALF_EVEN, so both sides get the same number.
			amount = Math.Round(amount, 2);
			if (amount < FieldLimits.FieldMoneyMin || amount > FieldLimits.FieldMoneyMax)
			{
				return (null, moneyProblem);
			}
			return (amount.ToString("0.00", CultureInfo.InvariantCulture), null);   // always 2 decimals: "4.50"
		}

		if (kind == KindYesNo)
		{
			var lowered = text.ToLowerInvariant();
			if (lowered == "true" || lowered == "false")
			{
				return (lowered, null);
			}
			return (null, $"{label} must be true or false.");
		}

		if (kind == KindDate)
		{
			return CleanDate(text, label);
		}

		// A kind this app version doesn't know (a newer server added one): don't save anything into it
		return (null, $"{label} can't hold a value.");
	}

	/// <summary>Just the sentence (null = fine). For the Save button's check.</summary>
	public static string? Check(string kind, string? value, string label)
	{
		var (_, problem) = Clean(kind, value, label);
		return problem;
	}

	/// <summary>
	/// The options of a pick-list field (the server's readers.read_choice_list): each trimmed, 1-50 characters, at most 50,
	/// and never the same option twice (capitals ignored: the person couldn't tell them apart).
	/// Returns (the clean list, null) or (null, the sentence).
	/// </summary>
	public static (List<string>? Options, string? Problem) CleanOptions(List<string> options)
	{
		if (options.Count > FieldLimits.ChoicesMax)
		{
			return (null, $"A pick list can have at most {FieldLimits.ChoicesMax} options.");
		}

		var clean = new List<string>();
		var seenLowercase = new HashSet<string>();
		foreach (var option in options)
		{
			var problem = FieldLimits.CheckText(option, "Option", FieldLimits.ChoiceMin, FieldLimits.ChoiceMax);
			if (problem != null)
			{
				return (null, problem);
			}
			var trimmed = option.Trim();
			if (seenLowercase.Contains(trimmed.ToLowerInvariant()))
			{
				return (null, $"The option \"{trimmed}\" is in the list twice.");
			}
			seenLowercase.Add(trimmed.ToLowerInvariant());
			clean.Add(trimmed);
		}
		return (clean, null);
	}

	// ── one helper per kind that needs more than a few lines ──

	// Text: FieldLimits.CheckText has the same sentences as the server's read_text
	private static (string? Value, string? Problem) TextOrProblem(string text, string label, int min, int max)
	{
		var problem = FieldLimits.CheckText(text, label, min, max);
		if (problem != null)
		{
			return (null, problem);
		}
		return (text, null);
	}

	// Decimal (e.g. a hook size): NOT rounded like money. More than 3 decimals is refused, so nothing typed changes silently.
	private static (string? Value, string? Problem) CleanDecimal(string text, string label)
	{
		var problem = $"{label} must be a number from {FormatWholeNumber(FieldLimits.FieldNumberMin)} " +
			$"to {FormatWholeNumber(FieldLimits.FieldNumberMax)} with at most {FieldLimits.FieldDecimalPlaces} decimal places.";

		// Step 1: only the plain written form
		if (!PlainDecimal.IsMatch(text))
		{
			return (null, problem);
		}

		// Step 2: count the digits after the point
		var point = text.IndexOf('.');
		if (point >= 0 && text.Length - point - 1 > FieldLimits.FieldDecimalPlaces)
		{
			return (null, problem);
		}

		// Step 3: inside the limits? (TryParse: 40 digits is too big even for decimal, that's a refusal too)
		if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
			CultureInfo.InvariantCulture, out var number))
		{
			return (null, problem);
		}
		if (number < FieldLimits.FieldNumberMin || number > FieldLimits.FieldNumberMax)
		{
			return (null, problem);
		}

		// Step 4: the shortest plain text, the same as the server's decimal_as_text: "4.50" -> "4.5", "-0.0" -> "0"
		if (number == 0m)
		{
			return ("0", null);
		}
		return (number.ToString("0.###", CultureInfo.InvariantCulture), null);   // "###" = up to 3 decimals, no trailing zeros
	}

	// Date: only "2026-12-31", so "12/11/2026" can never mean two different days. Years 1900-2100.
	private static (string? Value, string? Problem) CleanDate(string text, string label)
	{
		var problem = $"{label} must be a date like 2026-12-31, from {FieldLimits.FieldDateMinYear} to {FieldLimits.FieldDateMaxYear}.";

		if (!PlainDate.IsMatch(text))
		{
			return (null, problem);
		}
		// TryParseExact refuses dates that don't exist (2026-02-30, month 13)
		if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
		{
			return (null, problem);
		}
		if (date.Year < FieldLimits.FieldDateMinYear || date.Year > FieldLimits.FieldDateMaxYear)
		{
			return (null, problem);
		}
		return (date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null);
	}

	// Numbers in sentences always look the same, whatever language the phone is set to: 1,000,000 and 999,999.99
	private static string FormatWholeNumber(int number)
	{
		return number.ToString("N0", CultureInfo.InvariantCulture);
	}

	private static string FormatMoney(decimal amount)
	{
		return amount.ToString("N2", CultureInfo.InvariantCulture);
	}
}
