using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9f: body for POST terms/accept/
public class AcceptTermsRequest
{
	public string TermsVersion { get; set; } = "";   // JSON "terms_version"
	public bool AcceptTerms { get; set; }            // JSON "accept_terms"

	[JsonPropertyName("confirm_18_plus")]            // same fix as SignupRequest: snake_case would make "confirm18_plus"
	public bool Confirm18Plus { get; set; }

	// F8f: the username a brand-new Google account picked on "One last step" (JSON "username").
	// Left out of the JSON when null (every re-accept), because the server refuses a username after the first time.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Username { get; set; }
}
