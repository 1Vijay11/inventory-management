using NLog;
using System.Net;   // A9e: HttpStatusCode.TooManyRequests

namespace Blazor_Maui_Inventory_webapp.Services.Account;

public class AccountService : IAccountService
{
	private readonly HttpClient _http;
	private readonly IAppStateService _appState;   // A9b: refresh "has a password" after setting one
	private readonly Logger _log;

	// A9b: the "set a password" code that's waiting. Memory only, like the sign-in code challenge.
	private string? _setPasswordChallenge;

	public AccountService(HttpClient http, IAppStateService appState, LogService logService)
	{
		_http = http;
		_appState = appState;
		_log = logService.GetLogger(nameof(AccountService));
	}

	public async Task<(bool Success, List<DeviceSessionModel> Devices, string? ErrorMessage)> GetDevicesAsync()
	{
		try
		{
			var response = await _http.GetAsync("sessions/");
			if (!response.IsSuccessStatusCode)
			{
				// FIX-1: say what failed, then why in plain words (the status number only goes to the log)
				var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
				_log.Warn("Loading devices got status {0}.", (int)response.StatusCode);
				return (false, new List<DeviceSessionModel>(),
					FriendlyMessages.WithReason("Couldn't load your devices.", (int)response.StatusCode, error?.Code, error?.Error));
			}

			var devices = await response.Content.ReadJsonAsync<List<DeviceSessionModel>>();
			return (true, devices ?? new List<DeviceSessionModel>(), null);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Loading signed-in devices failed.");
			return (false, new List<DeviceSessionModel>(), FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, string? ErrorMessage)> SignOutDeviceAsync(int sessionId)
	{
		try
		{
			var response = await _http.DeleteAsync($"sessions/{sessionId}/");
			if (response.IsSuccessStatusCode)
			{
				_log.Info("Signed out device session {0}.", sessionId);
				return (true, null);
			}
			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Signing out device session {0} got status {1}.", sessionId, (int)response.StatusCode);
			return (false, FriendlyMessages.WithReason("Couldn't sign that device out.", (int)response.StatusCode, error?.Code, error?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Signing out device session {0} failed.", sessionId);
			return (false, FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, int Count, string? ErrorMessage)> SignOutOtherDevicesAsync()
	{
		try
		{
			var response = await _http.PostJsonAsync("logout-all/", new LogoutAllRequest { KeepCurrent = true });
			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<LogoutAllResponse>();
				int count = result?.SignedOutDevices ?? 0;
				_log.Info("Signed out {0} other device(s).", count);
				return (true, count, null);
			}
			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			_log.Warn("Signing out other devices got status {0}.", (int)response.StatusCode);
			return (false, 0, FriendlyMessages.WithReason("Couldn't sign the other devices out.", (int)response.StatusCode, error?.Code, error?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Signing out other devices failed.");
			return (false, 0, FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, int SignedOutDevices, string? ErrorMessage)> ChangePasswordAsync(
		string currentPassword, string newPassword, string newPasswordConfirm)
	{
		try
		{
			var response = await _http.PostJsonAsync("password/change/", new ChangePasswordRequest
			{
				CurrentPassword = currentPassword,
				NewPassword = newPassword,
				NewPasswordConfirm = newPasswordConfirm
			});

			if (response.IsSuccessStatusCode)
			{
				var result = await response.Content.ReadJsonAsync<LogoutAllResponse>();   // same {"signed_out_devices": n} shape
				_log.Info("Password changed.");
				return (true, result?.SignedOutDevices ?? 0, null);
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			return (false, 0, FriendlyMessages.ForReply((int)response.StatusCode, error?.Code, error?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Change password request failed.");
			return (false, 0, FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, string? EmailHint, string? ErrorMessage)> StartSetPasswordAsync()
	{
		_setPasswordChallenge = null;
		try
		{
			var response = await _http.PostJsonAsync("password/set/start/", new { });
			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();

			if (response.IsSuccessStatusCode && !string.IsNullOrEmpty(info?.ChallengeToken))
			{
				_setPasswordChallenge = info.ChallengeToken;   // kept private: the page never sees it
				_log.Info("Set-password code emailed.");
				return (true, info.EmailHint, null);
			}

			return (false, null, FriendlyMessages.ForReply((int)response.StatusCode, info?.Code, info?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Start set password request failed.");
			return (false, null, FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, string? ErrorMessage)> SetPasswordAsync(string code, string newPassword, string newPasswordConfirm)
	{
		if (_setPasswordChallenge is null)
			return (false, "Ask for a code first.");

		try
		{
			var response = await _http.PostJsonAsync("password/set/", new SetPasswordRequest
			{
				ChallengeToken = _setPasswordChallenge,
				Code = code,
				NewPassword = newPassword,
				NewPasswordConfirm = newPasswordConfirm
			});

			if (response.IsSuccessStatusCode)
			{
				_setPasswordChallenge = null;
				_log.Info("Password set.");
				await _appState.RefreshProfileAsync();   // HasPassword is true now → "Disconnect Google" unlocks
				return (true, null);
			}

			var info = await response.Content.ReadJsonAsync<AuthStatusResponse>();
			if (info?.Status == "start_again")
			{
				_setPasswordChallenge = null;   // that code is dead: ask for a new one
				return (false, info.Error);
			}
			if (info?.AttemptsLeft is not null)
				return (false, $"{info.Error} {info.AttemptsLeft} tries left.");

			return (false, FriendlyMessages.ForReply((int)response.StatusCode, info?.Code, info?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Set password request failed.");
			return (false, FriendlyMessages.CouldNotConnect);
		}
	}

	public async Task<(bool Success, string? FilePath, string? ErrorMessage)> DownloadMyDataAsync()
	{
		try
		{
			// Step 1: ask the server for the zip (empty body: our token says who we are)
			var response = await _http.PostAsync("account/export/", new StringContent(""));

			if (response.StatusCode == HttpStatusCode.TooManyRequests)
				return (false, null, "You can download your data 3 times a day. Please try again tomorrow.");
			if (!response.IsSuccessStatusCode)
			{
				var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
				_log.Warn("Downloading my data got status {0}.", (int)response.StatusCode);
				return (false, null, FriendlyMessages.WithReason("Couldn't download your data.", (int)response.StatusCode, error?.Code, error?.Error));
			}

			byte[] zipBytes = await response.Content.ReadAsByteArrayAsync();

			// Step 2: save it. Windows: straight into Downloads, where people look for downloads.
			// Phones: the app's cache folder; the page then opens the share sheet (Save to Files, Drive, email...).
			string fileName = $"my-data-{DateTime.Now:yyyy-MM-dd}.zip";
			string folder;
			if (DeviceInfo.Current.Platform == DevicePlatform.WinUI)
				folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
			else
				folder = FileSystem.CacheDirectory;

			string filePath = Path.Combine(folder, fileName);
			await File.WriteAllBytesAsync(filePath, zipBytes);

			_log.Info("Saved my-data export ({0} bytes) to {1}.", zipBytes.Length, filePath);
			return (true, filePath, null);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Download my data failed.");
			return (false, null, "Couldn't download your data. Check your connection and try again.");
		}
	}

	public async Task<(bool Success, string? ErrorMessage)> AcceptTermsAsync(string? username)
	{
		try
		{
			var response = await _http.PostJsonAsync("terms/accept/", new AcceptTermsRequest
			{
				TermsVersion = _appState.RequiredTermsVersion,   // the version the server told us about
				AcceptTerms = true,
				Confirm18Plus = true,
				Username = username                              // F8f: null = not sent
			});

			if (response.IsSuccessStatusCode)
			{
				_appState.MarkTermsAccepted();   // stop the redirects right away

				// F8f: a username was chosen, so ask the server for the profile again: the name at the top left and on the
				// Account page then show the chosen name straight away (AppState fires ProfileChanged, MainLayout redraws).
				if (username is not null)
				{
					await _appState.RefreshProfileAsync();
				}
				return (true, null);
			}

			if (response.StatusCode == HttpStatusCode.Conflict)
			{
				// The terms changed AGAIN while the screen was open: get the new version number and ask again.
				await _appState.RefreshProfileAsync();
			}

			var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
			return (false, FriendlyMessages.ForReply((int)response.StatusCode, error?.Code, error?.Error));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Accept terms request failed.");
			return (false, FriendlyMessages.CouldNotConnect);
		}
	}
}
