using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Account;

// Body for POST google/exchange/
public class GoogleExchangeRequest
{
	public string Code { get; set; } = "";          // the one-time code from the browser
	public string CodeVerifier { get; set; } = "";  // JSON "code_verifier": the secret only this app has
	public string DeviceName { get; set; } = "";
	public string Platform { get; set; } = "";

	// F6c: only for Settings → Connect Google. Intent = "connect" + the user's password; the app's token goes in the
	// Authorization header by itself (AuthHeaderHandler), and that token says WHICH account Google is connected to.
	// A normal sign-in leaves both null, and then the keys are left out of the JSON completely (WhenWritingNull),
	// because the server refuses any intent other than "connect" (and a sign-in has no password to send).
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Intent { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Password { get; set; }
}