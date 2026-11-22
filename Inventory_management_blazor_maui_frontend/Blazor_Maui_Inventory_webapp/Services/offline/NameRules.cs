namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// The server's rules for category / sub category names, copied here so the phone gives the SAME answer while offline.
// (Django: trim, at least 3 characters, no case-insensitive duplicate, then name.title().)
public static class NameRules
{
	public const int MinLength = 3;

	// Copy of Python's str.title(): a letter becomes upper-case when the character before it is NOT a letter,
	// and lower-case otherwise. So "mini hats" -> "Mini Hats" and "don't" -> "Don'T" (yes, Python does that too).
	// Why copy it: the name we show offline then equals the name the server will save.
	public static string ToServerTitleCase(string name)
	{
		var chars = name.ToCharArray();
		var previousWasLetter = false;

		for (var i = 0; i < chars.Length; i++)
		{
			if (char.IsLetter(chars[i]))
			{
				chars[i] = previousWasLetter ? char.ToLowerInvariant(chars[i]) : char.ToUpperInvariant(chars[i]);
				previousWasLetter = true;
			}
			else
			{
				previousWasLetter = false;   // digits, spaces, apostrophes... all start a new "word"
			}
		}

		return new string(chars);
	}

	// Returns the error message the server would give, or null when the name is fine.
	// "thing" is "category" or "subcategory" and only changes the wording.
	public static string? Validate(string cleanName, IEnumerable<string> otherNames, string thing)
	{
		if (cleanName.Length < MinLength)
		{
			return $"{char.ToUpperInvariant(thing[0])}{thing.Substring(1)} name must be at least {MinLength} characters.";
		}

		// iexact in Django = equal ignoring upper/lower case
		if (otherNames.Any(n => string.Equals(n, cleanName, StringComparison.OrdinalIgnoreCase)))
		{
			return $"\"{cleanName}\" already exists as a {thing}.";
		}

		return null;
	}
}
