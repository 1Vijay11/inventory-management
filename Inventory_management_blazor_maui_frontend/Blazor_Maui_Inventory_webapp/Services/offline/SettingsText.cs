using System.Globalization;   // CultureInfo, NumberStyles (the low stock box)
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

	// Step 4: Home's sort choices for "This device's layout" (moved from the old settings page; the same keys Home's
	// column menus use)
	public static readonly (string Value, string Label)[] SortChoices =
	{
		("name", "Name (A-Z)"), ("-name", "Name (Z-A)"),
		("sku", "SKU (low-high)"), ("-sku", "SKU (high-low)"),
		("price", "Price (low-high)"), ("-price", "Price (high-low)"),
		("stock_quantity", "Stock (low-high)"), ("-stock_quantity", "Stock (high-low)"),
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

	// Step 3: the one sentence for a low stock level the server won't take. AccountSettingsService uses it too, so the page
	// and the save always say the same thing. InvariantCulture so 100000 is always written "100,000", whatever the device's language.
	public static readonly string LowStockProblem = string.Format(CultureInfo.InvariantCulture,
		"Low stock level must be a whole number from {0} to {1:N0}.", FieldLimits.LowStockMin, FieldLimits.LowStockMax);

	// Step 3: what was typed in the "Low stock level" box, read as a level.
	//   empty (or only spaces)        -> Success, Level null  = "no low-stock warnings"
	//   a whole number in the range   -> Success, Level = that number
	//   anything else                 -> not Success, Error = LowStockProblem (shown under the box)
	// NumberStyles.None: only the digits 0-9, so "-1", "2.5" and "1,000" are all refused (the trim below allows spaces around).
	public static (bool Success, int? Level, string? Error) ReadLowStock(string? typed)
	{
		var clean = (typed ?? "").Trim();
		if (clean == "")
		{
			return (true, null, null);
		}

		// TryParse also says no to a number too big for an int ("99999999999"), so that can't crash
		if (!int.TryParse(clean, NumberStyles.None, CultureInfo.InvariantCulture, out var level))
		{
			return (false, null, LowStockProblem);
		}
		if (level < FieldLimits.LowStockMin || level > FieldLimits.LowStockMax)
		{
			return (false, null, LowStockProblem);
		}
		return (true, level, null);
	}

	// Step 4: the sentence for a page size the server won't take (the same words as layout_settings.py)
	public static readonly string PageSizeProblem = string.Format(CultureInfo.InvariantCulture,
		"Page size must be a whole number from {0} to {1}.", FieldLimits.PageSizeMin, FieldLimits.PageSizeMax);

	// Step 4: what was typed in the "Page size" box (This device's layout), read as a number.
	//   a whole number from 10 to 500 -> Success, Size = that number
	//   anything else, EMPTY TOO       -> not Success, Error = PageSizeProblem (Home always needs a page size)
	// Same reading rules as ReadLowStock: only the digits 0-9, spaces around are fine.
	public static (bool Success, int Size, string? Error) ReadPageSize(string? typed)
	{
		var clean = (typed ?? "").Trim();
		if (!int.TryParse(clean, NumberStyles.None, CultureInfo.InvariantCulture, out var size))
		{
			return (false, 0, PageSizeProblem);   // also empty: TryParse says no to ""
		}
		if (size < FieldLimits.PageSizeMin || size > FieldLimits.PageSizeMax)
		{
			return (false, 0, PageSizeProblem);
		}
		return (true, size, null);
	}

	// Step 4: the other way: a saved page size -> the text the box shows (plain digits, so ReadPageSize reads it back)
	public static string PageSizeText(int size)
	{
		return size.ToString(CultureInfo.InvariantCulture);
	}

	// Step 3: the other way: a saved level -> the text the box shows ("" = no warnings). No thousands comma, so the
	// box shows exactly what ReadLowStock reads back.
	public static string LowStockText(int? level)
	{
		if (level == null) return "";
		return level.Value.ToString(CultureInfo.InvariantCulture);
	}
}
