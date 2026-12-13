namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: the account's layout profiles ("Phone", "Desktop"...). Devices using the same profile stay matched (Q27).
// Changing a profile's SETTINGS works offline (saved on the phone at once, sent through the outbox, last change wins).
// Making, renaming and deleting a profile need the internet (plan decision D3).
public interface ILayoutProfileService
{
	// The cached profiles changed (a refresh found something new, or a save): pages re-read and redraw.
	event Action? ProfilesChanged;

	Task<List<LayoutProfileModel>> GetProfilesAsync();   // cache first, refreshed in the background

	// The profile THIS device uses. The first time on a device it links to (or makes) one, see LayoutProfilePicker.
	// Never fails: offline with nothing cached it gives the platform defaults with Id 0 (not saved; tried again next start).
	Task<LayoutProfileModel> GetCurrentAsync();
	Task UseProfileAsync(int profileId);                 // "this device now uses that profile" (the settings screen)
	Task RefreshAsync();                                 // ask the server now and wait (start-up uses it)

	Task<(bool Success, string? Error)> SaveSettingsAsync(int profileId, LayoutSettings settings);   // works offline
	Task<(bool Success, LayoutProfileModel? Profile, string? Error)> CreateAsync(string name, LayoutSettings settings);
	Task<(bool Success, string? Error)> RenameAsync(int profileId, string name);
	Task<(bool Success, string? Error)> DeleteAsync(int profileId);

	Task ApplyServerReplyAsync(LayoutProfileResponse reply);   // SyncEngine: a queued settings change was saved (review fix #2)
}
