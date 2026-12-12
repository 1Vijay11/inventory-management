namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9: reply from POST logout-all/
public class LogoutAllResponse
{
	public int SignedOutDevices { get; set; }   // JSON "signed_out_devices"
}
