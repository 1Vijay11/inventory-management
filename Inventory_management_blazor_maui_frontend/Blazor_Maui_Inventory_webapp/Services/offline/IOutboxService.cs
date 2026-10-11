namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public interface IOutboxService
{
	// Saves a new pending change and returns it (with its Id filled in).
	Task<OutboxEntry> EnqueueAsync<TPayload>(OutboxOperation operation, int entityId, TPayload payload);

	// Everything still waiting to be sent, oldest first.
	Task<List<OutboxEntry>> GetPendingAsync();

	// How many are waiting to be sent.
	Task<int> CountPendingAsync();

	Task<OutboxEntry?> GetNextPendingAsync();                                  // oldest Pending row
	Task SaveAsync(OutboxEntry entry);                                         // write status changes back
	Task RemoveAsync(int id);                                                  // delete a row once the server confirmed it
	Task<int> CountForEntityAsync(OutboxOperation operation, int entityId);    // how many rows touch this product
	Task ResetInFlightAsync();                                                 // after a crash, InFlight rows go back to Pending
}