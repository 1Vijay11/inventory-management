using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Account;
using Blazor_Maui_Inventory_webapp.Models.Common;
using Blazor_Maui_Inventory_webapp.Services.App;
using NLog;
using System.Net;   // for HttpStatusCode.Forbidden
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
	// Who is waiting to activate their account (see IAuthService). Memory only: closing the app forgets it, on purpose.
	public string? PendingActivationUsername { get; private set; }
	public string PendingActivationEmailHint { get; private set; } = "";
	// The sign-in attempt waiting for its emailed code. Memory only: closing the app means signing in again, on purpose.
	private string? _pendingCodeChallenge;
	public bool IsWaitingForCode => _pendingCodeChallenge is not null;
	public string PendingCodeEmailHint { get; private set; } = "";
	public int PendingCodeResendIn { get; private set; }

	private void ClearPendingCode()
	{
		_pendingCodeChallenge = null;
		PendingCodeEmailHint = "";
		PendingCodeResendIn = 0;
	}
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
		PendingActivationUsername = null;   // forget any earlier "waiting to activate" from a previous try
		ClearPendingCode();                 // and any half-finished code sign-in

		try
		{
			var response = await _http.PostJsonAsync("login/", new LoginRequest
			{
				Username = username,
				Password = password,
				DeviceName = DeviceInfo.Current.Name,                 // the phone's name, e.g. "Pixel 7" (A3d)
				Platform = DeviceInfo.Current.Platform.ToString()     // "Android", "WinUI", "iOS"
			});

			// 403 + "not_activated" = right password, but the email link hasn't been tapped yet.
			// Remember who it is, so the Check Email page can offer "Resend email" for this account.
			if (response.StatusCode == HttpStatusCode.Forbidden)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (info?.Status == "not_activated")
				{
					_log.Info("Login for \"{0}\": account not activated yet.", username);
					PendingActivationUsername = username;
					PendingActivationEmailHint = info.EmailHint ?? "";
					return (false, info.Error);
				}
			}
			// 200 + "code_required" = right password and activated. Not signed in YET: a code was emailed.
			// Keep the challenge (memory only); the Verify Code page finishes the sign-in.
			if (response.IsSuccessStatusCode)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (info?.Status == "code_required" && !string.IsNullOrEmpty(info.ChallengeToken))
				{
					_log.Info("Login for \"{0}\": password OK, sign-in code emailed.", username);
					_pendingCodeChallenge = info.ChallengeToken;
					PendingCodeEmailHint = info.EmailHint ?? "";
					PendingCodeResendIn = info.ResendIn ?? 60;
					return (false, null);   // "not signed in yet": Login.razor sees IsWaitingForCode and opens the code page
				}
			}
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
	public async Task<(bool Success, string? ErrorMessage)> SignupAsync(string username, string email, string password, string passwordConfirm,
	bool acceptTerms, bool confirm18Plus)
	{
		_log.Info("Signup attempt for user \"{0}\".", username);
		try
		{
			var response = await _http.PostJsonAsync("signup/", new SignupRequest
			{
				Username = username,
				Email = email,
				Password = password,
				PasswordConfirm = passwordConfirm,
				AcceptTerms = acceptTerms,
				Confirm18Plus = confirm18Plus
			});

			if (response.IsSuccessStatusCode)
			{
				// Account created but NOT activated: there's no token yet. Remember who, for the Check Email page.
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				PendingActivationUsername = username;
				PendingActivationEmailHint = info?.EmailHint ?? "";
				_log.Info("Signup succeeded for user \"{0}\": activation email sent.", username);
				return (true, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Signup failed for user \"{0}\": {1}", username, error?.Error);
			return (false, error?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Signup request failed for user \"{0}\".", username);
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? ErrorMessage)> ResendActivationAsync(string usernameOrEmail)
	{
		_log.Info("Resend activation email for \"{0}\".", usernameOrEmail);
		try
		{
			var response = await _http.PostJsonAsync("activate/resend/", new ResendActivationRequest { Username = usernameOrEmail });

			// The server always answers the same way on purpose (it never says whether the account exists),
			// so any 2xx just means "request received".
			if (response.IsSuccessStatusCode)
				return (true, null);

			return (false, $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Resend activation request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}
	public async Task<(bool Success, string? ErrorMessage)> VerifyLoginCodeAsync(string code)
	{
		if (_pendingCodeChallenge is null)
			return (false, "This sign-in has expired. Please sign in again.");

		try
		{
			var response = await _http.PostJsonAsync("login/verify/", new VerifyCodeRequest
			{
				ChallengeToken = _pendingCodeChallenge,
				Code = code,
				DeviceName = DeviceInfo.Current.Name,
				Platform = DeviceInfo.Current.Platform.ToString()
			});

			// Right code: the reply is the normal token reply, so the SAME method as always saves it
			// (SetUser first, then the token, then refresh the UI).
			if (response.IsSuccessStatusCode)
			{
				var result = await ReadAuthResponse(response);
				if (result.Success)
				{
					_log.Info("Sign-in code accepted.");
					ClearPendingCode();
				}
				return result;
			}

			// Wrong code, or the attempt is dead
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (info?.Status == "start_again")
			{
				ClearPendingCode();   // nothing left to try with: the page shows "sign in again"
				return (false, info.Error);
			}

			if (info?.AttemptsLeft is not null)
				return (false, $"{info.Error} {info.AttemptsLeft} tries left.");

			return (false, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Verify sign-in code request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, int WaitSeconds, string? ErrorMessage)> ResendLoginCodeAsync()
	{
		if (_pendingCodeChallenge is null)
			return (false, 0, "This sign-in has expired. Please sign in again.");

		try
		{
			var response = await _http.PostJsonAsync("login/resend/", new ResendCodeRequest { ChallengeToken = _pendingCodeChallenge });
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();

			if (response.IsSuccessStatusCode)
				return (true, info?.ResendIn ?? 60, null);   // new code sent; wait this long before the next one

			if (info?.Status == "start_again")
				ClearPendingCode();

			// e.g. 429 "please wait": the server says how many seconds are left
			return (false, info?.ResendIn ?? 0, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Resend sign-in code request failed.");
			return (false, 0, "Couldn't reach the server. Check your connection and try again.");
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
			// Step 1: tell the server first. This MUST happen before the token is cleared below,
			// because AuthHeaderHandler reads the token from storage to put it on the request.
			await TellServerWeLoggedOutAsync();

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

	// Tells the server to delete THIS phone's token, so it can never be used again (even if it was copied).
	// Best effort: if we're offline or the server is down, we still log out on the phone.
	// In that case the old token simply dies on its own after 30 days of not being used.
	private async Task TellServerWeLoggedOutAsync()
	{
		try
		{
			// Don't make the user wait forever if the server can't be reached: give up after 5 seconds.
			// "using" makes sure the timer is cleaned up when this method ends.
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

			// Empty body: the server only needs our token, which AuthHeaderHandler adds automatically.
			var response = await _http.PostAsync("logout/", new StringContent(""), timeout.Token);
			_log.Info("Server logout replied {0}.", (int)response.StatusCode);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't tell the server about the logout (offline?). Logging out on this phone anyway.");
		}
	}
}
