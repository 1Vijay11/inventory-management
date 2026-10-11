using Blazor_Maui_Inventory_webapp.Models.SubCategories;

namespace Blazor_Maui_Inventory_webapp.Services.SubCategories;

public interface ISubCategoryService
{
	Task<List<SubCategoryModel>> GetSubCategoriesAsync();
	Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> CreateSubCategoryAsync(string name);
	Task<(bool Success, SubCategoryModel? SubCategory, string? Error)> EditSubCategoryAsync(int id, string name);
	Task<(bool Success, string? Error)> DeleteSubCategoryAsync(int id);

	event Action<List<SubCategoryModel>> SubCategoriesRefreshed;
}
