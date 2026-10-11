namespace Blazor_Maui_Inventory_webapp.Models.Offline;

public class StockChangePayload
{
	public int ProductId { get; set; }
	public string Action { get; set; } = "";   // "add" or "minus"
}