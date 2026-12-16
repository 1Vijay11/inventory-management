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
				// No brand picker existed before Phase 2, yet every Home save stored the whole theme, so profiles hold the old
				// placeholder lavender without anyone choosing it. Read it as "never chosen" = the default coral.
				// (No swatch is this colour, themecheck makes sure; the lilac swatch is #C4B3E3. Only this exact value counts:
				// #B8A4E8, one step away, is kept as a real pick.)
				if (string.Equals(settings.Theme.Brand, ThemeLayout.OldPlaceholderBrand, StringComparison.OrdinalIgnoreCase))
				{
					settings.Theme.Brand = ThemeLayout.DefaultBrand;
				}
				settings.Theme.Mode = ReadText(theme, "mode", settings.Theme.Mode);
				settings.Theme.ReduceMotion = ReadBool(theme, "reduce_motion", settings.Theme.ReduceMotion);
			}

			if (TryGetObject(root, "home", out var home))
			{
				settings.Home.Columns = ReadTextList(home, "columns", settings.Home.Columns);
				settings.Home.StatCards = ReadTextList(home, "stat_cards", settings.Home.StatCards);
				settings.Home.Sort = ReadText(home, "sort", settings.Home.Sort);
				settings.Home.PageSize = ReadInt(home, "page_size", settings.Home.PageSize);
				settings.Home.ShowOutOfStock = ReadBool(home, "show_out_of_stock", settings.Home.ShowOutOfStock);
				settings.Home.ShowDiscontinued = ReadBool(home, "show_discontinued", settings.Home.ShowDiscontinued);
				settings.Home.MarkStock = ReadBool(home, "mark_stock", settings.Home.MarkStock);
			}

			if (TryGetObject(root, "market", out var market))
			{
				settings.Market.StatCards = ReadTextList(market, "stat_cards", settings.Market.StatCards);
			}
		}
		return settings;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Task 5: the first profile on a new device
	// ═══════════════════════════════════════════════════════════════

	// Every column Home can show, in order. Windows shows all of them by default (a big screen), phones the 4 that fit.
	// (Stored now; Home starts using columns in the 3.x page rewrite, plan decision D6.)
	public static readonly List<string> AllHomeColumns = new()
	{
		"name", "sku", "price", "stock_quantity", "categories", "subcategory", "total_value", "discontinued",
	};

	// platform = DeviceInfo.Current.Platform.ToString(): "WinUI", "Android", "iOS", "MacCatalyst"
	public static LayoutSettings DefaultsFor(string platform)
	{
		var settings = new LayoutSettings();   // phones: the class defaults (name, sku, price, stock)
		if (platform == "WinUI")
		{
			settings.Home.Columns = new List<string>(AllHomeColumns);   // a copy, so changing it can't change the master list
		}
		return settings;
	}

	// The name a device's own profile gets, and the name it looks for the first time ("WinUI" means nothing to a person)
	public static string ProfileNameFor(string platform)
	{
		if (platform == "WinUI") return "Windows";
		if (platform == "iOS") return "iPhone";
		if (platform == "MacCatalyst") return "Mac";
		return platform;   // "Android"
	}

	// The 4 values the old device-wide AppSettings.json held, copied into a new profile once (then the file is deleted).
	// Returns a changed COPY: the defaults passed in are left alone.
	public static LayoutSettings WithOldAppSettings(LayoutSettings defaults, string? sort, bool showOutOfStock, bool showDiscontinued, int pageSize)
	{
		var settings = defaults.Copy();
		if (!string.IsNullOrWhiteSpace(sort)) settings.Home.Sort = sort;
		settings.Home.ShowOutOfStock = showOutOfStock;
		settings.Home.ShowDiscontinued = showDiscontinued;
		settings.Home.PageSize = Math.Clamp(pageSize, 10, 500);   // the server's limits (layout_settings.py)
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
	// Today's coral, picked in Phase 2. Written out here (not ThemePalette.DefaultBrand) so the layoutcheck mini test can link this
	// file on its own; themecheck checks the two are the same.
	public const string DefaultBrand = "#E8927C";
	// The lavender the app used as a placeholder before Phase 2 (see FromJson)
	public const string OldPlaceholderBrand = "#B9A5E8";

	public string Brand { get; set; } = DefaultBrand;   // the accent colour
	public string Mode { get; set; } = "system";        // "system", "light" or "dark"
	public bool ReduceMotion { get; set; } = false;     // Phase 2: the app's own switch; the phone / computer setting counts too
}

public class HomeLayout
{
	// Which columns Home shows, in order. These are the phone defaults; Windows gets every column (DefaultsFor).
	public List<string> Columns { get; set; } = new() { "name", "sku", "price", "stock_quantity" };
	public List<string> StatCards { get; set; } = new() { "total_value", "out_of_stock", "low_stock" };
	public string Sort { get; set; } = "name";
	public int PageSize { get; set; } = 100;
	public bool ShowOutOfStock { get; set; } = true;
	public bool ShowDiscontinued { get; set; } = false;
	// P3-3 Step 5 (HOME-8): colour the stock number amber when low and red when out. On unless switched off in the
	// table columns sheet. Only the colour: the "only low stock" filter and the stat cards still work when it's off.
	public bool MarkStock { get; set; } = true;
}

public class MarketLayout
{
	public List<string> StatCards { get; set; } = new() { "revenue", "sales", "average_sale" };
}
