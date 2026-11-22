namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// Outbox payloads for market mode that are MORE than the plain request body.
// (The other market operations store their request class directly: StartMarketRequest, SaveNotesRequest,
//  CreateExpenseRequest, UpdateSaleRequest.)

// CreateSale: the request to send, PLUS the phone-only ids the lines were given.
// Why the line ids: when the server answers with the real line ids, we must know which phone-only line
// became which real line, so queued edits ("line -7 -> quantity 3") can be pointed at the real line.
// LocalItemIds[i] belongs to Request.Items[i]. They are matched to the server's lines by product id
// (a sale never has the same product on two lines, because the cart keeps one line per product).
public class SalePayload
{
	public CreateSaleRequest Request { get; set; } = new();
	public List<int> LocalItemIds { get; set; } = new();
}

// RemoveSaleItem: which line to remove. (The sale itself is the row's EntityId.)
public class SaleItemPayload
{
	public int SaleItemId { get; set; }
}
