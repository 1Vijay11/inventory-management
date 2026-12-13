using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class OutboxService : IOutboxService
{
	private readonly ILocalDatabaseService _localDb;
	private readonly Logger _log;
	public event Action? Changed;
	public OutboxService(ILocalDatabaseService localDb, LogService logService)
	{
		_localDb = localDb;
		_log = logService.GetLogger(nameof(OutboxService));
	}
	// TPAyLoad alows it to tryurn differnet payloads regardless of stock change product edit etc all return slightly different - however the actual callss will retunr in the form OutboxEntry
	public async Task<OutboxEntry> EnqueueAsync<TPayload>(OutboxOperation operation, int entityId, TPayload payload)
	{
		var entry = new OutboxEntry
		{
			Operation = operation,
			EntityId = entityId,
			PayloadJson = JsonSerializer.Serialize(payload),   // object -> JSON text
			Status = OutboxStatus.Pending,
			IdempotencyKey = Guid.NewGuid().ToString(),        // unique key, created once, kept for retries
			CreatedAt = DateTime.UtcNow,
		};

		var connection = await _localDb.GetConnectionAsync();
		await connection.InsertAsync(entry);   // after this, entry.Id holds the new row's number

		_log.Info("Queued outbox entry {0}: {1} for {2}.", entry.Id, operation, entityId);
		return entry;
	}

	public async Task<List<OutboxEntry>> GetPendingAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Pending)
			.OrderBy(e => e.Id)   // oldest first
			.ToListAsync();
	}

	public async Task<int> CountPendingAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>().CountAsync();
	}

	public async Task<OutboxEntry?> GetNextPendingAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var pending = await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Pending)
			.OrderBy(e => e.Id)               // oldest first = the order the user tapped
			.ToListAsync();

		// F4: skip rows that are still waiting after a server error. Checked here in C# instead of inside the
		// query, because the outbox is tiny and a plain loop is easier to read than a nullable-date query.
		foreach (var entry in pending)
		{
			if (!IsWaitingAfterServerError(entry)) return entry;
		}
		return null;   // nothing to send right now (empty, or everything is waiting)
	}

	// F4: "waiting" = still Pending, but a server error told it to wait and that time hasn't come yet.
	private static bool IsWaitingAfterServerError(OutboxEntry entry)
	{
		if (entry.Status != OutboxStatus.Pending) return false;
		if (entry.NextAttemptAt is null) return false;
		return entry.NextAttemptAt.Value > DateTime.UtcNow;
	}

	public async Task SaveAsync(OutboxEntry entry)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.UpdateAsync(entry);
		Changed?.Invoke();      // without this, a row turning Failed never reaches the badge

	}

	public async Task RemoveAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAsync<OutboxEntry>(id);
	}

	public async Task<int> CountForEntityAsync(OutboxOperation operation, int entityId)
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Operation == operation && e.EntityId == entityId)
			.CountAsync();
	}

	public async Task ResetInFlightAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var stuck = await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.InFlight)
			.ToListAsync();
		foreach (var entry in stuck)
		{
			entry.Status = OutboxStatus.Pending;   // the app died mid-send, so try again
			await connection.UpdateAsync(entry);
		}
	}

	public async Task<int> CountFailedAsync() // amount of times we have a failed atempt 
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Failed)
			.CountAsync();
	}

	public async Task<List<OutboxEntry>> GetFailedAsync() // get all failed rows ordered by id - oldest to newest
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Failed)
			.OrderBy(e => e.Id)
			.ToListAsync();
	}

	public async Task RetryAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var entry = await connection.FindAsync<OutboxEntry>(id);
		if (entry is null) return;

		entry.Status = OutboxStatus.Pending;    // the engine will pick it up on the next tick
		entry.LastError = null;
		entry.IsGoneOnServer = false;           // give it a fair try: if the server still says 404, the engine sets it again
		entry.ServerErrorCount = 0;             // F4: the user asked for a fresh try, so it gets 5 server errors again
		entry.UnreadableReplyCount = 0;         // B-23: and 5 unreadable replies again
		entry.NextAttemptAt = null;             // F4: and goes on the next tick, not after a wait
		await connection.UpdateAsync(entry);
		Changed?.Invoke();                      // tell listeners (the badge) something changed
	}

	// F4: the sync engine decided the server was down when this row got its server error, so that error shouldn't
	// count against the change. Takes it back: one error less, Pending again (even if that error had just made it
	// Failed), and no wait, so it is first in line when the engine's pause is over.
	// Reads the row fresh from the database instead of using the engine's copy: the user may have edited the
	// change since (e.g. a queued product losing a deleted category), and saving an old copy would undo that.
	public async Task UndoServerErrorAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var entry = await connection.FindAsync<OutboxEntry>(id);
		if (entry is null) return;                      // removed meanwhile (e.g. its product was discarded): nothing to undo

		if (entry.ServerErrorCount > 0) entry.ServerErrorCount--;
		entry.Status = OutboxStatus.Pending;
		entry.NextAttemptAt = null;
		entry.LastError = "The server is having problems. Will retry.";
		await connection.UpdateAsync(entry);
		Changed?.Invoke();                              // it may have just left the Failed list (the badge)
	}

	// ---------- Product wrappers: kept so existing callers keep working, they just use the generic methods below ----------

	public Task ReplaceProductIdAsync(int oldId, int newId)
		=> ReplaceEntityIdAsync(OutboxEntityKind.Product, oldId, newId);

	public Task RemoveProductEntriesAsync(int productId)
		=> RemoveEntityAndReferencesAsync(OutboxEntityKind.Product, productId);

	// Now also true for Blocked creates: a create that is waiting on a failed category is just as "not on the server" as a failed one.
	public Task<bool> HasFailedCreateAsync(int productId)
		=> HasStuckCreateAsync(OutboxEntityKind.Product, productId);

	public async Task<int> CountForProductAsync(int productId)
	{
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Product, productId);
		return rows.Count;
	}

	// ---------- Generic methods (any entity kind) ----------

	public async Task ReplaceEntityIdAsync(OutboxEntityKind kind, int oldId, int newId)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<OutboxEntry>().ToListAsync();   // the outbox is tiny, so look at every row
		var touched = 0;

		foreach (var row in rows)
		{
			var changed = false;

			// (a) rows ABOUT this entity: they were queued under the phone-only id, point them at the real one.
			if (OutboxOperationInfo.KindOf(row.Operation) == kind && row.EntityId == oldId)
			{
				row.EntityId = newId;
				changed = true;
			}

			// (b) product rows whose JSON mentions this category / sub category.
			if (kind != OutboxEntityKind.Product && RewriteProductPayload(row, kind, oldId, newId))
			{
				changed = true;
			}

			// (c) market rows whose JSON mentions this market (expense / sale) or this product (sale lines).
			if (RewriteMarketPayload(row, kind, oldId, newId))
			{
				changed = true;
			}

			if (!changed) continue;

			if (row.Status == OutboxStatus.Blocked) row.Status = OutboxStatus.Pending;   // what it was waiting for now exists
			await connection.UpdateAsync(row);
			touched++;
		}

		_log.Info("Outbox: {0} id {1} became {2}, updated {3} row(s).", kind, oldId, newId, touched);
		Changed?.Invoke();
	}

	// B-23 (DATA-1 review): reads a queued change's JSON, or null if it can't be read (e.g. saved by an older app version in a
	// different shape, like a number SKU). Every caller already treats null as "nothing to look at", so a bad row can't crash
	// the dependency checks or id swaps (which stalled the whole queue). SyncEngine's BuildRequest then marks it Failed.
	internal static T? ReadPayloadOrNull<T>(string json) where T : class
	{
		try
		{
			return JsonSerializer.Deserialize<T>(json);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public async Task RemoveEntityAndReferencesAsync(OutboxEntityKind kind, int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<OutboxEntry>().ToListAsync();
		var touched = 0;

		foreach (var row in rows)
		{
			// (a) the entity's own rows are simply deleted
			if (OutboxOperationInfo.KindOf(row.Operation) == kind && row.EntityId == id)
			{
				await connection.DeleteAsync<OutboxEntry>(row.Id);
				touched++;
				continue;
			}

			// (b) products that mention it lose the reference (null = "take it out") and may go ahead
			if (kind != OutboxEntityKind.Product && RewriteProductPayload(row, kind, id, null))
			{
				if (row.Status == OutboxStatus.Blocked) row.Status = OutboxStatus.Pending;
				await connection.UpdateAsync(row);
				touched++;
			}
		}

		_log.Info("Outbox: removed {0} id {1}, touched {2} row(s).", kind, id, touched);
		Changed?.Invoke();
	}

	public async Task<bool> HasStuckCreateAsync(OutboxEntityKind kind, int id)
	{
		var rows = await GetEntityEntriesAsync(kind, id);   // every row about this thing (the kind is already checked)

		// SQLite can't run our helper methods, so the create + "stuck" checks happen here in C#.
		foreach (var row in rows)
		{
			if (OutboxOperationInfo.IsCreate(row.Operation) && IsStuck(row)) return true;
		}
		return false;
	}

	// F4: "stuck" = this row isn't going to the server right now, so anything that needs it must wait:
	//   Failed  - the server said no, waiting for the user (Sync Issues)
	//   Blocked - itself waiting on another stuck row
	//   waiting after a server error - will be retried later by itself. Before F4 this couldn't happen (a server
	//             error stopped the whole round), so nothing could overtake it. Now the round carries on, so the
	//             rows that need it have to be told to wait, or they'd be sent with a phone-only id and be refused.
	private static bool IsStuck(OutboxEntry row)
	{
		if (row.Status == OutboxStatus.Failed) return true;
		if (row.Status == OutboxStatus.Blocked) return true;
		return IsWaitingAfterServerError(row);
	}

	// F4: is an EARLIER row about the same thing waiting after a server error? Then this row waits too, so the
	// changes to one thing still reach the server in the order the user made them. Without this, "rename to A"
	// (waiting) then "rename to B" (sent) would end with A on the server once A is retried.
	public async Task<bool> HasEarlierWaitingRowAsync(OutboxEntry entry)
	{
		var kind = OutboxOperationInfo.KindOf(entry.Operation);
		var rows = await GetEntityEntriesAsync(kind, entry.EntityId);

		foreach (var row in rows)
		{
			if (row.Id >= entry.Id) continue;                     // only rows tapped BEFORE this one
			if (IsWaitingAfterServerError(row)) return true;
		}
		return false;
	}

	public async Task<bool> HasStuckDependencyAsync(OutboxEntry entry)
	{
		// Market rows have their own rules (see below)
		switch (entry.Operation)
		{
			case OutboxOperation.CreateSale:
				return await SaleHasStuckDependencyAsync(entry);
			case OutboxOperation.CreateExpense:
				return await ExpenseHasStuckDependencyAsync(entry);
			case OutboxOperation.EndMarket:
				return await HasEarlierRowAsync(entry, OutboxOperation.CreateSale, entry.EntityId);
			case OutboxOperation.StartMarket:
				return await HasEarlierRowAsync(entry, OutboxOperation.EndMarket, null);
		}

		if (entry.Operation != OutboxOperation.CreateProduct && entry.Operation != OutboxOperation.UpdateProduct) return false;

		var payload = ReadPayloadOrNull<CreateProductRequest>(entry.PayloadJson);
		if (payload is null) return false;

		// Only negative ids are phone-only, positive ones already exist on the server.
		foreach (var categoryId in payload.Categories.Where(id => id < 0))
		{
			if (await HasStuckCreateAsync(OutboxEntityKind.Category, categoryId)) return true;
		}

		if (payload.SubCategory is int subId && subId < 0)
		{
			if (await HasStuckCreateAsync(OutboxEntityKind.SubCategory, subId)) return true;
		}

		return false;
	}

	// Review fix (2026-12-12): true when one of this thing's rows is being sent this very moment (InFlight).
	// Deleting it then would race the sync engine: the row is removed here, but the server still saves the thing, and the
	// reply puts it back in the cache (a deleted sale came back). The delete pages ask the user to try again in a moment.
	public async Task<bool> IsBeingSentAsync(OutboxEntityKind kind, int id)
	{
		var rows = await GetEntityEntriesAsync(kind, id);
		foreach (var row in rows)
		{
			if (row.Status == OutboxStatus.InFlight) return true;
		}
		return false;
	}

	public async Task<int> CountForEntityAsync(OutboxEntityKind kind, int id)
	{
		var rows = await GetEntityEntriesAsync(kind, id);
		return rows.Count;
	}

	public async Task<List<OutboxEntry>> RemoveProductEntriesByOperationAsync(int productId, params OutboxOperation[] operations)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Product, productId);

		// InFlight = being sent this very moment, deleting it now would race with the sync engine, so leave it.
		var toRemove = rows.Where(r => operations.Contains(r.Operation) && r.Status != OutboxStatus.InFlight).ToList();

		foreach (var row in toRemove)
		{
			await connection.DeleteAsync<OutboxEntry>(row.Id);
		}

		_log.Info("Outbox: removed {0} {1} row(s) for product {2}.", toRemove.Count, string.Join("/", operations), productId);
		Changed?.Invoke();
		return toRemove;
	}

	public async Task<List<OutboxEntry>> RemoveProductEntriesWhereAsync(int productId, Func<OutboxEntry, bool> shouldRemove)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Product, productId);

		// Never the row being sent right now (InFlight), it would race with the sync engine.
		var toRemove = rows.Where(r => r.Status != OutboxStatus.InFlight && shouldRemove(r)).ToList();

		foreach (var row in toRemove)
		{
			await connection.DeleteAsync<OutboxEntry>(row.Id);
		}

		_log.Info("Outbox: removed {0} matching row(s) for product {1}.", toRemove.Count, productId);
		Changed?.Invoke();
		return toRemove;
	}

	// ═══════════════════════════════════════════════════════════════
	//  MARKET MODE (step M9)
	// ═══════════════════════════════════════════════════════════════

	public async Task UnblockAllAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var blocked = await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Blocked)
			.ToListAsync();

		foreach (var row in blocked)
		{
			row.Status = OutboxStatus.Pending;   // the engine checks it again; if it's still waiting it goes straight back to Blocked
			await connection.UpdateAsync(row);
		}
	}

	public async Task<int> CountBlockedAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Blocked)
			.CountAsync();
	}

	public async Task<bool> HasGoneRowAsync(OutboxEntityKind kind, int id, int exceptEntryId)
	{
		var rows = await GetEntityEntriesAsync(kind, id);
		return rows.Any(r => r.Id != exceptEntryId && r.IsGoneOnServer);
	}

	public async Task ReplaceSaleItemIdsAsync(int saleId, Dictionary<int, int> realIdByLocalId)
	{
		if (realIdByLocalId.Count == 0) return;

		var connection = await _localDb.GetConnectionAsync();
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Sale, saleId);   // every queued row about this sale

		foreach (var row in rows)
		{
			var changed = false;

			if (row.Operation == OutboxOperation.UpdateSale)
			{
				// The quantities are keyed by line id (as text). Build a new dictionary with the real ids as keys.
				var request = ReadPayloadOrNull<UpdateSaleRequest>(row.PayloadJson);
				if (request is null) continue;

				var newQuantities = new Dictionary<string, int>();
				foreach (var pair in request.Quantities)
				{
					var key = pair.Key;
					if (int.TryParse(pair.Key, out var lineId) && realIdByLocalId.TryGetValue(lineId, out var realLineId))
					{
						key = realLineId.ToString();
						changed = true;
					}
					newQuantities[key] = pair.Value;
				}
				request.Quantities = newQuantities;
				if (changed) row.PayloadJson = JsonSerializer.Serialize(request);
			}
			else if (row.Operation == OutboxOperation.RemoveSaleItem)
			{
				var payload = ReadPayloadOrNull<SaleItemPayload>(row.PayloadJson);
				if (payload is not null && realIdByLocalId.TryGetValue(payload.SaleItemId, out var realLineId))
				{
					payload.SaleItemId = realLineId;
					row.PayloadJson = JsonSerializer.Serialize(payload);
					changed = true;
				}
			}

			if (changed) await connection.UpdateAsync(row);
		}

		_log.Info("Outbox: sale {0} — pointed queued edits at {1} real line id(s).", saleId, realIdByLocalId.Count);
		Changed?.Invoke();
	}

	public async Task<bool> HasQueuedSaleChangesAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var count = await connection.Table<OutboxEntry>()
			.Where(e => e.Operation == OutboxOperation.CreateSale
				|| e.Operation == OutboxOperation.UpdateSale
				|| e.Operation == OutboxOperation.DeleteSale
				|| e.Operation == OutboxOperation.RemoveSaleItem)
			.CountAsync();
		return count > 0;
	}

	public async Task RemoveProductFromQueuedSaleAsync(int saleId, int productId, List<int> lineIds, decimal maxDiscount)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Sale, saleId);   // every queued row about this sale

		foreach (var row in rows)
		{
			if (row.Operation == OutboxOperation.CreateSale)
			{
				var payload = ReadPayloadOrNull<SalePayload>(row.PayloadJson);
				if (payload is null) continue;

				// Walk backwards so removing an item doesn't skip the next one.
				// Items[i] and LocalItemIds[i] belong together, so both lose position i.
				for (var i = payload.Request.Items.Count - 1; i >= 0; i--)
				{
					if (payload.Request.Items[i].ProductId != productId) continue;
					payload.Request.Items.RemoveAt(i);
					if (i < payload.LocalItemIds.Count) payload.LocalItemIds.RemoveAt(i);
				}
				payload.Request.DiscountAmount = Math.Min(payload.Request.DiscountAmount, maxDiscount);

				row.PayloadJson = JsonSerializer.Serialize(payload);
				await connection.UpdateAsync(row);
			}
			else if (row.Operation == OutboxOperation.UpdateSale)
			{
				var request = ReadPayloadOrNull<UpdateSaleRequest>(row.PayloadJson);
				if (request is null) continue;

				foreach (var lineId in lineIds)
				{
					request.Quantities.Remove(lineId.ToString());   // that line won't exist any more
				}
				request.DiscountAmount = Math.Min(request.DiscountAmount, maxDiscount);

				row.PayloadJson = JsonSerializer.Serialize(request);
				await connection.UpdateAsync(row);
			}
			else if (row.Operation == OutboxOperation.RemoveSaleItem)
			{
				var payload = ReadPayloadOrNull<SaleItemPayload>(row.PayloadJson);
				if (payload is not null && lineIds.Contains(payload.SaleItemId))
				{
					await connection.DeleteAsync<OutboxEntry>(row.Id);   // removing a line that's already gone: nothing left to do
				}
			}
		}

		_log.Info("Outbox: took product {0} out of unsent sale {1}.", productId, saleId);
		Changed?.Invoke();
	}

	public async Task<List<int>> FindUnsentSaleIdsForMarketAsync(int marketId)
	{
		var result = new List<int>();
		foreach (var row in await GetRowsAsync(OutboxOperation.CreateSale))
		{
			var payload = ReadPayloadOrNull<SalePayload>(row.PayloadJson);
			if (payload is not null && payload.Request.MarketId == marketId) result.Add(row.EntityId);
		}
		return result;
	}

	public async Task<List<int>> FindUnsentSaleIdsUsingProductAsync(int productId)
	{
		var result = new List<int>();
		foreach (var row in await GetRowsAsync(OutboxOperation.CreateSale))
		{
			var payload = ReadPayloadOrNull<SalePayload>(row.PayloadJson);
			if (payload is null) continue;

			foreach (var line in payload.Request.Items)
			{
				if (line.ProductId == productId)
				{
					result.Add(row.EntityId);
					break;
				}
			}
		}
		return result;
	}

	// ---- the market blocking rules (called from HasStuckDependencyAsync) ----

	// A sale waits while its market, or ANY product it sells, has a problem.
	private async Task<bool> SaleHasStuckDependencyAsync(OutboxEntry entry)
	{
		var payload = ReadPayloadOrNull<SalePayload>(entry.PayloadJson);
		if (payload is null) return false;

		// The market only exists on the phone and its create is stuck -> the server has nowhere to put this sale
		if (payload.Request.MarketId < 0 && await HasStuckCreateAsync(OutboxEntityKind.Market, payload.Request.MarketId)) return true;

		foreach (var line in payload.Request.Items)
		{
			if (await HasProductProblemAsync(line.ProductId)) return true;
		}
		return false;
	}

	// An expense waits while its phone-only market's create is stuck.
	private async Task<bool> ExpenseHasStuckDependencyAsync(OutboxEntry entry)
	{
		var payload = ReadPayloadOrNull<CreateExpenseRequest>(entry.PayloadJson);
		if (payload is null) return false;
		return payload.MarketId < 0 && await HasStuckCreateAsync(OutboxEntityKind.Market, payload.MarketId);
	}

	// "Does this product have a problem?" = any of its rows is stuck (Failed, Blocked, or waiting after a server error). That covers:
	//   - its create was rejected or is itself waiting (it doesn't exist on the server yet)
	//   - the server said 404 (it was deleted somewhere else, IsGoneOnServer)
	//   - any other rejected change to it
	//   - F4: one of its changes got a server error and will be retried later
	// Until that's sorted (sent, Retry or Discard), every sale that sells this product waits.
	private async Task<bool> HasProductProblemAsync(int productId)
	{
		var rows = await GetEntityEntriesAsync(OutboxEntityKind.Product, productId);
		foreach (var row in rows)
		{
			if (IsStuck(row)) return true;
		}
		return false;
	}

	// Is there a row of this operation queued BEFORE this entry (smaller Id = tapped earlier)?
	// marketId: only count rows for this market (null = any market).
	//   EndMarket waits for earlier sales of the same market: the server refuses sales on an ended market,
	//              so ending first would make those sales impossible.
	//   StartMarket waits for any earlier EndMarket: the server allows only one running market,
	//              so starting first would be refused.
	// Normally the earlier rows are simply sent first (oldest first). This only matters when they are
	// Failed or Blocked: then this entry has to wait with them.
	private async Task<bool> HasEarlierRowAsync(OutboxEntry entry, OutboxOperation operation, int? marketId)
	{
		foreach (var row in await GetRowsAsync(operation))
		{
			if (row.Id >= entry.Id) continue;
			if (marketId is null) return true;

			if (operation == OutboxOperation.CreateSale)
			{
				var payload = ReadPayloadOrNull<SalePayload>(row.PayloadJson);
				if (payload is not null && payload.Request.MarketId == marketId) return true;
			}
		}
		return false;
	}

	// Every row of one operation, oldest first
	private async Task<List<OutboxEntry>> GetRowsAsync(OutboxOperation operation)
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Operation == operation)
			.OrderBy(e => e.Id)
			.ToListAsync();
	}

	// Edits the market / product ids INSIDE queued expense and sale JSON when a phone-only id becomes real.
	// Returns true if the row's JSON was changed (the caller saves it).
	private static bool RewriteMarketPayload(OutboxEntry row, OutboxEntityKind kind, int oldId, int newId)
	{
		if (row.Operation == OutboxOperation.CreateExpense && kind == OutboxEntityKind.Market)
		{
			var expense = ReadPayloadOrNull<CreateExpenseRequest>(row.PayloadJson);
			if (expense is null || expense.MarketId != oldId) return false;

			expense.MarketId = newId;
			row.PayloadJson = JsonSerializer.Serialize(expense);
			return true;
		}

		if (row.Operation == OutboxOperation.CreateSale && (kind == OutboxEntityKind.Market || kind == OutboxEntityKind.Product))
		{
			var sale = ReadPayloadOrNull<SalePayload>(row.PayloadJson);
			if (sale is null) return false;

			var changed = false;
			if (kind == OutboxEntityKind.Market && sale.Request.MarketId == oldId)
			{
				sale.Request.MarketId = newId;
				changed = true;
			}
			if (kind == OutboxEntityKind.Product)
			{
				foreach (var line in sale.Request.Items)
				{
					if (line.ProductId == oldId)
					{
						line.ProductId = newId;
						changed = true;
					}
				}
			}

			if (changed) row.PayloadJson = JsonSerializer.Serialize(sale);
			return changed;
		}

		return false;
	}

	// ---------- helpers ----------

	// Every row about one entity, whatever its status. The kind check stops product 5 and category 5 being confused.
	private async Task<List<OutboxEntry>> GetEntityEntriesAsync(OutboxEntityKind kind, int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<OutboxEntry>()
			.Where(e => e.EntityId == id)
			.ToListAsync();

		return rows.Where(r => OutboxOperationInfo.KindOf(r.Operation) == kind).ToList();
	}

	// Edits the category / sub category ids INSIDE a queued product's JSON.
	// newId == null means "remove the reference". Returns true if the row's JSON was changed (caller saves it).
	private static bool RewriteProductPayload(OutboxEntry row, OutboxEntityKind kind, int oldId, int? newId)
	{
		if (row.Operation != OutboxOperation.CreateProduct && row.Operation != OutboxOperation.UpdateProduct) return false;

		var payload = ReadPayloadOrNull<CreateProductRequest>(row.PayloadJson);
		if (payload is null) return false;

		var changed = false;

		if (kind == OutboxEntityKind.Category)
		{
			for (var i = payload.Categories.Count - 1; i >= 0; i--)   // backwards so removing doesn't skip items
			{
				if (payload.Categories[i] != oldId) continue;

				if (newId is int replacement) payload.Categories[i] = replacement;
				else payload.Categories.RemoveAt(i);
				changed = true;
			}
		}
		else if (kind == OutboxEntityKind.SubCategory && payload.SubCategory == oldId)
		{
			payload.SubCategory = newId;   // a real id, or null when the reference is removed
			changed = true;
		}

		if (changed) row.PayloadJson = JsonSerializer.Serialize(payload);
		return changed;
	}
}
