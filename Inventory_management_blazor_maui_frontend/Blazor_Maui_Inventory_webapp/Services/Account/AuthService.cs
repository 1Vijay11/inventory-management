using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Models.Account;
using Blazor_Maui_Inventory_webapp.Models.Common;
using Blazor_Maui_Inventory_webapp.Services.App;
using NLog;
using System.Net;   // for HttpStatusCode.Conflict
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
	private readonly LogService _logService;   // G-b: to clear the log file on sign out / account delete
	private readonly Logger _log;
	// The sign-in attempt waiting for its emailed code. Memory only: closing the app means signing in again, on purpose.
	private string? _pendingCodeChallenge;
	public bool IsWaitingForCode => _pendingCodeChallenge is not null;
	public string PendingCodeEmailHint { get; private set; } = "";
	public int PendingCodeResendIn { get; private set; }
	// F9c: true = the code also verifies a NEW account's email (after signup, or signing in before ever entering the code).
	// Only changes the code page's wording; the code itself is sent and checked exactly the same way.
	public bool IsVerifyingEmail { get; private set; }

	private void ClearPendingCode()
	{
		_pendingCodeChallenge = null;
		PendingCodeEmailHint = "";
		PendingCodeResendIn = 0;
		IsVerifyingEmail = false;
	}

	// F9c: signup and login both answer "code_required" with the same fields, so both keep the code attempt HERE, the same way.
	// The Verify Code page then finishes it (right code = signed in; for a new account it also verifies the email).
	private void KeepPendingCode(AuthStatusResponse info)
	{
		_pendingCodeChallenge = info.ChallengeToken;
		PendingCodeEmailHint = info.EmailHint ?? "";
		PendingCodeResendIn = info.ResendIn ?? 60;
		IsVerifyingEmail = info.VerifyEmail == true;   // missing (null) counts as false
	}

	// A8: Google sign-in found an existing account with the same email. The server's "confirm" ticket waits here
	// (memory only) until the Link Google page sends that account's password with it.
	private string? _pendingLinkTicket;
	public bool IsWaitingForGoogleLink => _pendingLinkTicket is not null;
	public string PendingGoogleLinkEmailHint { get; private set; } = "";

	private void ClearPendingGoogleLink()
	{
		_pendingLinkTicket = null;
		PendingGoogleLinkEmailHint = "";
	}

	// A9c: the forgot-password challenge (memory only, like the others)
	private string? _resetChallenge;

	// A9d: the delete-account challenge (Google-only accounts)
	private string? _deleteChallenge;

	// DATA-4 (KI-1): what the last person left in memory, cleared by ForgetLastPersonInMemory
	private readonly ITemporaryFilterService _filters;
	private readonly PendingPageMessage _pageMessage;
	public AuthService(HttpClient http, ITokenStore tokenStore, IAppStateService appState,
		ILocalDatabaseService localDb, IImageCacheService imageCache,
		IUserSession session, IOutboxService outbox, IPendingFileService pendingFiles, LogService logService,
		ITemporaryFilterService filters, PendingPageMessage pageMessage)
	{
		_filters = filters;           // DATA-4 (KI-1)
		_pageMessage = pageMessage;   // DATA-4 (KI-1)
		_http = http;
		_tokenStore = tokenStore;
		_appState = appState;
		_localDb = localDb;
		_imageCache = imageCache;
		_session = session;
		_outbox = outbox;
		_pendingFiles = pendingFiles;
		_logService = logService;
		_log = logService.GetLogger(nameof(AuthService));
	}
	public async Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password)
	{
		_log.Info("Login attempt for user \"{0}\".", username);
		ClearPendingCode();                 // forget any half-finished code sign-in
		ClearPendingGoogleLink();           // and any half-finished "connect Google" (A8)

		try
		{
			var response = await _http.PostJsonAsync("login/", new LoginRequest
			{
				Username = username,
				Password = password,
				DeviceName = DeviceInfo.Current.Name,                 // the phone's name, e.g. "Pixel 7" (A3d)
				Platform = DeviceInfo.Current.Platform.ToString()     // "Android", "WinUI", "iOS"
			});

			// 200 + "code_required" = right password. Not signed in YET: a code was emailed.
			// F9c: an account that never verified its email gets the same reply with verify_email = true (the server sends a
			// "verify your email" code instead of the old 403 "not activated"). Either way the Verify Code page finishes it.
			if (response.IsSuccessStatusCode)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (info?.Status == "code_required" && !string.IsNullOrEmpty(info.ChallengeToken))
				{
					_log.Info("Login for \"{0}\": password OK, code emailed (verify email: {1}).", username, info.VerifyEmail == true);
					KeepPendingCode(info);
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
		ClearPendingCode();                 // forget any half-finished code sign-in (F9c: signup now ends on the code page too)
		ClearPendingGoogleLink();           // and any half-finished "connect Google"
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

			// F9c: 201 + "code_required" = account created, NOT activated yet, and a "verify your email" code was emailed.
			// Keep the challenge exactly like a sign-in (memory only); the Verify Code page finishes it: the right code
			// verifies the email AND signs in. (The server gives this same reply for an email that already has an account,
			// so nobody can find out who has one; then no code arrives and the owner gets a notice instead.)
			if (response.IsSuccessStatusCode)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (info?.Status == "code_required" && !string.IsNullOrEmpty(info.ChallengeToken))
				{
					_log.Info("Signup for \"{0}\": verify-email code emailed.", username);
					KeepPendingCode(info);
					return (true, null);   // Signup.razor opens the code page
				}
				_log.Warn("Signup for \"{0}\": unexpected reply (no code challenge).", username);
				return (false, "Something went wrong. Please try signing in.");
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
				// DATA-4 (KI-1): a DIFFERENT person than last time (e.g. the last one's session expired without a sign-out):
				// forget what they left in memory first. (After a normal sign-out UserId is already null, so this also runs; harmless.)
				if (_session.UserId != result.UserId) ForgetLastPersonInMemory();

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
			ForgetLastPersonInMemory();               // DATA-4 (KI-1): market, filters, waiting message
			await _appState.RefreshAuthAsync();       // re-check login state and tell the UI
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Logout didn't fully clean up.");
		}

		// G-b: the log mentions this user's username and product names, so the next person on this device
		// shouldn't inherit it. Done last, so the lines above still end up in the log until this moment.
		// (Unsent changes are NOT in the log, they're in the cache file, so clearing it loses nothing.)
		_logService.ClearLog();
		_log.Info("Signed out; previous log cleared.");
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

	public async Task<(bool Success, string? ErrorMessage)> GoogleSignInAsync()
	{
		_log.Info("Google sign-in started.");
		ClearPendingCode();                 // forget any half-finished password sign-in
		ClearPendingGoogleLink();

		// Steps 1-4: the trip to Google in the browser (shared with "Connect Google", see RunGoogleBrowserAsync)
		var (code, verifier, browserError) = await RunGoogleBrowserAsync();
		if (code is null || verifier is null)
			return (false, browserError);   // browserError is null when the user simply cancelled

		// Step 5: trade the one-time code + our verifier for a token
		try
		{
			var response = await _http.PostJsonAsync("google/exchange/", new GoogleExchangeRequest
			{
				Code = code,
				CodeVerifier = verifier,
				DeviceName = DeviceInfo.Current.Name,
				Platform = DeviceInfo.Current.Platform.ToString()
			});

			// 409 = this Google email already belongs to an account. A8: keep the server's "confirm" ticket (memory only);
			// the Link Google page asks for that account's password and finishes the job.
			if (response.StatusCode == HttpStatusCode.Conflict)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (!string.IsNullOrEmpty(info?.LinkTicket))
				{
					_pendingLinkTicket = info.LinkTicket;
					PendingGoogleLinkEmailHint = info.EmailHint ?? "";
					return (false, null);   // "not signed in yet": Login.razor sees IsWaitingForGoogleLink and opens /link-google
				}
				return (false, info?.Error ?? "An account with this email already exists. Sign in with your password instead.");
			}

			// Step 6: the normal token reply: saved the same way as every other sign-in
			var authResult = await ReadAuthResponse(response);
			if (authResult.Success)
				_log.Info("Google sign-in succeeded.");
			return authResult;
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Google exchange request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A8: the Link Google page: the existing account's password + the waiting ticket → Google connected AND signed in
	public async Task<(bool Success, string? ErrorMessage)> ConfirmGoogleLinkAsync(string password)
	{
		if (_pendingLinkTicket is null)
			return (false, "This request has expired. Please sign in with Google again.");

		try
		{
			var response = await _http.PostJsonAsync("google/link/confirm/", new LinkConfirmRequest
			{
				LinkTicket = _pendingLinkTicket,
				Password = password,
				DeviceName = DeviceInfo.Current.Name,
				Platform = DeviceInfo.Current.Platform.ToString()
			});

			// Right password: the reply is the normal token reply, saved the same way as always
			if (response.IsSuccessStatusCode)
			{
				var result = await ReadAuthResponse(response);
				if (result.Success)
				{
					_log.Info("Google connected to the existing account, signed in.");
					ClearPendingGoogleLink();
				}
				return result;
			}

			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (info?.Status == "start_again")
			{
				ClearPendingGoogleLink();   // the ticket is dead: the page shows "sign in with Google again"
				return (false, info.Error);
			}
			if (info?.AttemptsLeft is not null)
				return (false, $"{info.Error} {info.AttemptsLeft} tries left.");

			return (false, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Confirm Google link request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A8: Settings → Connect Google (signed in)
	// F6c: no "connect" ticket any more. The Google trip is the same as for signing in; then the exchange carries
	// our token (AuthHeaderHandler adds it), intent "connect" and the password. The server connects Google to the
	// account whose token sent the exchange, so nobody can pre-load "connect to me" into a link (audit A-1).
	// Heads-up: the password is checked AFTER the Google trip now, so a mistyped password means doing the trip again.
	public async Task<(bool Success, string? ErrorMessage)> ConnectGoogleAsync(string password)
	{
		_log.Info("Connect Google started.");

		// Step 1: Google in the browser (exactly like "Continue with Google")
		var (code, verifier, browserError) = await RunGoogleBrowserAsync();
		if (code is null || verifier is null)
			return (false, browserError);   // null = cancelled

		// Step 2: exchange with intent "connect" + the password → "linked". No new token: we're already signed in.
		// A wrong password, "already connected" or "used by another account" come back as 400 with a sentence in "error".
		try
		{
			var response = await _http.PostJsonAsync("google/exchange/", new GoogleExchangeRequest
			{
				Code = code,
				CodeVerifier = verifier,
				DeviceName = DeviceInfo.Current.Name,
				Platform = DeviceInfo.Current.Platform.ToString(),
				Intent = "connect",
				Password = password
			});
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (response.IsSuccessStatusCode && info?.Status == "linked")
			{
				_log.Info("Google connected.");
				await _appState.RefreshProfileAsync();   // so the Account page shows "Connected"
				return (true, null);
			}
			_log.Info("Connect Google refused ({0}).", (int)response.StatusCode);
			return (false, info?.Error ?? "Couldn't connect Google. Please try again.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Connect Google exchange failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A8: Settings → Disconnect Google (signed in). The server refuses if Google is the only way in.
	public async Task<(bool Success, string? ErrorMessage)> DisconnectGoogleAsync(string password)
	{
		try
		{
			var response = await _http.PostJsonAsync("google/disconnect/", new PasswordRequest { Password = password });
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Google disconnected.");
				await _appState.RefreshProfileAsync();
				return (true, null);
			}
			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			return (false, error?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Disconnect Google request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// Steps 1-4 of a trip to Google, shared by "Continue with Google" and "Connect Google" (A8). The trip is the same
	// for both (F6c): the browser never says who it's for; the exchange afterwards does.
	// Returns the one-time code and the verifier that redeems it.
	// Code null + ErrorMessage null = the user cancelled (show nothing). Code null + ErrorMessage = show that message.
	private async Task<(string? Code, string? Verifier, string? ErrorMessage)> RunGoogleBrowserAsync()
	{
		// Step 1: this attempt's secrets. They only live in these local variables (memory), never saved anywhere.
		string verifier = Pkce.CreateVerifier();
		string challenge = Pkce.ChallengeFor(verifier);
		string state = Pkce.CreateState();

		// Step 2: open the browser at Django's start page and wait until it comes back to vividlyhooked://auth/callback.
		// Phones use MAUI's WebAuthenticator. Windows uses WinUIEx's (MAUI's doesn't work there).
		// Either way, we end up with the same thing: the values from the callback address, in a dictionary.
		string startUrl = $"{ApiConfig.BaseUrl}google/start/?app_challenge={Uri.EscapeDataString(challenge)}&app_state={Uri.EscapeDataString(state)}";
		var startUri = new Uri(startUrl);
		var callbackUri = new Uri("vividlyhooked://auth/callback");
		Dictionary<string, string> answer;
		try
		{
#if WINDOWS
			// An unpackaged Windows app has no installer to tell Windows "vividlyhooked:// belongs to me",
			// so register it just for this sign-in, and remove it again afterwards (the finally block).
			Microsoft.Windows.AppLifecycle.ActivationRegistrationManager.RegisterForProtocolActivation(
				"vividlyhooked", "", "Vividly Hooked", null);
			try
			{
				// Windows can't tell when the user closes the browser tab, so give up after 3 minutes (counts as "cancelled")
				using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
				var windowsResult = await WinUIEx.WebAuthenticator.AuthenticateAsync(startUri, callbackUri, timeout.Token);
				answer = new Dictionary<string, string>(windowsResult.Properties);
			}
			finally
			{
				Microsoft.Windows.AppLifecycle.ActivationRegistrationManager.UnregisterForProtocolActivation("vividlyhooked", null);
			}
#else
			var phoneResult = await WebAuthenticator.Default.AuthenticateAsync(startUri, callbackUri);
			answer = new Dictionary<string, string>(phoneResult.Properties);
#endif
		}
		catch (OperationCanceledException)
		{
			// Phone: the user closed the browser tab. Windows: 3 minutes passed. Not an error, just do nothing.
			_log.Info("Google trip cancelled.");
			return (null, null, null);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Couldn't open Google sign-in.");
			return (null, null, "Couldn't open Google sign-in. Please try again.");
		}

		// Step 3: is this answer for OUR sign-in? Our app_state must come back exactly as we sent it.
		// (Django returns it as "app_state", not "state": on Windows, "state" belongs to WinUIEx, which uses it
		// to pass the answer from the browser-opened copy of the app back to this one.)
		answer.TryGetValue("app_state", out string? returnedState);
		if (returnedState != state)
		{
			_log.Warn("Google sign-in: state didn't match. Ignoring the answer.");
			return (null, null, "Google sign-in failed. Please try again.");
		}

		// Step 4: did Django send back an error instead of a code?
		if (answer.TryGetValue("error", out string? error))
		{
			_log.Info("Google trip came back with error \"{0}\".", error);
			if (error == "cancelled")
				return (null, null, null);   // pressed Cancel on Google's page
			if (error == "email_not_verified")
				return (null, null, "Your Google account's email isn't verified, so it can't be used to sign in.");
			// (F6c: "already connected" / "used by another account" no longer come back here: the exchange answers them.)
			return (null, null, "Google sign-in failed. Please try again.");
		}

		if (!answer.TryGetValue("code", out string? code) || string.IsNullOrEmpty(code))
			return (null, null, "Google sign-in failed. Please try again.");

		return (code, verifier, null);
	}

	// A9c: forgot password, step 1. The server ALWAYS says "sent if it exists", so this succeeds even for an email
	// with no account. That's on purpose: the app can't tell either, so neither can anyone poking at it.
	public async Task<(bool Success, string? ErrorMessage)> ForgotPasswordAsync(string email)
	{
		_resetChallenge = null;
		try
		{
			var response = await _http.PostJsonAsync("password/forgot/", new ForgotPasswordRequest { Email = email });
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (response.IsSuccessStatusCode && !string.IsNullOrEmpty(info?.ChallengeToken))
			{
				_resetChallenge = info.ChallengeToken;
				_log.Info("Password reset requested.");
				return (true, null);
			}
			return (false, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Forgot password request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A9c: forgot password, step 2: the emailed code + the new password
	public async Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(string code, string newPassword, string newPasswordConfirm)
	{
		if (_resetChallenge is null)
			return (false, "Ask for a code first.");

		try
		{
			// Same body shape as "set a password" (challenge + code + new password twice), so the same model is reused
			var response = await _http.PostJsonAsync("password/reset/", new SetPasswordRequest
			{
				ChallengeToken = _resetChallenge,
				Code = code,
				NewPassword = newPassword,
				NewPasswordConfirm = newPasswordConfirm
			});

			if (response.IsSuccessStatusCode)
			{
				_resetChallenge = null;
				_log.Info("Password reset.");
				return (true, null);
			}

			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (info?.Status == "start_again")
			{
				_resetChallenge = null;
				return (false, info.Error);
			}
			if (info?.AttemptsLeft is not null)
				return (false, $"{info.Error} {info.AttemptsLeft} tries left.");

			return (false, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Reset password request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A9d: Google-only accounts: email a code before deleting
	public async Task<(bool Success, string? EmailHint, string? ErrorMessage)> StartDeleteAccountCodeAsync()
	{
		_deleteChallenge = null;
		try
		{
			var response = await _http.PostJsonAsync("account/delete/start/", new { });
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (response.IsSuccessStatusCode && !string.IsNullOrEmpty(info?.ChallengeToken))
			{
				_deleteChallenge = info.ChallengeToken;
				return (true, info.EmailHint, null);
			}
			return (false, null, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Start delete account request failed.");
			return (false, null, "Couldn't reach the server. Check your connection and try again.");
		}
	}

	// A9d: delete the account on the server, then wipe EVERYTHING of this user from the phone.
	// password is used for accounts that have one; code for Google-only accounts (the other one is just empty).
	public async Task<(bool Success, string? ErrorMessage)> DeleteAccountAsync(string password, string code)
	{
		_log.Info("Delete account requested.");
		try
		{
			var response = await _http.PostJsonAsync("account/delete/", new DeleteAccountRequest
			{
				Confirm = "DELETE",
				Password = password,
				ChallengeToken = _deleteChallenge ?? "",
				Code = code
			});

			if (!response.IsSuccessStatusCode)
			{
				var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
				if (info?.Status == "start_again")
					_deleteChallenge = null;
				if (info?.AttemptsLeft is not null)
					return (false, $"{info.Error} {info.AttemptsLeft} tries left.");
				return (false, info?.Error ?? $"Something went wrong (HTTP {(int)response.StatusCode}).");
			}
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Delete account request failed.");
			return (false, "Couldn't reach the server. Check your connection and try again.");
		}

		// The account is gone on the server. Now forget everything on this phone too.
		_deleteChallenge = null;
		await WipeDeletedAccountFromDeviceAsync();
		return (true, null);
	}

	// G26: the account was deleted on ANOTHER device. This device found out from a 401 "account_deleted"
	// (AuthHeaderHandler → SessionEvents → MainLayout calls this). Same clean-up as deleting from here.
	public async Task ForgetDeletedAccountAsync()
	{
		_log.Info("This account was deleted on another device; removing its data from this one.");
		await WipeDeletedAccountFromDeviceAsync();
	}

	// DATA-4 (KI-1): the ONE place that forgets what the last person left in memory. Every way out calls it (LogoutAsync,
	// WipeDeletedAccountFromDeviceAsync) and so does a sign-in by a different person. Files on disk are per user already;
	// this is the in-memory part: the running market + account details (AppState), search + filters, a message waiting for
	// the next page.
	private void ForgetLastPersonInMemory()
	{
		_appState.ClearForSignOut();
		_filters.Reset();
		_pageMessage.Message = null;
	}

	// A9d + G26: removes EVERYTHING of the current user from this device. Shared by "deleted here" and "deleted elsewhere",
	// so both always wipe exactly the same things.
	// Unlike a normal logout, the cache is deleted even if changes were still waiting: there's no account to send them to.
	private async Task WipeDeletedAccountFromDeviceAsync()
	{
		try
		{
			await _tokenStore.ClearTokenAsync();             // the token is already dead on the server; remove it here too
			if (_session.UserId is null)
			{
				await _localDb.ClearAllCachesAsync();        // (old shared cache, only right after an app update)
			}
			else
			{
				await _localDb.DeleteCurrentUserDataAsync(); // this user's whole cache file (the outbox lives in it too)
			}
			_imageCache.ClearAllImages();                   // this user's saved photos
			_pendingFiles.DeleteAll();                      // pattern files that were waiting to upload
			_session.Clear();
			ForgetLastPersonInMemory();                     // DATA-4 (KI-1)
			await _appState.RefreshAuthAsync();             // the UI now knows nobody is signed in
			_log.Info("Deleted account: local data wiped.");
		}
		catch (Exception ex)
		{
			// The account is already gone on the server; leftover local files belong to an account that no longer exists
			_log.Error(ex, "Deleted account: the local clean-up didn't fully finish.");
		}

		// G-b: the log is this user's data too (username, product names): delete it with everything else
		_logService.ClearLog();
		_log.Info("Deleted account: previous log cleared.");
	}
}
