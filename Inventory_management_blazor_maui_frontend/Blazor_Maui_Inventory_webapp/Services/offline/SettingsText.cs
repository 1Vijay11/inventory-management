using Blazor_Maui_Inventory_webapp.Services.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

/// <summary>
/// Phase 3.2 Step 2: the small text helpers the Settings page uses, moved out of the page into a plain class
/// so minitests/p3-2/settingstextcheck can check them without starting the app.
///
/// Nothing here saves or loads anything: each method only turns one piece of text into another.
/// </summary>
public static class SettingsText
{
	// The kinds a NEW field can have, with the plain name the page shows, in the order the "add a field" list shows them.
	// "photo" and "patterns" are missing on purpose: only the built-in fields have those kinds.
	public static readonly (string Value, string Label)[] KindChoices =
	{
		(FieldValueRules.KindText, "Short text"),
		(FieldValueRules.KindLongText, "Long text"),
		(FieldValueRules.KindWholeNumber, "Whole number"),
		(FieldValueRules.KindDecimal, "Number with decimals"),
		(FieldValueRules.KindMoney, "Money"),
		(FieldValueRules.KindYesNo, "Yes / no"),
		(FieldValueRules.KindDate, "Date"),
		(FieldValueRules.KindChoice, "Pick list"),
	};

	// The options box has one option per line. Empty lines are skipped (a blank line at the end is normal typing).
	// Trim also removes the "\r" a Windows line end leaves behind.
	// Repeated options are kept here: the save (FieldValueRules) is what refuses them, with its own sentence.
	public static List<string> OptionsFromText(string? text)
	{
		var options = new List<string>();
		foreach (var line in (text ?? "").Split('\n'))
		{
			var clean = line.Trim();
			if (clean != "") options.Add(clean);
		}
		return options;
	}

	// The plain name of a kind, for the small grey line under each field
	public static string KindName(string kind)
	{
		foreach (var (value, label) in KindChoices)
		{
			if (value == kind) return label;
		}
		if (kind == "photo") return "Photo";
		if (kind == "patterns") return "Pattern files";

		// A kind this app version doesn't know (a newer server): show it as it is rather than nothing
		return kind;
	}

	// "1 product" or "N products", for the "This removes it from ..." question before deleting a field
	public static string ProductCount(int count)
	{
		if (count == 1) return "1 product";
		return $"{count} products";
	}
}
