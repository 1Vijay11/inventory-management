using System.Net;
using System.Text.Json;
using System.Net;
using System.Text;
using System.Net.Http.Headers;   // for MediaTypeHeaderValue (the photo upload)
using System.Text.Json;
using NLog;
using Blazor_Maui_Inventory_webapp.Http;
public class SyncEngine : ISyncEngine
{
	private static readonly Logger _log = LogManager.GetLogger("Sync");

	private readonly HttpClient _http;
	private readonly IOutboxService _outbox;
	private readonly IProductService _products;
	private readonly IUserSession _session;   // which user's outbox we are draining
	private readonly IPendingFileService _pendingFiles;   // holds the pattern files waiting to be uploaded
	private readonly IImageCacheService _images;   // holds the photo files waiting to be uploaded
	private readonly ICacheMaintenanceService _cache;   // swaps ids / names inside the cached rows after a category create or rename
	private readonly MarketSyncSteps _marketSteps;      // builds + finishes market / sale / expense rows (market mode, step M9)

	private readonly SemaphoreSlim _drainLock = new(1, 1);   // only one drain at a time
	private bool _started;
	private string? _resetForKey;   // the user whose stuck InFlight rows we have already reset

	public SyncEngine(HttpClient http, IOutboxService outbox, IProductService products, IUserSession session, ICacheMaintenanceService cache, IImageCacheService images, IPendingFileService pendingFiles, MarketSyncSteps marketSteps)
	{
		_http = http;
		_outbox = outbox;
		_products = products;
		_session = session;
		_cache = cache;
		_images = images;
		_pendingFiles = pendingFiles;
		_marketSteps = marketSteps;
	}

	public void Start()
	{
		if (_started) return;          // already running
		_started = true;
		_ = Task.Run(RunLoopAsync);    // fire and forget on a background thread
	}

