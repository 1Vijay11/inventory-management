namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class ProductListItem
{
	// For a normal product this is the Django PRODUCT id.
	// For a subcategory group row this is the SUBCATEGORY id (Type tells you which one it is).
	public int Id { get; set; }

	public string Type { get; set; } = "";
	public string Name { get; set; } = "";
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public decimal Price { get; set; }
	public int StockQuantity { get; set; }
	public decimal TotalValue { get; set; }
	public bool Discontinued { get; set; }
	public List<string> Categories { get; set; } = new();
	public List<ProductListItem> Children { get; set; } = new(); // populated only for type == "subcategory"
}
