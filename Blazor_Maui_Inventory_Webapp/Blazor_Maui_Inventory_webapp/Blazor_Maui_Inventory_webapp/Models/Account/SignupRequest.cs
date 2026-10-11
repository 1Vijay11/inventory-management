namespace Blazor_Maui_Inventory_webapp.Models.Account;

public class SignupRequest
{
	public string Username { get; set; } = "";
	public string Email { get; set; } = "";
	public string Password { get; set; } = "";
	public string PasswordConfirm { get; set; } = "";
}
