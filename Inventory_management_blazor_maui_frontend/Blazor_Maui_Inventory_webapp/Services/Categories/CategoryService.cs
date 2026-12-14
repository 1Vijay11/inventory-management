using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Categories;
using NLog;
using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.Categories;

public class CategoryService : ICategoryService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IOutboxService _outbox;                       // where offline changes are queued
	private readonly ICacheMaintenanceService _cacheMaintenance;   // keeps product rows in step with category changes

	public CategoryService(HttpClient http, LogService logService, ILocalDatabaseService localDb,
		IOutboxService outbox, ICacheMaintenanceService cacheMaintenance)
	{
		_http = http;
		_log = logService.GetLogger(nameof(CategoryService));
		_localDb = localDb;
		_outbox = outbox;
		_cacheMaintenance = cacheMaintenance;

		// The sync engine swaps ids / names behind the scenes. When it does, re-read the cache and tell the pages.
		_cacheMaintenance.CategoriesChanged += OnCategoriesChanged;
	}

	public event Action<List<CategoryModel>>? CategoriesRefreshed;

	// "async void" is only OK for event handlers like this one, so everything inside is wrapped in try/catch.
	private async void OnCategoriesChanged()
	{
		try
		{
			CategoriesRefreshed?.Invoke(await LoadCategoriesFromCacheAsync());
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't tell the pages that categories changed.");
		}
	}

	public async Task<List<CategoryModel>> GetCategoriesAsync()
	{
		var cached = await LoadCategoriesFromCacheAsync();

		_ = RefreshCategoriesInBackgroundAsync(cached);

		return cached;
	}

	private async Task RefreshCategoriesInBackgroundAsync(List<CategoryModel> previouslyShown)
	{
		try
		{
			// Changes are waiting to be sent, so the server's list is out of date. Replacing the whole cache now
			// would wipe the categories that only exist on this phone, so wait until the outbox is empty.
			var waiting = await _outbox.CountPendingAsync();
			if (waiting > 0)
			{
				_log.Info("Skipping category refresh: {0} change(s) waiting to be sent.", waiting);
				return;
			}

			var response = await _http.GetAsync("categories/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background category refresh got status {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<CategoryModel>>() ?? new();

			if (IsSameAsCache(fresh, previouslyShown))
			{
				_log.Debug("Background category refresh found no changes.");
				return;
			}

			await SaveCategoriesToCacheAsync(fresh);
			_log.Debug("Background category refresh found new data — notifying subscribers.");
			CategoriesRefreshed?.Invoke(fresh);
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background category refresh couldn't reach the server.");
		}
	}

	// Same "compare as JSON text" approach as ProductService — no null-guard needed
	// here since GetCategoriesAsync() never returns null, only an empty list at worst.
	private static bool IsSameAsCache(List<CategoryModel> fresh, List<CategoryModel> previouslyShown)
	{
		return JsonSerializer.Serialize(fresh) == JsonSerializer.Serialize(previouslyShown);
	}

	// Wipes and re-saves the category cache — same "replace the whole snapshot" approach as products.
	// Bug B-3 (P1-prep): both steps now run inside ONE transaction, exactly like SaveProductsToCacheAsync. Before, a crash
	// between "delete all" and "insert all" left the table empty until the next refresh. Now it's both or neither.
	private async Task SaveCategoriesToCacheAsync(List<CategoryModel> categories)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = categories.Select(c => new CategoryCacheEntry { Id = c.Id, Name = c.Name }).ToList();

		// Inside the transaction only use "db" (the rule in cache-flow-complete.md §1), never the async connection.
		await connection.RunInTransactionAsync(db =>
		{
			db.DeleteAll<CategoryCacheEntry>();
			db.InsertAll(rows);
		});

		_log.Debug("Saved {0} categor(y/ies) to the local cache.", rows.Count);
	}

	// Reads back whatever we last cached, in the same shape GetCategoriesAsync() normally returns.
	private async Task<List<CategoryModel>> LoadCategoriesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<CategoryCacheEntry>().ToListAsync();
		_log.Info("Loaded {0} categor(y/ies) from the local cache.", rows.Count);
		return rows.Select(r => new CategoryModel { Id = r.Id, Name = r.Name }).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  CREATE / EDIT / DELETE — all three work on the phone first and queue the change for the server
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, CategoryModel? Category, string? Error)> CreateCategoryAsync(string name)
	{
		_log.Info("Creating category \"{0}\" locally.", FieldLimits.ShortForLog(name));
		try
		{
			var clean = (name ?? "").Trim();   // the server trims too, so check what it will actually see
			var connection = await _localDb.GetConnectionAsync();
			var existing = await connection.Table<CategoryCacheEntry>().ToListAsync();

			// Same rules as the server (length + duplicates), so the user hears "no" right now instead of after syncing.
			var problem = NameRules.Validate(clean, existing.Select(c => c.Name), "category");
			if (problem is not null) return (false, null, problem);

			// Temporary phone-only id: one lower than the lowest id we have (never above -1), so it never meets a real id.
			var lowest = existing.Count == 0 ? 0 : existing.Min(c => c.Id);
			var localId = Math.Min(lowest, 0) - 1;

			var category = new CategoryModel { Id = localId, Name = clean };   // saved exactly as typed: the server doesn't change the capitals either (F5b P1)

			await _outbox.EnqueueAsync(OutboxOperation.CreateCategory, localId, new CreateCategoryRequest { Name = clean });
			await connection.InsertAsync(new CategoryCacheEntry { Id = category.Id, Name = category.Name });

			_log.Info("Created category \"{0}\" locally with temporary id {1}.", category.Name, localId);
			return (true, category, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateCategoryAsync failed for \"{0}\".", FieldLimits.ShortForLog(name));
			return (false, null, "Something went wrong saving the category. Please try again.");
		}
	}

	public async Task<(bool Success, CategoryModel? Category, string? Error)> EditCategoryAsync(int id, string name)
	{
		_log.Info("Renaming category {0} -> \"{1}\" locally.", id, FieldLimits.ShortForLog(name));
		try
		{
			var clean = (name ?? "").Trim();
			var connection = await _localDb.GetConnectionAsync();
			var existing = await connection.Table<CategoryCacheEntry>().ToListAsync();

			if (!existing.Any(c => c.Id == id)) return (false, null, "That category no longer exists.");

			// Duplicate check ignores the category itself, so saving the same name back is allowed.
			var problem = NameRules.Validate(clean, existing.Where(c => c.Id != id).Select(c => c.Name), "category");
			if (problem is not null) return (false, null, problem);

			var newName = clean;   // saved exactly as typed (no title-casing, same as the server)

			// EntityId is the id right now (maybe negative). If the create hasn't been sent yet, the id swap
			// will re-point this rename at the real id later, and the engine always sends the create first.
			await _outbox.EnqueueAsync(OutboxOperation.RenameCategory, id, new CreateCategoryRequest { Name = clean });
			await _cacheMaintenance.RenameCategoryAsync(id, newName);   // category table + names inside product rows

			return (true, new CategoryModel { Id = id, Name = newName }, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "EditCategoryAsync failed for id {0}.", id);
			return (false, null, "Something went wrong saving the category. Please try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteCategoryAsync(int id)
	{
		_log.Info("Deleting category {0} locally.", id);
		try
		{
			// Anything still queued about this category is pointless now (its create, renames), and queued products
			// must stop mentioning it. If the category only ever existed here, that is the whole job.
			await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.Category, id);

			// A real (positive) id means the server has it, so the server must be told. A negative id never reached it.
			if (id > 0)
			{
				await _outbox.EnqueueAsync(OutboxOperation.DeleteCategory, id, new { });
			}

			await _cacheMaintenance.RemoveCategoryAsync(id);   // gone from the table and from every product row
			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteCategoryAsync failed for id {0}.", id);
			return (false, "Something went wrong deleting the category. Please try again.");
		}
	}
}
