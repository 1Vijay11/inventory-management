using SQLite;
using NLog;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.SubCategories;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class LocalDatabaseService : ILocalDatabaseService
{
	// The one shared file older versions of the app used. We only keep the name so we can hand its data to the first user.
	private const string LegacyDatabaseFilename = "local_cache.db3";

	// Remembers (in Preferences) that the old shared file has already been dealt with, so it is only ever handed over once.
	private const string LegacyAdoptedKey = "legacy_db_adopted";

	private readonly IUserSession _session;
	private readonly Logger _log;

	// One open database = which user it belongs to + the connection. Kept together in ONE object so another thread
	// can never see "new user's key with the old user's connection". Only set once the tables exist.
	private sealed record OpenDatabase(string Key, SQLiteAsyncConnection Connection);
	private volatile OpenDatabase? _open;

	// Makes sure only one caller opens/switches the database at a time.
	private readonly SemaphoreSlim _setupLock = new(1, 1);

	public LocalDatabaseService(IUserSession session, LogService logService)
	{
		_session = session;
		_log = logService.GetLogger(nameof(LocalDatabaseService));
	}

	public async Task<SQLiteAsyncConnection> GetConnectionAsync()
	{
		// Fast path (every normal call): the open database already belongs to the current user, hand it straight back.
		var key = _session.CacheKey;
		var open = _open;
		if (open is not null && open.Key == key)
		{
			return open.Connection;
		}

		// Slow path: first call ever, or the user changed. Only one caller at a time.
		await _setupLock.WaitAsync();
		try
		{
			// Look again: the user may have changed, or another caller may have finished setup, while we waited.
			key = _session.CacheKey;
			open = _open;
			if (open is not null && open.Key == key)
			{
				return open.Connection;
			}

			// The open database belongs to someone else (or to "nobody"): close it before opening the new one.
			if (open is not null)
			{
				_open = null;                          // stop new callers from picking it up while it closes
				await open.Connection.CloseAsync();    // release the file so it can be moved or reopened
			}

			var databasePath = ResolveDatabasePath(key);   // which file belongs to this user?

			// Why these two flags (fix 2026-12-01, "savePoint is not valid" on a first sign-in):
			// sqlite-net's default for SQLiteAsyncConnection also adds "FullMutex", and with that flag sqlite-net switches
			// OFF its own lock. Then a plain save (e.g. categories' InsertAllAsync) can run in the MIDDLE of another task's
			// RunInTransactionAsync (e.g. the products save). A transaction belongs to the whole connection, so one task's
			// commit / rollback finished or undid the other task's work: errors, and rows silently missing from the cache.
			// Without "FullMutex", sqlite-net's lock stays on and every cache operation waits its turn. (SQLite itself is
			// still thread-safe; dates are still saved as ticks, so existing cache files open exactly as before.)
			var connection = new SQLiteAsyncConnection(databasePath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create);

			// Earlier versions of the app saved products in tables that no longer exist in the code.
			// Dropping them frees the space. "IF EXISTS" makes this safe to run every time.
			await connection.ExecuteAsync("DROP TABLE IF EXISTS ProductCache");
			await connection.ExecuteAsync("DROP TABLE IF EXISTS ProductListStatsCache");
			await connection.ExecuteAsync("DROP TABLE IF EXISTS ProductDetailCache");

			// AD-5: if this file was made by an older app version whose cache had a different shape, rebuild it first.
			// Must run BEFORE the CreateTableAsync calls below, so they create the tables in the new shape.
			await UpgradeIfNeededAsync(connection, key);

			// Creates each table if it doesn't already exist. Safe to call every time.
			await connection.CreateTableAsync<ProductCacheEntry>();
			await connection.CreateTableAsync<CategoryCacheEntry>();
			await connection.CreateTableAsync<SubCategoryCacheEntry>();
			await connection.CreateTableAsync<OutboxEntry>();

			// Market mode tables (one per server model, plus the phone-only cart).
			await connection.CreateTableAsync<MarketCacheEntry>();
			await connection.CreateTableAsync<SaleCacheEntry>();
			await connection.CreateTableAsync<SaleItemCacheEntry>();
			await connection.CreateTableAsync<StockSnapshotCacheEntry>();
			await connection.CreateTableAsync<MarketExpenseCacheEntry>();
			await connection.CreateTableAsync<CartLineCacheEntry>();

			// DATA-4: settings, business profile, layout profiles
			await connection.CreateTableAsync<AccountSettingsCacheEntry>();
			await connection.CreateTableAsync<BusinessProfileCacheEntry>();
			await connection.CreateTableAsync<LayoutProfileCacheEntry>();
			await connection.CreateTableAsync<DeviceStateEntry>();   // which layout profile this device uses (phone-only)

			// DATA-2: the product field list. (The new product + sale line columns need nothing here: CreateTableAsync above
			// already adds missing columns to an existing table.)
			await connection.CreateTableAsync<FieldDefinitionCacheEntry>();

			// Publish it LAST, so nobody ever receives a connection whose tables are not ready.
			_open = new OpenDatabase(key, connection);
			_log.Info("Opened local database for {0}: {1}", key, Path.GetFileName(databasePath));
			return connection;
		}
		finally
		{
			_setupLock.Release();
		}
	}

	// AD-5 (P1-prep): compares the shape number stored inside this cache file with the one this app version needs.
	// Older file → drop every cache table (CreateTableAsync makes them again, empty) and the app refills them from the server.
	private async Task UpgradeIfNeededAsync(SQLiteAsyncConnection connection, string key)
	{
		// Step 1: the number SQLite keeps inside the file (0 for every file made before cache versions existed)
		var fileVersion = await connection.ExecuteScalarAsync<int>("PRAGMA user_version");
		if (fileVersion == CacheSchema.CurrentVersion)
		{
			return;   // the normal case: nothing to do
		}

		// A file NEWER than this app means someone went back to an older build. Dropping tables wouldn't help (this old app
		// doesn't know the new shape either), so leave it alone and say so in the log.
		if (fileVersion > CacheSchema.CurrentVersion)
		{
			_log.Warn("Cache for {0} is version {1}, newer than this app's {2}. Left as it is.", key, fileVersion, CacheSchema.CurrentVersion);
			return;
		}

		// Step 2: how many unsent changes are about to be dropped, so the log says it loudly (pre-release rule, see CacheSchema).
		// The outbox table may not exist yet in a brand-new file, so a failed count just means "none".
		var unsentChanges = 0;
		try
		{
			unsentChanges = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM OutboxEntry");
		}
		catch (SQLiteException)
		{
			unsentChanges = 0;
		}
		_log.Warn("Cache for {0} is version {1}, app needs {2}: rebuilding from the server. {3} unsent change(s) dropped (pre-release rule).",
			key, fileVersion, CacheSchema.CurrentVersion, unsentChanges);

		// Step 3: drop every cache table. "IF EXISTS" so a table that was never made doesn't stop the rest.
		foreach (var tableName in CacheSchema.CacheTableNames)
		{
			await connection.ExecuteAsync($"DROP TABLE IF EXISTS \"{tableName}\"");
		}

		// Step 4, LAST on purpose: save the new number. If the app is closed halfway through step 3, the file still has the
		// old number, so the next start simply rebuilds again. (PRAGMA can't take a "?" parameter, so the number goes into the
		// text: it's our own constant, never something a user typed.)
		await connection.ExecuteAsync($"PRAGMA user_version = {CacheSchema.CurrentVersion}");
	}

	public async Task ClearAllCachesAsync()
	{
		var connection = await GetConnectionAsync();
		await connection.DeleteAllAsync<ProductCacheEntry>();
		await connection.DeleteAllAsync<CategoryCacheEntry>();
		await connection.DeleteAllAsync<SubCategoryCacheEntry>();
		await connection.DeleteAllAsync<OutboxEntry>();

		await connection.DeleteAllAsync<MarketCacheEntry>();
		await connection.DeleteAllAsync<SaleCacheEntry>();
		await connection.DeleteAllAsync<SaleItemCacheEntry>();
		await connection.DeleteAllAsync<StockSnapshotCacheEntry>();
		await connection.DeleteAllAsync<MarketExpenseCacheEntry>();
		await connection.DeleteAllAsync<CartLineCacheEntry>();
	}

	public async Task DeleteCurrentUserDataAsync()
	{
		var key = _session.CacheKey;
		if (key == "none") return;   // safety: with no known user we never delete a file, it could be the old shared one

		await _setupLock.WaitAsync();   // don't delete while another caller is opening the same file
		try
		{
			var open = _open;
			_open = null;                                       // anyone asking next will reopen a fresh (empty) file
			if (open is not null)
			{
				await open.Connection.CloseAsync();             // Windows/Android cannot delete a file that is still open
			}

			var path = GetUserDatabasePath(key);
			if (File.Exists(path))
			{
				File.Delete(path);
				_log.Info("Deleted local database for {0}.", key);
			}
		}
		finally
		{
			_setupLock.Release();
		}
	}

	// The file that belongs to one user. Same key always gives the same file.
	private static string GetUserDatabasePath(string key)
	{
		return Path.Combine(FileSystem.AppDataDirectory, $"local_cache_{key}.db3");
	}

	// Decides which file to open for a key. Also hands the old shared file to the first user (one time only).
	private string ResolveDatabasePath(string key)
	{
		var legacyPath = Path.Combine(FileSystem.AppDataDirectory, LegacyDatabaseFilename);
		var legacyAdopted = Preferences.Default.Get(LegacyAdoptedKey, false);

		if (key == "none")
		{
			// We don't know who the user is yet. Right after an app update the old shared file still holds their
			// cache and any unsent changes, so keep using it until the server tells us who they are.
			// Otherwise use a separate scratch file so nobody's real data is ever mixed in.
			return (!legacyAdopted && File.Exists(legacyPath))
				? legacyPath
				: Path.Combine(FileSystem.AppDataDirectory, "local_cache_none.db3");
		}

		var userPath = GetUserDatabasePath(key);

		if (!legacyAdopted)
		{
			// First time a real user is known. If the old shared file exists and this user has no file yet,
			// the old data is theirs (the old logout always wiped it), so rename it instead of losing unsent changes.
			if (File.Exists(legacyPath) && !File.Exists(userPath))
			{
				File.Move(legacyPath, userPath);
				_log.Info("Old shared database handed over to {0}.", key);
			}
			Preferences.Default.Set(LegacyAdoptedKey, true);   // never do this again
		}

		return userPath;
	}
}
