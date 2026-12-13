namespace Blazor_Maui_Inventory_webapp.Models.Settings;

// DATA-4: who the account is (GET account/profile/). Changed online only (AD-2).
public class BusinessProfileModel
{
	public string DisplayName { get; set; } = "";     // "" only before the first download: the top-left then shows the username
	public string BusinessName { get; set; } = "";
	public string BusinessType { get; set; } = "";    // "", handmade, clothing, food, art, resale, other (BusinessTypes below)
	public string? LogoUrl { get; set; }              // the private download address, null = no logo
	public DateTime UpdatedAt { get; set; }

	// The same list as the server's limits.BUSINESS_TYPES, with the text the dropdown shows
	public static readonly (string Value, string Label)[] BusinessTypes =
	{
		("", "Not picked"),
		("handmade", "Handmade / crafts"),
		("clothing", "Clothing"),
		("food", "Food"),
		("art", "Art"),
		("resale", "Resale"),
		("other", "Other"),
	};
}

// PUT account/profile/update/ (the logo has its own upload)
public class UpdateBusinessProfileRequest
{
	public string DisplayName { get; set; } = "";
	public string BusinessName { get; set; } = "";
	public string BusinessType { get; set; } = "";
}
