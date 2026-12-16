using System.Globalization;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

/// <summary>
/// The size limits for every field the app can save, in ONE place.
///
/// Why: in the F4 test a 6.7-million-character category name got into the cache and the outbox and froze the app.
/// The same numbers are used three times: on the box itself (maxlength / min / max), when Save is pressed, and in the
/// service right before anything goes into the cache or the outbox. So a value over a limit can't be saved through the app.
///
/// These MUST match the server (claude-notes/audit/limits-table.md, and later inventory/limits.py). Change both together,
/// like UploadRules.
///
/// Every checker returns null when the value is fine, or the sentence to show (the same words the server uses).
/// </summary>
public static class FieldLimits
{
	// ── Products ────────────────────────────────────────────────────────────────────────
	public const int ProductNameMin = 3;
	public const int ProductNameMax = 255;          // the database column size

	public const int SkuMaxLength = 50;             // DATA-1: SKU = optional text, 0-50 characters (limits.SKU_MAX_LENGTH)

	public const decimal PriceMin = 0m;
	public const decimal PriceMax = 9999.99m;       // the column holds 4 digits + 2 decimals

	public const int StockMin = 0;
	public const int StockMax = 1_000_000;

	public const int DescriptionMax = 5000;         // product description AND pattern notes

	public const int ProductCategoriesMax = 100;    // categories ticked on one product

	// ── Categories and subcategories (same rules for both) ──────────────────────────────
	public const int CategoryNameMin = 3;
	public const int CategoryNameMax = 100;         // the database column size

	// ── Pattern links / files ───────────────────────────────────────────────────────────
	public const int PatternNameMin = 1;
	public const int PatternNameMax = 255;
	public const int WebLinkMax = 500;              // the database column size

	// ── Markets ─────────────────────────────────────────────────────────────────────────
	public const int MarketNameMin = 1;
	public const int MarketNameMax = 255;
	public const int MarketNotesMax = 5000;

	public const int ExpenseDescriptionMin = 1;
	public const int ExpenseDescriptionMax = 255;
	public const decimal ExpenseAmountMin = 0m;
	public const decimal ExpenseAmountMax = 999999.99m;   // the column holds 6 digits + 2 decimals

	// ── Sales ───────────────────────────────────────────────────────────────────────────
	public const decimal DiscountTipMin = 0m;
	public const decimal DiscountTipMax = 99999.99m;
	public const decimal SaleTotalMax = 999999.99m;       // subtotal - discount + tip must fit the total column

	public const int SaleQuantityMin = 1;
	public const int SaleQuantityMax = 10_000;
	public const int SaleLinesMax = 200;                  // different products in one sale

	// Money is typed into TEXT boxes (inputmode="decimal"), so they need a maxlength too.
	// The longest money anyone needs is "$999,999.99" = 11 characters; 12 leaves room for a stray space.
	public const int MoneyTextMax = 12;

	// ── Never saved, but a giant paste would freeze the list filter ─────────────────────
	public const int SearchTextMax = 100;

	// DATA-4: account settings, business profile, layout profiles (limits.py has the same numbers)
	public const int LowStockMin = 0;
	public const int LowStockMax = 100_000;
	public const int DisplayNameMin = 1;
	public const int DisplayNameMax = 50;
	public const int BusinessNameMax = 100;
	public const int LayoutNameMin = 1;
	public const int LayoutNameMax = 40;
	public const int LayoutProfilesMax = 10;
	public const int PageSizeMin = 10;    // Home's page size (layout_settings.py PAGE_SIZE_MIN / MAX)
	public const int PageSizeMax = 500;

