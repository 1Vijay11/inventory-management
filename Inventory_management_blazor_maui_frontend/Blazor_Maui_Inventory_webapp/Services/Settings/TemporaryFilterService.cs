namespace Blazor_Maui_Inventory_webapp.Services.Settings;

public class TemporaryFilterService : ITemporaryFilterService
{
	public TemporaryFilterSettings Current { get; } = new();

	// Clears the SAME object (not a new one): a page may still hold Current, and it must see the cleared values too.
	public void Reset()
	{
		Current.CurrentSearch = "";
		Current.SelectedCategories.Clear();
		Current.OnlyOutOfStock = false;
		Current.OnlyDiscontinued = false;
		Current.OnlyLowStock = false;
		Current.MinPrice = null;
		Current.MaxPrice = null;
	}
}