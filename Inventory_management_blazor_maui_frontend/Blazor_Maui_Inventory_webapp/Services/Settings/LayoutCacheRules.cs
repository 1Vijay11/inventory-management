namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4 review fix #2: when a refresh brings the server's copy of a layout profile, should the phone keep its own settings?
// Kept apart from LayoutProfileService (no database) so the layoutcheck mini test can try each case.
public static class LayoutCacheRules
{
	// Keep ours when:
	//  - a change to it is still waiting in the outbox (the server doesn't have it yet), or
	//  - ours is NEWER than the server's answer. That happens when a slow GET was answered just before our PUT was saved,
	//    but read here after the PUT finished (the sync engine then already wrote the PUT's reply, with its newer time, into the cache).
	// Otherwise the server's copy wins (e.g. changed on a linked device).
	public static bool KeepCachedSettings(DateTime cachedUpdatedAt, DateTime serverUpdatedAt, bool changeStillQueued)
	{
		if (changeStillQueued) return true;
		return cachedUpdatedAt > serverUpdatedAt;
	}
}
