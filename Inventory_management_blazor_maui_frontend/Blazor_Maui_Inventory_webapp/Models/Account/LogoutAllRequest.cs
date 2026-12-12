namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9: body for POST logout-all/. KeepCurrent = true → "sign out all OTHER devices" (this one stays signed in).
public class LogoutAllRequest
{
	public bool KeepCurrent { get; set; }   // JSON "keep_current"
}
