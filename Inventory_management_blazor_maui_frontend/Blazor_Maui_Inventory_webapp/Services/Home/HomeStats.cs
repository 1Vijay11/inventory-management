using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 (HOME-1, HOME-2): every stat card Home can show, and its number.
//   Offered -> the cards you can pick right now (cost / profit only with the Cost field on, ...)
//   Cards   -> this device's saved cards, in its order (no limit, Step 5b), each with its Value worked out
//   CardsPerRow -> how many cards go in one row, so the rows come out even
// Two kinds of card (plan Q-H2):
//   - totals (value, units, products, cost, profit) follow search + filters, like the old page: "what is this set worth?"
//   - status counts (low, out, discontinued, categories) always count everything
// Plain C#, no MAUI, so homecheck can test every card.
public static class HomeStats
{
	// Step 5b (user): no limit on cards (Q-H6's 6 dropped). Instead the rows are kept even: at most this many in one row.
	public const int MostPerRow = 5;

	// How many cards in each row, so the rows "fit perfectly" (user): up to 5 = all in one row; more = the fewest rows of
	// at most 5, shared out as evenly as possible. 6 -> 3 (3 + 3), 7 -> 4 (4 + 3), 8 -> 4 (4 + 4), 11 -> 4 (4 + 4 + 3).
	// The page uses it as the grid's number of columns. Same rule on phone and Windows (user's pick).
	public static int CardsPerRow(int count)
	{
		if (count <= 1) return 1;
		var rows = (count + MostPerRow - 1) / MostPerRow;   // whole-number "round up" of count / 5
		return (count + rows - 1) / rows;                    // round up of count / rows
	}

	private const string ShownHint = "of what's shown";
	private const string EverythingHint = "in your inventory";

	// ═══════════════════════════════════════════════════════════════
	//  Which cards
	// ═══════════════════════════════════════════════════════════════

	// builtInsOn = the built-in field keys switched on in Settings (the same set HomeColumns.Offered gets)
	public static List<HomeStatCard> Offered(HashSet<string> builtInsOn, bool categoriesOn, bool subcategoriesOn)
	{
		var cards = new List<HomeStatCard>();
		cards.Add(Make("total_value", "Stock value", false, ""));
		cards.Add(Make("total_stock", "Units", false, ""));
		cards.Add(Make("total_items", "Products", false, ""));
		cards.Add(Make("low_stock", "Low stock", true, "low"));
		cards.Add(Make("out_of_stock", "Out of stock", true, "out"));
		cards.Add(Make("discontinued", "Discontinued", true, "discontinued"));
		if (categoriesOn) cards.Add(Make("categories", "Categories", true, ""));
		if (subcategoriesOn) cards.Add(Make("subcategories", "Subcategories", true, ""));
		if (builtInsOn.Contains("cost"))
		{
			cards.Add(Make("total_cost", "Cost of stock", false, ""));
			cards.Add(Make("potential_profit", "Profit if all sold", false, ""));
		}
		return cards;
	}

