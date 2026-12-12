namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9: body for POST password/change/
public class ChangePasswordRequest
{
	public string CurrentPassword { get; set; } = "";      // JSON "current_password"
	public string NewPassword { get; set; } = "";          // JSON "new_password"
	public string NewPasswordConfirm { get; set; } = "";   // JSON "new_password_confirm"
}
