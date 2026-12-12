namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9: body for POST password/set/ (Google-only accounts: emailed code + the new password)
public class SetPasswordRequest
{
	public string ChallengeToken { get; set; } = "";       // JSON "challenge_token"
	public string Code { get; set; } = "";
	public string NewPassword { get; set; } = "";          // JSON "new_password"
	public string NewPasswordConfirm { get; set; } = "";   // JSON "new_password_confirm"
}
