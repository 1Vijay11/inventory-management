using Blazor_Maui_Inventory_webapp.Models.Settings;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: which layout profile THIS device uses. Kept apart from LayoutProfileService (no database, no server) so the
// layoutcheck mini test can try every case.
public static class LayoutProfilePicker
{
	// = FieldLimits.LayoutProfilesMax (written here too so the mini test can link this file on its own)
	private const int ProfilesMax = 10;

	// profiles:     this account's profiles (from the cache)
	// savedId:      the profile this device used last time (DeviceStateEntry), null = this device never picked one
	// platformName: "Windows", "Android", "iPhone" (LayoutSettings.ProfileNameFor)
	// Returns the id to use, or null = "make a new profile for this device".
	public static int? Pick(List<LayoutProfileModel> profiles, int? savedId, string platformName)
	{
		if (profiles.Count == 0) return null;

		// Step 1: the profile this device used before, if it still exists
		if (savedId is int saved)
		{
			foreach (var profile in profiles)
			{
				if (profile.Id == saved) return saved;
			}
			// It was deleted on another device (D5): move to the first one left
			return LowestId(profiles);
		}

		// Step 2: first time on this device: a profile named like the platform ("android" counts as "Android")
		foreach (var profile in profiles)
		{
			if (string.Equals(profile.Name, platformName, StringComparison.OrdinalIgnoreCase)) return profile.Id;
		}

		// Step 3: none. Make a new one, unless the account is already at the limit: then share the first one.
		if (profiles.Count >= ProfilesMax) return LowestId(profiles);
		return null;
	}

	private static int LowestId(List<LayoutProfileModel> profiles)
	{
		var lowest = profiles[0].Id;
		foreach (var profile in profiles)
		{
			if (profile.Id < lowest) lowest = profile.Id;
		}
		return lowest;
	}
}
