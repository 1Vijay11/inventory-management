using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Markets;

// ═══════════════════════════════════════════════════════════════
//  MARKET MODE — what the app SENDS to the write endpoints, and the replies that aren't a plain model
// ═══════════════════════════════════════════════════════════════
// Property names are PascalCase here; the shared JsonOptions send them as snake_case ("market_id").
// Full list of endpoints + example bodies: claude-notes/market-mode/02-backend-endpoints.md

// POST markets/create/
public class StartMarketRequest
{
	public string Name { get; set; } = "";
	public string Notes { get; set; } = "";

	// F3d: when the market was started on this phone (it may reach the server much later, if offline).
	// Saved in the outbox payload, so a retry sends the same time. A start queued by the OLD app version has none:
	// then the key is left out (WhenWritingNull) and the server uses its own time, like before.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public DateTime? StartedAt { get; set; }
}

// Reply from markets/create/: the new market AND the stock snapshots the server took for it
public class StartMarketResponse
{
	public MarketModel Market { get; set; } = new();
	public List<StockSnapshotModel> StockSnapshots { get; set; } = new();
}

// PUT markets/<id>/update/   (only the notes — the server leaves the name alone when it isn't sent)
public class SaveNotesRequest
{
	public string Notes { get; set; } = "";
}

// POST market-expenses/create/
public class CreateExpenseRequest
{
	public int MarketId { get; set; }
	public string Description { get; set; } = "";
	public decimal Amount { get; set; }
}

// POST sales/create/   (the whole cart in one go)
public class CreateSaleRequest
{
	public int MarketId { get; set; }
	public string PaymentMethod { get; set; } = "";
	public string CustomerType { get; set; } = "";
	public decimal DiscountAmount { get; set; }
	public decimal TipAmount { get; set; }
	public List<SaleLineRequest> Items { get; set; } = new();

	// F3d: when the sale was completed on this phone (same idea as StartMarketRequest.StartedAt: kept in the
	// outbox payload so a retry sends the same time; missing in old queued sales -> the server uses its time).
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public DateTime? SoldAt { get; set; }
}

public class SaleLineRequest
{
	public int ProductId { get; set; }
	public int Quantity { get; set; }
}

// PUT sales/<id>/update/   (the edit page always sends every field)
public class UpdateSaleRequest
{
	public string PaymentMethod { get; set; } = "";
	public string CustomerType { get; set; } = "";
	public decimal DiscountAmount { get; set; }
	public decimal TipAmount { get; set; }

	// sale ITEM id (as text, because JSON object keys are always text) -> new quantity
	public Dictionary<string, int> Quantities { get; set; } = new();
}

// Reply from sales/create/, sales/<id>/update/ and sale-items/<id>/delete/
public class SaleWithItemsResponse
{
	public SaleModel Sale { get; set; } = new();
	public List<SaleItemModel> Items { get; set; } = new();

	// F3a/F3b: products whose stock on the SERVER was lower than the quantity sold (it stopped at 0).
	// Only sent by sales/create/ and sales/<id>/update/; empty otherwise. The app only logs it: the user
	// already got a notice from the phone's own check when the sale was saved (SaleService.BuildStockNoticeAsync).
	public List<int> StockClampedProductIds { get; set; } = new();
}

// One line of the cart on the "Log New Sale" page (the cart only lives on the phone)
public class CartLineModel
{
	public int ProductId { get; set; }
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public string Name { get; set; } = "";
	public decimal UnitPrice { get; set; }    // for showing the total only; the server uses its own price
	public int Quantity { get; set; }

	public decimal LineTotal => UnitPrice * Quantity;
}
