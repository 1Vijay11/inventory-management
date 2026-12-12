namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// The server's rules for category / sub category names, copied here so the phone gives the SAME answer while offline.
// (Django: trim, 3–100 characters, no case-insensitive duplicate. The name is saved exactly as typed:
// no title-casing, the user decided that in F5b so e.g. "iPhone cases" or a lowercase acronym stays as written.)
// The 3 and the 100 live in FieldLimits, so every page and service uses the same numbers.
public static class NameRules
{
	// Returns the error message the server would give, or null when the name is fine.
	// "thing" is "category" or "subcategory" and only changes the wording.
	public static string? Validate(string cleanName, IEnumerable<string> otherNames, string thing)
	{
		// Length first: too short or too long ("Category name must be 100 characters or fewer.")
		var label = $"{char.ToUpperInvariant(thing[0])}{thing.Substring(1)} name";
		var lengthProblem = FieldLimits.CheckText(cleanName, label, FieldLimits.CategoryNameMin, FieldLimits.CategoryNameMax);
		if (lengthProblem != null)
		{
			return lengthProblem;
		}

		// iexact in Django = equal ignoring upper/lower case
		if (otherNames.Any(n => string.Equals(n, cleanName, StringComparison.OrdinalIgnoreCase)))
		{
			return $"\"{cleanName}\" already exists as a {thing}.";
		}

		return null;
	}
}
