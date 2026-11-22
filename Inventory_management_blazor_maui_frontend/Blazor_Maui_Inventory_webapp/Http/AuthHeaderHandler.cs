using System.Net.Http.Headers;
using Blazor_Maui_Inventory_webapp.Auth;
using NLog;
using System.Net;   // for HttpStatusCode

namespace Blazor_Maui_Inventory_webapp.Http;

public class AuthHeaderHandler : DelegatingHandler
{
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
		if (!string.IsNullOrEmpty(token))
			request.Headers.Authorization = new AuthenticationHeaderValue("Token", token);
		else
			_log.Debug("No auth token on hand for {0} {1}.", request.Method, request.RequestUri);

		_log.Debug("HTTP {0} {1}", request.Method, request.RequestUri);

		try
		{
			var response = await base.SendAsync(request, ct);

			if (!response.IsSuccessStatusCode)
				_log.Warn("HTTP {0} {1} returned {2}.", request.Method, request.RequestUri, (int)response.StatusCode);

			// 401 = the server no longer accepts our token (signed out from another phone, or 30 days unused).
			// Only react if we actually SENT a token. With no token a 401 is expected (we're simply not signed in).
			// And skip the logout call itself: we're already leaving, there's no need to say "you were signed out".
			if (response.StatusCode == HttpStatusCode.Unauthorized
				&& !string.IsNullOrEmpty(token)
				&& !IsLogoutRequest(request))
			{
				await HandleTokenRejectedAsync(token);
			}

			return response;
		}
		catch (Exception ex)
		{
			// Every single API call goes through here, so this is the one place that catches
			// "server unreachable" / DNS / timeout failures for the whole app. Logged then
			// rethrown — the service layer above decides what a failed call should mean for
			// its own return value (empty list, null, a friendly error message, etc.).
			_log.Error(ex, "HTTP {0} {1} failed before a response was received.", request.Method, request.RequestUri);
			throw;
		}
	}

	private static bool IsLogoutRequest(HttpRequestMessage request)
	{
		var address = request.RequestUri?.ToString() ?? "";
		return address.EndsWith("logout/");
	}

	private async Task HandleTokenRejectedAsync(string rejectedToken)
	{
		// Several calls can fail at the same moment (e.g. the sync engine and a page loading).
		// Only the first one should do this: if the saved token is already gone (or is a newer one),
		// someone else already handled it. Worst case two get through and the login page opens twice: harmless.
		var savedToken = await _tokenStore.GetTokenAsync();
		if (savedToken != rejectedToken) return;

		_log.Warn("The server rejected our token (401). Clearing it so the user can sign in again. Cache and unsent changes are kept.");

		// Only the token is removed. NOT a full logout: the user's cache file and outbox stay on the phone.
		await _tokenStore.ClearTokenAsync();
		_sessionEvents.RaiseSessionExpired();
	}
}
