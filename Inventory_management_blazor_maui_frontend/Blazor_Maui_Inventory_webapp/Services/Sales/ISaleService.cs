namespace Blazor_Maui_Inventory_webapp.Services.Sales;

// Sales and sale items (and later the phone-only cart).
public interface ISaleService
{
	// ── Reading (cache first, server in the background) ──
	Task<List<SaleModel>> GetSalesAsync();
	Task<List<SaleItemModel>> GetSaleItemsAsync();

	// Fires when a background refresh saved new sales or sale items. Carries no data: ask again.
	event Action? SalesRefreshed;

	// ── The cart (phone only — never sent on its own, so these always work, even offline) ──
	Task<List<CartLineModel>> GetCartAsync();
	Task AddToCartAsync(ProductDetailResponse product);    // +1 of this product
	Task RemoveOneFromCartAsync(int productId);            // -1 (the line goes when it reaches 0)
	Task ClearCartAsync();

	// ── Writing: saved on the phone straight away, queued in the outbox, sent by the sync engine (works offline) ──
	// CreateSale turns the whole cart into one sale (and empties the cart). Stock in the product cache follows every write.
	Task<(bool Success, SaleModel? Sale, string? Error, string? StockNotice)> CreateSaleAsync(int marketId, string paymentMethod, string customerType, decimal discountAmount, decimal tipAmount);
	Task<(bool Success, SaleModel? Sale, string? Error, string? StockNotice)> UpdateSaleAsync(int saleId, UpdateSaleRequest request);
	Task<(bool Success, string? Error)> DeleteSaleAsync(int saleId);
	Task<(bool Success, SaleModel? Sale, string? Error)> RemoveSaleItemAsync(int saleItemId);

	// ── Called by the sync engine after the server answered ──
	// Phone-only sale -> real ids. realIdByLocalItemId says which phone-only line became which real line.
	Task ReplaceLocalSaleAsync(int localSaleId, SaleWithItemsResponse server, Dictionary<int, int> realIdByLocalItemId);
	Task ReconcileSaleAsync(SaleWithItemsResponse server);   // save the server's copy if nothing else is queued for it

	// ── Called by the Sync Issues page when the user gives up on sales that can't be sent ──
	// "Unsent" = its CreateSale row is still in the outbox. Discarding puts its stock back.
	Task DiscardLocalSaleAsync(int saleId);
	// For the warning: how many unsent sales lose this product (and stay), how many are deleted (it was their only
	// product), and how much money comes off them.
	Task<(int SalesChanged, int SalesDeleted, decimal AmountRemoved)> CountUnsentSalesUsingProductAsync(int productId);
	// Takes JUST this product out of every unsent sale (stock back). A sale left with no lines is deleted.
	// Also takes the product out of the cart.
	Task DiscardUnsentSalesUsingProductAsync(int productId);
	Task<(int Count, decimal Total)> CountUnsentSalesForMarketAsync(int marketId);
	Task DiscardUnsentSalesForMarketAsync(int marketId);

	// A page showing a phone-only sale (/sale/-3/edit) can ask "what is its real id now?" after it synced. null = not swapped.
	int? FindReplacementId(int localId);
}
