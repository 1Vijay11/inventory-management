using SQLite;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public interface ILocalDatabaseService
{
	// first time it's called. Every cache-reading/writing service goes through this.
	Task<SQLiteAsyncConnection> GetConnectionAsync();
	Task ClearAllCachesAsync();

	// Closes and deletes the CURRENT user's cache file (used on sign-out when nothing is waiting to be sent).
	// Why a separate method: emptying tables keeps the file around, this removes every trace of the user.
	Task DeleteCurrentUserDataAsync();
}