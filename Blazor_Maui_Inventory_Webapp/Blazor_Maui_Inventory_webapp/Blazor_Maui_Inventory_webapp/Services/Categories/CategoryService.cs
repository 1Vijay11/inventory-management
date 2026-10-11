using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.Common;
using NLog;
using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.Categories;

public class CategoryService : ICategoryService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;

	public CategoryService(HttpClient http, LogService logService, ILocalDatabaseService localDb)
	{
		_http = http;
		_log = logService.GetLogger(nameof(CategoryService));
		_localDb = localDb;
	}
	public event Action<List<CategoryModel>>? CategoriesRefreshed;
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
			var response = await _http.GetAsync("categories/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background category refresh got HTTP {0}.", (int)response.StatusCode);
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
	private async Task SaveCategoriesToCacheAsync(List<CategoryModel> categories)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAllAsync<CategoryCacheEntry>();
		await connection.InsertAllAsync(categories.Select(c => new CategoryCacheEntry { Id = c.Id, Name = c.Name }));
		_log.Debug("Saved {0} categor(y/ies) to the local cache.", categories.Count);
	}

	// Reads back whatever we last cached, in the same shape GetCategoriesAsync() normally returns.
	private async Task<List<CategoryModel>> LoadCategoriesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<CategoryCacheEntry>().ToListAsync();
		_log.Info("Loaded {0} categor(y/ies) from the local cache.", rows.Count);
		return rows.Select(r => new CategoryModel { Id = r.Id, Name = r.Name }).ToList();
	}

	public async Task<(bool Success, CategoryModel? Category, string? Error)> CreateCategoryAsync(string name)
	{
		_log.Info("Creating category \"{0}\".", name);
		try
		{
			var response = await _http.PostJsonAsync("categories/create/", new CreateCategoryRequest { Name = name });
			if (response.IsSuccessStatusCode)
			{
				var category = await response.Content.ReadJsonAsync<CategoryModel>();
				_log.Info("Created category \"{0}\" (id {1}).", category?.Name, category?.Id);
				return (true, category, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Create category \"{0}\" rejected: {1}", name, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateCategoryAsync failed for \"{0}\".", name);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, CategoryModel? Category, string? Error)> EditCategoryAsync(int id, string name)
	{
		_log.Info("Editing category {0} -> \"{1}\".", id, name);
		try
		{
			var response = await _http.PutJsonAsync($"categories/{id}/edit/", new CreateCategoryRequest { Name = name });
			if (response.IsSuccessStatusCode)
			{
				var category = await response.Content.ReadJsonAsync<CategoryModel>();
				_log.Info("Edited category {0} -> \"{1}\".", id, category?.Name);
				return (true, category, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Edit category {0} rejected: {1}", id, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "EditCategoryAsync failed for id {0}.", id);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteCategoryAsync(int id)
	{
		_log.Info("Deleting category {0}.", id);
		try
		{
			var response = await _http.DeleteAsync($"categories/{id}/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Deleted category {0}.", id);
				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Delete category {0} rejected: {1}", id, error?.Error);
			return (false, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteCategoryAsync failed for id {0}.", id);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}
}
