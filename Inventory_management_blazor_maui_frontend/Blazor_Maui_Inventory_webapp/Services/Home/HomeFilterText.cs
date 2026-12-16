using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Models.Settings;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3: the small rules of Home's filters (the sheet on phones, the row of filter buttons on Windows). Kept out of the
// page so homecheck can test them, like SettingsText for the Settings page.
public static class HomeFilterText
{
	// ═══════════════════════════════════════════════════════════════
	//  The price slider (Step 4b): $0 on the left, the dearest product on the right
	// ═══════════════════════════════════════════════════════════════

	// The dearest product's price, looking inside subcategory groups too. No products = 0.
	public static decimal HighestPrice(List<ProductListItem> rows)
	{
		decimal highest = 0;
		foreach (var row in rows)
		{
			if (row.Type == "subcategory")
			{
				foreach (var child in row.Children)
				{
					if (child.Price > highest) highest = child.Price;
				}
			}
			else if (row.Price > highest)
			{
				highest = row.Price;
			}
		}
		return highest;
	}

	// The slider's right end: the dearest price rounded UP to a whole dollar ($37.20 -> $38, $1,234.56 -> $1,235), so the
	// dearest product can always be picked (user, 2026-12-15: "max price based off the actual highest price rounded up").
	// The slider moves in $1 steps so its end can be any whole dollar. At least $1, so it has room even with no products.
	public static int SliderTop(decimal highest)
	{
		var top = (int)Math.Ceiling(highest);
		if (top < 1) top = 1;
		return top;
	}

	// The two handles -> the filter. A handle at its end means "no limit" (null), so the default slider filters nothing,
	// and a product added later that costs more than today's top still shows.
	public static (decimal? Min, decimal? Max) FromSlider(int low, int high, int top)
	{
		decimal? min = low;
		decimal? max = high;
		if (low <= 0) min = null;
		if (high >= top) max = null;
		return (min, max);
	}

	// ═══════════════════════════════════════════════════════════════
	//  The words on the Windows filter buttons (they say what's on)
	// ═══════════════════════════════════════════════════════════════

	// "Price", "$5 – $20", "From $5", "Up to $20" (the slider moves in whole dollars)
	public static string PriceText(decimal? min, decimal? max)
	{
		if (min is null && max is null) return "Price";
		if (max is null) return "From " + WholeMoney(min!.Value);
		if (min is null) return "Up to " + WholeMoney(max.Value);
		return WholeMoney(min.Value) + " – " + WholeMoney(max.Value);
	}

	// The words on the Categories button. Stock sits inside the same drop-down (user, 2026-12-15: "like how we had it
	// before"), so the button counts both: nothing = "Categories"; one thing = its name ("Plushies", "Out of stock");
	// more = "2 filters". With categories switched off the drop-down only has the stock choices, so it says "Stock".
	public static string CategoryButtonText(TemporaryFilterSettings filters, bool categoriesOn)
	{
		var on = new List<string>();
		if (filters.OnlyLowStock) on.Add("Low stock");
		if (filters.OnlyOutOfStock) on.Add("Out of stock");
		if (filters.OnlyDiscontinued) on.Add("Discontinued");
		if (categoriesOn)
		{
			foreach (var name in filters.SelectedCategories) on.Add(name);
		}

		if (on.Count == 1) return on[0];
		if (on.Count > 1) return $"{on.Count} filters";
		if (categoriesOn) return "Categories";
		return "Stock";
	}

	// The coral number on the phone's Filters button: how many filters are on. Search isn't counted (it shows in its own box),
	// and neither are the Show switches (they're this device's settings, not a filter you turned on just now).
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

	// "$5": the device's money format, no cents
	private static string WholeMoney(decimal amount)
	{
		return amount.ToString("C0", CultureInfo.CurrentCulture);
	}
}
