using SQLite;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public interface ILocalDatabaseService
{
	// first time it's called. Every cache-reading/writing service goes through this.
	Task<SQLiteAsyncConnection> GetConnectionAsync();
	Task ClearAllCachesAsync();
}