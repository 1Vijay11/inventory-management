namespace Blazor_Maui_Inventory_webapp.Models.Common;

public class PageMessage
{
	public Guid Id { get; } = Guid.NewGuid();
	public string Text { get; set; } = "";
	public string CssTag { get; set; } = "success"; // "success" ─── "warning" ─── "danger"
	public bool Keep { get; set; }
}
