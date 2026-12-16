using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3: Home's sort, moved out of Home.razor (SortProducts) so homecheck can test it.
// A sort key is a column key, with "-" in front for the other way round: "price" = cheapest first, "-price" = dearest first.
// What changed in the move: equal values (two products at the same price) are now always put in name order, so the list
// never reshuffles on its own between two sorts.
public static class HomeSort
{
	// Returns a NEW sorted list; the list passed in is left as it was.
	public static List<ProductListItem> Sort(List<ProductListItem> rows, string sortKey, bool skuOn)
	{
		var sorted = new List<ProductListItem>(rows);
		if (string.IsNullOrEmpty(sortKey)) return sorted;   // nothing picked yet: keep the order they came in

		var reverse = sortKey.StartsWith("-");
		var field = reverse ? sortKey.Substring(1) : sortKey;

		// SKUs switched off, but this layout still says "sort by SKU": sort by name, so the order isn't a mystery
		if (field == "sku" && !skuOn) field = "name";

		sorted.Sort((a, b) => CompareRows(a, b, field, reverse));
		return sorted;
	}

	private static int CompareRows(ProductListItem a, ProductListItem b, string field, bool reverse)
	{
		int result;

		if (field == "sku")
		{
			// SKUs are text, so they get "natural" order (2 before 10) from SkuRules. Products with no SKU stay at the
			// bottom both ways: only real SKUs flip.
			result = SkuRules.Compare(a.Sku, b.Sku);
			if (reverse && a.Sku != "" && b.Sku != "") result = -result;
		}
		else if (field == "price")
		{
			result = a.Price.CompareTo(b.Price);
			if (reverse) result = -result;
		}
		else if (field == "stock_quantity")
		{
			result = a.StockQuantity.CompareTo(b.StockQuantity);
			if (reverse) result = -result;
		}
		else
		{
			// "name", and any key this version doesn't know (a newer app on another device may have saved one)
			result = CompareNames(a, b);
			if (reverse) result = -result;
		}

		// Equal: name order (A to Z, whichever way the column goes), so the list is always the same
		if (result == 0) result = CompareNames(a, b);
		return result;
	}

	// Capitals don't matter ("apple" before "Banana")
	private static int CompareNames(ProductListItem a, ProductListItem b)
	{
		return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
	}
}
