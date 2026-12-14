using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Account;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.App;

public class AppStateService : IAppStateService
{
	private readonly ITokenStore _tokenStore;
	private readonly HttpClient _http;
	private readonly IUserSession _session;   // told who the user is once the server confirms it
	private readonly Logger _log;

	public bool IsAuthenticated { get; private set; }
	public string Username { get; private set; } = "";
	public string Email { get; private set; } = "";
	public bool HasPassword { get; private set; } = true;       // A8 (assume yes until the server says otherwise)
	public bool GoogleConnected { get; private set; }           // A8
	public string GoogleEmail { get; private set; } = "";       // A8
	public bool NeedsTerms { get; private set; }                // A9f (false until the server says otherwise)
	public string RequiredTermsVersion { get; private set; } = "";   // A9f
	public bool TermsNeverAccepted { get; private set; }             // G-g
	public string TermsChanges { get; private set; } = "";          // what's new in this Terms version
	public long StorageUsedBytes { get; private set; }               // K2
	public long StorageLimitBytes { get; private set; }              // K2 (0 until the server says)
	public bool HasActiveMarket => ActiveMarketId is not null;
	public int? ActiveMarketId { get; private set; }
	public string ActiveMarketName { get; private set; } = "";
	public event Action? ProfileChanged;      // MainLayout listens so it can show the name once it arrives
	private bool _profileRefreshRunning;      // stops a second request starting while one is still waiting

	public AppStateService(ITokenStore tokenStore, HttpClient http, IUserSession session, LogService logService)
	{
		_tokenStore = tokenStore;
		_http = http;
		_session = session;
		_log = logService.GetLogger(nameof(AppStateService));

		Username = Preferences.Default.Get("last_username", "");
		Email = Preferences.Default.Get("last_email", "");
	}
	public async Task RefreshAuthAsync()
	{
		var token = await _tokenStore.GetTokenAsync();   // local secure storage, no network
		IsAuthenticated = !string.IsNullOrEmpty(token);
		_log.Debug("Auth refreshed. IsAuthenticated={0}", IsAuthenticated);

		if (!IsAuthenticated)
		{
			Username = "";
			Email = "";
			Preferences.Default.Remove("last_username");   // forget the last user on logout
			Preferences.Default.Remove("last_email");
			return;
		}

		// Don't wait for the server here — this method runs on every page change.
		_ = RefreshProfileInBackgroundAsync();
	}
	// A8: the Account page wants fresh details (e.g. right after connecting Google), so it waits for this one.
	public Task RefreshProfileAsync()
	{
		return RefreshProfileInBackgroundAsync();
	}

	private async Task RefreshProfileInBackgroundAsync()
	{
		if (_profileRefreshRunning) return;
		_profileRefreshRunning = true;
		try
		{
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));   // give up quickly
			var response = await _http.GetAsync("me/", timeout.Token);
			if (response.IsSuccessStatusCode)
			{
				var user = await response.Content.ReadJsonAsync<CurrentUserResponse>();
				if (user is not null) _session.SetUser(user.UserId);   // the server says who this token belongs to, so use that cache
				Username = user?.Username ?? Username;
				Email = user?.Email ?? Email;
				if (user is not null)
				{
					HasPassword = user.HasPassword;           // A8: for the Account page
					GoogleConnected = user.GoogleConnected;
					GoogleEmail = user.GoogleEmail;
					NeedsTerms = !user.TermsOk;                         // A9f: Routes + MainLayout send the user to /accept-terms
					RequiredTermsVersion = user.TermsVersionRequired;
					TermsNeverAccepted = user.TermsNeverAccepted;       // G-g: picks the wording on /accept-terms
					TermsChanges = user.TermsChanges;                   // the "What's changed" box on Accept Terms
					StorageUsedBytes = user.StorageUsedBytes;           // K2: Account page storage line
					StorageLimitBytes = user.StorageLimitBytes;
				}
				Preferences.Default.Set("last_username", Username);   // remembered for the next offline start
				Preferences.Default.Set("last_email", Email);
				ProfileChanged?.Invoke();
			}
			else
			{
				_log.Warn("Fetching current user profile got status {0}.", (int)response.StatusCode);
			}
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't refresh the current user's profile — staying logged in with what we last knew.");
		}
		finally
		{
			_profileRefreshRunning = false;
		}
	}
	public void MarkTermsAccepted()
	{
		NeedsTerms = false;
		TermsNeverAccepted = false;   // G-g: they have now
		_log.Info("Terms version {0} accepted.", RequiredTermsVersion);
	}

	public event Action? ActiveMarketChanged;

	// DATA-4 (KI-1): called by AuthService on every way out (sign-out, account deleted) and when a DIFFERENT person signs in.
	// Before, the running market's id and name stayed in memory, so the next person saw the last person's "live market" pill
	// and the route guard sent them to that market. The values come back from the new person's own cache / me/.
	public void ClearForSignOut()
	{
		_log.Info("Forgetting the last person's details in memory.");
		Username = "";
		Email = "";
		HasPassword = true;
		GoogleConnected = false;
		GoogleEmail = "";
		NeedsTerms = false;
		RequiredTermsVersion = "";
		TermsNeverAccepted = false;
		TermsChanges = "";
		StorageUsedBytes = 0;
		StorageLimitBytes = 0;
		ActiveMarketId = null;
		ActiveMarketName = "";
		ActiveMarketChanged?.Invoke();   // the "live market" pill disappears
		ProfileChanged?.Invoke();        // the name in the top bar is cleared
	}

	public void SetActiveMarket(int? marketId, string name)
	{
		// MarketService calls this on every market load, so only log and redraw when something really changed.
		if (marketId == ActiveMarketId && name == ActiveMarketName) return;

		_log.Info("Active market set. Id={0}, Name=\"{1}\"", marketId, name);
		ActiveMarketId = marketId;
		ActiveMarketName = name;
		ActiveMarketChanged?.Invoke();
	}
}