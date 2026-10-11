using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Categories;

// A local, offline-readable copy of one row from GetCategoriesAsync().
[Table("CategoryCache")]
public class CategoryCacheEntry
{
// django auto defines this 
	[PrimaryKey]
	public int Id { get; set; }

	// The category's name, exactly as Django sent it.
	public string Name { get; set; } = "";
}