	// DATA-2: product fields (limits.py has the same numbers; FieldValueRules uses them for the custom values)
	public const int FieldLabelMin = 1;
	public const int FieldLabelMax = 40;
	public const int CustomFieldsMax = 30;               // custom fields per account (built-ins don't count)
	public const int FieldTextMax = 500;                 // kind "text"
	public const int FieldLongTextMax = 5000;            // kind "long_text"
	public const int FieldNumberMin = -1_000_000;        // kinds "whole_number" and "decimal"
	public const int FieldNumberMax = 1_000_000;
	public const int FieldDecimalPlaces = 3;             // kind "decimal": at most 3 digits after the point
	public const decimal FieldMoneyMin = 0m;             // kind "money"
	public const decimal FieldMoneyMax = 999999.99m;
	public const int FieldDateMinYear = 1900;            // kind "date"
	public const int FieldDateMaxYear = 2100;
	public const int ChoicesMax = 50;                    // kind "choice": options in the pick list
	public const int ChoiceMin = 1;                      // characters in one option
	public const int ChoiceMax = 50;
	public const int ColourSizeMax = 50;                 // the built-in Colour and Size boxes
	public const decimal CostMin = 0m;                   // the built-in Cost (same column size as the price)
	public const decimal CostMax = 9999.99m;

	// ── Sign-in boxes ───────────────────────────────────────────────────────────────────
	public const int UsernameMin = 3;       // F8a: the full rules are in CheckUsername below
	public const int UsernameMax = 30;      // D5
	public const int EmailMax = 254;        // the email standard's maximum
	public const int PasswordMax = 128;     // the server gets the same cap in F5a
	public const int CodeLength = 6;        // the emailed code is always 6 digits
	public const int DeleteWordLength = 6;  // the "type DELETE" box

	// ── Checkers ────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// Text. label is how the field is named in the sentence, e.g. "Category name". min = 0 means it may be left empty.
	/// Spaces before and after are never saved (every service trims before saving), so both limits count the
	/// trimmed text, exactly like the server: "  Bunny  " is 5 characters.
	/// </summary>
	public static string? CheckText(string? value, string label, int min, int max)
	{
		var clean = (value ?? "").Trim();

		// F5a: the server's database can't store the NUL character ('\0'), so the server refuses it (readers.read_text).
		// Checking it here too means it's refused on the phone, not later as a Sync Issue.
		// Every other character is allowed, including line breaks and tabs (notes and descriptions have them).
		if (clean.Contains('\0'))
		{
			return $"{label} contains a character that can't be saved.";
		}

		if (clean.Length < min)
		{
			// "at least 1 character" reads oddly, so an empty required field gets its own sentence
			if (min == 1)
			{
				return $"{label} can't be empty.";
			}
			return $"{label} must be at least {min} characters.";
		}

		if (clean.Length > max)
		{
			return $"{label} must be {max} characters or fewer.";
		}

		return null;
	}

	/// <summary>
	/// A password is NEVER trimmed (a space is part of the password), so its length is counted exactly as typed.
	/// Only the maximum is checked here; the full password rules (12+ characters, a capital...) stay on the server.
	/// </summary>
	public static string? CheckPasswordLength(string? value, string label)
	{
		var text = value ?? "";
		if (text.Length > PasswordMax)
		{
			return $"{label} must be {PasswordMax} characters or fewer.";
		}
		return null;
	}

	// F8a: shown when a username has a character it can't have. The server (account_rules.py) has the SAME sentence.
	public const string UsernameCharactersMessage =
		"Username can only use letters, numbers, dots, underscores and dashes, and must start with a letter or number.";

	/// <summary>
	/// F8a: a username typed at signup. The SAME rules and sentences as the server (account_rules.check_username):
	/// 3–30 characters, only a–z A–Z 0–9 . _ -, starting with a letter or number. Spaces around it are ignored (both trim).
	/// Plain a–z only, like the server: char.IsLetter would also let through é and look-alike letters from other alphabets.
	/// </summary>
	public static string? CheckUsername(string? value)
	{
		var clean = (value ?? "").Trim();

		if (clean.Length == 0)
		{
			return "Username is required.";
		}
		if (clean.Length < UsernameMin)
		{
			return $"Username must be at least {UsernameMin} characters.";
		}
		if (clean.Length > UsernameMax)
		{
			return $"Username must be {UsernameMax} characters or fewer.";
		}

		// Only the allowed characters
		foreach (var character in clean)
		{
			if (!IsLetterOrNumber(character) && character != '.' && character != '_' && character != '-')
			{
				return UsernameCharactersMessage;
			}
		}

		// Starts with a letter or number (so no ".hidden", "-x" or "___")
		if (!IsLetterOrNumber(clean[0]))
		{
			return UsernameCharactersMessage;
		}

		return null;
	}

