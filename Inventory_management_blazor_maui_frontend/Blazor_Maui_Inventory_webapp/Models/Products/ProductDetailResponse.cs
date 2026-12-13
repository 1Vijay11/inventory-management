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
}
