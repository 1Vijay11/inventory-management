using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: everything ProductFormLayout needs to work out the form, filled in by Add Product / Edit Product.
// A plain class (no MAUI), so the console check (minitests/p3-4/productformcheck) can make one too.
public class ProductFormChoices
{
	public bool IsEdit { get; set; }            // Edit shows "Created at" and puts the photo first
	public bool CategoriesOn { get; set; } = true;      // AccountSettingsModel.UseCategories
	public bool SubcategoriesOn { get; set; } = true;   // AccountSettingsModel.UseSubcategories

	// The account's product fields, already in Settings order (FieldService sorts them by position)
	public List<FieldDefinitionModel> Fields { get; set; } = new();
}
