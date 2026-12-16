using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 Step 4: one line of Home's table, as the page draws it
public class HomeRow
{
	public ProductListItem Item { get; set; } = new();   // a product, or a subcategory group row
	public string? GroupName { get; set; }               // the subcategory this product sits in (null: standalone, or a group row)
	public bool IsChild { get; set; }                    // a product drawn under its OPEN group (its name is indented)
}

// Phase 3.3 Step 4: which lines Home's table draws, in order. Kept out of Home.razor so homecheck can test it.
//   - a shut group = only its group row; an open group = the group row, then its shown products under it
//   - while searching, matches show flat (design rule): no group rows, and products inside a shut group still show;
//     the flat list is sorted as one list (review fix, before merge)
//   - page size: only the first `limit` rows, then the page shows a "Show more" button. A group counts as 1 row, and the
//     products under an open group don't count (opening a group shouldn't push other rows off the page).
public static class HomeRows
{
	// sortKey + offered = the page's sort (HomeSort), needed only while searching: the flat list is sorted again as one list.
	public static List<HomeRow> Build(List<ProductListItem> rows, HomeFilterChoices choices, HashSet<int> openGroupIds, int limit,
		string sortKey, List<HomeColumn> offered)
	{
		if (IsSearching(choices)) return BuildFlat(rows, choices, limit, sortKey, offered);

		var result = new List<HomeRow>();
		var counted = 0;   // rows the page size counts so far

		foreach (var row in HomeFilter.VisibleRows(rows, choices))
		{
			if (counted >= limit) break;

			if (row.Type == "product")
			{
				result.Add(new HomeRow { Item = row });
				counted++;
			}
			else
			{
				result.Add(new HomeRow { Item = row });
				counted++;

				if (openGroupIds.Contains(row.Id))
				{
					foreach (var child in HomeFilter.VisibleChildren(row, choices))
					{
						result.Add(new HomeRow { Item = child, GroupName = row.Name, IsChild = true });
					}
				}
			}
		}

		return result;
	}

	// While searching: each matching product is its own row (and counts on its own), no group rows. All matches are sorted
	// as one list FIRST, then the page size cuts, so the cheapest match is on the first page even if it sits in a group.
	private static List<HomeRow> BuildFlat(List<ProductListItem> rows, HomeFilterChoices choices, int limit, string sortKey, List<HomeColumn> offered)
	{
		var matches = new List<HomeRow>();
		foreach (var row in HomeFilter.VisibleRows(rows, choices))
		{
			if (row.Type == "product")
			{
				matches.Add(new HomeRow { Item = row });
				continue;
			}
			foreach (var child in HomeFilter.VisibleChildren(row, choices))
			{
				matches.Add(new HomeRow { Item = child, GroupName = row.Name });
			}
		}

		var sorted = HomeSort.SortFlat(matches, sortKey, offered);

		var result = new List<HomeRow>();
		foreach (var match in sorted)
		{
			if (result.Count >= limit) break;
			result.Add(match);
		}
		return result;
	}

	// How many rows the page size counts with no limit, so the page knows whether to offer "Show more"
	public static int CountAll(List<ProductListItem> rows, HomeFilterChoices choices)
	{
		var count = 0;
		var searching = IsSearching(choices);

		foreach (var row in HomeFilter.VisibleRows(rows, choices))
		{
			if (row.Type == "subcategory" && searching)
			{
				count += HomeFilter.VisibleChildren(row, choices).Count;
			}
			else
			{
				count++;
			}
		}

		return count;
	}

	// Spaces alone don't count as a search (HomeFilter ignores them too)
	public static bool IsSearching(HomeFilterChoices choices)
	{
		return !string.IsNullOrWhiteSpace(choices.Search);
	}
}
