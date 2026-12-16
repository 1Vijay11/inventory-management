
namespace Blazor_Maui_Inventory_webapp.Models.Settings;

/// <summary>
/// This class never gets saved on disk 
/// there dor will always get reset on app restarts
/// however will save across pages will hte app is open 
/// 
/// used for filters that should not be saved forever like search
/// </summary>
public class TemporaryFilterSettings
{
	public string CurrentSearch { get; set; } = "";
	public HashSet<string> SelectedCategories { get; set; } = new();

	//These are temperary / fake cateogries that we need to adda check for that way the small checkbox in the filter 
	//sort actually gets updated 
	//as well the the cateogry active filter count gets updated - small little number when category filter 
	public bool OnlyOutOfStock { get; set; } = false;
	public bool OnlyDiscontinued { get; set; } = false;

	// Phase 3.3: the new Home filters, memory only like the ones above (plan Q5: search + filters reset when the app closes)
	public bool OnlyLowStock { get; set; } = false;
	public decimal? MinPrice { get; set; }   // null = no lowest price
	public decimal? MaxPrice { get; set; }   // null = no highest price
}