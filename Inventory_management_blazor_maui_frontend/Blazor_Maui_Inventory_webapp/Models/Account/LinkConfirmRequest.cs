namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A8: body for POST google/link/confirm/ (the existing account's password + the waiting ticket)
public class LinkConfirmRequest
{
	public string LinkTicket { get; set; } = "";   // JSON "link_ticket"
	public string Password { get; set; } = "";
	public string DeviceName { get; set; } = "";
	public string Platform { get; set; } = "";
}
