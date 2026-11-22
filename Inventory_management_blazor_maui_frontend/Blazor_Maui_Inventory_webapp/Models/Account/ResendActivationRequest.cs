namespace Blazor_Maui_Inventory_webapp.Models.Account;

// Body for POST activate/resend/. A username OR an email both work on the server.
public class ResendActivationRequest
{
	public string Username { get; set; } = "";
}