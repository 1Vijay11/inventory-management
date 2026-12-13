namespace Blazor_Maui_Inventory_webapp.Services.Haptics;

// Phase 2 (Task 7, plan P2-D10): when a button may give the phone a tiny buzz.
// Kept apart from HapticService (which uses MAUI) so the themecheck mini test can link this file on its own.
public static class HapticRules
{
	// platform = DeviceInfo.Current.Platform.ToString(): "Android", "iOS", "WinUI", "MacCatalyst"...
	public static bool ShouldBuzz(string platform, bool reduceMotion)
	{
		// "Reduce motion" means fewer things moving AND buzzing: the user asked for a calmer app
		if (reduceMotion) return false;

		// Only phones buzz. Windows (and anything we don't know) has no buzz to give.
		if (platform == "Android") return true;
		if (platform == "iOS") return true;
		return false;
	}
}
