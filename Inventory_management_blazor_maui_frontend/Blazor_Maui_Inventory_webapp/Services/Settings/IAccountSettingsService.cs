namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: the account settings and the business profile. Read from the cache first (works offline), refreshed in the background.
// Changing them needs the internet (AD-2): they change on every device, so they can't be changed on one device alone.
public interface IAccountSettingsService
{
	// Something new came from the server (a background refresh or a save): pages re-read and redraw.
	event Action? Changed;

	Task<AccountSettingsModel> GetSettingsAsync();
	Task<BusinessProfileModel> GetProfileAsync();

	Task<(bool Success, string? Error)> SaveSettingsAsync(AccountSettingsModel settings);
	Task<(bool Success, string? Error)> SaveProfileAsync(string displayName, string businessName, string businessType);
	Task<(bool Success, string? Error)> UploadLogoAsync(byte[] bytes, string fileName, string contentType);
	Task<(bool Success, string? Error)> RemoveLogoAsync();
}
