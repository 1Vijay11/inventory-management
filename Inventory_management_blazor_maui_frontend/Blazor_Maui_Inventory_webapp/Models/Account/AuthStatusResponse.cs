namespace Blazor_Maui_Inventory_webapp.Models.Account;

// The server's "here's what happened" replies that AREN'T a token:
// signup -> {"status": "activation_sent", "email_hint": "j•••@gmail.com"}
// login before activating -> 403 {"status": "not_activated", "error": "...", "email_hint": "..."}
public class AuthStatusResponse
{
	public string? Status { get; set; }
	public string? Error { get; set; }
	public string? EmailHint { get; set; }   // JSON "email_hint" (snake_case is automatic)

	public string? ChallengeToken { get; set; }   // JSON "challenge_token": the sign-in attempt the code belongs to
	public int? ResendIn { get; set; }            // JSON "resend_in": seconds to wait before "Resend" works
	public int? AttemptsLeft { get; set; }        // JSON "attempts_left": after a wrong code
}