namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: one section of the Add / Edit Product form ("PRODUCT DETAILS", "MORE FIELDS"...), and the boxes in it, in order.
public class ProductFormSection
{
	// "details", "more", "photo" or "patterns": the page picks how to draw the section from this
	public string Key { get; set; } = "";

	// The heading shown above it ("Product details")
	public string Title { get; set; } = "";

	// What to draw, in order. The fixed boxes have a name ("name", "sku", "price", "stock", "discontinued", "categories",
	// "subcategory", "photo", "description", "patterns"); a field in More fields uses its ProductFormFields.ValueKey
	// ("cost", "17"), the same key its value is kept under.
	public List<string> Boxes { get; set; } = new();
}
