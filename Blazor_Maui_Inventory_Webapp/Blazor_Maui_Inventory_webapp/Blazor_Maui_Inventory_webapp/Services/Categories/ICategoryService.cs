using Blazor_Maui_Inventory_webapp.Models.Categories;

namespace Blazor_Maui_Inventory_webapp.Services.Categories;

public interface ICategoryService
{
	Task<List<CategoryModel>> GetCategoriesAsync();
	event Action<List<CategoryModel>> CategoriesRefreshed;
	Task<(bool Success, CategoryModel? Category, string? Error)> CreateCategoryAsync(string name);
	Task<(bool Success, CategoryModel? Category, string? Error)> EditCategoryAsync(int id, string name);
	Task<(bool Success, string? Error)> DeleteCategoryAsync(int id);
}
