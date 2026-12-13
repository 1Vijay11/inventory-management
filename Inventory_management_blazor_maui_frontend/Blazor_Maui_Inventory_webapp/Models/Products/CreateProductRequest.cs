using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class CreateProductRequest
{
	public string Name { get; set; } = "";
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public decimal Price { get; set; }
	// F3a-2: null = "the user didn't change the stock". Then the key is left out of the JSON completely
	// (WhenWritingNull), and the server leaves the stock alone. Why: an edit queued on this phone must not
	// overwrite sales made on another phone in the meantime. Add Product always fills it in.
	// (Leave the key out, don't send null: the server answers 400 to "stock_quantity": null.)
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public int? StockQuantity { get; set; }
	public bool Discontinued { get; set; }
	public string? Description { get; set; }

	// snake_case like everything else — override the naming policy just for this one.
	[JsonPropertyName("patternDescription")]
	public string? PatternDescription { get; set; } = "";

	public List<int> Categories { get; set; } = new();
	public int? SubCategory { get; set; }
}
