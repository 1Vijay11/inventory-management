using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3: which rows Home shows. Moved out of Home.razor (IsVisible, MatchesSearch, VisibleProducts) with the same rules,
// so homecheck can test them; then "only low stock" and the price range were added.
public static class HomeFilter
{
	// Is this one product shown? subCategoryName = the name of the group it sits in (null for a standalone product), because
	// searching a group's name finds all of its products.
	public static bool IsVisible(ProductListItem item, string? subCategoryName, HomeFilterChoices choices)
	{
		if (!MatchesStockChips(item, choices)) return false;
		if (choices.OnlyDiscontinued && !item.Discontinued) return false;

		// The "Show ..." switches only hide things when the matching "only ..." chip isn't asking for exactly those products
		if (!choices.OnlyOutOfStock && !choices.ShowOutOfStock && StockLevels.IsOut(item)) return false;
		if (!choices.OnlyDiscontinued && !choices.ShowDiscontinued && item.Discontinued) return false;

		if (!HasEveryCategory(item, choices.Categories)) return false;
		if (!MatchesPrice(item, choices)) return false;
		if (!MatchesSearch(item, subCategoryName, choices)) return false;

		return true;
	}

	// The rows Home shows, in the same order: a standalone product if it is visible, a group if at least one of its
	// products is visible. (The group's products are picked with VisibleChildren when the group is drawn.)
	public static List<ProductListItem> VisibleRows(List<ProductListItem> rows, HomeFilterChoices choices)
	{
		var visible = new List<ProductListItem>();
		foreach (var row in rows)
		{
			if (row.Type == "product")
			{
				if (IsVisible(row, null, choices)) visible.Add(row);
			}
			else if (VisibleChildren(row, choices).Count > 0)
			{
				visible.Add(row);
			}
		}
		return visible;
	}

	// The products of one subcategory group that are shown
	public static List<ProductListItem> VisibleChildren(ProductListItem group, HomeFilterChoices choices)
	{
		var visible = new List<ProductListItem>();
		foreach (var child in group.Children)
		{
			if (IsVisible(child, group.Name, choices)) visible.Add(child);
		}
		return visible;
	}

	// "Only out of stock" and "Only low stock". With both on, a product passes if it is low OR out ("needs restocking"):
	// a product can never be both, so "both" would always show nothing.
	private static bool MatchesStockChips(ProductListItem item, HomeFilterChoices choices)
	{
		if (!choices.OnlyOutOfStock && !choices.OnlyLowStock) return true;

		if (choices.OnlyOutOfStock && StockLevels.IsOut(item)) return true;
		if (choices.OnlyLowStock && StockLevels.IsLow(item, choices.LowStockDefault)) return true;
		return false;
	}

	private static bool HasEveryCategory(ProductListItem item, HashSet<string> picked)
	{
		foreach (var category in picked)
		{
			if (!item.Categories.Contains(category)) return false;
		}
		return true;
	}

	// Both ends included. Min more than Max matches nothing on purpose; the filter sheet says why.
	private static bool MatchesPrice(ProductListItem item, HomeFilterChoices choices)
	{
		if (choices.MinPrice is not null && item.Price < choices.MinPrice.Value) return false;
		if (choices.MaxPrice is not null && item.Price > choices.MaxPrice.Value) return false;
		return true;
	}

	// Every word typed must be found somewhere: in the name, the SKU (when SKUs are on) or the group's name.
	// Capitals don't matter. (Same AND-across-words as the old Django search.)
	private static bool MatchesSearch(ProductListItem item, string? subCategoryName, HomeFilterChoices choices)
	{
		var search = choices.Search.Trim();
		if (search.Length == 0) return true;

		var words = search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (var word in words)
		{
			var lowerWord = word.ToLowerInvariant();

			var nameMatch = item.Name.ToLowerInvariant().Contains(lowerWord);
			var skuMatch = choices.SkuOn && SkuRules.Matches(item.Sku, lowerWord);
			var groupMatch = subCategoryName is not null && subCategoryName.ToLowerInvariant().Contains(lowerWord);

			if (!nameMatch && !skuMatch && !groupMatch) return false;
		}
		return true;
	}
}
