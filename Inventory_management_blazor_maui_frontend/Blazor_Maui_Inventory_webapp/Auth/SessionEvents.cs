namespace Blazor_Maui_Inventory_webapp.Auth;

/// <summary>
/// A tiny "noticeboard" for login-session news.
/// AuthHeaderHandler posts "the server rejected our token" here, and MainLayout listens and opens the login page.
/// It's its own class (instead of living in AppStateService) because AppStateService needs the HttpClient,
/// and the HttpClient needs AuthHeaderHandler. If the handler also needed AppStateService, each would need
/// the other to be created first.
/// </summary>
public class SessionEvents
{
	// MainLayout subscribes to this
	public event Action? SessionExpired;

	// The login page reads this once to show "you were signed out", then sets it back to false
	public bool ShowExpiredMessage { get; set; }

	public void RaiseSessionExpired()
	{
		ShowExpiredMessage = true;
		SessionExpired?.Invoke();
	}
}