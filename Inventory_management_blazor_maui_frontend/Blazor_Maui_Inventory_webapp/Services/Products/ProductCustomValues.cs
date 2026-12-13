using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2: small helpers for a product's custom field values ({"17": "Chunky", "18": "4.5"}).
// The cache keeps them as JSON text (SQLite can't hold a Dictionary); the pages and the requests use a Dictionary.
public static class ProductCustomValues
{
	// JSON text -> Dictionary. An old cache row (null) or a broken one gives an empty Dictionary, never a crash.
	public static Dictionary<string, string> FromJson(string? json)
	{
		if (string.IsNullOrEmpty(json)) return new Dictionary<string, string>();
		try
		{
			return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
		}
		catch (JsonException)
		{
			return new Dictionary<string, string>();
		}
	}

	public static string ToJson(Dictionary<string, string>? values)
	{
		return JsonSerializer.Serialize(values ?? new Dictionary<string, string>());
	}

	// The phone's copy of the server's merge (D6): start from a COPY of what's stored, then apply only what changed.
	// "" in changed = remove that value. So the cache shows straight away what the server will have after the sync.
	public static Dictionary<string, string> Merge(Dictionary<string, string> stored, Dictionary<string, string>? changed)
	{
		var merged = new Dictionary<string, string>(stored);
		if (changed is null) return merged;

		foreach (var pair in changed)
		{
			if (pair.Value == "")
			{
				merged.Remove(pair.Key);
			}
			else
			{
				merged[pair.Key] = pair.Value;
			}
		}
		return merged;
	}
}
