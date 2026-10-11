namespace Blazor_Maui_Inventory_webapp.Models.Products;

// What GET products/ returns now: one flat list of every product, each with its full details.
// (This is NOT what the Home page shows — ProductListBuilder turns it into ProductListResponse.)
public class AllProductsResponse
{
	public List<ProductDetailResponse> Products { get; set; } = new();
}
