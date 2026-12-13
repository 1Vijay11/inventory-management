using System.Globalization;

namespace Blazor_Maui_Inventory_webapp.Services.Markets;

// Works out every number on the Market Detail page, from the cached lists.
// This used to be done by Django (compute_market_stats in services.py). Now the phone does it,
// which also means the stats work offline. Same idea as ProductListBuilder.
//
// Lists in -> numbers out. It never touches the network or the database.
// Each Python section is one method below, in the same order as services.py.
//
// The methods marked "public" are also used by DashboardStatsBuilder (same maths, more markets).
public static class MarketStatsBuilder
{
	// The colours the "Colour Distribution" panel looks for in product names.
	private static readonly string[] Colours = { "pink", "purple", "green", "blue", "yellow" };

	public static MarketDetailStats Build(
		MarketModel market,
		List<SaleModel> allSales,
		List<SaleItemModel> allSaleItems,
		List<StockSnapshotModel> allSnapshots,
		List<MarketExpenseModel> allExpenses,
		List<ProductDetailResponse> products)
	{
		// ── Step 1: keep only the rows that belong to THIS market ──
		var sales = new List<SaleModel>();
		var saleIds = new HashSet<int>();
		foreach (var sale in allSales)
		{
			if (sale.MarketId == market.Id)
			{
				sales.Add(sale);
				saleIds.Add(sale.Id);
			}
		}

		var items = new List<SaleItemModel>();
		foreach (var item in allSaleItems)
		{
			if (saleIds.Contains(item.SaleId)) items.Add(item);
		}

		var snapshots = allSnapshots.Where(s => s.MarketId == market.Id).ToList();
		var expenses = allExpenses.Where(e => e.MarketId == market.Id).ToList();
		var productsById = MakeProductLookup(products);

		// ── Step 2: work out each section ──
		var stats = new MarketDetailStats { Market = market };
		stats.Sales = sales.OrderByDescending(s => s.SaleTime).ToList();   // F3d: by when it happened
		stats.Expenses = expenses.OrderBy(e => e.CreatedAt).ToList();

		AddTotals(stats, sales, items, expenses);
		stats.CustomerBreakdown = BuildCustomerBreakdown(sales);
		stats.CategoryStats = BuildCategoryStats(items, productsById);
		stats.Hourly = BuildHourly(sales, items);
		stats.ColourStats = BuildColourStats(items);

		// The two "top products" views each get their OWN freshly built rows, because sorting
		// one view's children by revenue must not reorder the other view's children by accident.
		stats.TopProductsByQty = SortSoldRows(BuildSoldRows(items, productsById), byRevenue: false).Take(10).ToList();
		stats.TopProductsByRevenue = SortSoldRows(BuildSoldRows(items, productsById), byRevenue: true).Take(10).ToList();
		stats.CombinedItemsSold = SortSoldRows(BuildSoldRows(items, productsById), byRevenue: false);

		stats.TopProductsByPercentSold = BuildPercentSold(items, snapshots);

		return stats;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Overall totals  (Python: "Overall totals" + "Items sold (total count)")
	// ═══════════════════════════════════════════════════════════════

	private static void AddTotals(MarketDetailStats stats, List<SaleModel> sales, List<SaleItemModel> items, List<MarketExpenseModel> expenses)
	{
		foreach (var sale in sales)
		{
			stats.TotalRevenue += sale.Total;
			stats.TotalTips += sale.TipAmount;
			stats.TotalDiscounts += sale.DiscountAmount;

			if (sale.PaymentMethod == "cash") stats.CashTotal += sale.Total;
			if (sale.PaymentMethod == "card") stats.CardTotal += sale.Total;
		}
		stats.TotalTransactions = sales.Count;

		// Average per sale (0 when there were no sales, so we never divide by 0)
		if (stats.TotalTransactions > 0)
		{
			stats.AvgSale = Math.Round(stats.TotalRevenue / stats.TotalTransactions, 2);
		}

		foreach (var expense in expenses)
		{
			stats.TotalExpenses += expense.Amount;
		}
		stats.TotalProfit = Math.Round(stats.TotalRevenue - stats.TotalExpenses, 2);

		foreach (var item in items)
		{
			stats.TotalItemsSold += item.Quantity;
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  Customer type breakdown
	// ═══════════════════════════════════════════════════════════════

	// One row per customer type: how many sales, how much they spent. Most common type first.
	public static List<CustomerTypeRow> BuildCustomerBreakdown(List<SaleModel> sales)
	{
		var rowByType = new Dictionary<string, CustomerTypeRow>();

		foreach (var sale in sales)
		{
			if (!rowByType.TryGetValue(sale.CustomerType, out var row))
			{
				row = new CustomerTypeRow { CustomerType = sale.CustomerType };
				rowByType[sale.CustomerType] = row;
			}
			row.Count += 1;
			row.TotalSpent += sale.Total;
		}

		return rowByType.Values.OrderByDescending(r => r.Count).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Category stats
	// ═══════════════════════════════════════════════════════════════

	// For every sale line, find its product and add the line to EACH of that product's categories.
	// (A product in 2 categories counts in both, same as Django.) Lines whose product was deleted can't
	// be matched to a category, so they're skipped. Best-selling category first.
	public static List<CategorySalesRow> BuildCategoryStats(List<SaleItemModel> items, Dictionary<int, ProductDetailResponse> productsById)
	{
		var rowByCategoryId = new Dictionary<int, CategorySalesRow>();

		foreach (var item in items)
		{
			if (item.ProductId is null) continue;
			if (!productsById.TryGetValue(item.ProductId.Value, out var product)) continue;

			foreach (var category in product.Categories)
			{
				if (!rowByCategoryId.TryGetValue(category.Id, out var row))
				{
					row = new CategorySalesRow { CategoryId = category.Id, Name = category.Name };
					rowByCategoryId[category.Id] = row;
				}
				row.TotalQty += item.Quantity;
				row.TotalRevenue += item.LineTotal;
			}
		}

		return rowByCategoryId.Values.OrderByDescending(r => r.TotalQty).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Per-hour breakdown (the table AND the revenue chart)
	// ═══════════════════════════════════════════════════════════════

	// Sales are stored in UTC. .ToLocalTime() turns them into the phone's time before picking the hour bucket.
	private static List<HourRow> BuildHourly(List<SaleModel> sales, List<SaleItemModel> items)
	{
		var quantityBySaleId = QuantityPerSale(items);
		var rowByHour = new Dictionary<int, HourRow>();

		foreach (var sale in sales)
		{
			var hour = sale.SaleTime.ToLocalTime().Hour;   // 0-23 (F3d: when it happened, not when it synced)

			if (!rowByHour.TryGetValue(hour, out var row))
			{
				row = new HourRow { Hour = hour, Label = HourLabel(hour) };
				rowByHour[hour] = row;
			}
			row.Revenue += sale.Total;
			row.SalesCount += 1;
			row.ItemsSold += quantityBySaleId.GetValueOrDefault(sale.Id);
		}

		return rowByHour.Values.OrderBy(r => r.Hour).ToList();   // clock order: 9 AM, 10 AM, 11 AM ...
	}

	// 0 -> "12 AM", 9 -> "9 AM", 13 -> "1 PM"   (same text the Python made)
	public static string HourLabel(int hour)
	{
		var time = new DateTime(2000, 1, 1, hour, 0, 0);
		return time.ToString("h tt", CultureInfo.InvariantCulture);
	}

	// How many items were in each sale: sale id -> total quantity.
	public static Dictionary<int, int> QuantityPerSale(List<SaleItemModel> items)
	{
		var quantityBySaleId = new Dictionary<int, int>();
		foreach (var item in items)
		{
			quantityBySaleId[item.SaleId] = quantityBySaleId.GetValueOrDefault(item.SaleId) + item.Quantity;
		}
		return quantityBySaleId;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Colour stats
	// ═══════════════════════════════════════════════════════════════

	// For each colour: every sale line whose product name contains it (ignoring upper/lower case). Most sold first.
	public static List<ColourRow> BuildColourStats(List<SaleItemModel> items)
	{
		var rows = new List<ColourRow>();

		foreach (var colour in Colours)
		{
			var row = new ColourRow { Colour = char.ToUpper(colour[0]) + colour.Substring(1) };   // "pink" -> "Pink"

			foreach (var item in items)
			{
				if (item.ProductNameSnapshot.Contains(colour, StringComparison.OrdinalIgnoreCase))
				{
					row.Qty += item.Quantity;
					row.Revenue += item.LineTotal;
				}
			}
			rows.Add(row);
		}

		return rows.OrderByDescending(r => r.Qty).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Products sold, grouped by subcategory
	//  (Python: top_products_grouped_by_qty / _revenue AND combined_items_sold — same grouping, different sort/limit)
	// ═══════════════════════════════════════════════════════════════

	// Builds the "products sold" rows: a product with no subcategory is its own row,
	// products in a subcategory are folded into one group row with the products as Children.
	// Returns them unsorted — use SortSoldRows afterwards.
	public static List<SoldRow> BuildSoldRows(List<SaleItemModel> items, Dictionary<int, ProductDetailResponse> productsById)
	{
		// ── Step 1: one row per product, adding up all its sale lines ──
		var productRowByKey = new Dictionary<string, SoldRow>();
		var subCategoryNameById = new Dictionary<int, string>();

		foreach (var item in items)
		{
			var key = ProductKey(item.ProductId, item.ProductSkuSnapshot, item.ProductNameSnapshot);

			if (!productRowByKey.TryGetValue(key, out var row))
			{
				row = new SoldRow
				{
					Type = "product",
					Name = item.ProductNameSnapshot,
					Sku = item.ProductSkuSnapshot,
					UnitPrice = item.UnitPriceSnapshot,
				};

				// Which subcategory is it in? That comes from the product cache (the product's CURRENT subcategory,
				// same as Django). A deleted product has none, so it shows as a normal row.
				if (item.ProductId is not null && productsById.TryGetValue(item.ProductId.Value, out var product))
				{
					if (product.SubCategoryId is not null)
					{
						row.SubCategoryId = product.SubCategoryId;
						subCategoryNameById[product.SubCategoryId.Value] = product.SubCategoryName ?? "";
					}
				}

				productRowByKey[key] = row;
			}

			row.TotalQty += item.Quantity;
			row.TotalRevenue += item.LineTotal;
			if (item.UnitPriceSnapshot < row.UnitPrice) row.UnitPrice = item.UnitPriceSnapshot;
		}

		// ── Step 2: standalone products go straight in, subcategory products go into their group ──
		var result = new List<SoldRow>();
		var groupBySubCategoryId = new Dictionary<int, SoldRow>();

		foreach (var row in productRowByKey.Values)
		{
			if (row.SubCategoryId is null)
			{
				result.Add(row);
				continue;
			}

			var subCategoryId = row.SubCategoryId.Value;
			if (!groupBySubCategoryId.TryGetValue(subCategoryId, out var group))
			{
				group = new SoldRow
				{
					Type = "subcategory",
					Name = subCategoryNameById[subCategoryId],
					SubCategoryId = subCategoryId,
					UnitPrice = row.UnitPrice,
				};
				groupBySubCategoryId[subCategoryId] = group;
				result.Add(group);
			}

			group.TotalQty += row.TotalQty;
			group.TotalRevenue += row.TotalRevenue;
			if (row.UnitPrice < group.UnitPrice) group.UnitPrice = row.UnitPrice;   // the group shows its cheapest child
			group.Children.Add(row);
		}

		return result;
	}

	// Sorts the rows (and each group's children) biggest first, by quantity or by revenue.
	public static List<SoldRow> SortSoldRows(List<SoldRow> rows, bool byRevenue)
	{
		foreach (var row in rows)
		{
			row.Children = SortBiggestFirst(row.Children, byRevenue);
		}
		return SortBiggestFirst(rows, byRevenue);
	}

	private static List<SoldRow> SortBiggestFirst(List<SoldRow> rows, bool byRevenue)
	{
		if (byRevenue)
		{
			return rows.OrderByDescending(r => r.TotalRevenue).ToList();
		}
		return rows.OrderByDescending(r => r.TotalQty).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Top products by percentage sold
	// ═══════════════════════════════════════════════════════════════

	// % sold = how many sold at this market ÷ how many there were when it started × 100.
	// Products with no snapshot, or that started at 0, are skipped (can't divide by 0). Top 10.
	private static List<PercentSoldRow> BuildPercentSold(List<SaleItemModel> items, List<StockSnapshotModel> snapshots)
	{
		// Step 1: how many of each product sold (and its name)
		var quantityByKey = new Dictionary<string, int>();
		var nameByKey = new Dictionary<string, string>();
		foreach (var item in items)
		{
			var key = ProductKey(item.ProductId, item.ProductSkuSnapshot, item.ProductNameSnapshot);
			quantityByKey[key] = quantityByKey.GetValueOrDefault(key) + item.Quantity;
			nameByKey[key] = item.ProductNameSnapshot;
		}

		// Step 2: how many of each product there were at the start
		var startingStockByKey = new Dictionary<string, int>();
		foreach (var snapshot in snapshots)
		{
			startingStockByKey[ProductKey(snapshot.ProductId, snapshot.ProductSkuSnapshot, snapshot.ProductNameSnapshot)] = snapshot.StockAtStart;
		}

		// Step 3: the percentage for each product that has a starting stock
		var rows = new List<PercentSoldRow>();
		foreach (var key in quantityByKey.Keys)
		{
			if (!startingStockByKey.TryGetValue(key, out var startingStock)) continue;
			if (startingStock == 0) continue;

			var quantitySold = quantityByKey[key];
			rows.Add(new PercentSoldRow
			{
				ProductName = nameByKey[key],
				QtySold = quantitySold,
				StartingStock = startingStock,
				PercentSold = Math.Round((decimal)quantitySold / startingStock * 100, 1),
			});
		}

		return rows.OrderByDescending(r => r.PercentSold).Take(10).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Small shared helpers
	// ═══════════════════════════════════════════════════════════════

	// product id -> product, so finding a sale line's product is one quick lookup instead of a search.
	public static Dictionary<int, ProductDetailResponse> MakeProductLookup(List<ProductDetailResponse> products)
	{
		var productsById = new Dictionary<int, ProductDetailResponse>();
		foreach (var product in products)
		{
			productsById[product.Id] = product;
		}
		return productsById;
	}

	// What makes two sale lines / snapshots "the same product".
	// Normally the product id (it never changes, even if the SKU or name does).
	// If the product was deleted (id is null), fall back to the SKU + name that were saved with the sale.
	// DATA-1: the name too, because SKUs are optional now: two deleted products with no SKU must not merge into one row.
	public static string ProductKey(int? productId, string sku, string name)
	{
		if (productId is not null) return "id:" + productId.Value;
		return "gone:" + sku + "|" + name;
	}
}
