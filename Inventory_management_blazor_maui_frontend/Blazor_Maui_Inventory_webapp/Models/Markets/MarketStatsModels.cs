namespace Blazor_Maui_Inventory_webapp.Models.Markets;

// ═══════════════════════════════════════════════════════════════
//  MARKET MODE — the stats results
// ═══════════════════════════════════════════════════════════════
// What MarketStatsBuilder / DashboardStatsBuilder hand back, and what the market pages show.
// Nothing here comes from the server: it is all worked out on the phone from the cached lists.
// Names follow the old Python dict keys (services.py) so the two are easy to compare.

// Everything the Market Detail page (one market) shows.
public class MarketDetailStats
{
	public MarketModel Market { get; set; } = new();

	// ── The totals at the top ──
	public decimal TotalRevenue { get; set; }
	public decimal TotalTips { get; set; }
	public decimal TotalDiscounts { get; set; }
	public int TotalTransactions { get; set; }
	public decimal CashTotal { get; set; }
	public decimal CardTotal { get; set; }
	public decimal AvgSale { get; set; }
	public decimal TotalExpenses { get; set; }
	public decimal TotalProfit { get; set; }        // revenue minus expenses
	public int TotalItemsSold { get; set; }

	// ── Lists ──
	public List<SaleModel> Sales { get; set; } = new();                  // this market's sales, newest first
	public List<MarketExpenseModel> Expenses { get; set; } = new();      // oldest first
	public List<CustomerTypeRow> CustomerBreakdown { get; set; } = new();
	public List<CategorySalesRow> CategoryStats { get; set; } = new();
	public List<HourRow> Hourly { get; set; } = new();                   // in clock order
	public List<ColourRow> ColourStats { get; set; } = new();
	public List<SoldRow> TopProductsByQty { get; set; } = new();         // top 10, grouped by subcategory
	public List<SoldRow> TopProductsByRevenue { get; set; } = new();     // top 10, grouped by subcategory
	public List<PercentSoldRow> TopProductsByPercentSold { get; set; } = new();   // top 10
	public List<SoldRow> CombinedItemsSold { get; set; } = new();        // everything sold, grouped, most sold first
}

// Everything the Market Dashboard (all ENDED markets together) shows.
public class DashboardStats
{
	public List<PastMarketRow> PastMarkets { get; set; } = new();        // most recently ended first
	public int MarketCount { get; set; }

	public decimal TotalRevenueAll { get; set; }
	public decimal TotalProfitAll { get; set; }
	public decimal AvgMarketRevenue { get; set; }
	public decimal AvgMarketProfit { get; set; }
	public decimal AvgMarketTransactions { get; set; }
	public decimal AvgSaleValue { get; set; }

	public List<SoldRow> BestSellersByQty { get; set; } = new();         // top 10, grouped by subcategory
	public List<SoldRow> BestSellersByRevenue { get; set; } = new();     // top 10, grouped by subcategory
	public List<AveragePercentSoldRow> BestSellersByPercentSold { get; set; } = new();   // top 10
	public List<CustomerTypeRow> CustomerBreakdown { get; set; } = new();
	public List<CategorySalesRow> CategoryStats { get; set; } = new();
	public List<ColourRow> ColourStats { get; set; } = new();
	public List<HourRow> AverageHourly { get; set; } = new();            // average per market, in clock order
}

// ── Row types ──

// One hour of the day, e.g. "2 PM".
public class HourRow
{
	public int Hour { get; set; }               // 0-23, only used to sort
	public string Label { get; set; } = "";     // "9 AM", "12 PM"
	public decimal Revenue { get; set; }        // dashboard: average per market
	public decimal ItemsSold { get; set; }      // dashboard: average per market (so it can be 2.5)
	public int SalesCount { get; set; }         // detail page only
}

// "Products sold" row. Either one product, or a subcategory group with its products in Children
// (same idea as ProductListItem on the inventory page).
public class SoldRow
{
	public string Type { get; set; } = "product";   // "product" or "subcategory"
	public string Name { get; set; } = "";
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)                    // product rows only
	public int? SubCategoryId { get; set; }         // group row: its own id (the expand/collapse key). Product row: the group it's in (null = none)
	public decimal UnitPrice { get; set; }          // product: its price. Group: the cheapest child.
	public int TotalQty { get; set; }
	public decimal TotalRevenue { get; set; }
	public List<SoldRow> Children { get; set; } = new();
}

public class CustomerTypeRow
{
	public string CustomerType { get; set; } = "";   // "young_adult" etc. (the page turns it into "Young Adult")
	public int Count { get; set; }
	public decimal TotalSpent { get; set; }
}

public class CategorySalesRow
{
	public int CategoryId { get; set; }
	public string Name { get; set; } = "";
	public int TotalQty { get; set; }
	public decimal TotalRevenue { get; set; }
}

public class ColourRow
{
	public string Colour { get; set; } = "";   // "Pink"
	public int Qty { get; set; }
	public decimal Revenue { get; set; }
}

// Detail page: how much of its starting stock a product sold at THIS market.
public class PercentSoldRow
{
	public string ProductName { get; set; } = "";
	public int QtySold { get; set; }
	public int StartingStock { get; set; }
	public decimal PercentSold { get; set; }   // 0-100, 1 decimal place
}

// Dashboard: the same idea, averaged over every market the product was at.
public class AveragePercentSoldRow
{
	public string ProductName { get; set; } = "";
	public decimal PercentSold { get; set; }
	public decimal AvgStockMade { get; set; }
	public decimal AvgQtySold { get; set; }
	public int MarketsCounted { get; set; }
}

public class PastMarketRow
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public DateTime StartedAt { get; set; }
	public DateTime? EndedAt { get; set; }
	public decimal TotalRevenue { get; set; }
	public int TransactionCount { get; set; }
}
