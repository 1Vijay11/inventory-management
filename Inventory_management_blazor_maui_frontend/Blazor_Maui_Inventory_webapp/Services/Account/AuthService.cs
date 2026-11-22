using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Account;
using Blazor_Maui_Inventory_webapp.Models.Common;
using Blazor_Maui_Inventory_webapp.Services.App;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Account;

public class AuthService : IAuthService
{
	private readonly HttpClient _http;
	private readonly ITokenStore _tokenStore;
	private readonly IAppStateService _appState;
	private readonly ILocalDatabaseService _localDb;
	private readonly IImageCacheService _imageCache;
	private readonly IUserSession _session;    // who is signed in on this phone
	private readonly IOutboxService _outbox;   // lets logout check for unsent changes
	private readonly IPendingFileService _pendingFiles;   // pattern files waiting to upload
	private readonly Logger _log;

	public AuthService(HttpClient http, ITokenStore tokenStore, IAppStateService appState,
		ILocalDatabaseService localDb, IImageCacheService imageCache,
		IUserSession session, IOutboxService outbox, IPendingFileService pendingFiles, LogService logService)
	{
		_http = http;
		_tokenStore = tokenStore;
		_appState = appState;
		_localDb = localDb;
		_imageCache = imageCache;
		_session = session;
		_outbox = outbox;
		_pendingFiles = pendingFiles;
		_log = logService.GetLogger(nameof(AuthService));
	}

	public async Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password)
	{
		_log.Info("Login attempt for user \"{0}\".", username);
		try
		{
			var response = await _http.PostJsonAsync("login/", new LoginRequest { Username = username, Password = password });
			var result = await ReadAuthResponse(response);

			if (result.Success)
				_log.Info("Login succeeded for user \"{0}\".", username);
			else
				_log.Warn("Login failed for user \"{0}\": {1}", username, result.ErrorMessage);

			return result;
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Login request failed for user \"{0}\".", username);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? ErrorMessage)> SignupAsync(string username, string email, string password, string passwordConfirm)
	{
		_log.Info("Signup attempt for user \"{0}\".", username);
		try
		{
			var response = await _http.PostJsonAsync("signup/", new SignupRequest
			{
				Username = username,
				Email = email,
				Password = password,
				PasswordConfirm = passwordConfirm
			});
			var result = await ReadAuthResponse(response);

			if (result.Success)
				_log.Info("Signup succeeded for user \"{0}\".", username);
			else
				_log.Warn("Signup failed for user \"{0}\": {1}", username, result.ErrorMessage);

			return result;
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Signup request failed for user \"{0}\".", username);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	private async Task<(bool Success, string? ErrorMessage)> ReadAuthResponse(HttpResponseMessage response)
	{
		if (response.IsSuccessStatusCode)
		{
			var result = await response.Content.ReadJsonAsync<LoginResponse>();
			if (result is not null)
			{
				// Switch to this user's own cache BEFORE the token is saved. If it were the other way round,
				// the sync engine could briefly send the previous user's unsent changes using the new user's login.
				_session.SetUser(result.UserId);
				await _tokenStore.SaveTokenAsync(result.Token);
				await _appState.RefreshAuthAsync();
				return (true, null);
			}

			_log.Warn("Auth response was successful (HTTP {0}) but the body didn't parse as a token.", (int)response.StatusCode);
		}

		var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
		return (false, error?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
	}

	public async Task LogoutAsync()
	{
		_log.Info("Logging out.");
		try
		{
			await _tokenStore.ClearTokenAsync();      // delete the saved login token from secure storage (nothing can be sent from now on)

			if (_session.UserId is null)
			{
				// We never learned who this was (only possible right after an app update), so the cache is the old
				// shared one. Wipe it exactly like the old version did, so it can't leak to the next person.
				await _localDb.ClearAllCachesAsync();
				_imageCache.ClearAllImages();
				_pendingFiles.DeleteAll();
			}
			else
			{
				// Count EVERY queued row (pending, failed or blocked): they are all changes the server hasn't accepted.
				var unsent = await _outbox.CountPendingAsync();
				if (unsent == 0)
				{
					await _localDb.DeleteCurrentUserDataAsync();   // nothing to lose: remove this user's cache file completely
					_imageCache.ClearAllImages();                  // and their photos
					_pendingFiles.DeleteAll();                     // and any pattern files that were waiting
				}
				else
				{
					// Keep the file AND the cache: the queued changes refer to cached rows (e.g. a product that only exists here).
					// They send the next time THIS user signs in.
					_log.Info("Logout is keeping {0} unsent change(s) for user {1}.", unsent, _session.UserId);
				}
			}

			_session.Clear();                         // from now on nobody is the "current user"
			await _appState.RefreshAuthAsync();       // re-check login state and tell the UI
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Logout didn't fully clean up.");
		}
	}
}
