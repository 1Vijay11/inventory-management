using SQLite;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.SubCategories;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class LocalDatabaseService : ILocalDatabaseService
{
	private const string DatabaseFilename = "local_cache.db3";

	// The open connection, once we've created it. Null until the first call.
	private SQLiteAsyncConnection? _connection;

	// Remembers whether we've already created the tables, so we don't try again.
	private bool _tablesCreated;

	// Makes sure only one caller sets things up, even if several parts of the
	// app ask for the connection at almost the same time.
	private readonly SemaphoreSlim _setupLock = new(1, 1);

	public async Task<SQLiteAsyncConnection> GetConnectionAsync()
	{
		if (_connection is not null && _tablesCreated)
		{
			return _connection;
		}

		// Only let one caller through this part at a time.
		await _setupLock.WaitAsync();
		try
		{
			// Check again — another caller may have just finished setup while we waited.
			if (_connection is null)
			{
				var databasePath = Path.Combine(FileSystem.AppDataDirectory, DatabaseFilename);
				_connection = new SQLiteAsyncConnection(databasePath);
			}

			if (!_tablesCreated)
			{
				// Earlier versions of the app saved products in tables that no longer exist in the code.
				// Dropping them here frees the space — "IF EXISTS" makes this safe to run every launch.
				await _connection.ExecuteAsync("DROP TABLE IF EXISTS ProductCache");
				await _connection.ExecuteAsync("DROP TABLE IF EXISTS ProductListStatsCache");
				await _connection.ExecuteAsync("DROP TABLE IF EXISTS ProductDetailCache");

				// Creates each table if it doesn't already exist — safe to call every launch.
				await _connection.CreateTableAsync<ProductCacheEntry>();
				await _connection.CreateTableAsync<CategoryCacheEntry>();
				await _connection.CreateTableAsync<SubCategoryCacheEntry>();
				await _connection.CreateTableAsync<OutboxEntry>();
				_tablesCreated = true;
			}
		}
		finally
		{
			_setupLock.Release();
		}

		return _connection;
	}

	public async Task ClearAllCachesAsync()
	{
		var connection = await GetConnectionAsync();
		await connection.DeleteAllAsync<ProductCacheEntry>();
		await connection.DeleteAllAsync<CategoryCacheEntry>();
		await connection.DeleteAllAsync<SubCategoryCacheEntry>();
		await connection.DeleteAllAsync<OutboxEntry>();   // TEMPORARY - later will make it so each cache table is based on user id 
	}
}