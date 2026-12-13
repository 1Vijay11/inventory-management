using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Markets;

// ═══════════════════════════════════════════════════════════════
//  MARKET MODE — what the server sends (and what pages use)
// ═══════════════════════════════════════════════════════════════
// One class per Django model, with only that model's own fields.
// Each one matches a GET endpoint:  GET markets/  ->  List<MarketModel>  and so on.
// The shared JsonOptions turn the server's snake_case ("market_id") into these names ("MarketId").
//
// Nothing here is added up. Totals / stats are worked out later by the stats builders.

// GET markets/
public class MarketModel
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public string? Notes { get; set; }
	public DateTime StartedAt { get; set; }
	public DateTime? EndedAt { get; set; }    // null while the market is still running
	public bool IsActive { get; set; }
}

// GET sales/
public class SaleModel
{
	public int Id { get; set; }
	public int MarketId { get; set; }                 // which market this sale happened at
	public DateTime CreatedAt { get; set; }           // when the SERVER saved it (an offline sale: when it synced)
	public DateTime? SoldAt { get; set; }             // F3d: when the sale really happened (this phone's clock, checked by the server)

	// F3d: the time to SHOW and COUNT a sale by (charts, sale list, sorting). Falls back to CreatedAt for a sale
	// cached before this update (it has no SoldAt until the next refresh). Worked out, not stored or sent: [JsonIgnore].
	[JsonIgnore]
	public DateTime SaleTime => SoldAt ?? CreatedAt;
	public string PaymentMethod { get; set; } = "";   // "cash" or "card" (same text Django uses)
	public string CustomerType { get; set; } = "";    // "child", "teen", "young_adult" or "adult"
	public decimal Subtotal { get; set; }
	public decimal DiscountAmount { get; set; }
	public decimal TipAmount { get; set; }
	public decimal Total { get; set; }
}

// GET sale-items/
// The "Snapshot" fields are copies taken at the moment of the sale, so they never change
// even if the product is renamed, re-priced or deleted later.
public class SaleItemModel
{
	public int Id { get; set; }
	public int SaleId { get; set; }                   // which sale this line belongs to
	public int? ProductId { get; set; }               // null if the product was deleted later
	public string ProductNameSnapshot { get; set; } = "";
	public string ProductSkuSnapshot { get; set; } = "";   // DATA-1: text, the SKU it was sold under
	public decimal UnitPriceSnapshot { get; set; }
	public int Quantity { get; set; }
	public decimal LineTotal { get; set; }
	// DATA-2: what one item COST to make when it was sold (the product's Cost at that moment). null = no cost was set,
	// or the sale was made on this phone and the server's copy hasn't come back yet (the server fills it when it saves the sale).
	public decimal? UnitCostSnapshot { get; set; }
}

// GET stock-snapshots/
// How much of each product there was when the market started. Used for "% sold".
public class StockSnapshotModel
{
	public int Id { get; set; }
	public int MarketId { get; set; }
	public int? ProductId { get; set; }               // null if the product was deleted later
	public string ProductNameSnapshot { get; set; } = "";
	public string ProductSkuSnapshot { get; set; } = "";   // DATA-1: text, the SKU it was sold under
	public int StockAtStart { get; set; }
}

// GET market-expenses/
public class MarketExpenseModel
{
	public int Id { get; set; }
	public int MarketId { get; set; }
	public string Description { get; set; } = "";
	public decimal Amount { get; set; }
	public DateTime CreatedAt { get; set; }
}
