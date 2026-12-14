using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.SubCategories;
using NLog;
using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.SubCategories;

public class SubCategoryService : ISubCategoryService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	private readonly IOutboxService _outbox;
	private readonly ICacheMaintenanceService _cacheMaintenance;
	public event Action<List<SubCategoryModel>>? SubCategoriesRefreshed;

	public SubCategoryService(HttpClient http, LogService logService, ILocalDatabaseService localDb,
		IOutboxService outbox, ICacheMaintenanceService cacheMaintenance)
	{
		_http = http;
		_log = logService.GetLogger(nameof(SubCategoryService));
		_localDb = localDb;
		_outbox = outbox;
		_cacheMaintenance = cacheMaintenance;

		// The sync engine swaps ids / names behind the scenes. When it does, re-read the cache and tell the pages.
		_cacheMaintenance.SubCategoriesChanged += OnSubCategoriesChanged;
	}

	private async void OnSubCategoriesChanged()
	{
		try
		{
			SubCategoriesRefreshed?.Invoke(await LoadSubCategoriesFromCacheAsync());
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't tell the pages that sub categories changed.");
		}
	}

	public async Task<List<SubCategoryModel>> GetSubCategoriesAsync()
	{
		var cached = await LoadSubCategoriesFromCacheAsync();
		_ = RefreshSubCategoriesInBackgroundAsync(cached);
		return cached;
	}
	private async Task RefreshSubCategoriesInBackgroundAsync(List<SubCategoryModel> previouslyShown)
	{
		try
		{
			// Changes waiting to be sent: the server's list is out of date and would wipe phone-only sub categories.
			var waiting = await _outbox.CountPendingAsync();
			if (waiting > 0)
			{
				_log.Info("Skipping sub category refresh: {0} change(s) waiting to be sent.", waiting);
				return;
			}

			var response = await _http.GetAsync("subcategories/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background subcategory refresh got status {0}.", (int)response.StatusCode);
				return;
			}

			var fresh = await response.Content.ReadJsonAsync<List<SubCategoryModel>>() ?? new();

			if (IsSameAsCache(fresh, previouslyShown))
			{
				_log.Debug("Background subcategory refresh found no changes.");
				return;
			}

			await SaveSubCategoriesToCacheAsync(fresh);
			_log.Debug("Background subcategory refresh found new data — notifying subscribers.");
			SubCategoriesRefreshed?.Invoke(fresh);
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background subcategory refresh couldn't reach the server.");
		}
	}

	private static bool IsSameAsCache(List<SubCategoryModel> fresh, List<SubCategoryModel> previouslyShown)
	{
		return JsonSerializer.Serialize(fresh) == JsonSerializer.Serialize(previouslyShown);
	}

	// Bug B-3 (P1-prep): delete + insert inside ONE transaction (same as products and categories), so a crash halfway can't
	// leave the table empty.
	private async Task SaveSubCategoriesToCacheAsync(List<SubCategoryModel> subCategories)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = subCategories.Select(s => new SubCategoryCacheEntry { Id = s.Id, Name = s.Name }).ToList();

		await connection.RunInTransactionAsync(db =>
		{
			db.DeleteAll<SubCategoryCacheEntry>();
			db.InsertAll(rows);
		});

		_log.Debug("Saved {0} subcategor(y/ies) to the local cache.", rows.Count);
	}

	private async Task<List<SubCategoryModel>> LoadSubCategoriesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<SubCategoryCacheEntry>().ToListAsync();
		_log.Info("Loaded {0} subcategor(y/ies) from the local cache.", rows.Count);
		return rows.Select(r => new SubCategoryModel { Id = r.Id, Name = r.Name }).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  CREATE / EDIT / DELETE — same pattern as categories: phone first, queue for the server
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> CreateSubCategoryAsync(string name)
	{
		_log.Info("Creating subcategory \"{0}\" locally.", FieldLimits.ShortForLog(name));
		try
		{
			var clean = (name ?? "").Trim();
			var connection = await _localDb.GetConnectionAsync();
			var existing = await connection.Table<SubCategoryCacheEntry>().ToListAsync();

			var problem = NameRules.Validate(clean, existing.Select(s => s.Name), "subcategory");
			if (problem is not null) return (false, null, problem);

			var lowest = existing.Count == 0 ? 0 : existing.Min(s => s.Id);
			var localId = Math.Min(lowest, 0) - 1;   // phone-only id, below every real id

			var subCategory = new SubCategoryModel { Id = localId, Name = clean };   // saved exactly as typed: the server doesn't change the capitals either (F5b P1)

			await _outbox.EnqueueAsync(OutboxOperation.CreateSubCategory, localId, new CreateSubCategoryRequest { Name = clean });
			await connection.InsertAsync(new SubCategoryCacheEntry { Id = subCategory.Id, Name = subCategory.Name });

			_log.Info("Created subcategory \"{0}\" locally with temporary id {1}.", subCategory.Name, localId);
			return (true, subCategory, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateSubCategoryAsync failed for \"{0}\".", FieldLimits.ShortForLog(name));
			return (false, null, "Something went wrong saving the subcategory. Please try again.");
		}
	}

	public async Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> EditSubCategoryAsync(int id, string name)
	{
		_log.Info("Renaming subcategory {0} -> \"{1}\" locally.", id, FieldLimits.ShortForLog(name));
		try
		{
			var clean = (name ?? "").Trim();
			var connection = await _localDb.GetConnectionAsync();
			var existing = await connection.Table<SubCategoryCacheEntry>().ToListAsync();

			if (!existing.Any(s => s.Id == id)) return (false, null, "That subcategory no longer exists.");

			var problem = NameRules.Validate(clean, existing.Where(s => s.Id != id).Select(s => s.Name), "subcategory");
			if (problem is not null) return (false, null, problem);

			var newName = clean;   // saved exactly as typed (no title-casing, same as the server)

			await _outbox.EnqueueAsync(OutboxOperation.RenameSubCategory, id, new CreateSubCategoryRequest { Name = clean });
			await _cacheMaintenance.RenameSubCategoryAsync(id, newName);   // table + the name stored on each product row

			return (true, new SubCategoryModel { Id = id, Name = newName }, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "EditSubCategoryAsync failed for id {0}.", id);
			return (false, null, "Something went wrong saving the subcategory. Please try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteSubCategoryAsync(int id)
	{
		_log.Info("Deleting subcategory {0} locally.", id);
		try
		{
			// Drop anything queued about it and take it out of queued products.
			await _outbox.RemoveEntityAndReferencesAsync(OutboxEntityKind.SubCategory, id);

			if (id > 0)
			{
				// The server has it. It deletes the products inside a sub category too (Django CASCADE), so the cache does the same.
				var removedProducts = await _cacheMaintenance.RemoveSubCategoryAsync(id);
				await _outbox.EnqueueAsync(OutboxOperation.DeleteSubCategory, id, new { });
				_log.Info("Deleted subcategory {0} locally together with {1} product(s).", id, removedProducts);
			}
			else
			{
				// Phone-only: the server never heard of it, so nothing is deleted there. Products just lose the link.
				await _cacheMaintenance.DiscardLocalSubCategoryAsync(id);
			}

			return (true, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteSubCategoryAsync failed for id {0}.", id);
			return (false, "Something went wrong deleting the subcategory. Please try again.");
		}
	}
}
