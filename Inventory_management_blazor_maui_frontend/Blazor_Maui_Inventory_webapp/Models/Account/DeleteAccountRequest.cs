namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9d: body for POST account/delete/. Password for accounts that have one; ChallengeToken + Code for Google-only accounts.
public class DeleteAccountRequest
{
	public string Confirm { get; set; } = "";           // must be exactly "DELETE"
	public string Password { get; set; } = "";
	public string ChallengeToken { get; set; } = "";    // JSON "challenge_token"
	public string Code { get; set; } = "";
}
