using System.Net.Http.Headers;
using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Configuration;   // F10d: ApiConfig.BaseUrl = our server
using NLog;
using System.Net;   // for HttpStatusCode

namespace Blazor_Maui_Inventory_webapp.Http;

public class AuthHeaderHandler : DelegatingHandler
{
	// ACC-5: the header the server's AppVersionMiddleware reads (inventory/app_version.py)
	private const string AppVersionHeader = "X-App-Version";

	private readonly ITokenStore _tokenStore;
	private readonly SessionEvents _sessionEvents;   // where we announce "the server rejected our token"
	private readonly Logger _log;

	public AuthHeaderHandler(ITokenStore tokenStore, SessionEvents sessionEvents, LogService logService)
	{
		_tokenStore = tokenStore;
		_sessionEvents = sessionEvents;
		_log = logService.GetLogger(nameof(AuthHeaderHandler));
	}

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
	{
		var token = await _tokenStore.GetTokenAsync();

		// F10d: the token we actually put on THIS request. Stays null when we have none, or when the request goes
		// somewhere other than our own server (the token must never leave for another site).
		string? sentToken = null;

		// ACC-5: tell our server which app version this is, on EVERY request (signed in or not), so it can answer
		// "please update" (426) to a version that's too old. Only to our server: other sites have no use for it.
		// AppInfo.Current.VersionString = ApplicationDisplayVersion in the .csproj (e.g. "1.0").
		if (IsOurServer(request))
		{
			request.Headers.Remove(AppVersionHeader);   // a retried request already has it; never send it twice
			request.Headers.Add(AppVersionHeader, AppInfo.Current.VersionString);
		}

		if (string.IsNullOrEmpty(token))
		{
			_log.Debug("No auth token on hand for {0} {1}.", request.Method, request.RequestUri);
		}
		else if (!IsOurServer(request))
		{
			_log.Warn("Not sending the login token to {0}: it isn't our server ({1}).", request.RequestUri, ApiConfig.BaseUrl);
		}
		else
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Token", token);
			sentToken = token;
		}

		_log.Debug("Request {0} {1}", request.Method, request.RequestUri);

		try
		{
			var response = await base.SendAsync(request, ct);

			if (!response.IsSuccessStatusCode)
				_log.Warn("Request {0} {1} returned status {2}.", request.Method, request.RequestUri, (int)response.StatusCode);

			// 401 = the server no longer accepts our token (signed out from another phone, or 30 days unused).
			// Only react if we actually SENT a token. With no token a 401 is expected (we're simply not signed in).
			// F10d: "sent" really means sent: a 401 from another site (where we kept the token back) says nothing about our login.
			// And skip the logout call itself: we're already leaving, there's no need to say "you were signed out".
			if (response.StatusCode == HttpStatusCode.Unauthorized
				&& sentToken is not null
				&& !IsLogoutRequest(request))
			{
				// G26: did the server say WHY? "account_deleted" = the account was deleted on another device.
				bool accountDeleted = await BodyContainsAsync(response, "\"account_deleted\"");
				await HandleTokenRejectedAsync(sentToken, accountDeleted);
			}

			// A10g: 403 "terms_required" = the terms changed and this user hasn't agreed yet. Tell MainLayout.
			if (response.StatusCode == HttpStatusCode.Forbidden && await BodyContainsAsync(response, "\"terms_required\""))
			{
				_log.Info("Server says the new terms must be accepted first ({0}).", request.RequestUri);
				_sessionEvents.RaiseTermsRequired();
			}

			// ACC-5: 426 "app_update_required" = this app version is too old for the server. Show the update panel.
			// (Checked by its code, not just the number, so a 426 from anywhere else can't trigger it.)
			if ((int)response.StatusCode == 426 && await BodyContainsAsync(response, "\"app_update_required\""))
			{
				_log.Warn("Server says this app version ({0}) is too old: showing the update panel.", AppInfo.Current.VersionString);
				_sessionEvents.RaiseUpdateRequired();
			}

			return response;
		}
		catch (Exception ex)
		{
			// Every single API call goes through here, so this is the one place that catches
			// "server unreachable" / DNS / timeout failures for the whole app. Logged then
			// rethrown — the service layer above decides what a failed call should mean for
			// its own return value (empty list, null, a friendly error message, etc.).
			_log.Error(ex, "Request {0} {1} failed before a response was received.", request.Method, request.RequestUri);
			throw;
		}
	}

	// Does the reply's body contain this text? Used for 403 "terms_required" (A10g) and 401 "account_deleted" (G26).
	private static async Task<bool> BodyContainsAsync(HttpResponseMessage response, string text)
	{
		// Buffer the body first so it can be read again by whoever made the request (normally it can be read only once)
		await response.Content.LoadIntoBufferAsync();
		var body = await response.Content.ReadAsStringAsync();
		return body.Contains(text);
	}

	// F10d: is this request going to our own API server? Compares scheme + host + port, e.g. "http://127.0.0.1:8000",
	// so another site, or another port on the same PC, never counts as ours.
	private static bool IsOurServer(HttpRequestMessage request)
	{
		if (request.RequestUri is null || !request.RequestUri.IsAbsoluteUri)
			return false;

		var ourServer = new Uri(ApiConfig.BaseUrl).GetLeftPart(UriPartial.Authority);
		var thisRequest = request.RequestUri.GetLeftPart(UriPartial.Authority);
		return string.Equals(thisRequest, ourServer, StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsLogoutRequest(HttpRequestMessage request)
	{
		var address = request.RequestUri?.ToString() ?? "";
		return address.EndsWith("logout/");
	}

	private async Task HandleTokenRejectedAsync(string rejectedToken, bool accountDeleted)
	{
		// Several calls can fail at the same moment (e.g. the sync engine and a page loading).
		// Only the first one should do this: if the saved token is already gone (or is a newer one),
		// someone else already handled it. Worst case two get through and the login page opens twice: harmless.
		var savedToken = await _tokenStore.GetTokenAsync();
		if (savedToken != rejectedToken) return;

		await _tokenStore.ClearTokenAsync();

		if (accountDeleted)
		{
			// G26: the account no longer exists, so its cache and unsent changes belong to nobody.
			// MainLayout wipes them (AuthService.ForgetDeletedAccountAsync), then opens the login page.
			_log.Warn("The server says this account was deleted (401 account_deleted). Its data will be removed from this device.");
			_sessionEvents.RaiseAccountDeleted();
			return;
		}

		// Normal 401 (expired, or signed out from another device): only the token is removed. NOT a full logout:
		// the user's cache file and outbox stay on the phone for when they sign back in.
		_log.Warn("The server rejected our token (401). Clearing it so the user can sign in again. Cache and unsent changes are kept.");
		_sessionEvents.RaiseSessionExpired();
	}
}
