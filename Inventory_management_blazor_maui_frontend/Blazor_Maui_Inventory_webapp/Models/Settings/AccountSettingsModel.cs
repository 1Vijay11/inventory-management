namespace Blazor_Maui_Inventory_webapp.Models.Settings;

// DATA-4: the account's settings about its DATA (GET account/settings/). The same on every device; changed online only (AD-2).
// Also the body of PUT account/settings/update/ (the app always sends all three, so null = "no low-stock warnings").
public class AccountSettingsModel
{
	public bool UseCategories { get; set; } = true;
	public bool UseSubcategories { get; set; } = true;
	public int? LowStockDefault { get; set; }          // null = no low-stock warnings
	public DateTime UpdatedAt { get; set; }
}
