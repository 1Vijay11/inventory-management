using System.Globalization;

namespace Blazor_Maui_Inventory_webapp.Services.Markets;

// Small helpers that turn market numbers / codes into the text the pages show.
// Kept in one place so every market page formats things the same way.
public static class MarketFormat
{
	// 861m -> "861.00"   (the page adds the "$")
	public static string Money(decimal value)
	{
		return value.ToString("0.00", CultureInfo.InvariantCulture);
	}

	// Reads a money box the user typed in (discount, tip, expense amount).
	// Empty box = 0. Not a number, or below 0 = null (the page shows an error).
	public static decimal? ReadMoney(string text)
	{
		var clean = (text ?? "").Trim().TrimStart('$');
		if (clean == "") return 0;

		if (!decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)) return null;
		if (value < 0) return null;
		return Math.Round(value, 2);
	}

	// The 4 customer types the server accepts, in the order the dropdown shows them
	public static readonly string[] CustomerTypes = { "child", "teen", "young_adult", "adult" };

	// "young_adult" -> "Young Adult"   (same as Django's |title filter after the underscore)
	public static string CustomerTypeLabel(string customerType)
	{
		var words = customerType.Split('_', StringSplitOptions.RemoveEmptyEntries);
		var result = new List<string>();
		foreach (var word in words)
		{
			result.Add(char.ToUpper(word[0]) + word.Substring(1));
		}
		return string.Join(" ", result);
	}

	// "card" -> "Card", "cash" -> "Cash"
	public static string PaymentLabel(string paymentMethod)
	{
		if (paymentMethod == "card") return "Card";
		if (paymentMethod == "cash") return "Cash";
		return paymentMethod;
	}

	// The CSS the bars use: style="--bar: 57%". value / max as a whole percent (0 if max is 0).
	public static string BarStyle(decimal value, decimal max)
	{
		if (max <= 0) return "--bar: 0%";
		var percent = Math.Round(value / max * 100);
		return "--bar: " + percent.ToString(CultureInfo.InvariantCulture) + "%";
	}

	// Server dates are UTC. These show them in the phone's own time.
	public static string DateAndTime(DateTime utc)   // "Nov 15, 2026 · 4:02 PM"
	{
		return utc.ToLocalTime().ToString("MMM d, yyyy · h:mm tt", CultureInfo.InvariantCulture);
	}

	public static string DateOnly(DateTime utc)      // "Nov 15, 2026"
	{
		return utc.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
	}

	public static string TimeOnly(DateTime utc)      // "4:02 PM"
	{
		return utc.ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
	}

	// The dot colour for each colour in "Colour Distribution" (same hex values as the old template)
	public static string ColourDot(string colour)
	{
		switch (colour.ToLower())
		{
			case "pink": return "#e08ba0";
			case "purple": return "#b08aa8";
			case "green": return "#84b39a";
			case "blue": return "#8aa6c0";
			case "yellow": return "#e6c06a";
			default: return "var(--accent)";
		}
	}
}
