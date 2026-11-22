namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// Edits the cached PRODUCT rows (and the category / sub category tables) when a category or sub category changes.
// Why a separate service: product rows store the category NAMES and the sub category name/id inside them, so a rename,
// an id swap or a delete has to be copied into them. The category services can't call ProductService (that would be a
// circular dependency: ProductService already uses them), so this small service does the cache surgery for everyone.
public interface ICacheMaintenanceService
{
	// Fired after the matching table / rows changed, so the services and pages can redraw.
	event Action? CategoriesChanged;
	event Action? SubCategoriesChanged;
	event Action? ProductsChanged;

	// ----- categories -----
	Task ReplaceCategoryIdAsync(int oldId, CategoryModel real);   // phone-only id -> server's category (in the category table AND inside product rows)
	Task RenameCategoryAsync(int id, string newName);             // new name in the category table AND inside product rows
	Task RemoveCategoryAsync(int id);                             // gone from the table and from every product row

	// ----- sub categories -----
	Task ReplaceSubCategoryIdAsync(int oldId, SubCategoryModel real);   // phone-only id -> server's sub category (table + product rows)
	Task RenameSubCategoryAsync(int id, string newName);                // new name in the table and on product rows
	Task<int> RemoveSubCategoryAsync(int id);                           // like the server: deletes the sub category AND its products. Returns how many products went.
	Task DiscardLocalSubCategoryAsync(int id);                          // phone-only sub category: remove it, products stay but lose the link
	Task<int> CountProductsInSubCategoryAsync(int id);                  // for the "this also deletes N products" warning
}
