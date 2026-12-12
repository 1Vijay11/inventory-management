namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A8: body for "confirm it's you" requests while signed in (google/disconnect/). (F6c: google/link-ticket/ is gone;
// Connect Google sends its password inside GoogleExchangeRequest.)
public class PasswordRequest
{
	public string Password { get; set; } = "";
}
