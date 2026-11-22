namespace Blazor_Maui_Inventory_webapp.Services.Markets;

// Markets, their stock snapshots and their expenses.
// (Sales and sale items are in ISaleService.)
public interface IMarketService
{
	// ── Reading (cache first, server in the background) ──
	Task<List<MarketModel>> GetMarketsAsync();
	Task<List<StockSnapshotModel>> GetStockSnapshotsAsync();
	Task<List<MarketExpenseModel>> GetExpensesAsync();

	// Fires when a background refresh saved new data for ANY of the three lists above.
	// It carries no data on purpose: a market page needs several lists at once,
	// so it simply asks for all of them again and rebuilds its stats.
	event Action? MarketDataRefreshed;

	// ── Writing: saved on the phone straight away, queued in the outbox, sent by the sync engine (works offline) ──
	// Success = "saved on this phone", not "the server has it". Error = a rule was broken (e.g. a market is already running).
	Task<(bool Success, MarketModel? Market, string? Error)> StartMarketAsync(string name, string notes);
	Task<(bool Success, MarketModel? Market, string? Error)> EndMarketAsync(int marketId);
	Task<(bool Success, MarketModel? Market, string? Error)> SaveNotesAsync(int marketId, string notes);
	Task<(bool Success, MarketExpenseModel? Expense, string? Error)> AddExpenseAsync(int marketId, string description, decimal amount);
	Task<(bool Success, string? Error)> DeleteExpenseAsync(int expenseId);

	// ── Called by the sync engine after the server answered ──
	Task ReplaceLocalMarketAsync(int localId, StartMarketResponse server);       // phone-only market -> real id (+ the server's snapshot)
	Task ReplaceLocalExpenseAsync(int localId, MarketExpenseModel server);       // phone-only expense -> real id
	Task ReconcileMarketAsync(MarketModel server);                               // save the server's copy if nothing else is queued for it

	// ── Called by the Sync Issues page when the user discards a stuck create ──
	Task DiscardLocalMarketAsync(int marketId);     // market + its expenses + its snapshot (discard its sales FIRST, via ISaleService)
	Task DiscardLocalExpenseAsync(int expenseId);

	// A page showing a phone-only market (/market/-1) can ask "what is its real id now?" after it synced. null = not swapped.
	int? FindReplacementId(int localId);
}
