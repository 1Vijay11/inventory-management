using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Models.Settings;

// DATA-4: what a layout profile holds (theme, Home's columns and filters, market stat cards), as C# classes.
// On the server it's one JSON column, checked by layout_settings.py; the same keys are used here (snake_case on the wire).
// This file uses nothing from MAUI, so the layoutcheck mini test can link it on its own.
public class LayoutSettings
{
	public int Version { get; set; } = 1;
	public ThemeLayout Theme { get; set; } = new();
	public HomeLayout Home { get; set; } = new();
	public MarketLayout Market { get; set; } = new();

	// The same naming as the API (HttpClientJsonExtensions): ShowOutOfStock <-> "show_out_of_stock".
	// Written here too so this file stands on its own.
	private static readonly JsonSerializerOptions SnakeCase = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, SnakeCase);
	}

	// A separate copy, so a page can change it without touching the one in the service until it's saved
	public LayoutSettings Copy()
	{
		return FromJson(ToJson());
	}

	// Reads the JSON one key at a time on purpose. The normal JsonSerializer gives up on the WHOLE thing if one value has the
	// wrong type; a cache row from another app version must never stop a page from showing. So: a missing or broken value
	// keeps its default, and everything else is still used.
	public static LayoutSettings FromJson(string? json)
	{
		var settings = new LayoutSettings();
		if (string.IsNullOrWhiteSpace(json)) return settings;

		JsonDocument document;
		try
		{
			document = JsonDocument.Parse(json);
		}
		catch (JsonException)
		{
			return settings;   // not JSON at all: all defaults
		}

		using (document)
		{
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object) return settings;

			settings.Version = ReadInt(root, "version", settings.Version);

			if (TryGetObject(root, "theme", out var theme))
			{
				settings.Theme.Brand = ReadText(theme, "brand", settings.Theme.Brand);
				settings.Theme.Mode = ReadText(theme, "mode", settings.Theme.Mode);
			}

			if (TryGetObject(root, "home", out var home))
			{
				settings.Home.Columns = ReadTextList(home, "columns", settings.Home.Columns);
				settings.Home.StatCards = ReadTextList(home, "stat_cards", settings.Home.StatCards);
				settings.Home.Sort = ReadText(home, "sort", settings.Home.Sort);
				settings.Home.PageSize = ReadInt(home, "page_size", settings.Home.PageSize);
				settings.Home.ShowOutOfStock = ReadBool(home, "show_out_of_stock", settings.Home.ShowOutOfStock);
				settings.Home.ShowDiscontinued = ReadBool(home, "show_discontinued", settings.Home.ShowDiscontinued);
			}

			if (TryGetObject(root, "market", out var market))
			{
				settings.Market.StatCards = ReadTextList(market, "stat_cards", settings.Market.StatCards);
			}
		}
		return settings;
	}

	// ── small readers: each returns the fallback when the key is missing or has the wrong type ──

	private static bool TryGetObject(JsonElement parent, string name, out JsonElement value)
	{
		return parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;
	}

	private static string ReadText(JsonElement parent, string name, string fallback)
	{
		if (parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String) return value.GetString() ?? fallback;
		return fallback;
	}

	private static int ReadInt(JsonElement parent, string name, int fallback)
	{
		if (parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
		{
			return number;
		}
		return fallback;
	}

	private static bool ReadBool(JsonElement parent, string name, bool fallback)
	{
		if (parent.TryGetProperty(name, out var value))
		{
			if (value.ValueKind == JsonValueKind.True) return true;
			if (value.ValueKind == JsonValueKind.False) return false;
		}
		return fallback;
	}

	// A list of texts. Items that aren't text are skipped (the rest of the list is still used).
	private static List<string> ReadTextList(JsonElement parent, string name, List<string> fallback)
	{
		if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array) return fallback;

		var list = new List<string>();
		foreach (var item in value.EnumerateArray())
		{
			if (item.ValueKind == JsonValueKind.String) list.Add(item.GetString() ?? "");
		}
		return list;
	}
}

public class ThemeLayout
{
	public string Brand { get; set; } = "#B9A5E8";   // the accent colour
	public string Mode { get; set; } = "system";     // "system", "light" or "dark"
}

public class HomeLayout
{
	// Which columns Home shows, in order. The defaults per platform come from DefaultsFor (Task 5).
	public List<string> Columns { get; set; } = new() { "name", "sku", "price", "stock_quantity" };
	public List<string> StatCards { get; set; } = new() { "total_value", "out_of_stock", "low_stock" };
	public string Sort { get; set; } = "name";
	public int PageSize { get; set; } = 100;
	public bool ShowOutOfStock { get; set; } = true;
	public bool ShowDiscontinued { get; set; } = false;
}

public class MarketLayout
{
	public List<string> StatCards { get; set; } = new() { "revenue", "sales", "average_sale" };
}
