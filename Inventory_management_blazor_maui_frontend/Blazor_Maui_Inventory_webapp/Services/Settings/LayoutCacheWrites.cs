using Blazor_Maui_Inventory_webapp.Models.Settings;
using SQLite;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// P3-2 Step 4, bug B-29: the one cache write that saving a layout's settings makes.
// Kept apart from LayoutProfileService (nothing from MAUI here) so the layoutcheck mini test can run it on a real SQLite file.
public static class LayoutCacheWrites
{
	// Writes ONLY the settings column of one cached layout profile.
	//
	// Why not "read the row, change it, write the row back" (what the service did before)? A background refresh can land
	// between that read and that write. Writing the whole row back then puts the OLD name and time over the refresh's new
	// ones. One UPDATE of one column never holds an old copy of the row, so there's nothing stale to write back.
	//
	// Returns false when there's no such profile in the cache (deleted meanwhile): nothing is written.
	public static bool SaveSettingsJson(SQLiteConnection db, int profileId, string settingsJson)
	{
		var rowsChanged = db.Execute("UPDATE LayoutProfileCache SET SettingsJson = ? WHERE Id = ?", settingsJson, profileId);
		return rowsChanged == 1;
	}
}