	private async Task RunLoopAsync()
	{
		var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));   // wakes up every 10 seconds
		while (await timer.WaitForNextTickAsync())
		{
			await DrainAsync();
		}
	}

	public async Task DrainAsync()
	{
		if (!await _drainLock.WaitAsync(0)) return;   // a drain is already running, skip - whole point of hte semaphore , alow one fetch at a time in order not to have dropped calls ever 

		try
		{
			// Nobody known yet = no user database to send from, so do nothing this round.
			if (_session.UserId is null) return;

			// Clean up after a crash, once per user. It used to run once at startup, but the database is now per user,
			// so it has to run again whenever a different user's database is opened.
			var key = _session.CacheKey;
			if (_resetForKey != key)
			{
				await _outbox.ResetInFlightAsync();
				_resetForKey = key;
			}

			// Every pass, Blocked rows get checked again: if what they were waiting for has been fixed (retried and sent,
			// or discarded) they can go now; if not, the checks in SendEntryAsync simply block them again.
			await _outbox.UnblockAllAsync();

			while (true)
			{
				var entry = await _outbox.GetNextPendingAsync();
				if (entry is null) break;                 // nothing left to send

				var keepGoing = await SendEntryAsync(entry);
				if (!keepGoing) break;                    // server unreachable, try next tick
			}
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Sync drain crashed.");
		}
		finally
		{
			_drainLock.Release();
		}
	}

	// Returns true if the loop should carry on with the next entry
	private async Task<bool> SendEntryAsync(OutboxEntry entry)
	{
		// Anything about a thing that only exists on this phone (negative id) must wait for that thing's create.
		// The create is always ahead of it in the queue, so by the time we get here it has either
		// succeeded (id already rewritten, so this doesn't apply) or is stuck (Failed, or Blocked itself).
		var kind = OutboxOperationInfo.KindOf(entry.Operation);   // negative ids repeat between kinds, so the kind matters

		// The server already said "this doesn't exist" (404) about this same thing on another row: wait for the user.
		if (await _outbox.HasGoneRowAsync(kind, entry.EntityId, entry.Id))
		{
			entry.Status = OutboxStatus.Blocked;
			await _outbox.SaveAsync(entry);
			_log.Info("Outbox entry {0} blocked: {1} {2} no longer exists on the server (waiting for the user).", entry.Id, kind, entry.EntityId);
			return true;
		}

		if (entry.EntityId < 0 && !OutboxOperationInfo.IsCreate(entry.Operation))
		{
			if (await _outbox.HasStuckCreateAsync(kind, entry.EntityId))
			{
				entry.Status = OutboxStatus.Blocked;
				await _outbox.SaveAsync(entry);
				_log.Info("Outbox entry {0} blocked: {1} {2} was never created on the server.", entry.Id, kind, entry.EntityId);
				return true;     // carry on with the entries behind it
			}
		}

		// A product that points at a phone-only category / sub category must also wait for those creates.
		if (await _outbox.HasStuckDependencyAsync(entry))
		{
			entry.Status = OutboxStatus.Blocked;
			await _outbox.SaveAsync(entry);
			_log.Info("Outbox entry {0} blocked: a category or sub category it uses was never created on the server.", entry.Id);
			return true;
		}

		// An upload needs its photo file. If the file is gone (e.g. app data was cleared) retrying can never work,
		// so park it as Failed and let the user decide, instead of retrying forever.
		if (entry.Operation == OutboxOperation.UploadProductImage)
		{
			var imagePayload = JsonSerializer.Deserialize<ProductImagePayload>(entry.PayloadJson);
			if (imagePayload?.PendingImageKey is null || !_images.HasCachedImage(imagePayload.PendingImageKey))
			{
				entry.Status = OutboxStatus.Failed;
				entry.LastError = "The saved photo is missing from this phone.";
				await _outbox.SaveAsync(entry);
				_log.Warn("Outbox entry {0} failed: its photo file is missing.", entry.Id);
				return true;
			}
		}

		// Same safety check for a pattern FILE (links have no file).
		if (entry.Operation == OutboxOperation.AddPattern)
		{
			var patternPayload = JsonSerializer.Deserialize<PatternPayload>(entry.PayloadJson);
			if (patternPayload is not null && patternPayload.Type != "link"
				&& (patternPayload.PendingFileKey is null || !_pendingFiles.Exists(patternPayload.PendingFileKey)))
			{
				entry.Status = OutboxStatus.Failed;
				entry.LastError = "The saved file is missing from this phone.";
				await _outbox.SaveAsync(entry);
				_log.Warn("Outbox entry {0} failed: its pattern file is missing.", entry.Id);
				return true;
			}
		}

		// Mark it InFlight first so the rest of the app knows it is being sent
		entry.Status = OutboxStatus.InFlight;
		entry.AttemptCount++;
		await _outbox.SaveAsync(entry);
		_log.Info("Sending outbox entry {0} ({1}), attempt {2}.", entry.Id, entry.Operation, entry.AttemptCount);

		try
		{
			var response = await _http.SendAsync(BuildRequest(entry));
			if (response.IsSuccessStatusCode)
			{
				var keepGoing = await HandleSuccessAsync(entry, response);
				if (keepGoing) _log.Info("Outbox entry {0} sent and removed.", entry.Id);
				return keepGoing;
			}

			// Not logged in right now, so keep the entry and try later
			if (response.StatusCode == HttpStatusCode.Unauthorized)
			{
				entry.Status = OutboxStatus.Pending;
				await _outbox.SaveAsync(entry);
				return false;
			}

			// 404 = the server doesn't have the thing this row is about.
			if (response.StatusCode == HttpStatusCode.NotFound)
			{
				// A delete: it's already gone, which is what we wanted. Done.
				if (OutboxOperationInfo.IsDelete(entry.Operation))
				{
					await _outbox.RemoveAsync(entry.Id);
					_log.Info("Outbox entry {0} ({1}): already gone on the server, counted as done.", entry.Id, entry.Operation);
					return true;
				}

				// Anything else: it was deleted somewhere else (e.g. on the website). Retrying can never work, and dropping
				// it quietly would lose the change without telling anyone. So it stays as Failed + "gone", which:
				//   - shows it on the Sync Issues page for the user to decide
				//   - blocks everything that depends on it (e.g. sales that sell this product) until they do
				entry.Status = OutboxStatus.Failed;
				entry.IsGoneOnServer = true;
				entry.LastError = GoneMessage(entry.Operation);
				await _outbox.SaveAsync(entry);
				_log.Warn("Outbox entry {0} ({1}) failed: {2} {3} no longer exists on the server.", entry.Id, entry.Operation, OutboxOperationInfo.KindOf(entry.Operation), entry.EntityId);
				return true;    // carry on with the rows that don't depend on it
			}

			// 500 and above: the server had a problem, not the user. Retry later like a network failure.
			if ((int)response.StatusCode >= 500)
			{
				entry.Status = OutboxStatus.Pending;
				entry.LastError = $"Server error {(int)response.StatusCode}";
				await _outbox.SaveAsync(entry);
				_log.Warn("Outbox entry {0} hit a server error ({1}). Will retry.", entry.Id, (int)response.StatusCode);
				return false;   // server is struggling, so stop this round
			}
			// Any other error: park it as Failed (step 4 will handle these properly)
			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			entry.Status = OutboxStatus.Failed;
			entry.LastError = error?.Error ?? $"HTTP {(int)response.StatusCode}";
			await _outbox.SaveAsync(entry);
			_log.Warn("Outbox entry {0} failed: {1}", entry.Id, entry.LastError);
			return true;     // a failed entry must not block the ones behind it
		}
		catch (Exception ex)
		{
			// Most likely no connection, so put it back and wait for the next tick
			entry.Status = OutboxStatus.Pending;
			entry.LastError = "Couldn't reach the server.";
			await _outbox.SaveAsync(entry);
			_log.Info("Outbox entry {0} not sent ({1}). Will retry.", entry.Id, ex.GetType().Name);
			return false;
		}
	}

	// The text shown on the Sync Issues page for a 404
	private static string GoneMessage(OutboxOperation operation)
	{
		return OutboxOperationInfo.KindOf(operation) switch
		{
			OutboxEntityKind.Product => "This product no longer exists on the server (it was deleted somewhere else).",
			OutboxEntityKind.Category => "This category no longer exists on the server.",
			OutboxEntityKind.SubCategory => "This subcategory no longer exists on the server.",
			OutboxEntityKind.Market => "This market no longer exists on the server.",
			OutboxEntityKind.Sale => "This sale (or its market) no longer exists on the server.",
			_ => "This no longer exists on the server.",
		};
	}

	// Picks the right request for this kind of entry
	private HttpRequestMessage BuildRequest(OutboxEntry entry)
	{
		// Market, sale and expense rows are built by MarketSyncSteps
		if (MarketSyncSteps.Handles(entry.Operation)) return _marketSteps.BuildRequest(entry);

		return entry.Operation switch
		{	// expand for all cases
			OutboxOperation.ChangeStock => BuildStockRequest(entry),
			OutboxOperation.CreateProduct => BuildCreateProductRequest(entry),
			OutboxOperation.UpdateProduct => BuildUpdateProductRequest(entry),
			OutboxOperation.DeleteProduct => BuildDeleteProductRequest(entry),

			OutboxOperation.CreateCategory => BuildNamedRequest(entry, HttpMethod.Post, "categories/create/"),
			OutboxOperation.RenameCategory => BuildNamedRequest(entry, HttpMethod.Put, $"categories/{entry.EntityId}/edit/"),
			OutboxOperation.DeleteCategory => BuildDeleteRequest(entry, $"categories/{entry.EntityId}/"),

			OutboxOperation.CreateSubCategory => BuildNamedRequest(entry, HttpMethod.Post, "subcategories/create/"),
			OutboxOperation.RenameSubCategory => BuildNamedRequest(entry, HttpMethod.Put, $"subcategories/{entry.EntityId}/edit/"),
			OutboxOperation.DeleteSubCategory => BuildDeleteRequest(entry, $"subcategories/{entry.EntityId}/"),

			OutboxOperation.UploadProductImage => BuildUploadImageRequest(entry),
			OutboxOperation.RemoveProductImage => BuildDeleteRequest(entry, $"products/{entry.EntityId}/image/remove/"),

			OutboxOperation.AddPattern => BuildAddPatternRequest(entry),
			OutboxOperation.DeletePattern => BuildDeletePatternRequest(entry),
			_ => throw new NotSupportedException($"Unknown outbox operation {entry.Operation}"),
		};
	}

	private static HttpRequestMessage BuildStockRequest(OutboxEntry entry)
	{
		var payload = JsonSerializer.Deserialize<StockChangePayload>(entry.PayloadJson)!;
		var body = new StockChangeRequest { Action = payload.Action };

		// EntityId, not the id inside the payload: EntityId gets rewritten when a temporary id becomes real
		return BuildJsonRequest(entry, HttpMethod.Post, $"products/{entry.EntityId}/change-stock/", body);
	}

	private static HttpRequestMessage BuildCreateProductRequest(OutboxEntry entry)
	{
		var body = JsonSerializer.Deserialize<CreateProductRequest>(entry.PayloadJson)!;
		return BuildJsonRequest(entry, HttpMethod.Post, "products/create/", body);
	}

	// Shared by every operation: JSON body plus the idempotency header. (Public so MarketSyncSteps uses the same one.)
	public static HttpRequestMessage BuildJsonRequest<TBody>(OutboxEntry entry, HttpMethod method, string url, TBody body)
	{
		var json = JsonSerializer.Serialize(body, HttpClientJsonExtensions.JsonOptions);

		var request = new HttpRequestMessage(method, url)
		{
			Content = new StringContent(json, Encoding.UTF8, "application/json")
		};

		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);
		return request;
	}

	private async Task<bool> HandleSuccessAsync(OutboxEntry entry, HttpResponseMessage response)
	{
		// Market, sale and expense rows are finished by MarketSyncSteps
		if (MarketSyncSteps.Handles(entry.Operation)) return await _marketSteps.HandleSuccessAsync(entry, response);

		switch (entry.Operation)
		{
			case OutboxOperation.ChangeStock:
				{
					var result = await response.Content.ReadJsonAsync<StockChangeResponse>();
					await _outbox.RemoveAsync(entry.Id);       // server has it, so the row is done

					if (result is not null)
					{
						await _products.ReconcileStockAsync(entry.EntityId, result.Stock);
					}
					return true;
				}

			case OutboxOperation.CreateProduct:
				{
					var created = await response.Content.ReadJsonAsync<ProductDetailResponse>();
					if (created is null)
					{
						// Server said yes but we can't read the answer: keep the entry and try again later
						entry.Status = OutboxStatus.Pending;
						await _outbox.SaveAsync(entry);
						return false;
					}

					// Order matters. Each step is safe to run twice if the app dies in between.
					await _products.ReplaceLocalProductAsync(entry.EntityId, created);   // 1. cache: temporary id -> real id
					await _outbox.ReplaceProductIdAsync(entry.EntityId, created.Id);     // 2. queued entries: temporary id -> real id
					await _outbox.RemoveAsync(entry.Id);                                 // 3. done with the create entry
					return true;
				}
			case OutboxOperation.UpdateProduct:
				{
					var updated = await response.Content.ReadJsonAsync<ProductDetailResponse>();
					await _outbox.RemoveAsync(entry.Id);

					if (updated is not null)
					{
						await _products.ReconcileProductAsync(entry.EntityId, updated);
					}
					return true;
				}
			case OutboxOperation.DeleteProduct:
				{
					await _outbox.RemoveAsync(entry.Id);   // the server has deleted it, nothing to reconcile
					return true;
				}
			case OutboxOperation.CreateCategory:
				{
					var created = await response.Content.ReadJsonAsync<CategoryModel>();
					if (created is null)
					{
						// Server said yes but we can't read the answer: keep the entry and try again later
						entry.Status = OutboxStatus.Pending;
						await _outbox.SaveAsync(entry);
						return false;
					}

					// Same order as products. Each step is safe to run twice if the app dies in between.
					await _cache.ReplaceCategoryIdAsync(entry.EntityId, created);                                // 1. cache: temporary id -> real id (table + product rows)
					await _outbox.ReplaceEntityIdAsync(OutboxEntityKind.Category, entry.EntityId, created.Id);   // 2. queued rows + queued products: temporary id -> real id
					await _outbox.RemoveAsync(entry.Id);                                                          // 3. done with the create entry
					return true;
				}
			case OutboxOperation.RenameCategory:
				{
					var renamed = await response.Content.ReadJsonAsync<CategoryModel>();
					await _outbox.RemoveAsync(entry.Id);

					// Another change to this category still queued? Then the server's copy is already out of date, leave the cache alone.
					if (renamed is not null && await _outbox.CountForEntityAsync(OutboxEntityKind.Category, entry.EntityId) == 0)
					{
						await _cache.RenameCategoryAsync(entry.EntityId, renamed.Name);   // the server may have title-cased it differently
					}
					return true;
				}
			case OutboxOperation.DeleteCategory:
				{
					await _outbox.RemoveAsync(entry.Id);   // the cache was already updated when the user deleted it
					return true;
				}

			case OutboxOperation.CreateSubCategory:
				{
					var created = await response.Content.ReadJsonAsync<SubCategoryModel>();
					if (created is null)
					{
						entry.Status = OutboxStatus.Pending;
						await _outbox.SaveAsync(entry);
						return false;
					}

					await _cache.ReplaceSubCategoryIdAsync(entry.EntityId, created);
					await _outbox.ReplaceEntityIdAsync(OutboxEntityKind.SubCategory, entry.EntityId, created.Id);
					await _outbox.RemoveAsync(entry.Id);
					return true;
				}
			case OutboxOperation.RenameSubCategory:
				{
					var renamed = await response.Content.ReadJsonAsync<SubCategoryModel>();
					await _outbox.RemoveAsync(entry.Id);

					if (renamed is not null && await _outbox.CountForEntityAsync(OutboxEntityKind.SubCategory, entry.EntityId) == 0)
					{
						await _cache.RenameSubCategoryAsync(entry.EntityId, renamed.Name);
					}
					return true;
				}
			case OutboxOperation.DeleteSubCategory:
				{
					await _outbox.RemoveAsync(entry.Id);
					return true;
				}

			case OutboxOperation.UploadProductImage:
				{
					var result = await response.Content.ReadJsonAsync<UploadImageResponse>();
					var payload = JsonSerializer.Deserialize<ProductImagePayload>(entry.PayloadJson)!;

					// Finish the cache work BEFORE deleting the row: if the app dies in between, the retry replays
					// the server's saved answer (same idempotency key) and this step simply runs again.
					if (result?.ImageUrl is string serverPath && payload.PendingImageKey is not null)
					{
						await _products.CompleteImageUploadAsync(entry.EntityId, payload.PendingImageKey, serverPath, payload.OldImagePath);
					}

					await _outbox.RemoveAsync(entry.Id);
					return true;
				}
			case OutboxOperation.RemoveProductImage:
				{
					await _outbox.RemoveAsync(entry.Id);   // the cache already shows "no photo"
					return true;
				}

			case OutboxOperation.AddPattern:
				{
					var result = await response.Content.ReadJsonAsync<PatternAddResponse>();
					var payload = JsonSerializer.Deserialize<PatternPayload>(entry.PayloadJson)!;

					// Cache work first, then delete the row: the retry replays the server's saved answer and this runs again safely.
					await _products.CompletePatternAddAsync(entry.EntityId, payload.LocalPatternId, result?.Pattern, payload.PendingFileKey);
					await _outbox.RemoveAsync(entry.Id);
					return true;
				}
			case OutboxOperation.DeletePattern:
				{
					await _outbox.RemoveAsync(entry.Id);   // the cache already lost the pattern when the user deleted it
					return true;
				}

			default:
				return true;
		}
	}

	// Category and sub category create/rename bodies are the same shape ({"name": "..."}), so one builder serves both.
	private static HttpRequestMessage BuildNamedRequest(OutboxEntry entry, HttpMethod method, string url)
	{
		var body = JsonSerializer.Deserialize<CreateCategoryRequest>(entry.PayloadJson)!;
		return BuildJsonRequest(entry, method, url, body);
	}

	// A photo upload is a multipart form (like the old online code): the file goes in a field called "image".
	private HttpRequestMessage BuildUploadImageRequest(OutboxEntry entry)
	{
		var payload = JsonSerializer.Deserialize<ProductImagePayload>(entry.PayloadJson)!;
		var bytes = _images.TryReadCachedBytes(payload.PendingImageKey!)
			?? throw new FileNotFoundException("Pending photo is missing.");   // already checked before sending, this is only a safety net

		var fileContent = new ByteArrayContent(bytes);
		fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(payload.ContentType) ? "application/octet-stream" : payload.ContentType);

		var content = new MultipartFormDataContent();
		content.Add(fileContent, "image", payload.FileName ?? "photo");

		var request = new HttpRequestMessage(HttpMethod.Post, $"products/{entry.EntityId}/image/") { Content = content };
		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);   // a retry after a lost reply must not upload twice
		return request;
	}

	// A link is a small JSON body. A file is a multipart form (field names are what Django's add_pattern reads).
	private HttpRequestMessage BuildAddPatternRequest(OutboxEntry entry)
	{
		var payload = JsonSerializer.Deserialize<PatternPayload>(entry.PayloadJson)!;
		var url = $"products/{entry.EntityId}/patterns/add/";   // EntityId = the product id (rewritten when a phone-only product gets its real id)

		if (payload.Type == "link")
		{
			return BuildJsonRequest(entry, HttpMethod.Post, url, new AddPatternLinkRequest { Name = payload.Name, Type = "link", Url = payload.Url ?? "" });
		}

		var bytes = _pendingFiles.TryRead(payload.PendingFileKey!)
			?? throw new FileNotFoundException("Pending pattern file is missing.");   // already checked before sending, this is only a safety net

		var fileContent = new ByteArrayContent(bytes);
		fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(payload.ContentType) ? "application/octet-stream" : payload.ContentType);

		var content = new MultipartFormDataContent();
		content.Add(new StringContent(payload.Name), "name");
		content.Add(new StringContent("file"), "type");
		content.Add(fileContent, "pattern_file", payload.FileName ?? "file");

		var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);   // a retry after a lost reply must not create the pattern twice
		return request;
	}

	// The pattern id to delete is inside the payload. The product id (in the URL) is the EntityId.
	private static HttpRequestMessage BuildDeletePatternRequest(OutboxEntry entry)
	{
		var payload = JsonSerializer.Deserialize<PatternDeletePayload>(entry.PayloadJson)!;
		return BuildDeleteRequest(entry, $"products/{entry.EntityId}/patterns/{payload.PatternId}/");
	}

	// A delete with no body: just the URL and the idempotency header. (Public so MarketSyncSteps uses the same one.)
	public static HttpRequestMessage BuildDeleteRequest(OutboxEntry entry, string url)
	{
		var request = new HttpRequestMessage(HttpMethod.Delete, url);
		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);
		return request;
	}

	private static HttpRequestMessage BuildUpdateProductRequest(OutboxEntry entry)
	{
		var body = JsonSerializer.Deserialize<CreateProductRequest>(entry.PayloadJson)!;
		return BuildJsonRequest(entry, HttpMethod.Put, $"products/{entry.EntityId}/update/", body);
	}

	// A delete has no body, just the URL and the idempotency header
	private static HttpRequestMessage BuildDeleteProductRequest(OutboxEntry entry)
	{
		var request = new HttpRequestMessage(HttpMethod.Delete, $"products/{entry.EntityId}/delete/");
		request.Headers.Add("Idempotency-Key", entry.IdempotencyKey);
		return request;
	}
}