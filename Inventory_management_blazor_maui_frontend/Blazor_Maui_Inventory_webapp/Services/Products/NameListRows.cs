using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Models.SubCategories;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// One row of the Categories / Subcategories tab on Add Product: the name and how many products use it.
public class NameListRow
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public int ProductCount { get; set; }
}

// P3-4 Step 4: the rules behind the Categories / Subcategories tabs on Add Product, kept out of the page so a console check
// can test them. Everything here works from the phone's cache, so it works offline (phone-only negative ids count too).
// Checked by claude-notes/app-v2/minitests/p3-4/productformcheck.
public static class NameListRows
{
	// The category rows, A to Z, each with how many cached products are ticked into it.
	public static List<NameListRow> ForCategories(List<CategoryModel> categories, List<ProductDetailResponse> cached)
	{
		var rows = new List<NameListRow>();
		foreach (var category in categories)
		{
			var count = 0;
			foreach (var product in cached)
			{
				if (HasCategory(product, category.Id)) count++;
			}
			rows.Add(new NameListRow { Id = category.Id, Name = category.Name, ProductCount = count });
		}
		SortByName(rows);
		return rows;
	}

	// The subcategory rows, A to Z, each with how many cached products sit in it.
	public static List<NameListRow> ForSubcategories(List<SubCategoryModel> subCategories, List<ProductDetailResponse> cached)
	{
		var rows = new List<NameListRow>();
		foreach (var subCategory in subCategories)
		{
			var count = 0;
			foreach (var product in cached)
			{
				if (product.SubCategoryId == subCategory.Id) count++;
			}
			rows.Add(new NameListRow { Id = subCategory.Id, Name = subCategory.Name, ProductCount = count });
		}
		SortByName(rows);
		return rows;
	}

	// The sentence in the delete sheet (under its "Delete Plushies?" title). Four cases, because the server treats them
	// differently:
	//   - nothing uses it: nothing else happens;
	//   - a category: products only lose that one tick, everything else stays;
	//   - a subcategory the server knows: the server deletes its products too (that's how the model is set up);
	//   - a phone-only subcategory (negative id): the server never had it, so its products just lose the subcategory.
	public static string DeleteWarning(bool isSubcategory, int id, int productCount)
	{
		if (productCount == 0) return "No products use it.";

		if (!isSubcategory)
		{
			if (productCount == 1) return "1 product uses it. It keeps everything else.";
			return $"{productCount} products use it. They keep everything else.";
		}

		if (id < 0)
		{
			if (productCount == 1) return "Its 1 product stays, it just loses the subcategory.";
			return $"Its {productCount} products stay, they just lose the subcategory.";
		}

		return $"This also deletes its {ProductWord(productCount)}. This can't be undone.";
	}

	// The danger button in the sheet. When products would be deleted too, the button says so (Q-S6), so nobody taps
	// a plain "Delete" without seeing what it costs.
	public static string DeleteButtonLabel(bool isSubcategory, int id, string name, int productCount)
	{
		var deletesProducts = isSubcategory && id > 0 && productCount > 0;
		if (!deletesProducts) return "Delete";
		return $"Delete {name} and {ProductWord(productCount)}";
	}

	private static bool HasCategory(ProductDetailResponse product, int categoryId)
	{
		foreach (var category in product.Categories)
		{
			if (category.Id == categoryId) return true;
		}
		return false;
	}

	// "1 product" / "4 products"
	private static string ProductWord(int count)
	{
		return count == 1 ? "1 product" : $"{count} products";
	}

	// A to Z, ignoring capitals, so "plushies" doesn't land after every capital letter.
	private static void SortByName(List<NameListRow> rows)
	{
		rows.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
	}
}