	/// <summary>Plain a–z, A–Z or 0–9 (used by the username rules).</summary>
	private static bool IsLetterOrNumber(char character)
	{
		return (character >= 'a' && character <= 'z')
			|| (character >= 'A' && character <= 'Z')
			|| (character >= '0' && character <= '9');
	}

	/// <summary>
	/// The emailed code: exactly 6 digits. Spaces around it are ignored (the server trims too).
	/// Only 0–9 count: char.IsDigit would also let through digits from other alphabets.
	/// </summary>
	public static string? CheckCode(string? value)
	{
		var clean = (value ?? "").Trim();
		if (clean.Length != CodeLength)
		{
			return "The code is 6 digits.";
		}
		foreach (var character in clean)
		{
			if (character < '0' || character > '9')
			{
				return "The code is 6 digits.";
			}
		}
		return null;
	}

	/// <summary>
	/// For log lines only: the first 50 characters + how long the text really was.
	/// Why: services log what the user typed BEFORE checking it, and in the F4 incident a 6.7-million-character
	/// name went into the log file too.
	/// </summary>
	public static string ShortForLog(string? value)
	{
		var text = value ?? "";
		if (text.Length <= 50)
		{
			return text;
		}
		return $"{text.Substring(0, 50)}… ({text.Length} characters)";
	}

	/// <summary>A whole number (SKU, stock, quantity) must sit between min and max.</summary>
	public static string? CheckWholeNumber(int value, string label, int min, int max)
	{
		if (value < min || value > max)
		{
			return $"{label} must be a whole number from {FormatWholeNumber(min)} to {FormatWholeNumber(max)}.";
		}
		return null;
	}

	/// <summary>Money (price, amount, discount, tip) must sit between min and max.</summary>
	public static string? CheckMoney(decimal value, string label, decimal min, decimal max)
	{
		if (value < min || value > max)
		{
			return $"{label} must be from {FormatMoney(min)} to {FormatMoney(max)}.";
		}
		return null;
	}

	/// <summary>
	/// A web link: only http:// or https:// (so a stored "javascript:..." link can never run), and at most WebLinkMax.
	/// An empty link counts as fine here: the caller decides whether a link is needed at all.
	/// </summary>
	public static string? CheckWebLink(string? value)
	{
		var clean = (value ?? "").Trim();

		if (clean.Length == 0)
		{
			return null;
		}

		if (clean.Length > WebLinkMax)
		{
			return $"Link must be {WebLinkMax} characters or fewer.";
		}

		if (!IsWebLink(clean))
		{
			return "Link must start with http:// or https://.";
		}

		return null;
	}

	/// <summary>True when the text starts with http:// or https:// (any capitals). Also used to decide if a link is clickable.</summary>
	public static bool IsWebLink(string? value)
	{
		var clean = (value ?? "").Trim();
		return clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
			|| clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
	}

	// Numbers in sentences always look the same, whatever language the phone is set to: 1,000,000 and 9,999.99
	// (public since P3-4: ProductFormChecks uses them for "abc" typed in Price / Quantity, so it reads like the range sentence)
	public static string FormatWholeNumber(int number)
	{
		return number.ToString("N0", CultureInfo.InvariantCulture);
	}

	public static string FormatMoney(decimal amount)
	{
		return amount.ToString("N2", CultureInfo.InvariantCulture);
	}
}
