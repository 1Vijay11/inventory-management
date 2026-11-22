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
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Pending)
			.OrderBy(e => e.Id)               // oldest first = the order the user tapped
			.FirstOrDefaultAsync();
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
		await connection.UpdateAsync(entry);
		Changed?.Invoke();                      // tell listeners (the badge) something changed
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

			if (!changed) continue;

			if (row.Status == OutboxStatus.Blocked) row.Status = OutboxStatus.Pending;   // what it was waiting for now exists
			await connection.UpdateAsync(row);
			touched++;
		}

		_log.Info("Outbox: {0} id {1} became {2}, updated {3} row(s).", kind, oldId, newId, touched);
		Changed?.Invoke();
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
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<OutboxEntry>()
			.Where(e => e.EntityId == id && (e.Status == OutboxStatus.Failed || e.Status == OutboxStatus.Blocked))
			.ToListAsync();

		// SQLite can't run our helper methods, so the create/kind check happens here in C#.
		return rows.Any(r => OutboxOperationInfo.IsCreate(r.Operation) && OutboxOperationInfo.KindOf(r.Operation) == kind);
	}

	public async Task<bool> HasStuckDependencyAsync(OutboxEntry entry)
	{
		if (entry.Operation != OutboxOperation.CreateProduct && entry.Operation != OutboxOperation.UpdateProduct) return false;

		var payload = JsonSerializer.Deserialize<CreateProductRequest>(entry.PayloadJson);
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

		var payload = JsonSerializer.Deserialize<CreateProductRequest>(row.PayloadJson);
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
