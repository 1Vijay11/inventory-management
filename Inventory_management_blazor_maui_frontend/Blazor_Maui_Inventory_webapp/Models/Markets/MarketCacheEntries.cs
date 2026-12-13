using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Markets;

// ═══════════════════════════════════════════════════════════════
//  MARKET MODE — the local SQLite tables (the cache)
// ═══════════════════════════════════════════════════════════════
// One table per server model, same fields. Pages never read these directly:
// the services turn them back into the models in MarketModels.cs.
//
// Rules (copied from ProductCacheEntry):
//  - [PrimaryKey] is the SERVER's id, with NO AutoIncrement. Later (offline writes) a market or sale
//    made on the phone can be saved with a negative id (-1, -2 ...) and swapped for the real id after sync.
//  - Child rows keep their parent's id (MarketId, SaleId). [Indexed] makes "every sale for market 7" quick.
//
// Dates: SQLite saves a DateTime as a plain number and forgets that it was UTC.
// So when a service reads a row back it must mark the date as UTC again
// (DateTime.SpecifyKind(value, DateTimeKind.Utc)) before turning it into local time for the screen.

[Table("MarketCache")]
public class MarketCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public string? Notes { get; set; }
	public DateTime StartedAt { get; set; }
	public DateTime? EndedAt { get; set; }
	public bool IsActive { get; set; }
}

[Table("SaleCache")]
public class SaleCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }

	[Indexed]
	public int MarketId { get; set; }

	public DateTime CreatedAt { get; set; }
	public DateTime? SoldAt { get; set; }   // F3d. Empty for rows saved before the update (sqlite-net adds the column by itself)
	public string PaymentMethod { get; set; } = "";
	public string CustomerType { get; set; } = "";
	public decimal Subtotal { get; set; }
	public decimal DiscountAmount { get; set; }
	public decimal TipAmount { get; set; }
	public decimal Total { get; set; }
}

[Table("SaleItemCache")]
public class SaleItemCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }

	[Indexed]
	public int SaleId { get; set; }

	public int? ProductId { get; set; }
	public string ProductNameSnapshot { get; set; } = "";
	public string ProductSkuSnapshot { get; set; } = "";   // DATA-1: text, the SKU it was sold under
	public decimal UnitPriceSnapshot { get; set; }
	public int Quantity { get; set; }
	public decimal LineTotal { get; set; }
	public decimal? UnitCostSnapshot { get; set; }   // DATA-2: a new nullable column, so old rows just read null (no cache rebuild)
}

[Table("StockSnapshotCache")]
public class StockSnapshotCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }

	[Indexed]
	public int MarketId { get; set; }

	public int? ProductId { get; set; }
	public string ProductNameSnapshot { get; set; } = "";
	public string ProductSkuSnapshot { get; set; } = "";   // DATA-1: text, the SKU it was sold under
	public int StockAtStart { get; set; }
}

[Table("MarketExpenseCache")]
public class MarketExpenseCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }

	[Indexed]
	public int MarketId { get; set; }

	public string Description { get; set; } = "";
	public decimal Amount { get; set; }
	public DateTime CreatedAt { get; set; }
}

// The cart for the sale being rung up right now. This one ONLY lives on the phone:
// the server never sees it. When "Add sale" is pressed, the whole cart is sent as one request
// and then this table is emptied. Kept in SQLite (not just memory) so a crash mid-sale loses nothing.
[Table("CartLine")]
public class CartLineCacheEntry
{
	// One row per product: tapping the same product again just adds 1 to Quantity.
	[PrimaryKey]
	public int ProductId { get; set; }

	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public string Name { get; set; } = "";

	// Only for showing the running total on screen. The server uses its OWN price when the sale is saved.
	public decimal UnitPrice { get; set; }

	public int Quantity { get; set; }
}
