namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// Remembers WHICH user this phone is working for.
// Why: every user gets their own cache file, outbox and photo folder, so two people sharing a phone never see (or send) each other's data.
public interface IUserSession
{
	// The server's id for the current user. Null when we don't know yet (fresh install, or signed out).
	int? UserId { get; }

	// Short text used inside file and folder names: "u5" for user 5, "none" when nobody is known.
	// Services compare this to notice that the user changed.
	string CacheKey { get; }

	// Call when we learn who the user is (login, signup, or the me/ lookup).
	void SetUser(int userId);

	// Call on sign-out so the next person starts from a clean slate.
	void Clear();
}
