using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class OutboxService : IOutboxService
{
	private readonly ILocalDatabaseService _localDb;
	private readonly Logger _log;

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
		return await connection.Table<OutboxEntry>()
			.Where(e => e.Status == OutboxStatus.Pending)
			.CountAsync();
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
}