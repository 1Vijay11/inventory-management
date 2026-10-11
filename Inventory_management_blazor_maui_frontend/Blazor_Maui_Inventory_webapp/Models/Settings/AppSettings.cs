namespace Blazor_Maui_Inventory_webapp.Models.Settings;

public class AppSettings
{
	// NOTE THAT MANY OF THESE SETTINGS OR UNUSED HOWEVER WILL BE HERE FOR FUTURE USE WHNE I GET AROUND TO IT 
	#region General settings
	public bool UseSubcategories { get; set; } = true;
	public bool UseCategories { get; set; } = true;

	#endregion
	#region HomePageSettings
	#region SavingFilters
	/// <summary>
	/// Theres some field we save always such as out of stockor discontinued as this more a personal prefernces and useually stays constant
	/// however others lik search filter is more of a one time thing therfore we only pass it along pages nothing else 
	/// </summary>
	public bool ShowOutOfStock { get; set; } = true;
	public bool ShowDiscontinued { get; set; } = false;
	public string CurrentInventorySort { get; set; } = "name";

	#endregion
	public int InventoryHomePagePaginationAmount { get; set; } = 100;
	
	#endregion

}
