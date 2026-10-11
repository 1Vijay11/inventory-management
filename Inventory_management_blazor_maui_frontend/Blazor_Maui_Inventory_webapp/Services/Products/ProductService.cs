using System.Net.Http.Headers;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Common;
using Blazor_Maui_Inventory_webapp.Models.Products;
using NLog;
using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

public class ProductService : IProductService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IImageCacheService _imageCache;
	private readonly IOutboxService _outbox;

	public ProductService(HttpClient http, LogService logService, ILocalDatabaseService localDb, IImageCacheService imageCache, IOutboxService outbox)
	{
		_http = http;
		_log = logService.GetLogger(nameof(ProductService));
		_localDb = localDb;
		_imageCache = imageCache;
		_outbox = outbox;
	}

	public event Action<ProductListResponse>? ProductsRefreshed;

	// ═══════════════════════════════════════════════════════════════
	//  READING THE PRODUCT LIST  (cache first, server in the background)
	// ═══════════════════════════════════════════════════════════════

	public async Task<ProductListResponse?> GetProductsAsync()
	{
		// Cache-first: read every product we saved last time. This never touches the network,
		// so a dead connection can't make the page wait.
		var cachedProducts = await LoadProductsFromCacheAsync();

		// Very first launch (or just logged in): nothing saved yet, so we HAVE to wait for the server.
		if (cachedProducts.Count == 0)
		{
			_log.Info("Product cache is empty — waiting for the server.");
			var firstFetch = await FetchProductsFromServerAsync();
			if (firstFetch is null) return null;

			await SaveProductsToCacheAsync(firstFetch);
			_ = _imageCache.PrefetchImagesAsync(firstFetch.Select(p => p.Image));
			return ProductListBuilder.Build(firstFetch);
		}

		// We have something to show, so show it now and check the server afterwards.
		_ = RefreshProductsInBackgroundAsync(cachedProducts);

		return ProductListBuilder.Build(cachedProducts);
	}

	// Runs after GetProductsAsync() has already returned. Fetches the real data, and
	// only bothers the page about it if something actually changed.
	private async Task RefreshProductsInBackgroundAsync(List<ProductDetailResponse> previouslyShown)
	{
		// Changes are waiting to be sent, so the server's list is out of date. Don't overwrite what the user sees.
		var waiting = await _outbox.CountPendingAsync();
		if (waiting > 0)
		{
			_log.Info("Skipping product refresh: {0} change(s) waiting to be sent.", waiting);
			return;
		}
		try
		{
			var fresh = await FetchProductsFromServerAsync();
			if (fresh is null) return;

			// Download any product photos we don't have yet (cheap if we already have them all).
			_ = _imageCache.PrefetchImagesAsync(fresh.Select(p => p.Image));

			if (IsSameAsCache(fresh, previouslyShown))
			{
				_log.Debug("Background product refresh found no changes.");
				return;
			}

			await SaveProductsToCacheAsync(fresh);
			_log.Debug("Background product refresh found new data — notifying subscribers.");
			ProductsRefreshed?.Invoke(ProductListBuilder.Build(fresh));
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background product refresh failed.");
		}
	}

	// Asks Django for every product (with all details). Returns null if we couldn't get it.
	private async Task<List<ProductDetailResponse>?> FetchProductsFromServerAsync()
	{
		try
		{
			var response = await _http.GetAsync("products/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Fetching the product list got HTTP {0}.", (int)response.StatusCode);
				return null;
			}

			var body = await response.Content.ReadJsonAsync<AllProductsResponse>();
			return body?.Products;
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Couldn't reach the server for the product list.");
			return null;
		}
	}

	// The simplest reliable way to check "is this the same data" — turn both into JSON
	// text and compare the text. Both lists are put in id order first so order can't cause a false "different".
	private static bool IsSameAsCache(List<ProductDetailResponse> fresh, List<ProductDetailResponse> cached)
	{
		var freshJson = JsonSerializer.Serialize(fresh.OrderBy(p => p.Id).ToList());
		var cachedJson = JsonSerializer.Serialize(cached.OrderBy(p => p.Id).ToList());
		return freshJson == cachedJson;
	}

	// ═══════════════════════════════════════════════════════════════
	//  THE LOCAL CACHE  (one row per product, keyed by the Django product id)
	// ═══════════════════════════════════════════════════════════════

	// Replaces the whole cache with what the server just sent. Done in one transaction,
	// so a crash half way can't leave us with a half-empty cache.
	private async Task SaveProductsToCacheAsync(List<ProductDetailResponse> products)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = products.Select(ToCacheEntry).ToList();

		await connection.RunInTransactionAsync(db =>
		{
			db.DeleteAll<ProductCacheEntry>();
			db.InsertAll(rows);
		});

		_log.Debug("Saved {0} product(s) to the local cache.", rows.Count);
	}

	private async Task<List<ProductDetailResponse>> LoadProductsFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<ProductCacheEntry>().OrderBy(r => r.Id).ToListAsync();

		_log.Info("Loaded {0} product(s) from the local cache.", rows.Count);
		return rows.Select(ToDetailResponse).ToList();
	}

	// Saves (or replaces) ONE product's row. Used after we create or edit a product.
	// A cache problem must never make a successful server save look like a failure, so it only logs.
	private async Task SaveProductToCacheAsync(ProductDetailResponse product)
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			await connection.InsertOrReplaceAsync(ToCacheEntry(product));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't save product {0} to the local cache.", product.Id);
		}
	}

	private async Task RemoveProductFromCacheAsync(int productId)
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			await connection.DeleteAsync<ProductCacheEntry>(productId);   // delete by primary key
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't remove product {0} from the local cache.", productId);
		}
	}

	// Changes part of one cached row (e.g. just the stock number) without touching the rest.
	private async Task UpdateCachedProductAsync(int productId, Action<ProductCacheEntry> change)
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);   // find by primary key
			if (row is null) return;

			change(row);
			await connection.UpdateAsync(row);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't update product {0} in the local cache.", productId);
		}
	}

	// Looks up a product's current photo path in the cache (null if none / not cached).
	private async Task<string?> GetCachedImagePathAsync(int productId)
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			return row?.Image;
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read the cached image path for product {0}.", productId);
			return null;
		}
	}

	// Server shape -> cache row.
	private static ProductCacheEntry ToCacheEntry(ProductDetailResponse product)
	{
		return new ProductCacheEntry
		{
			Id = product.Id,
			Sku = product.Sku,
			Name = product.Name,
			Price = product.Price,
			StockQuantity = product.StockQuantity,
			Discontinued = product.Discontinued,
			SubCategoryId = product.SubCategoryId,
			SubCategoryName = product.SubCategoryName,
			Image = product.Image,
			Description = product.Description,
			PatternDescription = product.PatternDescription,
			CategoriesJson = JsonSerializer.Serialize(product.Categories),   // list -> JSON text
			PatternsJson = JsonSerializer.Serialize(product.Patterns),
		};
	}

	// Cache row -> server shape. The reverse of ToCacheEntry().
	private static ProductDetailResponse ToDetailResponse(ProductCacheEntry entry)
	{
		return new ProductDetailResponse
		{
			Id = entry.Id,
			Sku = entry.Sku,
			Name = entry.Name,
			Price = entry.Price,
			StockQuantity = entry.StockQuantity,
			Discontinued = entry.Discontinued,
			TotalValue = entry.Price * entry.StockQuantity,   // never stored, always worked out
			SubCategoryId = entry.SubCategoryId,
			SubCategoryName = entry.SubCategoryName,
			Image = entry.Image,
			Description = entry.Description,
			PatternDescription = entry.PatternDescription,
			Categories = JsonSerializer.Deserialize<List<CategoryModel>>(entry.CategoriesJson) ?? new(),   // JSON text -> list
			Patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(entry.PatternsJson) ?? new(),
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  STOCK
	// ═══════════════════════════════════════════════════════════════
	public async Task<(bool Success, string? Error)> ChangeStockAsync(int productId, string action)
	{
		_log.Info("Changing stock for product {0}: {1}", productId, action);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			if (row is null) return (false, "That product isn't saved on this device yet.");

			if (action == "minus" && row.StockQuantity <= 0)
				return (false, "Stock cannot go below 0.");

			// 1. Queue the change FIRST — once this line finishes, the change can't be lost.
			await _outbox.EnqueueAsync(OutboxOperation.ChangeStock, productId,
				new StockChangePayload { ProductId = productId, Action = action });

			// 2. Then update the saved product so the number is right after a restart too.
			row.StockQuantity += action == "add" ? 1 : -1;
			await connection.UpdateAsync(row);

			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "ChangeStockAsync failed for product {0}.", productId);
			return (false, "Couldn't save that change on this device.");
		}
	}
	public async Task<(bool Success, StockChangeResponse? Result, string? Error)> SendStockChangeToServerAsync(int productId, string action)
	{
		_log.Info("Changing stock for product {0}: {1}", productId, action);
		try
		{
			var response = await _http.PostJsonAsync($"products/{productId}/change-stock/", new StockChangeRequest { Action = action });
			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<StockChangeResponse>();
				_log.Debug("Product {0} stock is now {1}.", productId, result?.Stock);

				// Keep the cache in step with the server, so going offline now shows the new number.
				if (result is not null)
				{
					await UpdateCachedProductAsync(productId, row => row.StockQuantity = result.Stock);
				}

				return (true, result, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("ChangeStockAsync for product {0} got HTTP {1}: {2}", productId, (int)response.StatusCode, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "ChangeStockAsync failed for product {0}.", productId);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}
	public async Task ReconcileStockAsync(int productId, int serverStock)
	{
		// If more taps for this product are still waiting, the server number is already out of date
		var waiting = await _outbox.CountForEntityAsync(OutboxOperation.ChangeStock, productId);
		if (waiting > 0)
		{
			_log.Debug("Not reconciling product {0}: {1} change(s) still waiting.", productId, waiting);
			return;
		}

		// Nothing else pending, so the server's number is the truth
		await UpdateCachedProductAsync(productId, row => row.StockQuantity = serverStock);
	}
	// ═══════════════════════════════════════════════════════════════
	//  CREATE
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, ProductDetailResponse? Product, string? Error)> CreateProductAsync(CreateProductRequest request)
	{
		_log.Info("Creating product \"{0}\" (SKU {1}).", request.Name, request.Sku);
		try
		{
			var response = await _http.PostJsonAsync("products/create/", request);
			if (response.IsSuccessStatusCode)
			{
				var product = await response.Content.ReadJsonAsync<ProductDetailResponse>();
				_log.Info("Created product \"{0}\" (SKU {1}).", product?.Name, product?.Sku);

				if (product is not null) await SaveProductToCacheAsync(product);

				return (true, product, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Create product \"{0}\" (SKU {1}) rejected: {2}", request.Name, request.Sku, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateProductAsync failed for \"{0}\" (SKU {1}).", request.Name, request.Sku);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// The next free SKU is just "highest SKU we have + 1", so we can work it out from the cache
	// without asking the server (it only asks the server if the cache is empty).
	public async Task<int?> GetSuggestedSkuAsync()
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var highest = await connection.Table<ProductCacheEntry>().OrderByDescending(r => r.Sku).FirstOrDefaultAsync();
			if (highest is not null) return highest.Sku + 1;
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't work out the suggested SKU from the cache.");
		}

		return await GetSuggestedSkuFromServerAsync();
	}

	private async Task<int?> GetSuggestedSkuFromServerAsync()
	{
		try
		{
			var response = await _http.GetAsync("products/suggested-sku/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("GetSuggestedSkuFromServerAsync got HTTP {0}.", (int)response.StatusCode);
				return null;
			}

			var result = await response.Content.ReadJsonAsync<SuggestedSkuResponse>();
			return result?.SuggestedSku;
		}
		catch (Exception ex)
		{
			_log.Error(ex, "GetSuggestedSkuFromServerAsync failed.");
			return null;
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  IMAGE
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, string? ImageUrl, string? Error)> UploadProductImageAsync(int productId, byte[] imageBytes, string fileName, string contentType)
	{
		_log.Info("Uploading image for product {0} ({1} bytes).", productId, imageBytes.Length);
		try
		{
			using var content = new MultipartFormDataContent();
			var fileContent = new ByteArrayContent(imageBytes);
			fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(contentType) ? "application/octet-stream" : contentType);
			content.Add(fileContent, "image", fileName);

			var response = await _http.PostAsync($"products/{productId}/image/", content);
			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<UploadImageResponse>();
				_log.Info("Uploaded image for product {0}.", productId);

				// The old photo is gone from the server, so delete our saved copy, then remember the new path.
				var oldImagePath = await GetCachedImagePathAsync(productId);
				_imageCache.DeleteCachedImage(oldImagePath);
				var newImagePath = result?.ImageUrl;
				await UpdateCachedProductAsync(productId, row => row.Image = newImagePath);

				return (true, result?.ImageUrl, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Upload image for product {0} rejected: {1}", productId, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "UploadProductImageAsync failed for product {0}.", productId);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? Error)> RemoveProductImageAsync(int productId)
	{
		_log.Info("Removing image for product {0}.", productId);
		try
		{
			var response = await _http.DeleteAsync($"products/{productId}/image/remove/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Removed image for product {0}.", productId);

				var oldImagePath = await GetCachedImagePathAsync(productId);
				_imageCache.DeleteCachedImage(oldImagePath);
				await UpdateCachedProductAsync(productId, row => row.Image = null);

				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Remove image for product {0} rejected: {1}", productId, error?.Error);
			return (false, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "RemoveProductImageAsync failed for product {0}.", productId);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  PATTERNS
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, ProductDetailResponse? Product, string? Error)> AddPatternFilesAsync(int productId, List<PatternQueueItem> patterns)
	{
		_log.Info("Adding {0} pattern file(s)/link(s) for product {1}.", patterns.Count, productId);
		try
		{
			using var content = new MultipartFormDataContent();
			foreach (var p in patterns)
			{
				content.Add(new StringContent(p.Name), "pattern_name");
				content.Add(new StringContent(p.Type), "pattern_type");

				if (p.Type == "link")
				{
					content.Add(new StringContent(p.Url ?? ""), "pattern_url");
				}
				else if (p.FileBytes is not null)
				{
					var fileContent = new ByteArrayContent(p.FileBytes);
					fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(p.ContentType) ? "application/octet-stream" : p.ContentType);
					content.Add(fileContent, "pattern_file", p.FileName ?? "file");
				}
			}

			var response = await _http.PostAsync($"products/{productId}/patterns/", content);
			if (response.IsSuccessStatusCode)
			{
				var product = await response.Content.ReadJsonAsync<ProductDetailResponse>();
				_log.Info("Added {0} pattern(s) for product {1}.", patterns.Count, productId);

				if (product is not null) await SaveProductToCacheAsync(product);

				return (true, product, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Add patterns for product {0} rejected: {1}", productId, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "AddPatternFilesAsync failed for product {0}.", productId);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, PatternFileResponse? Pattern, string? Error)> AddPatternAsync(int productId, PatternQueueItem pattern)
	{
		_log.Info("Adding pattern \"{0}\" ({1}) for product {2}.", pattern.Name, pattern.Type, productId);
		try
		{
			HttpResponseMessage response;

			if (pattern.Type == "link")
			{
				response = await _http.PostJsonAsync($"products/{productId}/patterns/add/", new AddPatternLinkRequest
				{
					Name = pattern.Name,
					Type = "link",
					Url = pattern.Url ?? "",
				});
			}
			else
			{
				using var content = new MultipartFormDataContent();
				content.Add(new StringContent(pattern.Name), "name");
				content.Add(new StringContent("file"), "type");
				if (pattern.FileBytes is not null)
				{
					var fileContent = new ByteArrayContent(pattern.FileBytes);
					fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(pattern.ContentType) ? "application/octet-stream" : pattern.ContentType);
					content.Add(fileContent, "pattern_file", pattern.FileName ?? "file");
				}
				response = await _http.PostAsync($"products/{productId}/patterns/add/", content);
			}

			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<PatternAddResponse>();
				_log.Info("Added pattern \"{0}\" for product {1}.", pattern.Name, productId);

				// Add the new pattern to this product's saved pattern list.
				var newPattern = result?.Pattern;
				if (newPattern is not null)
				{
					await UpdateCachedProductAsync(productId, row =>
					{
						var savedPatterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
						savedPatterns.Add(newPattern);
						row.PatternsJson = JsonSerializer.Serialize(savedPatterns);
					});
				}

				return (true, result?.Pattern, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Add pattern \"{0}\" for product {1} rejected: {2}", pattern.Name, productId, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "AddPatternAsync failed for product {0}.", productId);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeletePatternAsync(int productId, int patternId)
	{
		_log.Info("Deleting pattern {0} for product {1}.", patternId, productId);
		try
		{
			var response = await _http.DeleteAsync($"products/{productId}/patterns/{patternId}/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Deleted pattern {0} for product {1}.", patternId, productId);

				// Take the pattern out of this product's saved pattern list.
				await UpdateCachedProductAsync(productId, row =>
				{
					var patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
					patterns.RemoveAll(p => p.Id == patternId);
					row.PatternsJson = JsonSerializer.Serialize(patterns);
				});

				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Delete pattern {0} for product {1} rejected: {2}", patternId, productId, error?.Error);
			return (false, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeletePatternAsync failed for product {0}, pattern {1}.", productId, patternId);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  ONE PRODUCT  (edit page)
	// ═══════════════════════════════════════════════════════════════

	// Every product's full details are already in the cache from the list, so this is just a lookup by id.
	public async Task<ProductDetailResponse?> GetProductAsync(int productId)
	{
		_log.Info("Loading product {0}.", productId);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);   // find by primary key
			if (row is not null) return ToDetailResponse(row);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read product {0} from the cache.", productId);
		}

		// Not in the cache (rare — e.g. the cache was just cleared), so ask the server directly.
		return await GetProductFromServerAsync(productId);
	}

	private async Task<ProductDetailResponse?> GetProductFromServerAsync(int productId)
	{
		try
		{
			var response = await _http.GetAsync($"products/{productId}/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("GetProductFromServerAsync for product {0} got HTTP {1}.", productId, (int)response.StatusCode);
				return null;
			}

			return await response.Content.ReadJsonAsync<ProductDetailResponse>();
		}
		catch (Exception ex)
		{
			_log.Error(ex, "GetProductFromServerAsync failed for product {0}.", productId);
			return null;
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  UPDATE / DELETE
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, ProductDetailResponse? Product, string? Error)> UpdateProductAsync(int productId, CreateProductRequest request)
	{
		_log.Info("Updating product {0}.", productId);
		try
		{
			var response = await _http.PutJsonAsync($"products/{productId}/update/", request);
			if (response.IsSuccessStatusCode)
			{
				var product = await response.Content.ReadJsonAsync<ProductDetailResponse>();
				_log.Info("Updated product {0}.", productId);

				// The id never changes (even if the SKU did), so this just replaces the same row.
				if (product is not null) await SaveProductToCacheAsync(product);

				return (true, product, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Update product {0} rejected: {1}", productId, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "UpdateProductAsync failed for product {0}.", productId);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteProductAsync(int productId)
	{
		_log.Info("Deleting product {0}.", productId);
		try
		{
			var response = await _http.DeleteAsync($"products/{productId}/delete/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Deleted product {0}.", productId);

				// Remove its saved photo and its cache row, so it disappears from the list offline too.
				var oldImagePath = await GetCachedImagePathAsync(productId);
				_imageCache.DeleteCachedImage(oldImagePath);
				await RemoveProductFromCacheAsync(productId);

				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Delete product {0} rejected: {1}", productId, error?.Error);
			return (false, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteProductAsync failed for product {0}.", productId);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}
}
