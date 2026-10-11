namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class ProductListResponse
{
	public List<ProductListItem> Products { get; set; } = new();
	public decimal TotalStockValue { get; set; }
	public int TotalStockAmount { get; set; }
	public int TotalUniqueItems { get; set; }
}
