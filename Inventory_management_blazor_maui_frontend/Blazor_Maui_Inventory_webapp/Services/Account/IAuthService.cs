namespace Blazor_Maui_Inventory_webapp.Services.Account;

public interface IAuthService
{
	Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password);
	Task<(bool Success, string? ErrorMessage)> SignupAsync(string username, string email, string password, string passwordConfirm,
		bool acceptTerms, bool confirm18Plus);
	// Emailed code (2FA, and since F9c also "verify your email" after signup). The challenge secret stays private inside AuthService.
	bool IsWaitingForCode { get; }          // true after signup or a right password, until the code works or the attempt dies
	string PendingCodeEmailHint { get; }
	int PendingCodeResendIn { get; }        // seconds before "Resend" is allowed, as the server said
	bool IsVerifyingEmail { get; }          // F9c: true = the code also verifies a new account's email (code page wording)

	Task<(bool Success, string? ErrorMessage)> VerifyLoginCodeAsync(string code);
	Task<(bool Success, int WaitSeconds, string? ErrorMessage)> ResendLoginCodeAsync();
	Task LogoutAsync();
	// Opens Google sign-in in the browser. (false, null) = the user cancelled: show nothing.
	Task<(bool Success, string? ErrorMessage)> GoogleSignInAsync();

	// A8: Google sign-in found an existing account with the same email. The ticket stays private inside AuthService;
	// the Link Google page asks for that account's password.
	bool IsWaitingForGoogleLink { get; }
	string PendingGoogleLinkEmailHint { get; }
	Task<(bool Success, string? ErrorMessage)> ConfirmGoogleLinkAsync(string password);

	// A8: Settings → Connect / Disconnect Google (signed in; both re-check the password)
	Task<(bool Success, string? ErrorMessage)> ConnectGoogleAsync(string password);
	Task<(bool Success, string? ErrorMessage)> DisconnectGoogleAsync(string password);

	// A9c: forgot password (signed out). Step 1 asks for a code (the challenge stays private inside AuthService),
	// step 2 sends the code + the new password. Afterwards the user signs in normally.
	Task<(bool Success, string? ErrorMessage)> ForgotPasswordAsync(string email);
	Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(string code, string newPassword, string newPasswordConfirm);

	// A9d: delete the account. Accounts with a password confirm with it; Google-only accounts ask for an emailed code first.
	// On success the server has deleted everything AND this phone forgets everything (token, cache file, photos, pending files).
	Task<(bool Success, string? EmailHint, string? ErrorMessage)> StartDeleteAccountCodeAsync();
	Task<(bool Success, string? ErrorMessage)> DeleteAccountAsync(string password, string code);
	Task ForgetDeletedAccountAsync();   // G26: the account was deleted on another device → wipe it from this one
}