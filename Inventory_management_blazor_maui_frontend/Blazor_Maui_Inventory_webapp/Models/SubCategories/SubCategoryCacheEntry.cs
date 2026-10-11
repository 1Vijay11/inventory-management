using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.SubCategories;

[Table("SubCategoryCache")]
public class SubCategoryCacheEntry
{
// django auto asigns this
	[PrimaryKey]
	public int Id { get; set; }

	public string Name { get; set; } = "";
}