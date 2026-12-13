namespace Blazor_Maui_Inventory_webapp.Services.Markets;

// Works out every number on the Market Dashboard: all ENDED markets added together.
// This used to be compute_dashboard_stats in services.py.
//
// Anything that is the same maths as the detail page (customer mix, categories, colours, the grouped
// "products sold" rows) is NOT copied here: it calls the public methods in MarketStatsBuilder with a bigger list.
public static class DashboardStatsBuilder
{
	public static DashboardStats Build(
		List<MarketModel> allMarkets,
		List<SaleModel> allSales,
		List<SaleItemModel> allSaleItems,
		List<StockSnapshotModel> allSnapshots,
		List<MarketExpenseModel> allExpenses,
		List<ProductDetailResponse> products)
	{
		// ── Step 1: keep only ENDED markets, and the rows that belong to them ──
		var endedMarkets = new List<MarketModel>();
		var endedMarketIds = new HashSet<int>();
		foreach (var market in allMarkets)
		{
			if (!market.IsActive)
			{
				endedMarkets.Add(market);
				endedMarketIds.Add(market.Id);
			}
		}

		var sales = new List<SaleModel>();
		var saleIds = new HashSet<int>();
		foreach (var sale in allSales)
		{
			if (endedMarketIds.Contains(sale.MarketId))
			{
				sales.Add(sale);
				saleIds.Add(sale.Id);
			}
		}

		var items = allSaleItems.Where(i => saleIds.Contains(i.SaleId)).ToList();
		var snapshots = allSnapshots.Where(s => endedMarketIds.Contains(s.MarketId)).ToList();
		var expenses = allExpenses.Where(e => endedMarketIds.Contains(e.MarketId)).ToList();
		var productsById = MarketStatsBuilder.MakeProductLookup(products);

		// ── Step 2: work out each section ──
		var stats = new DashboardStats();
		stats.PastMarkets = BuildPastMarkets(endedMarkets, sales);
		stats.MarketCount = endedMarkets.Count;
		AddTotals(stats, sales, expenses);

		// Same grouping as the detail page, just across every ended market
		stats.BestSellersByQty = MarketStatsBuilder.SortSoldRows(MarketStatsBuilder.BuildSoldRows(items, productsById), byRevenue: false).Take(10).ToList();
		stats.BestSellersByRevenue = MarketStatsBuilder.SortSoldRows(MarketStatsBuilder.BuildSoldRows(items, productsById), byRevenue: true).Take(10).ToList();
		stats.BestSellersByPercentSold = BuildAveragePercentSold(sales, items, snapshots);

		stats.CustomerBreakdown = MarketStatsBuilder.BuildCustomerBreakdown(sales);
		stats.CategoryStats = MarketStatsBuilder.BuildCategoryStats(items, productsById);
		stats.ColourStats = MarketStatsBuilder.BuildColourStats(items);
		stats.AverageHourly = BuildAverageHourly(sales, items);

		return stats;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Past markets list (each with its own revenue and number of sales)
	// ═══════════════════════════════════════════════════════════════

	private static List<PastMarketRow> BuildPastMarkets(List<MarketModel> endedMarkets, List<SaleModel> sales)
	{
		var rowByMarketId = new Dictionary<int, PastMarketRow>();
		foreach (var market in endedMarkets)
		{
			rowByMarketId[market.Id] = new PastMarketRow
			{
				Id = market.Id,
				Name = market.Name,
				StartedAt = market.StartedAt,
				EndedAt = market.EndedAt,
			};
		}

		foreach (var sale in sales)
		{
			var row = rowByMarketId[sale.MarketId];
			row.TotalRevenue += sale.Total;
			row.TransactionCount += 1;
		}

		return rowByMarketId.Values.OrderByDescending(r => r.EndedAt).ToList();   // most recently ended first
	}

	// ═══════════════════════════════════════════════════════════════
	//  Totals + averages across every ended market
	// ═══════════════════════════════════════════════════════════════

	private static void AddTotals(DashboardStats stats, List<SaleModel> sales, List<MarketExpenseModel> expenses)
	{
		decimal totalExpenses = 0;
		foreach (var sale in sales)
		{
			stats.TotalRevenueAll += sale.Total;
		}
		foreach (var expense in expenses)
		{
			totalExpenses += expense.Amount;
		}
		stats.TotalProfitAll = Math.Round(stats.TotalRevenueAll - totalExpenses, 2);

		var transactions = sales.Count;

		// Every average is guarded so we never divide by 0
		if (stats.MarketCount > 0)
		{
			stats.AvgMarketRevenue = Math.Round(stats.TotalRevenueAll / stats.MarketCount, 2);
			stats.AvgMarketProfit = Math.Round(stats.TotalProfitAll / stats.MarketCount, 2);
			stats.AvgMarketTransactions = Math.Round((decimal)transactions / stats.MarketCount, 2);
		}
		if (transactions > 0)
		{
			stats.AvgSaleValue = Math.Round(stats.TotalRevenueAll / transactions, 2);
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  Best sellers by percentage sold — averaged across every market a product was at
	// ═══════════════════════════════════════════════════════════════
	// Work out "% of starting stock sold" at EACH market separately, then average those percentages.
	// That way one lucky (or unlucky) market doesn't skew things.

	// Collects one product's numbers from every market it was at, before averaging.
	private class PercentBucket
	{
		public string Name = "";
		public List<decimal> Percentages = new();
		public List<int> StartingStocks = new();
		public List<int> QuantitiesSold = new();
	}

	private static List<AveragePercentSoldRow> BuildAveragePercentSold(List<SaleModel> sales, List<SaleItemModel> items, List<StockSnapshotModel> snapshots)
	{
		// Step 1: which market each sale was at, so every sale line knows its market
		var marketIdBySaleId = new Dictionary<int, int>();
		foreach (var sale in sales)
		{
			marketIdBySaleId[sale.Id] = sale.MarketId;
		}

		// Step 2: how many of each product sold at each market. Key = "market id|product key"
		var quantityByMarketAndProduct = new Dictionary<string, int>();
		foreach (var item in items)
		{
			var key = marketIdBySaleId[item.SaleId] + "|" + MarketStatsBuilder.ProductKey(item.ProductId, item.ProductSkuSnapshot, item.ProductNameSnapshot);
			quantityByMarketAndProduct[key] = quantityByMarketAndProduct.GetValueOrDefault(key) + item.Quantity;
		}

		// Step 3: one snapshot = one product at one market. Work out that market's % and drop it in the product's bucket.
		var bucketByProduct = new Dictionary<string, PercentBucket>();
		foreach (var snapshot in snapshots)
		{
			if (snapshot.StockAtStart == 0) continue;   // can't divide by 0

			var productKey = MarketStatsBuilder.ProductKey(snapshot.ProductId, snapshot.ProductSkuSnapshot, snapshot.ProductNameSnapshot);
			var quantitySold = quantityByMarketAndProduct.GetValueOrDefault(snapshot.MarketId + "|" + productKey);

			if (!bucketByProduct.TryGetValue(productKey, out var bucket))
			{
				bucket = new PercentBucket();
				bucketByProduct[productKey] = bucket;
			}
			bucket.Name = snapshot.ProductNameSnapshot;
			bucket.Percentages.Add((decimal)quantitySold / snapshot.StockAtStart * 100);
			bucket.StartingStocks.Add(snapshot.StockAtStart);
			bucket.QuantitiesSold.Add(quantitySold);
		}

		// Step 4: average each product's numbers over however many markets it was at
		var rows = new List<AveragePercentSoldRow>();
		foreach (var bucket in bucketByProduct.Values)
		{
			var marketsCounted = bucket.Percentages.Count;
			rows.Add(new AveragePercentSoldRow
			{
				ProductName = bucket.Name,
				PercentSold = Math.Round(bucket.Percentages.Sum() / marketsCounted, 1),
				AvgStockMade = Math.Round((decimal)bucket.StartingStocks.Sum() / marketsCounted, 1),
				AvgQtySold = Math.Round((decimal)bucket.QuantitiesSold.Sum() / marketsCounted, 1),
				MarketsCounted = marketsCounted,
			});
		}

		return rows.OrderByDescending(r => r.PercentSold).Take(10).ToList();
	}

	// ═══════════════════════════════════════════════════════════════
	//  Average activity per hour
	// ═══════════════════════════════════════════════════════════════
	// For each hour: the total across all markets ÷ the number of markets that had a sale in that hour.
	// (Not every market was open at every hour, so dividing by ALL markets would make hours look too quiet.)

	private static List<HourRow> BuildAverageHourly(List<SaleModel> sales, List<SaleItemModel> items)
	{
		var quantityBySaleId = MarketStatsBuilder.QuantityPerSale(items);

		var revenueByHour = new Dictionary<int, decimal>();
		var itemsByHour = new Dictionary<int, int>();
		var marketIdsByHour = new Dictionary<int, HashSet<int>>();

		foreach (var sale in sales)
		{
			var hour = sale.SaleTime.ToLocalTime().Hour;   // F3d: when it happened, not when it synced

			revenueByHour[hour] = revenueByHour.GetValueOrDefault(hour) + sale.Total;
			itemsByHour[hour] = itemsByHour.GetValueOrDefault(hour) + quantityBySaleId.GetValueOrDefault(sale.Id);

			if (!marketIdsByHour.ContainsKey(hour)) marketIdsByHour[hour] = new HashSet<int>();
			marketIdsByHour[hour].Add(sale.MarketId);
		}

		var rows = new List<HourRow>();
		foreach (var hour in revenueByHour.Keys.OrderBy(h => h))   // clock order
		{
			var marketsThisHour = marketIdsByHour[hour].Count;
			rows.Add(new HourRow
			{
				Hour = hour,
				Label = MarketStatsBuilder.HourLabel(hour),
				Revenue = Math.Round(revenueByHour[hour] / marketsThisHour, 2),
				ItemsSold = Math.Round((decimal)itemsByHour[hour] / marketsThisHour, 1),
			});
		}
		return rows;
	}
}
