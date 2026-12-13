using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// Every product call is now keyed by the Django product ID (productId), not the SKU.
// The SKU is just a label the user can see and change.
public interface IProductService
{
	Task<ProductListResponse?> GetProductsAsync();

	// Every cached product as a FLAT list (not grouped into subcategory rows), straight from the cache.
	// No server call. The market stats use it to find each sold product's subcategory and categories.
	Task<List<ProductDetailResponse>> GetCachedProductsAsync();

	// A sale changed stock on the SERVER (sold = stock down, deleted sale = stock back up).
	// This makes the same change to the cached rows, so the inventory page is right straight away.
	// product id -> amount to add (negative to take away). Stock never goes below 0, same as the server.
	Task AdjustCachedStockAsync(Dictionary<int, int> stockChangeByProductId);
	//Task<(bool Success, StockChangeResponse? Result, string? Error)> ChangeStockAsync(int productId, string action);

	Task<(bool Success, string? Error)> ChangeStockAsync(int productId, string action);
	Task<(bool Success, StockChangeResponse? Result, string? Error)> SendStockChangeToServerAsync(int productId, string action);
	Task ReconcileStockAsync(int productId, int serverStock);


	Task<(bool Success, ProductDetailResponse? Product, string? Error)> CreateProductAsync(CreateProductRequest request);
	Task<string> GetSuggestedSkuAsync();   // DATA-1: worked out from the cache (SkuRules.SuggestNext), never null
	Task<(bool Success, string? ImageUrl, string? Error)> UploadProductImageAsync(int productId, byte[] imageBytes, string fileName, string contentType);
	Task<(bool Success, string? Error)> OpenPatternFileAsync(string fileAddress, string title);   // K3: download (with token) + open
	Task<(bool Success, ProductDetailResponse? Product, string? Error)> AddPatternFilesAsync(int productId, List<PatternQueueItem> patterns);

	Task<ProductDetailResponse?> GetProductAsync(int productId);
	Task<(bool Success, ProductDetailResponse? Product, string? Error)> UpdateProductAsync(int productId, CreateProductRequest request);
	Task<(bool Success, string? Error)> DeleteProductAsync(int productId);
	Task<(bool Success, string? Error)> RemoveProductImageAsync(int productId);
	Task<(bool Success, PatternFileResponse? Pattern, string? Error)> AddPatternAsync(int productId, PatternQueueItem pattern);
	Task<(bool Success, string? Error)> DeletePatternAsync(int productId, int patternId);

	// Fires when a background refresh finds the server's data is actually different
	// from what GetProductsAsync() already returned from cache. Home.razor listens
	// for this and updates the screen when it happens.
	event Action<ProductListResponse> ProductsRefreshed;

	Task ReplaceLocalProductAsync(int localId, ProductDetailResponse serverProduct);

	Task DiscardLocalProductAsync(int productId);

	// The sync engine calls these two for photo changes:
	// the upload succeeded: swap the pending path for the server's, tidy up the old photo, redraw
	Task CompleteImageUploadAsync(int productId, string pendingKey, string serverImagePath, string? oldImagePath);
	// the user discarded a failed upload: forget the pending file and show the old photo again
	Task DiscardPendingImageAsync(int productId, string? pendingKey, string? oldImagePath);

	// ...and for pattern changes:
	// the add worked: swap the phone-only pattern (negative id) for the server's, delete the pending file, redraw
	Task CompletePatternAddAsync(int productId, int localPatternId, PatternFileResponse? serverPattern, string? pendingFileKey);
	// the user discarded a failed add: forget the file and take the pattern off the product again
	Task DiscardPendingPatternAsync(int productId, int localPatternId, string? pendingFileKey);

	Task ReconcileProductAsync(int productId, ProductDetailResponse serverProduct);
}
