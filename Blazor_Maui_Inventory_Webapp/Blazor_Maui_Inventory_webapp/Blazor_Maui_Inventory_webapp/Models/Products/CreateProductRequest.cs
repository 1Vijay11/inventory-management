using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class CreateProductRequest
{
	public string Name { get; set; } = "";
	public int Sku { get; set; }
	public decimal Price { get; set; }
	public int StockQuantity { get; set; }
	public bool Discontinued { get; set; }
	public string? Description { get; set; }

	// snake_case like everything else — override the naming policy just for this one.
	[JsonPropertyName("patternDescription")]
	public string? PatternDescription { get; set; } = "";

	public List<int> Categories { get; set; } = new();
	public int? SubCategory { get; set; }
}
