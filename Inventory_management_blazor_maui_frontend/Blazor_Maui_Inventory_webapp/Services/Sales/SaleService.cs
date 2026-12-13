using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Sales;

// Sales, sale items, and the phone-only cart.
// Reads come from the cache; writes are saved on the phone and queued in the outbox (see the WRITES section).
//
// Same read pattern as MarketService / CategoryService:
//   1. read the SQLite cache and return it straight away
//   2. in the background, ask Django for the real list
//   3. if it's different, save it to the cache and fire SalesRefreshed
public class SaleService : ISaleService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IUserSession _session;       // which user is signed in (whose cache file we use)
	private readonly IProductService _products;   // a sale changes stock, so the product cache has to follow
	private readonly IOutboxService _outbox;      // where changes wait until they can be sent

	// Phone-only id -> real id, for sales that synced while the app was open (lets /sale/-3/edit move on)
	private readonly Dictionary<int, int> _replacedIds = new();

	public SaleService(HttpClient http, LogService logService, ILocalDatabaseService localDb, IUserSession session,
		IProductService products, IOutboxService outbox)
	{
		_http = http;
		_log = logService.GetLogger(nameof(SaleService));
		_localDb = localDb;
		_session = session;
		_products = products;
		_outbox = outbox;
	}

	public event Action? SalesRefreshed;

	// ═══════════════════════════════════════════════════════════════
	//  SALES
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<SaleModel>> GetSalesAsync()
	{
		var cached = await LoadSalesFromCacheAsync();

		_ = RefreshSalesInBackgroundAsync(cached);   // don't wait for it

		return cached;
	}

	private async Task RefreshSalesInBackgroundAsync(List<SaleModel> previouslyShown)
	{
		try
		{
			if (!await CanRefreshAsync()) return;   // changes still queued, or nobody signed in

			var response = await _http.GetAsync("sales/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background sale refresh got HTTP {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<SaleModel>>();
			if (fresh is null) return;

			if (CacheCompare.IsSame(fresh, previouslyShown))
			{
				_log.Debug("Background sale refresh found no changes.");
				return;
			}

			var connection = await _localDb.GetConnectionAsync();
			var rows = fresh.Select(ToCacheEntry).ToList();
			var skipped = false;
			await connection.RunInTransactionAsync(db =>   // delete + insert together, so a crash can't leave it half empty
			{
				// Review fix (2026-12-12): look at the outbox AGAIN here. The download can take seconds on market internet;
				// a sale rung up in the meantime is only on this phone, and replacing the table would hide it until it syncs.
				if (db.Table<OutboxEntry>().Count() > 0)
				{
					skipped = true;
					return;
				}
				db.DeleteAll<SaleCacheEntry>();
				db.InsertAll(rows);
			});
			if (skipped)
			{
				_log.Debug("Background sale refresh skipped: a change was queued while it downloaded.");
				return;
			}

			_log.Debug("Saved {0} sale(s) to the local cache — notifying pages.", rows.Count);
			SalesRefreshed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background sale refresh couldn't reach the server.");
		}
	}

	private async Task<List<SaleModel>> LoadSalesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<SaleCacheEntry>().OrderBy(r => r.Id).ToListAsync();
		_log.Info("Loaded {0} sale(s) from the local cache.", rows.Count);
		return rows.Select(ToModel).ToList();
	}

	// F3d: SQLite gives back the time without "this is UTC"; rows cached before the update have no SoldAt at all.
	private static DateTime? SoldAtAsUtc(DateTime? soldAt)
	{
		if (soldAt is null) return null;
		return DateTime.SpecifyKind(soldAt.Value, DateTimeKind.Utc);
	}

	private static SaleCacheEntry ToCacheEntry(SaleModel sale)
	{
		return new SaleCacheEntry
		{
			Id = sale.Id,
			MarketId = sale.MarketId,
			CreatedAt = sale.CreatedAt,
			SoldAt = sale.SoldAt,   // F3d
			PaymentMethod = sale.PaymentMethod,
			CustomerType = sale.CustomerType,
			Subtotal = sale.Subtotal,
			DiscountAmount = sale.DiscountAmount,
			TipAmount = sale.TipAmount,
			Total = sale.Total,
		};
	}

	private static SaleModel ToModel(SaleCacheEntry row)
	{
		return new SaleModel
		{
			Id = row.Id,
			MarketId = row.MarketId,
			CreatedAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),   // SQLite forgot it was UTC
			SoldAt = SoldAtAsUtc(row.SoldAt),                                     // F3d: same, and it may be empty
			PaymentMethod = row.PaymentMethod,
			CustomerType = row.CustomerType,
			Subtotal = row.Subtotal,
			DiscountAmount = row.DiscountAmount,
			TipAmount = row.TipAmount,
			Total = row.Total,
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  SALE ITEMS
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<SaleItemModel>> GetSaleItemsAsync()
	{
		var cached = await LoadSaleItemsFromCacheAsync();

		_ = RefreshSaleItemsInBackgroundAsync(cached);

		return cached;
	}

	private async Task RefreshSaleItemsInBackgroundAsync(List<SaleItemModel> previouslyShown)
	{
		try
		{
			if (!await CanRefreshAsync()) return;   // changes still queued, or nobody signed in

			var response = await _http.GetAsync("sale-items/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background sale item refresh got HTTP {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<SaleItemModel>>();
			if (fresh is null) return;

			if (CacheCompare.IsSame(fresh, previouslyShown))
			{
				_log.Debug("Background sale item refresh found no changes.");
				return;
			}

			var connection = await _localDb.GetConnectionAsync();
			var rows = fresh.Select(ToCacheEntry).ToList();
			await connection.RunInTransactionAsync(db =>
			{
				db.DeleteAll<SaleItemCacheEntry>();
				db.InsertAll(rows);
			});

			_log.Debug("Saved {0} sale item(s) to the local cache — notifying pages.", rows.Count);
			SalesRefreshed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background sale item refresh couldn't reach the server.");
		}
	}

	private async Task<List<SaleItemModel>> LoadSaleItemsFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<SaleItemCacheEntry>().OrderBy(r => r.Id).ToListAsync();
		_log.Info("Loaded {0} sale item(s) from the local cache.", rows.Count);
		return rows.Select(ToModel).ToList();
	}

	private static SaleItemCacheEntry ToCacheEntry(SaleItemModel item)
	{
		return new SaleItemCacheEntry
		{
			Id = item.Id,
			SaleId = item.SaleId,
			ProductId = item.ProductId,
			ProductNameSnapshot = item.ProductNameSnapshot,
			ProductSkuSnapshot = item.ProductSkuSnapshot,
			UnitPriceSnapshot = item.UnitPriceSnapshot,
			Quantity = item.Quantity,
			LineTotal = item.LineTotal,
			UnitCostSnapshot = item.UnitCostSnapshot,   // DATA-2
		};
	}

	private static SaleItemModel ToModel(SaleItemCacheEntry row)
	{
		return new SaleItemModel
		{
			Id = row.Id,
			SaleId = row.SaleId,
			ProductId = row.ProductId,
			ProductNameSnapshot = row.ProductNameSnapshot,
			ProductSkuSnapshot = row.ProductSkuSnapshot,
			UnitPriceSnapshot = row.UnitPriceSnapshot,
			Quantity = row.Quantity,
			LineTotal = row.LineTotal,
			UnitCostSnapshot = row.UnitCostSnapshot,   // DATA-2
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  THE CART  (phone only — one CartLine row per product)
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<CartLineModel>> GetCartAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<CartLineCacheEntry>().ToListAsync();

		var cart = new List<CartLineModel>();
		foreach (var row in rows)
		{
			cart.Add(new CartLineModel
			{
				ProductId = row.ProductId,
				Sku = row.Sku,
				Name = row.Name,
				UnitPrice = row.UnitPrice,
				Quantity = row.Quantity,
			});
		}
		return cart.OrderBy(c => c.Name).ToList();
	}

	public async Task AddToCartAsync(ProductDetailResponse product)
	{
		var connection = await _localDb.GetConnectionAsync();
		var row = await connection.FindAsync<CartLineCacheEntry>(product.Id);   // find by primary key (product id)

		if (row is null)
		{
			row = new CartLineCacheEntry
			{
				ProductId = product.Id,
				Sku = product.Sku,
				Name = product.Name,
				UnitPrice = product.Price,
				Quantity = 1,
			};
			await connection.InsertAsync(row);
		}
		else
		{
			row.Quantity += 1;
			await connection.UpdateAsync(row);
		}
		_log.Debug("Cart: {0} x{1}.", product.Name, row.Quantity);
	}

	public async Task RemoveOneFromCartAsync(int productId)
	{
		var connection = await _localDb.GetConnectionAsync();
		var row = await connection.FindAsync<CartLineCacheEntry>(productId);
		if (row is null) return;

		if (row.Quantity > 1)
		{
			row.Quantity -= 1;
			await connection.UpdateAsync(row);
		}
		else
		{
			await connection.DeleteAsync<CartLineCacheEntry>(productId);
		}
	}

	public async Task ClearCartAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAllAsync<CartLineCacheEntry>();
	}

	// ═══════════════════════════════════════════════════════════════
	//  WRITES — phone first, queued for the server (same pattern as MarketService / ProductService)
	// ═══════════════════════════════════════════════════════════════
	// Every write: check the server's rules -> queue in the outbox FIRST -> change the cache -> fire SalesRefreshed.
	// Extra for sales: a sale changes stock, so the product cache gets the same change straight away.
	// When the queued change reaches the server, the server makes that same stock change on its side.

	public async Task<(bool Success, SaleModel? Sale, string? Error, string? StockNotice)> CreateSaleAsync(
		int marketId, string paymentMethod, string customerType, decimal discountAmount, decimal tipAmount)
	{
		_log.Info("Saving a sale for market {0} locally.", marketId);
		var queued = false;   // review fix: set once the sale is in the outbox (from then on it WILL be sent)
		try
		{
			var cart = await GetCartAsync();
			if (cart.Count == 0) return (false, null, "Your cart is empty.", null);
			// F5e: the server takes at most 200 different products in one sale
			if (cart.Count > FieldLimits.SaleLinesMax) return (false, null, $"A sale can have at most {FieldLimits.SaleLinesMax} different products. Remove some from the cart.", null);

			var connection = await _localDb.GetConnectionAsync();

			// ── 1. The same checks the server makes ──
			var market = await connection.FindAsync<MarketCacheEntry>(marketId);
			if (market is null) return (false, null, "That market isn't on this device.", null);
			if (!market.IsActive) return (false, null, "This market has ended. Sales can only be added to a running market.", null);
			if (paymentMethod != "cash" && paymentMethod != "card") return (false, null, "Payment method must be cash or card.", null);
			if (!MarketFormat.CustomerTypes.Contains(customerType)) return (false, null, "Invalid customer type.", null);
			// (discount and tip are checked below, once the subtotal is known: CheckSaleMoney)

			// Prices come from the cached products. The server uses ITS price when the sale arrives;
			// if a price was changed on the website in the meantime, the server's answer corrects this sale.
			var productsById = new Dictionary<int, ProductDetailResponse>();
			foreach (var product in await _products.GetCachedProductsAsync())
			{
				productsById[product.Id] = product;
			}

			decimal subtotal = 0;
			foreach (var line in cart)
			{
				if (!productsById.TryGetValue(line.ProductId, out var product)) return (false, null, $"'{line.Name}' is no longer on this device. Remove it from the cart.", null);
				if (product.Discontinued) return (false, null, $"'{product.Name}' is discontinued and can't be sold.", null);
				// F5e: 1–10,000 of one product per line
				var quantityProblem = FieldLimits.CheckWholeNumber(line.Quantity, $"Quantity of '{product.Name}'", FieldLimits.SaleQuantityMin, FieldLimits.SaleQuantityMax);
				if (quantityProblem is not null) return (false, null, quantityProblem, null);
				subtotal += product.Price * line.Quantity;
			}
			var moneyProblem = CheckSaleMoney(discountAmount, tipAmount, subtotal);
			if (moneyProblem is not null) return (false, null, moneyProblem, null);
			if (discountAmount > subtotal) return (false, null, "Discount can't be more than the subtotal.", null);

			// ── 2. Phone-only ids: one for the sale, one for each line (lowest id we have, minus 1, never above -1) ──
			var lowestSale = await connection.Table<SaleCacheEntry>().OrderBy(s => s.Id).FirstOrDefaultAsync();
			var saleId = Math.Min(lowestSale?.Id ?? 0, 0) - 1;
			// Review fix: phone-only ids get used again (-1 after the old -1 synced). Forget the old id's mapping, or a page
			// showing the NEW -1 would be sent to the OLD sale's real id when the next sync finishes.
			_replacedIds.Remove(saleId);
			var lowestItem = await connection.Table<SaleItemCacheEntry>().OrderBy(i => i.Id).FirstOrDefaultAsync();
			var nextItemId = Math.Min(lowestItem?.Id ?? 0, 0) - 1;

			// F3d: the moment the sale was completed. The SAME value goes into the cache and into the outbox payload,
			// so the sale shows at this time now, and the server gets this time even if it syncs hours later.
			var soldAt = DateTime.UtcNow;

			var sale = new SaleModel
			{
				Id = saleId,
				MarketId = marketId,   // may itself be a phone-only (negative) market: the id swap fixes both later
				CreatedAt = soldAt,
				SoldAt = soldAt,
				PaymentMethod = paymentMethod,
				CustomerType = customerType,
				Subtotal = subtotal,
				DiscountAmount = discountAmount,
				TipAmount = tipAmount,
				Total = subtotal - discountAmount + tipAmount,
			};

			// The outbox payload: the request to send + which phone-only line id each request line got
			var payload = new SalePayload
			{
				Request = new CreateSaleRequest
				{
					MarketId = marketId,
					PaymentMethod = paymentMethod,
					CustomerType = customerType,
					DiscountAmount = discountAmount,
					TipAmount = tipAmount,
					SoldAt = soldAt,   // F3d
				},
			};

			var itemRows = new List<SaleItemCacheEntry>();
			var stockChanges = new Dictionary<int, int>();
			foreach (var line in cart)
			{
				var product = productsById[line.ProductId];
				itemRows.Add(new SaleItemCacheEntry
				{
					Id = nextItemId,
					SaleId = saleId,
					ProductId = product.Id,
					ProductNameSnapshot = product.Name,
					ProductSkuSnapshot = product.Sku,
					UnitPriceSnapshot = product.Price,
					Quantity = line.Quantity,
					LineTotal = product.Price * line.Quantity,
					// DATA-2: UnitCostSnapshot stays empty here. The server copies the product's cost when it saves the sale,
					// and its copy replaces this row after the sync.
				});
				payload.Request.Items.Add(new SaleLineRequest { ProductId = product.Id, Quantity = line.Quantity });
				payload.LocalItemIds.Add(nextItemId);
				stockChanges[product.Id] = -line.Quantity;   // sold -> stock goes down
				nextItemId--;
			}

			// ── 3. Queue first (from here on the sale can't be lost), then save it and empty the cart together ──
			await _outbox.EnqueueAsync(OutboxOperation.CreateSale, saleId, payload);
			queued = true;

			var saleRow = ToCacheEntry(sale);
			await connection.RunInTransactionAsync(db =>
			{
				db.Insert(saleRow);
				db.InsertAll(itemRows);
				db.DeleteAll<CartLineCacheEntry>();
			});

			// F3b: BEFORE the stock changes, so we compare against the stock this phone had when the sale was made
			var stockNotice = await BuildStockNoticeAsync(stockChanges);
			await _products.AdjustCachedStockAsync(stockChanges);

			_log.Info("Saved sale {0} locally: {1} line(s), total {2}.", saleId, itemRows.Count, sale.Total);
			SalesRefreshed?.Invoke();
			return (true, sale, null, stockNotice);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateSaleAsync failed for market {0} (already queued: {1}).", marketId, queued);
			// Review fix: once it's queued the sale WILL reach the server, so never say "try again" (that made a second sale)
			if (queued)
			{
				return (false, null, "The sale was saved and will be sent, but this screen couldn't finish updating. Don't ring it up again: check the sales list.", null);
			}
			return (false, null, "Something went wrong saving the sale. Your cart is still saved.", null);
		}
	}

	public async Task<(bool Success, SaleModel? Sale, string? Error, string? StockNotice)> UpdateSaleAsync(int saleId, UpdateSaleRequest request)
	{
		_log.Info("Updating sale {0} locally.", saleId);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var saleRow = await connection.FindAsync<SaleCacheEntry>(saleId);
			if (saleRow is null) return (false, null, "That sale isn't on this device.", null);

			// ── The same checks the server makes ──
			if (request.PaymentMethod != "cash" && request.PaymentMethod != "card") return (false, null, "Payment method must be cash or card.", null);
			if (!MarketFormat.CustomerTypes.Contains(request.CustomerType)) return (false, null, "Invalid customer type.", null);
			// (discount and tip are checked below, once the new subtotal is known: CheckSaleMoney)

			var items = await LoadCachedItemsForSaleAsync(saleId);

			// The new quantity of every line (a line not in the request keeps its quantity)
			var newQuantityByItemId = new Dictionary<int, int>();
			foreach (var item in items)
			{
				newQuantityByItemId[item.Id] = item.Quantity;
			}
			foreach (var pair in request.Quantities)
			{
				if (!int.TryParse(pair.Key, out var itemId) || !newQuantityByItemId.ContainsKey(itemId)) return (false, null, "One of the lines isn't part of this sale.", null);
				if (pair.Value < 1) return (false, null, "Each quantity must be 1 or more. To remove a line, delete the item.", null);
				// F5e: and at most 10,000
				var quantityProblem = FieldLimits.CheckWholeNumber(pair.Value, "Quantity", FieldLimits.SaleQuantityMin, FieldLimits.SaleQuantityMax);
				if (quantityProblem is not null) return (false, null, quantityProblem, null);
				newQuantityByItemId[itemId] = pair.Value;
			}

			decimal newSubtotal = 0;
			foreach (var item in items)
			{
				newSubtotal += item.UnitPriceSnapshot * newQuantityByItemId[item.Id];
			}
			var moneyProblem = CheckSaleMoney(request.DiscountAmount, request.TipAmount, newSubtotal);
			if (moneyProblem is not null) return (false, null, moneyProblem, null);
			if (request.DiscountAmount > newSubtotal) return (false, null, "Discount can't be more than the subtotal.", null);

			// ── Queue first, then change the cache ──
			await _outbox.EnqueueAsync(OutboxOperation.UpdateSale, saleId, request);

			var stockChanges = new Dictionary<int, int>();
			foreach (var item in items)
			{
				var difference = newQuantityByItemId[item.Id] - item.Quantity;   // +2 = sold 2 more, -1 = sold 1 fewer
				if (difference != 0 && item.ProductId is not null)
				{
					stockChanges[item.ProductId.Value] = stockChanges.GetValueOrDefault(item.ProductId.Value) - difference;
				}
				item.Quantity = newQuantityByItemId[item.Id];
				item.LineTotal = item.UnitPriceSnapshot * item.Quantity;
			}

			saleRow.PaymentMethod = request.PaymentMethod;
			saleRow.CustomerType = request.CustomerType;
			saleRow.DiscountAmount = request.DiscountAmount;
			saleRow.TipAmount = request.TipAmount;
			saleRow.Subtotal = newSubtotal;
			saleRow.Total = newSubtotal - request.DiscountAmount + request.TipAmount;

			await connection.RunInTransactionAsync(db =>
			{
				db.Update(saleRow);
				foreach (var item in items) db.Update(item);
			});
			// F3b: check BEFORE the stock changes (same as CreateSaleAsync)
			string? stockNotice = null;
			if (stockChanges.Count > 0)
			{
				stockNotice = await BuildStockNoticeAsync(stockChanges);
				await _products.AdjustCachedStockAsync(stockChanges);
			}

			SalesRefreshed?.Invoke();
			return (true, ToModel(saleRow), null, stockNotice);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "UpdateSaleAsync failed for sale {0}.", saleId);
			return (false, null, "Something went wrong saving the sale. Please try again.", null);
		}
	}

	// F5e: discount and tip must be in range, and the sale's money must fit the server's columns (999,999.99 each).
	// The subtotal and total have their own column, so both are checked. null = fine.
	private static string? CheckSaleMoney(decimal discountAmount, decimal tipAmount, decimal subtotal)
	{
		var problem = FieldLimits.CheckMoney(discountAmount, "Discount", FieldLimits.DiscountTipMin, FieldLimits.DiscountTipMax);
		if (problem is not null) return problem;

		problem = FieldLimits.CheckMoney(tipAmount, "Tip", FieldLimits.DiscountTipMin, FieldLimits.DiscountTipMax);
		if (problem is not null) return problem;

		problem = FieldLimits.CheckMoney(subtotal, "Subtotal", 0m, FieldLimits.SaleTotalMax);
		if (problem is not null) return problem;

		var total = subtotal - discountAmount + tipAmount;
		return FieldLimits.CheckMoney(total, "Total", 0m, FieldLimits.SaleTotalMax);
	}

	// F3b (decision D1): selling more than the stock is allowed (a real sale at the stall is never refused), the stock just
	// stops at 0. But the user should know their count was off, so this builds a sentence naming those products.
	// stockChanges = product id -> change (-3 = 3 sold). Call it BEFORE AdjustCachedStockAsync changes the cache.
	// Returns null when every product had enough stock.
	private async Task<string?> BuildStockNoticeAsync(Dictionary<int, int> stockChanges)
	{
		var names = new List<string>();
		foreach (var product in await _products.GetCachedProductsAsync())
		{
			if (!stockChanges.TryGetValue(product.Id, out var change)) continue;

			var takenOff = -change;   // -3 -> 3 taken off. Stock going UP (change > 0) can never run short.
			if (takenOff > 0 && product.StockQuantity < takenOff)
			{
				names.Add(product.Name);
			}
		}

		if (names.Count == 0) return null;

		_log.Info("Stock was lower than the amount sold for: {0}. Stock stops at 0.", string.Join(", ", names));
		return $"Stock for {string.Join(", ", names)} was lower than the amount sold — check your count.";
	}

	public async Task<(bool Success, string? Error)> DeleteSaleAsync(int saleId)
	{
		_log.Info("Deleting sale {0} locally.", saleId);
		try
		{
			// Review fix: being sent right now? Then wait, or the server saves it anyway and it comes back (see IsBeingSentAsync).
			if (await _outbox.IsBeingSentAsync(OutboxEntityKind.Sale, saleId))
			{
				return (false, "This sale is being sent to the server right now. Try again in a moment.");
			}

			var items = await LoadCachedItemsForSaleAsync(saleId);

			// Anything still queued about this sale (its create, edits) is pointless now.
			await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Sale, saleId);

			// A real (positive) id means the server has it, so the server must be told. A negative id never reached it.
			if (saleId > 0)
			{
				await _outbox.EnqueueAsync(OutboxOperation.DeleteSale, saleId, new { });
			}

			await RemoveSaleFromCacheAndRestoreStockAsync(saleId, items);
			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteSaleAsync failed for sale {0}.", saleId);
			return (false, "Something went wrong deleting the sale. Please try again.");
		}
	}

	public async Task<(bool Success, SaleModel? Sale, string? Error)> RemoveSaleItemAsync(int saleItemId)
	{
		_log.Info("Removing sale item {0} locally.", saleItemId);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var item = await connection.FindAsync<SaleItemCacheEntry>(saleItemId);
			if (item is null) return (false, null, "That item isn't on this device.");
			var saleRow = await connection.FindAsync<SaleCacheEntry>(item.SaleId);
			if (saleRow is null) return (false, null, "That sale isn't on this device.");

			// ── The same checks the server makes ──
			var items = await LoadCachedItemsForSaleAsync(saleRow.Id);
			if (items.Count <= 1) return (false, null, "Can't remove the last item. Delete the whole sale instead.");
			var newSubtotal = saleRow.Subtotal - item.LineTotal;
			if (saleRow.DiscountAmount > newSubtotal) return (false, null, "Removing this item would make the discount bigger than the subtotal. Lower the discount first.");

			// ── Queue first, then change the cache ──
			await _outbox.EnqueueAsync(OutboxOperation.RemoveSaleItem, saleRow.Id, new SaleItemPayload { SaleItemId = saleItemId });

			saleRow.Subtotal = newSubtotal;
			saleRow.Total = newSubtotal - saleRow.DiscountAmount + saleRow.TipAmount;
			await connection.RunInTransactionAsync(db =>
			{
				db.Delete<SaleItemCacheEntry>(saleItemId);
				db.Update(saleRow);
			});

			if (item.ProductId is not null)
			{
				await _products.AdjustCachedStockAsync(new Dictionary<int, int> { { item.ProductId.Value, item.Quantity } });   // back into stock
			}

			SalesRefreshed?.Invoke();
			return (true, ToModel(saleRow), null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "RemoveSaleItemAsync failed for item {0}.", saleItemId);
			return (false, null, "Something went wrong removing the item. Please try again.");
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  CALLED BY THE SYNC ENGINE once the server has answered
	// ═══════════════════════════════════════════════════════════════

	public async Task ReplaceLocalSaleAsync(int localSaleId, SaleWithItemsResponse server, Dictionary<int, int> realIdByLocalItemId)
	{
		var realSaleId = server.Sale.Id;
		var connection = await _localDb.GetConnectionAsync();

		// Is anything else about this sale still queued (an edit, a removed line)? Then the phone's copy is NEWER than
		// the server's answer, so keep the phone's values and only change the ids. "> 1" because the CreateSale row
		// itself is still in the outbox at this point (the engine removes it last).
		var keepPhoneValues = await _outbox.CountForEntityAsync(OutboxEntityKind.Sale, localSaleId) > 1;

		var serverSaleRow = ToCacheEntry(server.Sale);
		var serverItemRows = server.Items.Select(ToCacheEntry).ToList();

		await connection.RunInTransactionAsync(db =>
		{
			if (keepPhoneValues && db.Find<SaleCacheEntry>(localSaleId) is not null)
			{
				db.Execute("UPDATE SaleCache SET Id = ? WHERE Id = ?", realSaleId, localSaleId);
				foreach (var pair in realIdByLocalItemId)
				{
					db.Execute("UPDATE SaleItemCache SET Id = ? WHERE Id = ?", pair.Value, pair.Key);
				}
				db.Execute("UPDATE SaleItemCache SET SaleId = ? WHERE SaleId = ?", realSaleId, localSaleId);
			}
			else
			{
				db.Delete<SaleCacheEntry>(localSaleId);
				db.Execute("DELETE FROM SaleItemCache WHERE SaleId = ?", localSaleId);
				db.InsertOrReplace(serverSaleRow);
				db.Execute("DELETE FROM SaleItemCache WHERE SaleId = ?", realSaleId);   // safe to run twice after a crash
				db.InsertAll(serverItemRows);
			}
		});

		_replacedIds[localSaleId] = realSaleId;   // so a page still showing /sale/-3/edit can jump to the real id
		_log.Info("Sale {0} is now sale {1} on the server.", localSaleId, realSaleId);
		SalesRefreshed?.Invoke();
	}

	public async Task ReconcileSaleAsync(SaleWithItemsResponse server)
	{
		// More changes to this sale still queued? Then the server's copy is already out of date: leave the cache alone.
		if (await _outbox.CountForEntityAsync(OutboxEntityKind.Sale, server.Sale.Id) > 0) return;

		await SaveSaleWithItemsAsync(server);
		SalesRefreshed?.Invoke();
	}

	// ═══════════════════════════════════════════════════════════════
	//  CALLED BY THE SYNC ISSUES PAGE when the user gives up on sales that can't be sent
	// ═══════════════════════════════════════════════════════════════

	// One sale that never reached the server: forget it, its queued rows, and put its stock back.
	public async Task DiscardLocalSaleAsync(int saleId)
	{
		var items = await LoadCachedItemsForSaleAsync(saleId);
		await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Sale, saleId);
		await RemoveSaleFromCacheAndRestoreStockAsync(saleId, items);
		_log.Info("Discarded unsent sale {0}.", saleId);
	}

	public async Task<(int SalesChanged, int SalesDeleted, decimal AmountRemoved)> CountUnsentSalesUsingProductAsync(int productId)
	{
		var salesChanged = 0;
		var salesDeleted = 0;
		decimal amountRemoved = 0;

		foreach (var saleId in await _outbox.FindUnsentSaleIdsUsingProductAsync(productId))
		{
			var items = await LoadCachedItemsForSaleAsync(saleId);
			var hasOtherProducts = false;
			foreach (var item in items)
			{
				if (item.ProductId == productId) amountRemoved += item.LineTotal;
				else hasOtherProducts = true;
			}

			if (hasOtherProducts) salesChanged++;   // the sale stays, without this product
			else salesDeleted++;                    // this product was all it had, so the whole sale goes
		}
		return (salesChanged, salesDeleted, amountRemoved);
	}

	// The product doesn't exist on the server, so it can't be in a sale that's sent there.
	// Each unsent sale that sells it loses JUST that product's line: the rest of the sale stays (so a mis-tap can be
	// fixed by editing the sale). A sale where it was the only product is deleted completely. Stock goes back.
	public async Task DiscardUnsentSalesUsingProductAsync(int productId)
	{
		var connection = await _localDb.GetConnectionAsync();

		foreach (var saleId in await _outbox.FindUnsentSaleIdsUsingProductAsync(productId))
		{
			var items = await LoadCachedItemsForSaleAsync(saleId);

			// Split the lines: this product's lines go, the others stay
			var removedLines = new List<SaleItemCacheEntry>();
			decimal newSubtotal = 0;
			foreach (var item in items)
			{
				if (item.ProductId == productId) removedLines.Add(item);
				else newSubtotal += item.LineTotal;
			}

			// Nothing else in the sale: delete the whole sale (same as discarding it)
			if (removedLines.Count == items.Count)
			{
				await DiscardLocalSaleAsync(saleId);
				continue;
			}

			var saleRow = await connection.FindAsync<SaleCacheEntry>(saleId);
			if (saleRow is null) continue;

			// The discount can't be bigger than what's left
			var newDiscount = Math.Min(saleRow.DiscountAmount, newSubtotal);

			// 1. The queued rows for this sale stop mentioning the product
			var removedLineIds = removedLines.Select(line => line.Id).ToList();
			await _outbox.RemoveProductFromQueuedSaleAsync(saleId, productId, removedLineIds, newDiscount);

			// 2. The cached sale loses those lines and gets its totals worked out again
			saleRow.Subtotal = newSubtotal;
			saleRow.DiscountAmount = newDiscount;
			saleRow.Total = newSubtotal - newDiscount + saleRow.TipAmount;
			await connection.RunInTransactionAsync(db =>
			{
				foreach (var line in removedLines) db.Delete<SaleItemCacheEntry>(line.Id);
				db.Update(saleRow);
			});

			// 3. Their quantities go back into stock
			var stockBack = 0;
			foreach (var line in removedLines) stockBack += line.Quantity;
			await _products.AdjustCachedStockAsync(new Dictionary<int, int> { { productId, stockBack } });

			_log.Info("Took product {0} out of unsent sale {1} ({2} line(s)); the rest of the sale stays.", productId, saleId, removedLines.Count);
		}

		// It can't be sold any more either, so it leaves the cart too
		await connection.DeleteAsync<CartLineCacheEntry>(productId);
		SalesRefreshed?.Invoke();
	}

	public async Task<(int Count, decimal Total)> CountUnsentSalesForMarketAsync(int marketId)
	{
		return await CountSalesAsync(await _outbox.FindUnsentSaleIdsForMarketAsync(marketId));
	}

	public async Task DiscardUnsentSalesForMarketAsync(int marketId)
	{
		foreach (var saleId in await _outbox.FindUnsentSaleIdsForMarketAsync(marketId))
		{
			await DiscardLocalSaleAsync(saleId);
		}
	}

	public int? FindReplacementId(int localId)
	{
		if (_replacedIds.TryGetValue(localId, out var realId)) return realId;
		return null;
	}

	// ═══════════════════════════════════════════════════════════════
	//  HELPERS
	// ═══════════════════════════════════════════════════════════════

	// Deletes a sale + its lines from the cache and puts the lines' quantities back into the product cache's stock.
	private async Task RemoveSaleFromCacheAndRestoreStockAsync(int saleId, List<SaleItemCacheEntry> items)
	{
		var stockChanges = new Dictionary<int, int>();
		foreach (var item in items)
		{
			if (item.ProductId is null) continue;
			stockChanges[item.ProductId.Value] = stockChanges.GetValueOrDefault(item.ProductId.Value) + item.Quantity;
		}

		var connection = await _localDb.GetConnectionAsync();
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<SaleCacheEntry>(saleId);
			db.Execute("DELETE FROM SaleItemCache WHERE SaleId = ?", saleId);
		});

		if (stockChanges.Count > 0) await _products.AdjustCachedStockAsync(stockChanges);
		SalesRefreshed?.Invoke();
	}

	// How many of these sales there are, and their total money (for the "this also deletes N sales ($X)" warning)
	private async Task<(int Count, decimal Total)> CountSalesAsync(List<int> saleIds)
	{
		var connection = await _localDb.GetConnectionAsync();
		decimal total = 0;
		foreach (var saleId in saleIds)
		{
			var sale = await connection.FindAsync<SaleCacheEntry>(saleId);
			if (sale is not null) total += sale.Total;
		}
		return (saleIds.Count, total);
	}

	// Saves one sale and replaces ALL its lines with the ones the server sent back.
	private async Task SaveSaleWithItemsAsync(SaleWithItemsResponse body)
	{
		var connection = await _localDb.GetConnectionAsync();
		var saleRow = ToCacheEntry(body.Sale);
		var itemRows = body.Items.Select(ToCacheEntry).ToList();

		await connection.RunInTransactionAsync(db =>
		{
			db.InsertOrReplace(saleRow);
			db.Execute("DELETE FROM SaleItemCache WHERE SaleId = ?", saleRow.Id);
			db.InsertAll(itemRows);
		});
	}

	private async Task<List<SaleItemCacheEntry>> LoadCachedItemsForSaleAsync(int saleId)
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<SaleItemCacheEntry>().Where(i => i.SaleId == saleId).ToListAsync();
	}

	// A background refresh REPLACES the whole list with the server's copy. It must not run while changes are still
	// queued (the server doesn't have them yet, so the refresh would wipe sales that only exist on the phone).
	// Same rule as ProductService / CategoryService / MarketService. Also not while nobody is signed in.
	private async Task<bool> CanRefreshAsync()
	{
		if (_session.UserId is null) return false;

		var waiting = await _outbox.CountPendingAsync();
		if (waiting > 0)
		{
			_log.Info("Skipping sale refresh: {0} change(s) waiting to be sent.", waiting);
			return false;
		}
		return true;
	}
}
