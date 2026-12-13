namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: the account's layout profiles ("Phone", "Desktop"...). Devices using the same profile stay matched (Q27).
// Changing a profile's SETTINGS works offline (saved on the phone at once, sent through the outbox, last change wins).
// Making, renaming and deleting a profile need the internet (plan decision D3).
public interface ILayoutProfileService
{
	// The cached profiles changed (a refresh found something new, or a save): pages re-read and redraw.
	event Action? ProfilesChanged;

	Task<List<LayoutProfileModel>> GetProfilesAsync();   // cache first, refreshed in the background
	Task RefreshAsync();                                 // ask the server now and wait (start-up uses it)

	Task<(bool Success, string? Error)> SaveSettingsAsync(int profileId, LayoutSettings settings);   // works offline
	Task<(bool Success, LayoutProfileModel? Profile, string? Error)> CreateAsync(string name, LayoutSettings settings);
	Task<(bool Success, string? Error)> RenameAsync(int profileId, string name);
	Task<(bool Success, string? Error)> DeleteAsync(int profileId);
}
