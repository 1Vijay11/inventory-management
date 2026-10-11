using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Common;
using Blazor_Maui_Inventory_webapp.Models.SubCategories;
using NLog;
using System.Text.Json;

namespace Blazor_Maui_Inventory_webapp.Services.SubCategories;

public class SubCategoryService : ISubCategoryService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;
	public event Action<List<SubCategoryModel>>? SubCategoriesRefreshed;

	public SubCategoryService(HttpClient http, LogService logService, ILocalDatabaseService localDb)
	{
		_http = http;
		_log = logService.GetLogger(nameof(SubCategoryService));
		_localDb = localDb;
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
			var response = await _http.GetAsync("subcategories/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background subcategory refresh got HTTP {0}.", (int)response.StatusCode);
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

	private async Task SaveSubCategoriesToCacheAsync(List<SubCategoryModel> subCategories)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAllAsync<SubCategoryCacheEntry>();
		await connection.InsertAllAsync(subCategories.Select(s => new SubCategoryCacheEntry { Id = s.Id, Name = s.Name }));
		_log.Debug("Saved {0} subcategor(y/ies) to the local cache.", subCategories.Count);
	}

	private async Task<List<SubCategoryModel>> LoadSubCategoriesFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<SubCategoryCacheEntry>().ToListAsync();
		_log.Info("Loaded {0} subcategor(y/ies) from the local cache.", rows.Count);
		return rows.Select(r => new SubCategoryModel { Id = r.Id, Name = r.Name }).ToList();
	}

	public async Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> CreateSubCategoryAsync(string name)
	{
		_log.Info("Creating subcategory \"{0}\".", name);
		try
		{
			var response = await _http.PostJsonAsync("subcategories/create/", new CreateSubCategoryRequest { Name = name });
			if (response.IsSuccessStatusCode)
			{
				var subCategory = await response.Content.ReadJsonAsync<SubCategoryModel>();
				_log.Info("Created subcategory \"{0}\" (id {1}).", subCategory?.Name, subCategory?.Id);
				return (true, subCategory, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Create subcategory \"{0}\" rejected: {1}", name, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "CreateSubCategoryAsync failed for \"{0}\".", name);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> EditSubCategoryAsync(int id, string name)
	{
		_log.Info("Editing subcategory {0} -> \"{1}\".", id, name);
		try
		{
			var response = await _http.PutJsonAsync($"subcategories/{id}/edit/", new CreateSubCategoryRequest { Name = name });
			if (response.IsSuccessStatusCode)
			{
				var subCategory = await response.Content.ReadJsonAsync<SubCategoryModel>();
				_log.Info("Edited subcategory {0} -> \"{1}\".", id, subCategory?.Name);
				return (true, subCategory, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Edit subcategory {0} rejected: {1}", id, error?.Error);
			return (false, null, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "EditSubCategoryAsync failed for id {0}.", id);
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? Error)> DeleteSubCategoryAsync(int id)
	{
		_log.Info("Deleting subcategory {0}.", id);
		try
		{
			var response = await _http.DeleteAsync($"subcategories/{id}/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Deleted subcategory {0}.", id);
				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Delete subcategory {0} rejected: {1}", id, error?.Error);
			return (false, error?.Error ?? "Something went wrong.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "DeleteSubCategoryAsync failed for id {0}.", id);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}
}
