namespace Blazor_Maui_Inventory_webapp.Services.Account;

public interface IAuthService
{
	Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password);
	Task<(bool Success, string? ErrorMessage)> SignupAsync(string username, string email, string password, string passwordConfirm,
		bool acceptTerms, bool confirm18Plus);
	Task<(bool Success, string? ErrorMessage)> ResendActivationAsync(string usernameOrEmail);

	// Who is waiting to activate their account right now (null = nobody). Kept in memory only.
	// Set after signup, or when login says "not activated". Read by the Check Email page.
	string? PendingActivationUsername { get; }
	string PendingActivationEmailHint { get; }
	// Sign-in code (2FA). The challenge secret itself stays private inside AuthService.
	bool IsWaitingForCode { get; }          // true after a right password, until the code works or the attempt dies
	string PendingCodeEmailHint { get; }
	int PendingCodeResendIn { get; }        // seconds before "Resend" is allowed, as the server said

	Task<(bool Success, string? ErrorMessage)> VerifyLoginCodeAsync(string code);
	Task<(bool Success, int WaitSeconds, string? ErrorMessage)> ResendLoginCodeAsync();
	Task LogoutAsync();
}