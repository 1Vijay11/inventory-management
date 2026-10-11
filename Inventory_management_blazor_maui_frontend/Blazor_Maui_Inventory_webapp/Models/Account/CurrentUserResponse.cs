namespace Blazor_Maui_Inventory_webapp.Models.Account;

public class CurrentUserResponse
{
	public int UserId { get; set; }
	public string Username { get; set; } = "";
	public string Email { get; set; } = "";
}