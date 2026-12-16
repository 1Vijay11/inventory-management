using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3: Home's sort, moved out of Home.razor (SortProducts) so homecheck can test it.
// A sort key is a column key, with "-" in front for the other way round: "price" = cheapest first, "-price" = dearest first.
// Step 2: equal values (two products at the same price) are always put in name order, so the list never reshuffles on its own.
// Step 3: any column can sort. The column says HOW it compares (HomeColumn.SortAs): text, number, date or sku.
public static class HomeSort
{
	// Returns a NEW sorted list; the list passed in is left as it was.
	// offered = HomeColumns.Offered(...): every column that can be picked now, not only the shown ones, so a saved sort keeps
	// working while its column is hidden.
	public static List<ProductListItem> Sort(List<ProductListItem> rows, string sortKey, List<HomeColumn> offered)
	{
		var sorted = new List<ProductListItem>(rows);
		if (string.IsNullOrEmpty(sortKey)) return sorted;   // nothing picked yet: keep the order they came in

		var reverse = sortKey.StartsWith("-");
		var key = reverse ? sortKey.Substring(1) : sortKey;

		// A column that isn't offered (SKUs or its field switched off, a key a newer app saved): sort by name, so the order
		// isn't a mystery. Same rule the old page had for "sort by SKU" with SKUs off.
		var column = HomeColumns.Find(offered, key);
		if (column is null || !column.Sortable) column = HomeColumns.Find(offered, "name");

		sorted.Sort((a, b) => CompareRows(a, b, column, reverse));
		return sorted;
	}

	private static int CompareRows(ProductListItem a, ProductListItem b, HomeColumn? column, bool reverse)
	{
		int result;

		if (column is null || column.Key == "name")
		{
			result = CompareNames(a, b);
			if (reverse) result = -result;
		}
		else if (column.SortAs == "sku")
		{
			// SKUs are text, so they get "natural" order (2 before 10) from SkuRules. Products with no SKU stay at the
			// bottom both ways: only real SKUs flip.
			result = SkuRules.Compare(a.Sku, b.Sku);
			if (reverse && a.Sku != "" && b.Sku != "") result = -result;
		}
		else if (column.SortAs == "number")
		{
			result = CompareEmptyLast(HomeColumns.NumberFor(column, a), HomeColumns.NumberFor(column, b), reverse);
		}
		else if (column.SortAs == "date")
		{
			result = CompareEmptyLast(HomeColumns.DateFor(column, a), HomeColumns.DateFor(column, b), reverse);
		}
		else
		{
			result = CompareTextEmptyLast(HomeColumns.TextFor(column, a, null), HomeColumns.TextFor(column, b, null), reverse);
		}

		// Equal: name order (A to Z, whichever way the column goes), so the list is always the same
		if (result == 0) result = CompareNames(a, b);
		return result;
	}

	// Numbers and dates. A row with no value goes last BOTH ways (like a missing SKU); only real values flip.
	private static int CompareEmptyLast(decimal? a, decimal? b, bool reverse)
	{
		if (a is null && b is null) return 0;
		if (a is null) return 1;
		if (b is null) return -1;

		var result = a.Value.CompareTo(b.Value);
		if (reverse) result = -result;
		return result;
	}

	private static int CompareEmptyLast(DateTime? a, DateTime? b, bool reverse)
	{
		if (a is null && b is null) return 0;
		if (a is null) return 1;
		if (b is null) return -1;

		var result = a.Value.CompareTo(b.Value);
		if (reverse) result = -result;
		return result;
	}

	// Text: capitals don't matter, and "" goes last both ways
	private static int CompareTextEmptyLast(string a, string b, bool reverse)
	{
		if (a == "" && b == "") return 0;
		if (a == "") return 1;
		if (b == "") return -1;

		var result = string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
		if (reverse) result = -result;
		return result;
	}

	// Capitals don't matter ("apple" before "Banana")
	private static int CompareNames(ProductListItem a, ProductListItem b)
	{
		return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
	}
}
