namespace Blazor_Maui_Inventory_webapp.Services.App;

public interface IAppStateService
{
	bool IsAuthenticated { get; }
	string Username { get; }
	string Email { get; }
	bool HasPassword { get; }       // A8: false = Google-only account (can't disconnect Google)
	bool GoogleConnected { get; }   // A8
	string GoogleEmail { get; }     // A8
	bool NeedsTerms { get; }                // A9f: true = the server says the terms changed; show /accept-terms
	string RequiredTermsVersion { get; }    // A9f: the version the user is agreeing to (sent back to the server)
	bool TermsNeverAccepted { get; }        // G-g: true = never agreed to any version yet (new Google account): first-time wording
	string TermsChanges { get; }            // what's new in the version to accept (shown on "We've updated our terms")
	long StorageUsedBytes { get; }          // K2: for the Account page's "84 MB of 1 GB used"
	long StorageLimitBytes { get; }         // K2
	bool HasActiveMarket { get; }
	int? ActiveMarketId { get; }      // the running market's id (null = no market running). Used for the nav links.
	string ActiveMarketName { get; }

	Task RefreshAuthAsync();
	Task RefreshProfileAsync();     // A8: ask the server for the latest account details (me/) and WAIT for the answer
	void SetActiveMarket(int? marketId, string name);   // null = no market running
	void MarkTermsAccepted();       // A9f: the server accepted, so stop sending the user to /accept-terms
	void ClearForSignOut();         // DATA-4 (KI-1): forget everything the last person left in memory (market, account details)

	event Action? ProfileChanged;
	event Action? ActiveMarketChanged;   // MainLayout listens so the "live market" pill appears / disappears
}