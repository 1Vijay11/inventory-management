using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Settings;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 Step 4: the small text jobs of Home's filters (the sheet on phones, the bar on Windows). Kept out of the page
// so homecheck can test them, like SettingsText for the Settings page.
public static class HomeFilterText
{
	// A price typed in the Min / Max box. Empty = no limit (Ok, null). Read the device's own way ("12.50", "1,000"), because
	// that's how the person types it. A "$" typed in front is fine (the box already shows one, people type it anyway).
	public static (bool Ok, decimal? Price) ReadPrice(string? text)
	{
		var cleaned = (text ?? "").Trim();
		if (cleaned.StartsWith("$"))
		{
			cleaned = cleaned.Substring(1).Trim();
		}

		if (cleaned == "")
		{
			return (true, null);
		}

		if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.CurrentCulture, out var price))
		{
			return (false, null);
		}

		if (price < 0)
		{
			return (false, null);   // no product has a price below 0
		}

		return (true, price);
	}

	// HomeFilter shows nothing when Min is more than Max (on purpose); this is the line that says why. "" = no problem.
	public static string PriceProblem(decimal? min, decimal? max)
	{
		if (min is null || max is null) return "";
		if (min.Value <= max.Value) return "";
		return "The lowest price is more than the highest, so nothing matches.";
	}

	// The coral number on the Filters button: how many filters are on. Search isn't counted (it shows in its own box), and
	// neither are the Show switches (they're this device's settings, not a filter you turned on just now).
	public static int ActiveCount(TemporaryFilterSettings filters, bool categoriesOn)
	{
		var count = 0;
		if (filters.OnlyLowStock) count++;
		if (filters.OnlyOutOfStock) count++;
		if (filters.OnlyDiscontinued) count++;

		// With categories switched off the picks aren't shown, and the page doesn't use them either
		if (categoriesOn) count += filters.SelectedCategories.Count;

		// Min and Max together are one filter: "a price range"
		if (filters.MinPrice is not null || filters.MaxPrice is not null) count++;

		return count;
	}
}
