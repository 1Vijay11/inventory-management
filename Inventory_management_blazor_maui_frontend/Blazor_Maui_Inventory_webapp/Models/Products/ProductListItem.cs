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

	// Phase 3.3 (HOME-5): the DATA-2 fields, so Home can show them as columns. Same meaning as in ProductDetailResponse
	// (null / "" = not filled in). A subcategory group row leaves them empty: a group has no cost or colour of its own.
	public int? LowStockLevel { get; set; }
	public decimal? Cost { get; set; }
	public string Colour { get; set; } = "";
	public string Size { get; set; } = "";
	public DateTime? CreatedAt { get; set; }
	public Dictionary<string, string> CustomValues { get; set; } = new();   // own fields, keyed by the field's id as text ("17")
}
