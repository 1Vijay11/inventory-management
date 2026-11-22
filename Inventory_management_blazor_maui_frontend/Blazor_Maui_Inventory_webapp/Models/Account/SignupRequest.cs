namespace Blazor_Maui_Inventory_webapp.Models.Account;

public class SignupRequest
{
	public string Username { get; set; } = "";
	public string Email { get; set; } = "";
	public string Password { get; set; } = "";
	public string PasswordConfirm { get; set; } = "";
	public string DeviceName { get; set; } = "";
	public string Platform { get; set; } = "";
	public bool AcceptTerms { get; set; }   

	// The automatic snake_case naming would turn "Confirm18Plus" into "confirm18_plus" (no underscore before the 18),
	// which the server wouldn't recognise. This attribute spells the JSON name out exactly.
	[System.Text.Json.Serialization.JsonPropertyName("confirm_18_plus")]
	public bool Confirm18Plus { get; set; }
}
