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

	private readonly ICategoryService _categoryService;
	private readonly ISubCategoryService _subCategoryService;
	private readonly IPendingFileService _pendingFiles;   // holds pattern files until they can be uploaded
	private readonly IFieldService _fieldService;         // DATA-2: the field list, to check custom values before saving
	public ProductService(HttpClient http, LogService logService, ILocalDatabaseService localDb, IImageCacheService imageCache, IOutboxService outbox, ICategoryService categoryService, ISubCategoryService subCategoryService, ICacheMaintenanceService cacheMaintenance, IPendingFileService pendingFiles, IFieldService fieldService)
	{
		_http = http;
		_log = logService.GetLogger(nameof(ProductService));
		_localDb = localDb;
		_imageCache = imageCache;
		_outbox = outbox;
		_categoryService = categoryService;              
		_subCategoryService = subCategoryService;        
		_pendingFiles = pendingFiles;
		_fieldService = fieldService;

		// A category rename / id swap / sub category delete edits product rows behind our back.
		// When that happens, tell the pages so the list redraws.
		cacheMaintenance.ProductsChanged += OnProductRowsChanged;
	}

	// async void is only OK for event handlers like this one, so the body is wrapped in try/catch.
	private async void OnProductRowsChanged()
	{
		try
		{
			ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't tell the pages that product rows changed.");
		}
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

	public Task<List<ProductDetailResponse>> GetCachedProductsAsync()
	{
		return LoadProductsFromCacheAsync();
	}

	public async Task AdjustCachedStockAsync(Dictionary<int, int> stockChangeByProductId)
	{
		foreach (var pair in stockChangeByProductId)
		{
			var productId = pair.Key;
			var change = pair.Value;
			await UpdateCachedProductAsync(productId, row => row.StockQuantity = Math.Max(0, row.StockQuantity + change));
		}

		_log.Info("Adjusted cached stock for {0} product(s) after a sale change.", stockChangeByProductId.Count);
		OnProductRowsChanged();   // redraws the inventory page if it's open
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

			// Review fix (2026-12-12): look at the outbox AGAIN. The download can take seconds; a product added or a stock tap
			// made in the meantime is only on this phone, and overwriting the list would hide it until it syncs.
			if (await _outbox.CountPendingAsync() > 0)
			{
				_log.Debug("Background product refresh skipped: a change was queued while it downloaded.");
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
			// DATA-2
			LowStockLevel = product.LowStockLevel,
			Cost = product.Cost,
			Colour = product.Colour,
			Size = product.Size,
			CreatedAt = product.CreatedAt,
			CustomValuesJson = ProductCustomValues.ToJson(product.CustomValues),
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
			// DATA-2. A row saved before this version has null in the new columns (D15): that reads as "not filled in".
			LowStockLevel = entry.LowStockLevel,
			Cost = entry.Cost,
			Colour = entry.Colour ?? "",
			Size = entry.Size ?? "",
			CreatedAt = AsUtc(entry.CreatedAt),
			CustomValues = ProductCustomValues.FromJson(entry.CustomValuesJson),
		};
	}

	// SQLite forgets a date was UTC (see AccountSettingsService); put that back so it matches the server's copy
	private static DateTime? AsUtc(DateTime? value)
	{
		if (value is null) return null;
		return DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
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
		var waiting = await _outbox.CountForProductAsync(productId);
		if (waiting > 0)
		{
			_log.Debug("Not reconciling product {0}: {1} change(s) still waiting.", productId, waiting);
			return;
		}

		// Same if sales are still waiting: they already took stock off here, but not on the server yet
		if (await _outbox.HasQueuedSaleChangesAsync())
		{
			_log.Debug("Not reconciling product {0}: sale changes still waiting.", productId);
			return;
		}

		// Nothing else pending, so the server's number is the truth
		await UpdateCachedProductAsync(productId, row => row.StockQuantity = serverStock);
	}

	public async Task ReconcileProductAsync(int productId, ProductDetailResponse serverProduct)
	{
		// Other entries still waiting for this product? Then the server's copy is already out of date.
		var waiting = await _outbox.CountForProductAsync(productId);
		if (waiting > 0)
		{
			_log.Debug("Not reconciling product {0}: {1} change(s) still waiting.", productId, waiting);
			return;
		}

		// Queued sales already changed this phone's stock but not the server's yet: keep our stock number
		if (await _outbox.HasQueuedSaleChangesAsync())
		{
			var connection = await _localDb.GetConnectionAsync();
			var current = await connection.FindAsync<ProductCacheEntry>(productId);
			if (current is not null) serverProduct.StockQuantity = current.StockQuantity;
		}

		await SaveProductToCacheAsync(serverProduct);   // nothing else pending, so the server's copy is the truth
	}

	// Builds the product the way the server would return it, from what the user typed in the form
	private async Task<ProductDetailResponse> BuildProductFromRequestAsync(int id, CreateProductRequest request)
	{
		var allCategories = await _categoryService.GetCategoriesAsync();
		var allSubCategories = await _subCategoryService.GetSubCategoriesAsync();
		var subCategory = allSubCategories.FirstOrDefault(s => s.Id == request.SubCategory);

		// F3a-2: an edit that didn't change the stock has no number here. UpdateProductAsync puts the cached stock back.
		int stock = request.StockQuantity ?? 0;

		return new ProductDetailResponse
		{
			Id = id,
			Sku = request.Sku,
			Name = request.Name,
			Price = request.Price,
			StockQuantity = stock,
			Discontinued = request.Discontinued,
			TotalValue = request.Price * stock,
			Categories = allCategories.Where(c => request.Categories.Contains(c.Id)).ToList(),
			SubCategoryId = request.SubCategory,
			SubCategoryName = subCategory?.Name,
			Description = request.Description,
			PatternDescription = request.PatternDescription,
			// DATA-2
			LowStockLevel = request.LowStockLevel,
			Cost = request.Cost,
			Colour = request.Colour,
			Size = request.Size,
			CreatedAt = request.CreatedAt,   // null on an edit: UpdateProductAsync puts the cached one back
			CustomValues = ProductCustomValues.Merge(new Dictionary<string, string>(), request.CustomValues),   // an edit merges again
		};
	}
	// ═══════════════════════════════════════════════════════════════
	//  CREATE
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, ProductDetailResponse? Product, string? Error)> CreateProductAsync(CreateProductRequest request)
	{
		_log.Info("Creating product \"{0}\"{1} locally.", FieldLimits.ShortForLog(request.Name), SkuRules.ForMessage(request.Sku));

		// F5e: tidy the text, then check the size limits, BEFORE anything goes into the cache or the outbox
		CleanProductRequest(request);
		var problem = CheckProductRequest(request) ?? await CleanCustomValuesAsync(request);
		if (problem is not null) return (false, null, problem);

		// DATA-2: when the product was made = now, on this phone. The server keeps it if it's within its window (D8).
		request.CreatedAt = DateTime.UtcNow;

		try
		{
			var connection = await _localDb.GetConnectionAsync();

			// temperary id creation
			var lowest = await connection.Table<ProductCacheEntry>().OrderBy(r => r.Id).FirstOrDefaultAsync();
			var localId = Math.Min(lowest?.Id ?? 0, 0) - 1; // grab the lowest ids of the list then subtract 1 to get new unique id 

			var product = await BuildProductFromRequestAsync(localId, request);

			await _outbox.EnqueueAsync(OutboxOperation.CreateProduct, localId, request);

			await connection.InsertOrReplaceAsync(ToCacheEntry(product));

			return (true, product, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateProductAsync failed for \"{0}\"{1}.", request.Name, SkuRules.ForMessage(request.Sku));
			return (false, null, "Something went wrong saving the product. Please try again.");
		}
	}

	// F5e: spaces before or after a text are never saved, only spaces in the middle ("  Bunny  " -> "Bunny").
	// The price is rounded to cents, like the server does when it saves (so the cache shows what the server will have).
	// This changes the request the page passed in, so the outbox AND the cache both get the tidy values.
	private static void CleanProductRequest(CreateProductRequest request)
	{
		request.Name = (request.Name ?? "").Trim();
		request.Sku = (request.Sku ?? "").Trim();   // DATA-1: "" = no SKU
		request.Description = (request.Description ?? "").Trim();
		request.PatternDescription = (request.PatternDescription ?? "").Trim();
		request.Price = Math.Round(request.Price, 2);
		// DATA-2: the built-in suggested fields, tidied the same way
		request.Colour = (request.Colour ?? "").Trim();
		request.Size = (request.Size ?? "").Trim();
		if (request.Cost is decimal cost) request.Cost = Math.Round(cost, 2);
	}

	// F5e: the size limits for every field of a product (Add and Edit both send this request).
	// Same numbers and words as the server (FieldLimits / audit/limits-table.md). null = everything is fine.
	private static string? CheckProductRequest(CreateProductRequest request)
	{
		var problem = FieldLimits.CheckText(request.Name, "Product name", FieldLimits.ProductNameMin, FieldLimits.ProductNameMax);
		if (problem is not null) return problem;

		problem = FieldLimits.CheckText(request.Sku, "SKU", 0, FieldLimits.SkuMaxLength);   // DATA-1: optional text, 0-50
		if (problem is not null) return problem;

		problem = FieldLimits.CheckMoney(request.Price, "Price", FieldLimits.PriceMin, FieldLimits.PriceMax);
		if (problem is not null) return problem;

		// null = the user didn't change the stock on Edit (F3a-2), so there's nothing to check
		if (request.StockQuantity is not null)
		{
			problem = FieldLimits.CheckWholeNumber(request.StockQuantity.Value, "Stock", FieldLimits.StockMin, FieldLimits.StockMax);
			if (problem is not null) return problem;
		}

		problem = FieldLimits.CheckText(request.Description, "Description", 0, FieldLimits.DescriptionMax);
		if (problem is not null) return problem;

		problem = FieldLimits.CheckText(request.PatternDescription, "Pattern notes", 0, FieldLimits.DescriptionMax);
		if (problem is not null) return problem;

		if (request.Categories.Count > FieldLimits.ProductCategoriesMax)
		{
			return $"A product can have at most {FieldLimits.ProductCategoriesMax} categories.";
		}

		// DATA-2: the built-in suggested fields (null / "" = not filled in, always fine)
		if (request.LowStockLevel is int lowStock)
		{
			problem = FieldLimits.CheckWholeNumber(lowStock, "Low stock level", FieldLimits.LowStockMin, FieldLimits.LowStockMax);
			if (problem is not null) return problem;
		}

		if (request.Cost is decimal cost)
		{
			problem = FieldLimits.CheckMoney(cost, "Cost", FieldLimits.CostMin, FieldLimits.CostMax);
			if (problem is not null) return problem;
		}

		problem = FieldLimits.CheckText(request.Colour, "Colour", 0, FieldLimits.ColourSizeMax);
		if (problem is not null) return problem;

		problem = FieldLimits.CheckText(request.Size, "Size", 0, FieldLimits.ColourSizeMax);
		if (problem is not null) return problem;

		return null;
	}

	// DATA-2: checks each changed custom value with its field's rules (the same sentences as the server) and puts the
	// cleaned text back into the request ("4.50" -> "4.5" for a decimal; an emptied box -> "" = remove).
	// A value for a field this phone doesn't know (deleted on another device) is dropped: the server would ignore it anyway (D7).
	// Returns the problem sentence, or null when everything is fine.
	private async Task<string?> CleanCustomValuesAsync(CreateProductRequest request)
	{
		if (request.CustomValues is null || request.CustomValues.Count == 0)
		{
			request.CustomValues = null;   // nothing changed: the key is left out of the JSON
			return null;
		}

		// Look up the custom fields by id as text, like the server's custom_fields_by_id
		var fieldsById = new Dictionary<string, FieldDefinitionModel>();
		foreach (var field in await _fieldService.GetFieldsAsync())
		{
			if (!field.IsBuiltin) fieldsById[field.Id.ToString()] = field;
		}

		var cleaned = new Dictionary<string, string>();
		foreach (var pair in request.CustomValues)
		{
			if (!fieldsById.TryGetValue(pair.Key, out var field))
			{
				_log.Info("Dropping a value for product field {0}: it isn't in the field list any more.", pair.Key);
				continue;
			}

			var (value, problem) = FieldValueRules.Clean(field.Kind, pair.Value, field.Label);
			if (problem is not null) return problem;
			cleaned[pair.Key] = value ?? "";   // null = the box was emptied -> "" tells the server to remove it
		}

		request.CustomValues = cleaned.Count == 0 ? null : cleaned;
		return null;
	}

	// DATA-1: the SKU to suggest on Add Product, worked out from the cache only (the server no longer has an endpoint for it:
	// backend rule). SkuRules.SuggestNext follows the NEWEST product's style, so the SKUs go in newest first:
	//   1. phone-made products (negative ids), most negative first: -3 was made after -1
	//   2. then synced products by id, highest first (the server hands out ids in order)
	// An empty cache just means no products yet -> "1".
	public async Task<string> GetSuggestedSkuAsync()
	{
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var rows = await connection.Table<ProductCacheEntry>().ToListAsync();

			var phoneMade = new List<ProductCacheEntry>();
			var synced = new List<ProductCacheEntry>();
			foreach (var row in rows)
			{
				if (row.Id < 0) phoneMade.Add(row);
				else synced.Add(row);
			}
			phoneMade.Sort((a, b) => a.Id.CompareTo(b.Id));   // -3, -2, -1
			synced.Sort((a, b) => b.Id.CompareTo(a.Id));      // 150, 149, ...

			var skusNewestFirst = new List<string>();
			foreach (var row in phoneMade) skusNewestFirst.Add(row.Sku);
			foreach (var row in synced) skusNewestFirst.Add(row.Sku);

			return SkuRules.SuggestNext(skusNewestFirst);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't work out the suggested SKU from the cache.");
			return "";   // the box just stays empty (no SKU is fine)
		}
	}

	public async Task ReplaceLocalProductAsync(int localId, ProductDetailResponse serverProduct)
	{
		var connection = await _localDb.GetConnectionAsync();

		var oldRow = await connection.FindAsync<ProductCacheEntry>(localId);
		var newRow = ToCacheEntry(serverProduct);

		// Keep the local stock number: taps made on the new product are still queued
		// and will bring the server up to date when they are sent.
		if (oldRow is not null) newRow.StockQuantity = oldRow.StockQuantity;

		// Same for a photo that is still waiting to be uploaded: the server's copy of the product has no photo yet.
		if (oldRow is not null && PendingImageKey.IsPending(oldRow.Image)) newRow.Image = oldRow.Image;

		// ...and patterns still waiting to upload (negative ids): the server's copy of the product doesn't have them yet.
		if (oldRow is not null)
		{
			var unsentPatterns = (JsonSerializer.Deserialize<List<PatternFileResponse>>(oldRow.PatternsJson) ?? new()).Where(p => p.Id < 0).ToList();
			if (unsentPatterns.Count > 0)
			{
				var merged = JsonSerializer.Deserialize<List<PatternFileResponse>>(newRow.PatternsJson) ?? new();
				merged.AddRange(unsentPatterns);
				newRow.PatternsJson = JsonSerializer.Serialize(merged);
			}
		}

		// Delete the temporary row and insert the real one in one transaction.
		// Market mode also points at products by id: a sale line, a stock snapshot or a cart line made offline
		// may still use the temporary id, so they switch to the real id in the same transaction.
		// (Plain SQL here, because ProductService can't call SaleService — SaleService already uses ProductService.)
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<ProductCacheEntry>(localId);
			db.InsertOrReplace(newRow);
			db.Execute("UPDATE SaleItemCache SET ProductId = ? WHERE ProductId = ?", serverProduct.Id, localId);
			db.Execute("UPDATE StockSnapshotCache SET ProductId = ? WHERE ProductId = ?", serverProduct.Id, localId);
			db.Execute("UPDATE CartLine SET ProductId = ? WHERE ProductId = ?", serverProduct.Id, localId);
		});

		_log.Info("Product {0} is now product {1} on the server.", localId, serverProduct.Id);

		// Tell the Home page so its list switches to the real id
		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}
	public async Task DiscardLocalProductAsync(int productId)
	{
		await DeleteQueuedPatternFilesAsync(productId);   // its unsent pattern files are useless now
		var imagePath = await GetCachedImagePathAsync(productId);
		if (PendingImageKey.IsPending(imagePath)) _imageCache.DeleteCachedImage(imagePath);   // its unsent photo file is useless now
		await RemoveProductFromCacheAsync(productId);   // gone from the local list
		_log.Info("Discarded local-only product {0}.", productId);

		// Tell the Home page so the product disappears from the list
		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}
	// ═══════════════════════════════════════════════════════════════
	//  IMAGE
	// ═══════════════════════════════════════════════════════════════

	// K3: pattern files are private (K1), so a plain link can't open them: the download needs the login token.
	// So: download it with the app's HttpClient (which adds the token) into this user's cache folder, then hand the
	// file to the phone's / PC's default app (a PDF viewer, the photo viewer...). Already downloaded once? It opens
	// straight from the cache, so it also works offline.
	public async Task<(bool Success, string? Error)> OpenPatternFileAsync(string fileAddress, string title)
	{
		var localPath = await _imageCache.GetLocalFileAsync(fileAddress);
		if (localPath is null)
		{
			_log.Info("Pattern file {0} isn't on this device and couldn't be downloaded.", fileAddress);
			return (false, "Couldn't download this pattern. Check your connection and try again.");
		}

		try
		{
			await Launcher.Default.OpenAsync(new OpenFileRequest(title, new ReadOnlyFile(localPath)));
			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Opening pattern file {0} failed.", fileAddress);
			return (false, "There's no app on this device that can open this file.");
		}
	}

	public async Task<(bool Success, string? ImageUrl, string? Error)> UploadProductImageAsync(int productId, byte[] imageBytes, string fileName, string contentType)
	{
		_log.Info("Saving new image for product {0} locally ({1} bytes).", productId, imageBytes.Length);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			if (row is null) return (false, null, "That product couldn't be found.");

			// 1. Older queued photo changes for this product are replaced by this one. Cancel them, delete their files,
			//    and work out which photo the server still has (so we can tidy up after the upload).
			var serverImage = await CancelQueuedImageChangesAsync(productId, row.Image,
				OutboxOperation.UploadProductImage, OutboxOperation.RemoveProductImage);

			// 2. Keep the new photo on the phone under a "pending:" key. This is what the upload will read later.
			var pendingKey = PendingImageKey.New(fileName);
			await _imageCache.SavePendingImageAsync(pendingKey, imageBytes);

			// 3. Queue the upload first, then show the photo (same order as every other offline change).
			await _outbox.EnqueueAsync(OutboxOperation.UploadProductImage, productId, new ProductImagePayload
			{
				PendingImageKey = pendingKey,
				FileName = fileName,
				ContentType = contentType,
				OldImagePath = serverImage,
			});
			await UpdateCachedProductAsync(productId, r => r.Image = pendingKey);

			// The page treats this like a server path: it stores it and asks the image cache to show it.
			return (true, pendingKey, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "UploadProductImageAsync failed for product {0}.", productId);
			return (false, null, "Something went wrong saving the photo. Please try again.");
		}
	}

	public async Task<(bool Success, string? Error)> RemoveProductImageAsync(int productId)
	{
		_log.Info("Removing image for product {0} locally.", productId);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			if (row is null) return (false, "That product couldn't be found.");

			// An upload that hasn't been sent yet is simply cancelled. Then we know what the server really has.
			var serverImage = await CancelQueuedImageChangesAsync(productId, row.Image, OutboxOperation.UploadProductImage);

			// The server only needs telling if it has a photo AND already knows the product (a negative id was never sent).
			if (productId > 0 && serverImage is not null)
			{
				await _outbox.EnqueueAsync(OutboxOperation.RemoveProductImage, productId, new ProductImagePayload { OldImagePath = serverImage });
			}

			_imageCache.DeleteCachedImage(serverImage);                       // the photo is going away, drop our saved copy
			await UpdateCachedProductAsync(productId, r => r.Image = null);   // and show "no photo" straight away

			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "RemoveProductImageAsync failed for product {0}.", productId);
			return (false, "Something went wrong removing the photo. Please try again.");
		}
	}

	// Deletes this product's queued photo rows of the given kinds, deletes the pending files they point to,
	// and returns the photo path the SERVER has once none of them is sent (null = the server has no photo).
	private async Task<string?> CancelQueuedImageChangesAsync(int productId, string? currentRowImage, params OutboxOperation[] operations)
	{
		var removed = await _outbox.RemoveProductEntriesByOperationAsync(productId, operations);

		// Start from what the row shows. A "pending:" path is not on the server, so it says nothing about the server.
		var serverImage = PendingImageKey.IsPending(currentRowImage) ? null : currentRowImage;

		foreach (var entry in removed)
		{
			var payload = JsonSerializer.Deserialize<ProductImagePayload>(entry.PayloadJson);
			if (payload is null) continue;

			if (payload.PendingImageKey is not null) _imageCache.DeleteCachedImage(payload.PendingImageKey);   // that file will never be sent
			if (payload.OldImagePath is not null) serverImage = payload.OldImagePath;                          // the queued change remembered what the server has
		}

		return serverImage;
	}

	// The sync engine calls this after the server accepted an upload. Safe to run twice.
	public async Task CompleteImageUploadAsync(int productId, string pendingKey, string serverImagePath, string? oldImagePath)
	{
		_imageCache.PromotePendingImage(pendingKey, serverImagePath);   // rename the file, so no re-download
		_imageCache.DeleteCachedImage(oldImagePath);                    // the photo it replaced

		// Only swap the path if the row still shows THIS pending photo (the user may have picked another since).
		await UpdateCachedProductAsync(productId, row =>
		{
			if (row.Image == pendingKey) row.Image = serverImagePath;
		});

		// Pages hold the old "pending:" path, so tell them to redraw with the real one.
		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}

	// The user discarded a failed upload (Sync issues page): give the product its old photo back.
	public async Task DiscardPendingImageAsync(int productId, string? pendingKey, string? oldImagePath)
	{
		if (pendingKey is not null) _imageCache.DeleteCachedImage(pendingKey);

		await UpdateCachedProductAsync(productId, row =>
		{
			if (row.Image == pendingKey) row.Image = oldImagePath;
		});

		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}

	// ═══════════════════════════════════════════════════════════════
	//  PATTERNS
	// ═══════════════════════════════════════════════════════════════

	// Used by the Add page after a product is created: queue every collected pattern.
	public async Task<(bool Success, ProductDetailResponse? Product, string? Error)> AddPatternFilesAsync(int productId, List<PatternQueueItem> patterns)
	{
		_log.Info("Queuing {0} pattern file(s)/link(s) for product {1}.", patterns.Count, productId);

		// F5e: check them ALL first, so a bad one in the middle doesn't leave half of them queued
		foreach (var pattern in patterns)
		{
			var problem = CheckPattern(pattern);
			if (problem is not null) return (false, null, problem);
		}

		foreach (var pattern in patterns)
		{
			var (success, _, error) = await AddPatternAsync(productId, pattern);   // each one goes through the normal offline path
			if (!success) return (false, null, error);
		}

		return (true, await GetProductAsync(productId), null);   // read back from the cache, patterns included
	}

	public async Task<(bool Success, PatternFileResponse? Pattern, string? Error)> AddPatternAsync(int productId, PatternQueueItem pattern)
	{
		_log.Info("Adding pattern \"{0}\" ({1}) for product {2} locally.", FieldLimits.ShortForLog(pattern.Name), pattern.Type, productId);

		// F5e: no spaces before or after the name or the link, then the size limits, BEFORE anything goes into the cache or the outbox
		pattern.Name = (pattern.Name ?? "").Trim();
		pattern.Url = pattern.Url?.Trim();
		var problem = CheckPattern(pattern);
		if (problem is not null) return (false, null, problem);

		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			if (row is null) return (false, null, "That product couldn't be found.");

			var isLink = pattern.Type == "link";

			// Phone-only pattern id: one below the lowest id on this product (never above -1).
			var existing = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
			var localId = Math.Min(existing.Count == 0 ? 0 : existing.Min(p => p.Id), 0) - 1;

			// A file's bytes go to disk now. The outbox row only keeps the file's key.
			string? fileKey = null;
			if (!isLink)
			{
				if (pattern.FileBytes is null) return (false, null, "Please choose a file.");
				fileKey = await _pendingFiles.SaveAsync(pattern.FileBytes, pattern.FileName);
			}

			// Queue first, then show it (same order as every other offline change).
			await _outbox.EnqueueAsync(OutboxOperation.AddPattern, productId, new PatternPayload
			{
				LocalPatternId = localId,
				Name = pattern.Name,
				Type = isLink ? "link" : "file",
				Url = isLink ? pattern.Url : null,
				PendingFileKey = fileKey,
				FileName = pattern.FileName,
				ContentType = pattern.ContentType,
			});

			var local = new PatternFileResponse
			{
				Id = localId,
				Name = pattern.Name,
				IsLink = isLink,
				Url = isLink ? pattern.Url : null,   // a link works straight away. A file has nothing to open until it is uploaded.
				File = null,
				UploadedAt = DateTime.UtcNow,
			};

			await UpdateCachedProductAsync(productId, r =>
			{
				var saved = JsonSerializer.Deserialize<List<PatternFileResponse>>(r.PatternsJson) ?? new();
				saved.Add(local);
				r.PatternsJson = JsonSerializer.Serialize(saved);
			});

			return (true, local, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "AddPatternAsync failed for product {0}.", productId);
			return (false, null, "Something went wrong saving the pattern. Please try again.");
		}
	}

	// F5e: a pattern's name, and for a link the link itself (needed, http/https only, at most 500).
	// A file's own size and type are checked by UploadRules when it's picked. null = fine.
	private static string? CheckPattern(PatternQueueItem pattern)
	{
		var problem = FieldLimits.CheckText(pattern.Name, "Pattern name", FieldLimits.PatternNameMin, FieldLimits.PatternNameMax);
		if (problem is not null) return problem;

		if (pattern.Type == "link")
		{
			// A link pattern needs a link (the server refuses an empty one)
			problem = FieldLimits.CheckText(pattern.Url, "Link", 1, FieldLimits.WebLinkMax);
			if (problem is not null) return problem;

			return FieldLimits.CheckWebLink(pattern.Url);
		}

		return null;
	}

	public async Task<(bool Success, string? Error)> DeletePatternAsync(int productId, int patternId)
	{
		_log.Info("Deleting pattern {0} for product {1} locally.", patternId, productId);
		try
		{
			if (patternId < 0)
			{
				// Never sent to the server: just cancel the queued add and forget its file.
				var cancelled = await _outbox.RemoveProductEntriesWhereAsync(productId, e =>
					e.Operation == OutboxOperation.AddPattern
					&& JsonSerializer.Deserialize<PatternPayload>(e.PayloadJson)?.LocalPatternId == patternId);

				foreach (var entry in cancelled)
				{
					_pendingFiles.Delete(JsonSerializer.Deserialize<PatternPayload>(entry.PayloadJson)?.PendingFileKey);
				}
			}
			else
			{
				// The server has it, so the server must be told.
				await _outbox.EnqueueAsync(OutboxOperation.DeletePattern, productId, new PatternDeletePayload { PatternId = patternId });
			}

			// Either way it disappears from the product right now.
			await UpdateCachedProductAsync(productId, row =>
			{
				var patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
				patterns.RemoveAll(p => p.Id == patternId);
				row.PatternsJson = JsonSerializer.Serialize(patterns);
			});

			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeletePatternAsync failed for product {0}, pattern {1}.", productId, patternId);
			return (false, "Something went wrong removing the pattern. Please try again.");
		}
	}

	// The sync engine calls this after the server accepted a pattern. Safe to run twice.
	public async Task CompletePatternAddAsync(int productId, int localPatternId, PatternFileResponse? serverPattern, string? pendingFileKey)
	{
		_pendingFiles.Delete(pendingFileKey);   // the server has the file now

		if (serverPattern is not null)
		{
			await UpdateCachedProductAsync(productId, row =>
			{
				var patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
				var index = patterns.FindIndex(p => p.Id == localPatternId);   // -1 if the user already removed it or this already ran
				if (index >= 0) patterns[index] = serverPattern;               // phone-only pattern -> the server's (real id)
				row.PatternsJson = JsonSerializer.Serialize(patterns);
			});
		}

		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}

	// The user discarded a failed add (Sync issues page).
	public async Task DiscardPendingPatternAsync(int productId, int localPatternId, string? pendingFileKey)
	{
		_pendingFiles.Delete(pendingFileKey);

		await UpdateCachedProductAsync(productId, row =>
		{
			var patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();
			patterns.RemoveAll(p => p.Id == localPatternId);
			row.PatternsJson = JsonSerializer.Serialize(patterns);
		});

		ProductsRefreshed?.Invoke(ProductListBuilder.Build(await LoadProductsFromCacheAsync()));
	}

	// Removes this product's queued AddPattern rows and deletes the files they point to.
	// Used when the whole product goes away (deleted, or a failed create is discarded).
	private async Task DeleteQueuedPatternFilesAsync(int productId)
	{
		var removed = await _outbox.RemoveProductEntriesWhereAsync(productId, e => e.Operation == OutboxOperation.AddPattern);
		foreach (var entry in removed)
		{
			_pendingFiles.Delete(JsonSerializer.Deserialize<PatternPayload>(entry.PayloadJson)?.PendingFileKey);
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
		_log.Info("Updating product {0} locally.", productId);

		// F5e: tidy the text, then check the size limits, BEFORE anything goes into the cache or the outbox
		CleanProductRequest(request);
		var problem = CheckProductRequest(request) ?? await CleanCustomValuesAsync(request);
		if (problem is not null) return (false, null, problem);

		request.CreatedAt = null;   // DATA-2: an edit never changes when the product was made (the key is left out)

		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<ProductCacheEntry>(productId);
			if (row is null) return (false, null, "That product couldn't be found.");

			var product = await BuildProductFromRequestAsync(productId, request);

			// F3a-2: the user didn't change the stock, so keep the number the cache has NOW
			// (it may have changed since the edit page opened, e.g. a sale on this phone).
			if (request.StockQuantity is null)
			{
				product.StockQuantity = row.StockQuantity;
				product.TotalValue = product.Price * row.StockQuantity;
			}

			// The form doesn't touch the photo or pattern files, so carry them over from what we had
			product.Image = row.Image;
			product.Patterns = JsonSerializer.Deserialize<List<PatternFileResponse>>(row.PatternsJson) ?? new();

			// DATA-2: keep when it was made, and merge ONLY the changed custom values into the cached ones (D6), the same way
			// the server will. So the page shows the new values straight away, even offline.
			product.CreatedAt = AsUtc(row.CreatedAt);
			product.CustomValues = ProductCustomValues.Merge(ProductCustomValues.FromJson(row.CustomValuesJson), request.CustomValues);

			await _outbox.EnqueueAsync(OutboxOperation.UpdateProduct, productId, request);   // queue first
			await connection.InsertOrReplaceAsync(ToCacheEntry(product));                     // then show it locally

			return (true, product, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "UpdateProductAsync failed for product {0}.", productId);
			return (false, null, "Something went wrong saving the changes. Please try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteProductAsync(int productId)
	{
		_log.Info("Deleting product {0} locally.", productId);
		try
		{
			// Review fix: being sent right now? Then wait, or the server saves it anyway and it comes back (see IsBeingSentAsync).
			if (await _outbox.IsBeingSentAsync(OutboxEntityKind.Product, productId))
			{
				return (false, "This product is being sent to the server right now. Try again in a moment.");
			}

			// A sale that sells this product is still waiting to be sent. Deleting the product now would make that sale
			// impossible to save on the server (it needs the product to exist), so wait until the sales are sent.
			var unsentSales = await _outbox.FindUnsentSaleIdsUsingProductAsync(productId);
			if (unsentSales.Count > 0)
			{
				return (false, $"This product is in {unsentSales.Count} sale(s) that haven't been sent to the server yet. Try again once they're sent.");
			}

			await DeleteQueuedPatternFilesAsync(productId);   // forget the unsent pattern files first, while the outbox rows that name them still exist

			// Anything still waiting for this product (stock taps, edits, even its create) is pointless now
			await _outbox.RemoveProductEntriesAsync(productId);

			// A product that only exists on the phone (negative id) was never sent to the server,
			// so there is nothing to delete there. Only real products need a delete queued.
			if (productId > 0)
			{
				await _outbox.EnqueueAsync(OutboxOperation.DeleteProduct, productId, new { });   // empty payload
			}

			// Remove its saved photo and its cache row, so it disappears from the list straight away
			var oldImagePath = await GetCachedImagePathAsync(productId);
			_imageCache.DeleteCachedImage(oldImagePath);
			await RemoveProductFromCacheAsync(productId);

			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteProductAsync failed for product {0}.", productId);
			return (false, "Something went wrong deleting the product. Please try again.");
		}
	}
}
