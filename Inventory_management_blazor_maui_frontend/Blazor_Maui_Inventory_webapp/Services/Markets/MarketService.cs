using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Markets;

// Markets, stock snapshots and expenses.
// Reads come from the cache; writes are saved on the phone and queued in the outbox (see the WRITES section).
//
// Every list is read the same way (copied from CategoryService):
//   1. read the SQLite cache and return it straight away  -> the page shows instantly, even offline
//   2. in the background, ask Django for the real list
//   3. if it's different from what we showed, save it to the cache and fire MarketDataRefreshed
//
// The three lists are written out separately on purpose (no shared generic method),
// so each one reads top to bottom on its own.
public class MarketService : IMarketService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IUserSession _session;          // which user is signed in (whose cache file we use)
	private readonly IAppStateService _appState;     // told which market is running, for the nav bar
	private readonly IOutboxService _outbox;         // where changes wait until they can be sent
	private readonly IProductService _products;      // the cached products, for the stock snapshot at market start

	// Phone-only id -> real id, for markets that synced while the app was open (lets a page on /market/-1 move on)
	private readonly Dictionary<int, int> _replacedIds = new();

	public MarketService(HttpClient http, LogService logService, ILocalDatabaseService localDb,
		IUserSession session, IAppStateService appState, IOutboxService outbox, IProductService products)
	{
		_http = http;
		_log = logService.GetLogger(nameof(MarketService));
		_localDb = localDb;
		_session = session;
		_appState = appState;
		_outbox = outbox;
		_products = products;
	}

	public event Action? MarketDataRefreshed;

	// ═══════════════════════════════════════════════════════════════
	//  MARKETS
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<MarketModel>> GetMarketsAsync()
	{
		var cached = await LoadMarketsFromCacheAsync();
		UpdateActiveMarket(cached);

		_ = RefreshMarketsInBackgroundAsync(cached);   // don't wait for it

		return cached;
	}

	private async Task RefreshMarketsInBackgroundAsync(List<MarketModel> previouslyShown)
	{
		try
		{
			if (!await CanRefreshAsync()) return;   // changes still queued, or nobody signed in

			var response = await _http.GetAsync("markets/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background market refresh got status {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<MarketModel>>();
			if (fresh is null) return;

			UpdateActiveMarket(fresh);   // the server knows best which market is running

			if (CacheCompare.IsSame(fresh, previouslyShown))
			{
				_log.Debug("Background market refresh found no changes.");
				return;
			}

			var connection = await _localDb.GetConnectionAsync();
			var rows = fresh.Select(ToCacheEntry).ToList();
			await connection.RunInTransactionAsync(db =>   // delete + insert together, so a crash can't leave it half empty
			{
				db.DeleteAll<MarketCacheEntry>();
				db.InsertAll(rows);
			});

			_log.Debug("Saved {0} market(s) to the local cache — notifying pages.", rows.Count);
			MarketDataRefreshed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background market refresh couldn't reach the server.");
		}
	}

	private async Task<List<MarketModel>> LoadMarketsFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<MarketCacheEntry>().OrderBy(r => r.Id).ToListAsync();
		_log.Info("Loaded {0} market(s) from the local cache.", rows.Count);
		return rows.Select(ToModel).ToList();
	}

	// Finds the running market (if any) and tells AppState, so the nav bar's "live" pill shows it.
	private void UpdateActiveMarket(List<MarketModel> markets)
	{
		MarketModel? running = null;
		foreach (var market in markets)
		{
			if (market.IsActive)
			{
				running = market;
				break;   // only one market can run at a time
			}
		}

		if (running is null)
		{
			_appState.SetActiveMarket(null, "");
		}
		else
		{
			_appState.SetActiveMarket(running.Id, running.Name);
		}
	}

	private static MarketCacheEntry ToCacheEntry(MarketModel market)
	{
		return new MarketCacheEntry
		{
			Id = market.Id,
			Name = market.Name,
			Notes = market.Notes,
			StartedAt = market.StartedAt,
			EndedAt = market.EndedAt,
			IsActive = market.IsActive,
		};
	}

	private static MarketModel ToModel(MarketCacheEntry row)
	{
		return new MarketModel
		{
			Id = row.Id,
			Name = row.Name,
			Notes = row.Notes,
			StartedAt = AsUtc(row.StartedAt),
			EndedAt = row.EndedAt is null ? null : AsUtc(row.EndedAt.Value),
			IsActive = row.IsActive,
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  STOCK SNAPSHOTS
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<StockSnapshotModel>> GetStockSnapshotsAsync()
	{
		var cached = await LoadStockSnapshotsFromCacheAsync();

		_ = RefreshStockSnapshotsInBackgroundAsync(cached);

		return cached;
	}

	private async Task RefreshStockSnapshotsInBackgroundAsync(List<StockSnapshotModel> previouslyShown)
	{
		try
		{
			if (!await CanRefreshAsync()) return;   // changes still queued, or nobody signed in

			var response = await _http.GetAsync("stock-snapshots/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background stock snapshot refresh got status {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<StockSnapshotModel>>();
			if (fresh is null) return;

			if (CacheCompare.IsSame(fresh, previouslyShown))
			{
				_log.Debug("Background stock snapshot refresh found no changes.");
				return;
			}

			var connection = await _localDb.GetConnectionAsync();
			var rows = fresh.Select(ToCacheEntry).ToList();
			await connection.RunInTransactionAsync(db =>
			{
				db.DeleteAll<StockSnapshotCacheEntry>();
				db.InsertAll(rows);
			});

			_log.Debug("Saved {0} stock snapshot(s) to the local cache — notifying pages.", rows.Count);
			MarketDataRefreshed?.Invoke(); 
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background stock snapshot refresh couldn't reach the server.");
		}
	}

	private async Task<List<StockSnapshotModel>> LoadStockSnapshotsFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<StockSnapshotCacheEntry>().OrderBy(r => r.Id).ToListAsync();
		_log.Info("Loaded {0} stock snapshot(s) from the local cache.", rows.Count);
		return rows.Select(ToModel).ToList();
	}

	private static StockSnapshotCacheEntry ToCacheEntry(StockSnapshotModel snapshot)
	{
		return new StockSnapshotCacheEntry
		{
			Id = snapshot.Id,
			MarketId = snapshot.MarketId,
			ProductId = snapshot.ProductId,
			ProductNameSnapshot = snapshot.ProductNameSnapshot,
			ProductSkuSnapshot = snapshot.ProductSkuSnapshot,
			StockAtStart = snapshot.StockAtStart,
		};
	}

	private static StockSnapshotModel ToModel(StockSnapshotCacheEntry row)
	{
		return new StockSnapshotModel
		{
			Id = row.Id,
			MarketId = row.MarketId,
			ProductId = row.ProductId,
			ProductNameSnapshot = row.ProductNameSnapshot,
			ProductSkuSnapshot = row.ProductSkuSnapshot,
			StockAtStart = row.StockAtStart,
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  EXPENSES
	// ═══════════════════════════════════════════════════════════════

	public async Task<List<MarketExpenseModel>> GetExpensesAsync()
	{
		var cached = await LoadExpensesFromCacheAsync();

		_ = RefreshExpensesInBackgroundAsync(cached);

		return cached;
	}

	private async Task RefreshExpensesInBackgroundAsync(List<MarketExpenseModel> previouslyShown)
	{
		try
		{
			if (!await CanRefreshAsync()) return;   // changes still queued, or nobody signed in

			var response = await _http.GetAsync("market-expenses/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background expense refresh got status {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<MarketExpenseModel>>();
			if (fresh is null) return;

			if (CacheCompare.IsSame(fresh, previouslyShown))
			{
				_log.Debug("Background expense refresh found no changes.");
				return;
			}

			var connection = await _localDb.GetConnectionAsync();
			var rows = fresh.Select(ToCacheEntry).ToList();
			await connection.RunInTransactionAsync(db =>
			{
				db.DeleteAll<MarketExpenseCacheEntry>();
				db.InsertAll(rows);
			});

			_log.Debug("Saved {0} expense(s) to the local cache — notifying pages.", rows.Count);
			MarketDataRefreshed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background expense refresh couldn't reach the server.");
		}
	}

	private async Task<List<MarketExpenseModel>> LoadExpensesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<MarketExpenseCacheEntry>().OrderBy(r => r.Id).ToListAsync();
		_log.Info("Loaded {0} expense(s) from the local cache.", rows.Count);
		return rows.Select(ToModel).ToList();
	}

	private static MarketExpenseCacheEntry ToCacheEntry(MarketExpenseModel expense)
	{
		return new MarketExpenseCacheEntry
		{
			Id = expense.Id,
			MarketId = expense.MarketId,
			Description = expense.Description,
			Amount = expense.Amount,
			CreatedAt = expense.CreatedAt,
		};
	}

	private static MarketExpenseModel ToModel(MarketExpenseCacheEntry row)
	{
		return new MarketExpenseModel
		{
			Id = row.Id,
			MarketId = row.MarketId,
			Description = row.Description,
			Amount = row.Amount,
			CreatedAt = AsUtc(row.CreatedAt),
		};
	}

	// ═══════════════════════════════════════════════════════════════
	//  WRITES — phone first, queued for the server (same pattern as CategoryService / ProductService)
	// ═══════════════════════════════════════════════════════════════
	// Every write:
	//   1. checks the same rules the server checks, so the user hears "no" straight away
	//   2. queues the change in the outbox FIRST (once that row is saved, the change can't be lost)
	//   3. then changes the cache, so the screen shows it straight away (online or not)
	//   4. fires MarketDataRefreshed, so open pages redraw
	// Later the sync engine sends the queued change (MarketSyncSteps) and swaps phone-only ids for real ones.

	public async Task<(bool Success, MarketModel? Market, string? Error)> StartMarketAsync(string name, string notes)
	{
		_log.Info("Starting market \"{0}\" locally.", FieldLimits.ShortForLog(name));
		try
		{
			// F5e: the size limits (FieldLimits), BEFORE anything goes into the cache or the outbox
			var problem = FieldLimits.CheckText(name, "Market name", FieldLimits.MarketNameMin, FieldLimits.MarketNameMax);
			if (problem is not null) return (false, null, problem);
			problem = FieldLimits.CheckText(notes, "Notes", 0, FieldLimits.MarketNotesMax);
			if (problem is not null) return (false, null, problem);

			var cleanName = (name ?? "").Trim();

			var connection = await _localDb.GetConnectionAsync();
			var markets = await connection.Table<MarketCacheEntry>().ToListAsync();

			// Only one market can run at a time (the server refuses a second one)
			foreach (var existing in markets)
			{
				if (existing.IsActive) return (false, null, $"\"{existing.Name}\" is still running. End it before starting a new one.");
			}

			// Phone-only id: one lower than the lowest id we have (never above -1), so it never meets a real id
			var lowest = markets.Count == 0 ? 0 : markets.Min(m => m.Id);
			var localId = Math.Min(lowest, 0) - 1;

			var market = new MarketModel
			{
				Id = localId,
				Name = cleanName,
				Notes = (notes ?? "").Trim(),
				StartedAt = DateTime.UtcNow,
				IsActive = true,
			};

			// Our own stock snapshot, so "% sold" works straight away. When the start reaches the server it
			// takes its own snapshot, and that copy replaces ours (see ReplaceLocalMarketAsync).
			var snapshotRows = await BuildLocalSnapshotsAsync(localId);

			// F3d: StartedAt = when it was started HERE, so a market started offline keeps its real start time on the server
			var startRequest = new StartMarketRequest
			{
				Name = market.Name,
				Notes = market.Notes ?? "",
				StartedAt = market.StartedAt,
			};
			await _outbox.EnqueueAsync(OutboxOperation.StartMarket, localId, startRequest);

			var marketRow = ToCacheEntry(market);
			await connection.RunInTransactionAsync(db =>
			{
				db.Insert(marketRow);
				db.InsertAll(snapshotRows);
			});

			_log.Info("Started market \"{0}\" locally with temporary id {1} ({2} snapshot rows).", market.Name, localId, snapshotRows.Count);
			_appState.SetActiveMarket(market.Id, market.Name);
			MarketDataRefreshed?.Invoke();
			return (true, market, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "StartMarketAsync failed for \"{0}\".", FieldLimits.ShortForLog(name));
			return (false, null, "Something went wrong starting the market. Please try again.");
		}
	}

	public async Task<(bool Success, MarketModel? Market, string? Error)> EndMarketAsync(int marketId)
	{
		_log.Info("Ending market {0} locally.", marketId);
		try
		{
			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<MarketCacheEntry>(marketId);
			if (row is null) return (false, null, "That market isn't on this device.");
			if (!row.IsActive) return (false, null, "This market has already ended.");

			await _outbox.EnqueueAsync(OutboxOperation.EndMarket, marketId, new { });   // no payload needed

			row.IsActive = false;
			row.EndedAt = DateTime.UtcNow;
			await connection.UpdateAsync(row);

			_appState.SetActiveMarket(null, "");
			MarketDataRefreshed?.Invoke();
			return (true, ToModel(row), null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "EndMarketAsync failed for market {0}.", marketId);
			return (false, null, "Something went wrong ending the market. Please try again.");
		}
	}

	public async Task<(bool Success, MarketModel? Market, string? Error)> SaveNotesAsync(int marketId, string notes)
	{
		_log.Info("Saving notes for market {0} locally.", marketId);
		try
		{
			// F5e: the size limit, BEFORE anything goes into the cache or the outbox
			var problem = FieldLimits.CheckText(notes, "Notes", 0, FieldLimits.MarketNotesMax);
			if (problem is not null) return (false, null, problem);

			var connection = await _localDb.GetConnectionAsync();
			var row = await connection.FindAsync<MarketCacheEntry>(marketId);
			if (row is null) return (false, null, "That market isn't on this device.");

			var cleanNotes = (notes ?? "").Trim();
			await _outbox.EnqueueAsync(OutboxOperation.UpdateMarketNotes, marketId, new SaveNotesRequest { Notes = cleanNotes });

			row.Notes = cleanNotes;
			await connection.UpdateAsync(row);

			MarketDataRefreshed?.Invoke();
			return (true, ToModel(row), null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "SaveNotesAsync failed for market {0}.", marketId);
			return (false, null, "Something went wrong saving the notes. Please try again.");
		}
	}

	public async Task<(bool Success, MarketExpenseModel? Expense, string? Error)> AddExpenseAsync(int marketId, string description, decimal amount)
	{
		_log.Info("Adding expense \"{0}\" ({1}) to market {2} locally.", FieldLimits.ShortForLog(description), amount, marketId);
		try
		{
			// F5e: the size limits (FieldLimits), BEFORE anything goes into the cache or the outbox
			var problem = FieldLimits.CheckText(description, "Description", FieldLimits.ExpenseDescriptionMin, FieldLimits.ExpenseDescriptionMax);
			if (problem is not null) return (false, null, problem);
			problem = FieldLimits.CheckMoney(amount, "Amount", FieldLimits.ExpenseAmountMin, FieldLimits.ExpenseAmountMax);
			if (problem is not null) return (false, null, problem);

			var cleanDescription = (description ?? "").Trim();

			var connection = await _localDb.GetConnectionAsync();
			if (await connection.FindAsync<MarketCacheEntry>(marketId) is null) return (false, null, "That market isn't on this device.");

			var expenses = await connection.Table<MarketExpenseCacheEntry>().ToListAsync();
			var lowest = expenses.Count == 0 ? 0 : expenses.Min(e => e.Id);
			var localId = Math.Min(lowest, 0) - 1;

			var expense = new MarketExpenseModel
			{
				Id = localId,
				MarketId = marketId,   // may itself be a phone-only (negative) market: the id swap fixes both later
				Description = cleanDescription,
				Amount = Math.Round(amount, 2),
				CreatedAt = DateTime.UtcNow,
			};

			var request = new CreateExpenseRequest { MarketId = marketId, Description = expense.Description, Amount = expense.Amount };
			await _outbox.EnqueueAsync(OutboxOperation.CreateExpense, localId, request);
			await connection.InsertAsync(ToCacheEntry(expense));

			MarketDataRefreshed?.Invoke();
			return (true, expense, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "AddExpenseAsync failed for market {0}.", marketId);
			return (false, null, "Something went wrong adding the expense. Please try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteExpenseAsync(int expenseId)
	{
		_log.Info("Deleting expense {0} locally.", expenseId);
		try
		{
			// Anything still queued about this expense (its create) is pointless now.
			await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Expense, expenseId);

			// A real (positive) id means the server has it, so the server must be told. A negative id never reached it.
			if (expenseId > 0)
			{
				await _outbox.EnqueueAsync(OutboxOperation.DeleteExpense, expenseId, new { });
			}

			var connection = await _localDb.GetConnectionAsync();
			await connection.DeleteAsync<MarketExpenseCacheEntry>(expenseId);

			MarketDataRefreshed?.Invoke();
			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteExpenseAsync failed for expense {0}.", expenseId);
			return (false, "Something went wrong deleting the expense. Please try again.");
		}
	}

	// One snapshot row per product that isn't discontinued (the same rule the server uses), with phone-only ids.
	private async Task<List<StockSnapshotCacheEntry>> BuildLocalSnapshotsAsync(int marketId)
	{
		var connection = await _localDb.GetConnectionAsync();
		var existing = await connection.Table<StockSnapshotCacheEntry>().ToListAsync();
		var nextId = Math.Min(existing.Count == 0 ? 0 : existing.Min(s => s.Id), 0) - 1;

		var rows = new List<StockSnapshotCacheEntry>();
		foreach (var product in await _products.GetCachedProductsAsync())
		{
			if (product.Discontinued) continue;

			rows.Add(new StockSnapshotCacheEntry
			{
				Id = nextId,
				MarketId = marketId,
				ProductId = product.Id,
				ProductNameSnapshot = product.Name,
				ProductSkuSnapshot = product.Sku,
				StockAtStart = product.StockQuantity,
			});
			nextId--;
		}
		return rows;
	}

	// ═══════════════════════════════════════════════════════════════
	//  CALLED BY THE SYNC ENGINE once the server has answered (same idea as ProductService.ReplaceLocalProductAsync)
	// ═══════════════════════════════════════════════════════════════

	public async Task ReplaceLocalMarketAsync(int localId, StartMarketResponse server)
	{
		var realId = server.Market.Id;
		var connection = await _localDb.GetConnectionAsync();

		// Is anything else about this market still queued (notes, End)? Then the phone's copy is NEWER than the
		// server's answer, so keep the phone's values and only change the id. "> 1" because the StartMarket row
		// itself is still in the outbox at this point (the engine removes it last).
		var keepPhoneValues = await _outbox.CountForEntityAsync(OutboxEntityKind.Market, localId) > 1;

		var serverRow = ToCacheEntry(server.Market);
		var snapshotRows = server.StockSnapshots.Select(ToCacheEntry).ToList();

		// One transaction, so a crash can never leave half the rows on the old id
		await connection.RunInTransactionAsync(db =>
		{
			var phoneRow = db.Find<MarketCacheEntry>(localId);
			db.Delete<MarketCacheEntry>(localId);

			if (phoneRow is not null && keepPhoneValues)
			{
				phoneRow.Id = realId;
				db.InsertOrReplace(phoneRow);
			}
			else
			{
				db.InsertOrReplace(serverRow);
			}

			// Everything that points at the market follows it to the real id
			db.Execute("UPDATE SaleCache SET MarketId = ? WHERE MarketId = ?", realId, localId);
			db.Execute("UPDATE MarketExpenseCache SET MarketId = ? WHERE MarketId = ?", realId, localId);

			// Our snapshot was only a stand-in: the server's real one replaces it
			db.Execute("DELETE FROM StockSnapshotCache WHERE MarketId = ?", localId);
			foreach (var row in snapshotRows) db.InsertOrReplace(row);
		});

		_replacedIds[localId] = realId;   // so a page still showing /market/-1 can jump to the real id
		if (_appState.ActiveMarketId == localId) _appState.SetActiveMarket(realId, server.Market.Name);

		_log.Info("Market {0} is now market {1} on the server.", localId, realId);
		MarketDataRefreshed?.Invoke();
	}

	public async Task ReplaceLocalExpenseAsync(int localId, MarketExpenseModel server)
	{
		var connection = await _localDb.GetConnectionAsync();
		var serverRow = ToCacheEntry(server);
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<MarketExpenseCacheEntry>(localId);
			db.InsertOrReplace(serverRow);
		});

		_log.Info("Expense {0} is now expense {1} on the server.", localId, server.Id);
		MarketDataRefreshed?.Invoke();
	}

	public async Task ReconcileMarketAsync(MarketModel server)
	{
		// More changes to this market still queued? Then the server's copy is already out of date: leave the cache alone.
		if (await _outbox.CountForEntityAsync(OutboxEntityKind.Market, server.Id) > 0) return;

		var connection = await _localDb.GetConnectionAsync();
		await connection.InsertOrReplaceAsync(ToCacheEntry(server));
		MarketDataRefreshed?.Invoke();
	}

	// ═══════════════════════════════════════════════════════════════
	//  CALLED BY THE SYNC ISSUES PAGE when the user discards a stuck create
	// ═══════════════════════════════════════════════════════════════

	public async Task DiscardLocalMarketAsync(int marketId)
	{
		var connection = await _localDb.GetConnectionAsync();

		// Its expenses only exist on the phone too: forget their queued rows
		var expenses = await connection.Table<MarketExpenseCacheEntry>().Where(e => e.MarketId == marketId).ToListAsync();
		foreach (var expense in expenses)
		{
			await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Expense, expense.Id);
		}

		// ...and the market's own rows (its start, notes, End)
		await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Market, marketId);

		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<MarketCacheEntry>(marketId);
			db.Execute("DELETE FROM MarketExpenseCache WHERE MarketId = ?", marketId);
			db.Execute("DELETE FROM StockSnapshotCache WHERE MarketId = ?", marketId);
		});

		if (_appState.ActiveMarketId == marketId) _appState.SetActiveMarket(null, "");
		_log.Info("Discarded phone-only market {0}.", marketId);
		MarketDataRefreshed?.Invoke();
	}

	public async Task DiscardLocalExpenseAsync(int expenseId)
	{
		await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Expense, expenseId);
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAsync<MarketExpenseCacheEntry>(expenseId);
		MarketDataRefreshed?.Invoke();
	}

	public int? FindReplacementId(int localId)
	{
		if (_replacedIds.TryGetValue(localId, out var realId)) return realId;
		return null;
	}

	// A background refresh REPLACES a whole list with the server's copy. It must not run while changes are still
	// queued: the server doesn't have them yet, so the refresh would wipe markets / expenses that only exist on the
	// phone, and undo changes not sent yet. Same rule as ProductService and CategoryService.
	// Also not while nobody is signed in (we wouldn't know whose cache file to save into).
	private async Task<bool> CanRefreshAsync()
	{
		if (_session.UserId is null) return false;

		var waiting = await _outbox.CountPendingAsync();
		if (waiting > 0)
		{
			_log.Info("Skipping market refresh: {0} change(s) waiting to be sent.", waiting);
			return false;
		}
		return true;
	}

	// ═══════════════════════════════════════════════════════════════
	//  SHARED
	// ═══════════════════════════════════════════════════════════════

	// SQLite forgets that a saved date was UTC. Mark it as UTC again, so .ToLocalTime() on a page gives the right hour.
	private static DateTime AsUtc(DateTime value)
	{
		return DateTime.SpecifyKind(value, DateTimeKind.Utc);
	}
}
