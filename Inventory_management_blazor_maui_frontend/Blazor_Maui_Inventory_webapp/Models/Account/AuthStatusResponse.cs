namespace Blazor_Maui_Inventory_webapp.Models.Account;

// The server's "here's what happened" replies that AREN'T a token, e.g.:
// signup, or login with the right password -> {"status": "code_required", "challenge_token": "...", "email_hint": "j•••@gmail.com",
//                                              "resend_in": 60, "verify_email": true/false}
// a wrong code -> 400 {"error": "That code isn't right.", "attempts_left": 4}
public class AuthStatusResponse
{
	public string? Status { get; set; }
	public string? Error { get; set; }
	public string? Code { get; set; }        // FIX-1: JSON "code", the API's short word for an error ("throttled"...)
	public string? EmailHint { get; set; }   // JSON "email_hint" (snake_case is automatic)

	public string? ChallengeToken { get; set; }   // JSON "challenge_token": the sign-in attempt the code belongs to
	public int? ResendIn { get; set; }            // JSON "resend_in": seconds to wait before "Resend" works
	public int? AttemptsLeft { get; set; }        // JSON "attempts_left": after a wrong code
	public bool? VerifyEmail { get; set; }        // F9c: JSON "verify_email": true = this code also verifies a NEW account's email
	public string? LinkTicket { get; set; }       // A8: JSON "link_ticket": the "confirm" pass from a 409 link_required
}