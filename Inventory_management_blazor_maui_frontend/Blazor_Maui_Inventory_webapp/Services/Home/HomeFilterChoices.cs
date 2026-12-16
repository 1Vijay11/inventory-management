namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3: everything ONE filter pass on Home needs, in one plain object. The page fills it in from three places:
//   - the search box, categories, "only ..." chips, price range  -> TemporaryFilters (memory only, reset when the app closes)
//   - Show out of stock / Show discontinued                       -> this device's layout profile (saved)
//   - SkuOn, LowStockDefault                                       -> the account's fields and settings
// HomeFilter only reads it, so HomeFilter can be checked without the app (homecheck).
public class HomeFilterChoices
{
	public string Search { get; set; } = "";

	// Saved for this device. The defaults are the same as a new layout profile's.
	public bool ShowOutOfStock { get; set; } = true;
	public bool ShowDiscontinued { get; set; } = false;

	// The "only ..." chips. Low and out together mean "low OR out" (needs restocking); see HomeFilter.
	public bool OnlyOutOfStock { get; set; } = false;
	public bool OnlyLowStock { get; set; } = false;
	public bool OnlyDiscontinued { get; set; } = false;

	// A product must have EVERY picked category
	public HashSet<string> Categories { get; set; } = new();

	// Either end can be empty (null). Both ends are included.
	public decimal? MinPrice { get; set; }
	public decimal? MaxPrice { get; set; }

	// SKUs switched off in Product fields: then they aren't searched
	public bool SkuOn { get; set; } = true;

	// The account's low stock level (Settings → Inventory), used when a product has no level of its own
	public int? LowStockDefault { get; set; }
}