	// The saved keys in their saved order, each with its number. A key that isn't offered (Cost off, a key from a newer app)
	// is skipped here only; the saved list keeps it. categoryCount / subcategoryCount come from the cache's lists, so a
	// category with no products still counts.
	public static List<HomeStatCard> Cards(List<string> savedKeys, List<HomeStatCard> offered, List<ProductListItem> allRows,
		HomeFilterChoices choices, int categoryCount, int subcategoryCount)
	{
		var cards = new List<HomeStatCard>();

		foreach (var key in savedKeys)
		{
			if (FindCard(cards, key) is not null) continue;   // listed twice: show it once

			var offeredCard = FindCard(offered, key);
			if (offeredCard is null) continue;

			// A fresh copy, so filling in Value never changes the offered list
			var card = Make(offeredCard.Key, offeredCard.Label, offeredCard.CountsEverything, offeredCard.OnlyFilter);
			card.Value = ValueFor(key, allRows, choices, categoryCount, subcategoryCount);
			card.ShortValue = ShortValueFor(key, card.Value, allRows, choices);
			cards.Add(card);
		}

		return cards;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Each card's number
	// ═══════════════════════════════════════════════════════════════

	private static string ValueFor(string key, List<ProductListItem> allRows, HomeFilterChoices choices, int categoryCount, int subcategoryCount)
	{
		if (key == "total_value") return Money(TotalValue(ShownProducts(allRows, choices)));
		if (key == "total_stock") return Whole(TotalStock(ShownProducts(allRows, choices)));
		if (key == "total_items") return Whole(HomeFilter.VisibleRows(allRows, choices).Count);   // a group counts 1, like the old page
		if (key == "low_stock") return Whole(CountLow(AllProducts(allRows), choices.LowStockDefault));
		if (key == "out_of_stock") return Whole(CountOut(AllProducts(allRows)));
		if (key == "discontinued") return Whole(CountDiscontinued(AllProducts(allRows)));
		if (key == "categories") return Whole(categoryCount);
		if (key == "subcategories") return Whole(subcategoryCount);
		if (key == "total_cost") return MoneyOrDash(TotalCost(ShownProducts(allRows, choices)));
		if (key == "potential_profit") return MoneyOrDash(TotalProfit(ShownProducts(allRows, choices)));
		return "";
	}

	// A phone's small card: the money cards in whole dollars, everything else as it is
	private static string ShortValueFor(string key, string value, List<ProductListItem> allRows, HomeFilterChoices choices)
	{
		if (key == "total_value") return WholeMoney(TotalValue(ShownProducts(allRows, choices)));
		if (key == "total_cost") return WholeMoneyOrDash(TotalCost(ShownProducts(allRows, choices)));
		if (key == "potential_profit") return WholeMoneyOrDash(TotalProfit(ShownProducts(allRows, choices)));
		return value;
	}

	private static decimal TotalValue(List<ProductListItem> products)
	{
		decimal total = 0;
		foreach (var product in products) total += product.TotalValue;
		return total;
	}

	private static int TotalStock(List<ProductListItem> products)
	{
		var total = 0;
		foreach (var product in products) total += product.StockQuantity;
		return total;
	}

	// Discontinued products aren't counted low or out (Q-H1): they're not meant to be restocked
	private static int CountLow(List<ProductListItem> products, int? accountDefault)
	{
		var count = 0;
		foreach (var product in products)
		{
			if (product.Discontinued) continue;
			if (StockLevels.IsLow(product, accountDefault)) count++;
		}
		return count;
	}

	private static int CountOut(List<ProductListItem> products)
	{
		var count = 0;
		foreach (var product in products)
		{
			if (product.Discontinued) continue;
			if (StockLevels.IsOut(product)) count++;
		}
		return count;
	}

	private static int CountDiscontinued(List<ProductListItem> products)
	{
		var count = 0;
		foreach (var product in products)
		{
			if (product.Discontinued) count++;
		}
		return count;
	}

	// cost × stock, only over products that have a cost. null = no product had one (shown as "—", Q-H9).
	private static decimal? TotalCost(List<ProductListItem> products)
	{
		decimal? total = null;
		foreach (var product in products)
		{
			if (product.Cost is null) continue;
			total = (total ?? 0) + product.Cost.Value * product.StockQuantity;
		}
		return total;
	}

	// (price − cost) × stock, only over products that have a cost
	private static decimal? TotalProfit(List<ProductListItem> products)
	{
		decimal? total = null;
		foreach (var product in products)
		{
			if (product.Cost is null) continue;
			total = (total ?? 0) + (product.Price - product.Cost.Value) * product.StockQuantity;
		}
		return total;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Which products a card looks at
	// ═══════════════════════════════════════════════════════════════

	// The products search + filters leave. Inside a group only its VISIBLE products, not the group's full total
	// (the old page's VisibleTotals, moved here).
	private static List<ProductListItem> ShownProducts(List<ProductListItem> allRows, HomeFilterChoices choices)
	{
		var products = new List<ProductListItem>();
		foreach (var row in HomeFilter.VisibleRows(allRows, choices))
		{
			if (row.Type == "subcategory")
			{
				products.AddRange(HomeFilter.VisibleChildren(row, choices));
			}
			else
			{
				products.Add(row);
			}
		}
		return products;
	}

	// Every product, the ones inside groups too, ignoring search and filters
	private static List<ProductListItem> AllProducts(List<ProductListItem> allRows)
	{
		var products = new List<ProductListItem>();
		foreach (var row in allRows)
		{
			if (row.Type == "subcategory")
			{
				products.AddRange(row.Children);
			}
			else
			{
				products.Add(row);
			}
		}
		return products;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Small helpers
	// ═══════════════════════════════════════════════════════════════

	private static HomeStatCard Make(string key, string label, bool countsEverything, string onlyFilter)
	{
		return new HomeStatCard
		{
			Key = key,
			Label = label,
			Hint = countsEverything ? EverythingHint : ShownHint,
			CountsEverything = countsEverything,
			OnlyFilter = onlyFilter,
		};
	}

	private static HomeStatCard? FindCard(List<HomeStatCard> cards, string key)
	{
		foreach (var card in cards)
		{
			if (card.Key == key) return card;
		}
		return null;
	}

	private static string Money(decimal amount)
	{
		return amount.ToString("C", CultureInfo.CurrentCulture);
	}

	private static string MoneyOrDash(decimal? amount)
	{
		if (amount is null) return "—";
		return Money(amount.Value);
	}

	// A phone's small card fits about 6 characters at the card's size: "$9,999" fits, "$67,113" doesn't.
	// So: under 10,000 = whole dollars ("$9,999"); from 10,000 = thousands with one decimal ("$67.1K"); from a million =
	// millions ("$1.2M"). The device's own money format either way. (Windows shows the full Value.)
	private static string WholeMoney(decimal amount)
	{
		var rounded = Math.Round(amount, 0);
		var size = Math.Abs(rounded);

		if (size >= 1000000)
		{
			return (amount / 1000000).ToString("C1", CultureInfo.CurrentCulture) + "M";
		}
		if (size >= 10000)
		{
			return (amount / 1000).ToString("C1", CultureInfo.CurrentCulture) + "K";
		}
		return amount.ToString("C0", CultureInfo.CurrentCulture);
	}

	private static string WholeMoneyOrDash(decimal? amount)
	{
		if (amount is null) return "—";
		return WholeMoney(amount.Value);
	}

	private static string Whole(int number)
	{
		return number.ToString(CultureInfo.CurrentCulture);
	}
}
