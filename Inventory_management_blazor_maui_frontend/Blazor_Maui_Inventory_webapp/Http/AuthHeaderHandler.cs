using System.Net.Http.Headers;
using Blazor_Maui_Inventory_webapp.Auth;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Http;

public class AuthHeaderHandler : DelegatingHandler
{
	private readonly ITokenStore _tokenStore;
	private readonly Logger _log;

	public AuthHeaderHandler(ITokenStore tokenStore, LogService logService)
	{
		_tokenStore = tokenStore;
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
}
