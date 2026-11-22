namespace Blazor_Maui_Inventory_webapp.Models.Account;

// Body for POST login/verify/. The token is made HERE now, so the device name goes here too.
public class VerifyCodeRequest
{
	public string ChallengeToken { get; set; } = "";
	public string Code { get; set; } = "";
	public string DeviceName { get; set; } = "";
	public string Platform { get; set; } = "";
}