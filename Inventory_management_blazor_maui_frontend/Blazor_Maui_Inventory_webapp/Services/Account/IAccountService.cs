namespace Blazor_Maui_Inventory_webapp.Services.Account;

// A9: everything on the Account page that isn't signing in or out. Kept apart from AuthService so that one doesn't keep growing.
public interface IAccountService
{
	// The devices this account is signed in on (newest first)
	Task<(bool Success, List<DeviceSessionModel> Devices, string? ErrorMessage)> GetDevicesAsync();

	// Sign out ONE other device (its token is deleted on the server; its next request gets 401)
	Task<(bool Success, string? ErrorMessage)> SignOutDeviceAsync(int sessionId);

	// Sign out every device EXCEPT this one. Count = how many were signed out.
	Task<(bool Success, int Count, string? ErrorMessage)> SignOutOtherDevicesAsync();

	// A9b: change the password (current one needed). The server signs out every OTHER device.
	Task<(bool Success, int SignedOutDevices, string? ErrorMessage)> ChangePasswordAsync(string currentPassword, string newPassword, string newPasswordConfirm);

	// A9b: Google-only accounts. Step 1 emails a code (the challenge stays private inside AccountService),
	// step 2 sends the code + the new password.
	Task<(bool Success, string? EmailHint, string? ErrorMessage)> StartSetPasswordAsync();
	Task<(bool Success, string? ErrorMessage)> SetPasswordAsync(string code, string newPassword, string newPasswordConfirm);

	// A9e: download my data. Saves the zip and returns where it is
	// (Windows: the Downloads folder; phones: the app's cache folder, then the page opens the share sheet).
	Task<(bool Success, string? FilePath, string? ErrorMessage)> DownloadMyDataAsync();

	// A9f: agree to the current Terms of Service + Privacy Policy.
	// F8f: username = the name a brand-new Google account picked on "One last step"; null for every re-accept.
	Task<(bool Success, string? ErrorMessage)> AcceptTermsAsync(string? username);
}
