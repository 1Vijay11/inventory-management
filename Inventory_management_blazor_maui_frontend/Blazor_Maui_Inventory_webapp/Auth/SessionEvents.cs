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

	// G26: true = the 401 said "account_deleted" (the account was deleted on another device).
	// MainLayout then wipes this account's data from the device before opening the login page, and the login page
	// shows "this account was deleted" instead of "you were signed out". Both set it back to false when done.
	public bool AccountWasDeleted { get; set; }

	public void RaiseAccountDeleted()
	{
		AccountWasDeleted = true;
		SessionExpired?.Invoke();   // same event as a normal 401: MainLayout checks AccountWasDeleted to tell them apart
	}

	// A10g: the server refused a request because the user hasn't accepted the latest terms (403 "terms_required").
	// MainLayout subscribes, refreshes the profile, and the usual A9f redirect to /accept-terms happens.
	public event Action? TermsRequired;

	public void RaiseTermsRequired()
	{
		TermsRequired?.Invoke();
	}

	// ACC-5: the server answered 426 "app_update_required": this app version is too old. The update panel (shown from
	// Routes.razor, so it covers signed-in AND signed-out pages) subscribes. UpdateIsRequired stays true until the app is
	// closed: a newer version has to be installed, nothing inside this one can fix it.
	public event Action? UpdateRequired;
	public bool UpdateIsRequired { get; private set; }

	public void RaiseUpdateRequired()
	{
		UpdateIsRequired = true;
		UpdateRequired?.Invoke();
	}
}