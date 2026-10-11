namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class StockChangeResponse
{
	public int Stock { get; set; }
	public decimal TotalValue { get; set; }
	public int? SubcategoryStock { get; set; }
	public decimal? SubcategoryTotalValue { get; set; }
	public int? SubcategoryId { get; set; }   // was SubcategorySku — groups are identified by id now
}
