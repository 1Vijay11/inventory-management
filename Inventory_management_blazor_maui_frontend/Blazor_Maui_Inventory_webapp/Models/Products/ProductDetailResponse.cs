using System.Text.Json.Serialization;
using Blazor_Maui_Inventory_webapp.Models.Categories;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class ProductDetailResponse
{
	public int Id { get; set; }
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public string Name { get; set; } = "";
	public decimal Price { get; set; }
	public int StockQuantity { get; set; }
	public bool Discontinued { get; set; }
	public decimal TotalValue { get; set; }
	public List<CategoryModel> Categories { get; set; } = new();
	public string? SubCategoryName { get; set; }
	public string? Image { get; set; }
	public string? Description { get; set; }

	[JsonPropertyName("patternDescription")]
	public string? PatternDescription { get; set; }
	public int? SubCategoryId { get; set; }
	public List<PatternFileResponse> Patterns { get; set; } = new();

	// DATA-2: the built-in suggested fields (null / "" = not filled in)
	public int? LowStockLevel { get; set; }
	public decimal? Cost { get; set; }
	public string Colour { get; set; } = "";
	public string Size { get; set; } = "";
	public DateTime? CreatedAt { get; set; }   // when the product was first saved (on the phone that made it)

	// DATA-2: the custom field values, keyed by the field's id as text: {"17": "Chunky", "18": "4.5"}.
	// Always text (D2); FieldValueRules knows how to read each kind. A key whose field no longer exists is just ignored.
	public Dictionary<string, string> CustomValues { get; set; } = new();
}
