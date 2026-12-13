namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 8): a size written in a parameter ("60%", "120px", "1.5rem") goes into the page's CSS, so only the characters a
// length needs are kept: digits, ".", "%" and letters (px, em, rem, vw). Anything else is dropped. Nothing typed by a user ever
// gets here, but a size can never break out of its style="" this way.
public static class CssLength
{
	public static string Clean(string? text, string fallback)
	{
		if (string.IsNullOrWhiteSpace(text)) return fallback;

		var kept = new System.Text.StringBuilder();
		foreach (var letter in text)
		{
			var isDigit = letter >= '0' && letter <= '9';
			var isLetter = letter >= 'a' && letter <= 'z';
			if (isDigit || isLetter || letter == '.' || letter == '%') kept.Append(letter);
		}
		if (kept.Length == 0) return fallback;
		return kept.ToString();
	}
}
