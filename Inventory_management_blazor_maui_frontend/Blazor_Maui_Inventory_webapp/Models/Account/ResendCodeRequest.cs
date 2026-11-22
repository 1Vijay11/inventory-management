namespace Blazor_Maui_Inventory_webapp.Models.Account;

// Body for POST login/resend/
public class ResendCodeRequest
{
	public string ChallengeToken { get; set; } = "";
}