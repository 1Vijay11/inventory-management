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

	event Action? Changed;                  // fires whenever the outbox table changes
	Task<int> CountFailedAsync();           // how many need the user's attention
	Task<List<OutboxEntry>> GetFailedAsync();
	Task RetryAsync(int id);                // Failed -> Pending again
	Task UndoServerErrorAsync(int id);      // F4: "the server was down" - take back this row's last server error

	Task ReplaceProductIdAsync(int oldId, int newId);   // temporary product id -> real id once sucessfull create 

	Task<bool> HasFailedCreateAsync(int productId);        // did this product's create fail?
	Task RemoveProductEntriesAsync(int productId);         // delete every entry for one product

	Task<int> CountForProductAsync(int productId);   // every entry about this product, any status

	// ---- Same ideas, but for any kind of entity (product / category / sub category) ----

	// A phone-only id became a real one: move the entity's own rows to the new id AND fix every queued product
	// that mentions it (categories list / sub category). Rows that were Blocked on it are set back to Pending.
	Task ReplaceEntityIdAsync(OutboxEntityKind kind, int oldId, int newId);

	// The user discarded a stuck create: delete the entity's own rows AND take the id out of queued products
	// that mention it (they still get created, just without that category/sub category). Unblocks them.
	Task RemoveEntityAndReferencesAsync(OutboxEntityKind kind, int id);
	Task<bool> IsBeingSentAsync(OutboxEntityKind kind, int id);   // review fix: one of its rows is InFlight right now

	// True when this entity's create is Failed or Blocked: anything that needs it must wait.
	Task<bool> HasStuckCreateAsync(OutboxEntityKind kind, int id);

	// True when a queued product create/edit points at a phone-only category/sub category whose create is stuck.
	Task<bool> HasStuckDependencyAsync(OutboxEntry entry);

	// F4: true when an earlier row about the same thing is waiting after a server error (keeps the order per thing).
	Task<bool> HasEarlierWaitingRowAsync(OutboxEntry entry);

	// How many rows (any status) are about this one entity. Used to decide whether a server answer is still up to date.
	Task<int> CountForEntityAsync(OutboxEntityKind kind, int id);

	// Deletes this product's queued rows of the given kinds (not the one being sent right now) and returns them,
	// so the caller can read their payloads and clean up. Used when a newer photo change replaces older ones.
	Task<List<OutboxEntry>> RemoveProductEntriesByOperationAsync(int productId, params OutboxOperation[] operations);

	// Same, but you decide which rows go (e.g. "the AddPattern row for pattern -2"). Returns the removed rows.
	Task<List<OutboxEntry>> RemoveProductEntriesWhereAsync(int productId, Func<OutboxEntry, bool> shouldRemove);

	// ---- Market mode (step M9) ----

	// Start of every sync pass: Blocked rows go back to Pending so the engine checks them again.
	// Anything still waiting on a problem is simply blocked again; anything whose problem was fixed can now go.
	Task UnblockAllAsync();

	// How many rows are waiting on a problem (shown on the Sync Issues page).
	Task<int> CountBlockedAsync();

	// True when another row about this same entity already got a 404 (IsGoneOnServer): sending more rows about it
	// would only get more 404s, so they wait until the user decides on the first one.
	Task<bool> HasGoneRowAsync(OutboxEntityKind kind, int id, int exceptEntryId);

	// After a phone-only sale got its real id: point queued edits / line removals for that sale at the REAL line ids.
	Task ReplaceSaleItemIdsAsync(int saleId, Dictionary<int, int> realIdByLocalId);

	// True while ANY sale change is still queued. Those changes move stock on the server once they're sent,
	// so until then the server's stock numbers are out of date (ProductService checks this before copying them).
	Task<bool> HasQueuedSaleChangesAsync();

	// Takes one product OUT of a sale that hasn't been sent yet (the rest of the sale stays):
	//   - its line leaves the queued CreateSale
	//   - queued edits forget those line ids, queued "remove line" rows for them are deleted
	//   - the discount is capped at maxDiscount (it can't be bigger than the new, smaller subtotal)
	Task RemoveProductFromQueuedSaleAsync(int saleId, int productId, List<int> lineIds, decimal maxDiscount);

	// Sales that haven't reached the server yet (their CreateSale row is still queued)...
	Task<List<int>> FindUnsentSaleIdsForMarketAsync(int marketId);      // ...at this market
	Task<List<int>> FindUnsentSaleIdsUsingProductAsync(int productId);  // ...that sell this product
}