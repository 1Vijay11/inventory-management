using System.Net.Http.Headers;   // MediaTypeHeaderValue (the logo upload)
using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

// DATA-4: see IAccountSettingsService. Reading copies CategoryService (cache first, refresh in the background).
// Writing is a direct call: on success the server's reply replaces the cache row; offline nothing is queued (AD-2).
public class AccountSettingsService : IAccountSettingsService
{
	// AD-2, exactly as the design says it
	public const string OfflineMessage = FriendlyMessages.ChangesOnAllDevicesOffline;   // FIX-1: the sentence lives in FriendlyMessages

	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly ILocalDatabaseService _localDb;

	public AccountSettingsService(HttpClient http, LogService logService, ILocalDatabaseService localDb)
	{
		_http = http;
		_log = logService.GetLogger(nameof(AccountSettingsService));
		_localDb = localDb;
	}

	public event Action? Changed;

	// ═══════════════════════════════════════════════════════════════
	//  READ: cache first, then ask the server in the background
	// ═══════════════════════════════════════════════════════════════

	public async Task<AccountSettingsModel> GetSettingsAsync()
	{
		var cached = await LoadSettingsFromCacheAsync();
		_ = RefreshSettingsInBackgroundAsync(cached);
		return cached;
	}

	public async Task<BusinessProfileModel> GetProfileAsync()
	{
		var cached = await LoadProfileFromCacheAsync();
		_ = RefreshProfileInBackgroundAsync(cached);
		return cached;
	}

	private async Task RefreshSettingsInBackgroundAsync(AccountSettingsModel previouslyShown)
	{
		try
		{
			var response = await _http.GetAsync("account/settings/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background account settings refresh got status {0}.", (int)response.StatusCode);
				return;
			}
			var fresh = await response.Content.ReadJsonAsync<AccountSettingsModel>();
			if (fresh is null || IsSame(fresh, previouslyShown)) return;

			await SaveSettingsToCacheAsync(fresh);
			Changed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background account settings refresh couldn't reach the server.");
		}
	}

	private async Task RefreshProfileInBackgroundAsync(BusinessProfileModel previouslyShown)
	{
		try
		{
			var response = await _http.GetAsync("account/profile/");
			if (!response.IsSuccessStatusCode)
			{
				_log.Warn("Background business profile refresh got status {0}.", (int)response.StatusCode);
				return;
			}
			var fresh = await response.Content.ReadJsonAsync<BusinessProfileModel>();
			if (fresh is null || IsSame(fresh, previouslyShown)) return;

			await SaveProfileToCacheAsync(fresh);
			Changed?.Invoke();
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Background business profile refresh couldn't reach the server.");
		}
	}

	// Same "compare as JSON text" approach as CategoryService
	private static bool IsSame<T>(T fresh, T previouslyShown)
	{
		return JsonSerializer.Serialize(fresh) == JsonSerializer.Serialize(previouslyShown);
	}

	// ═══════════════════════════════════════════════════════════════
	//  WRITE: online only (AD-2)
	// ═══════════════════════════════════════════════════════════════

	public async Task<(bool Success, string? Error)> SaveSettingsAsync(AccountSettingsModel settings)
	{
		// The same checks as the server, so the user hears "no" right away
		if (settings.LowStockDefault is int lowStock && (lowStock < FieldLimits.LowStockMin || lowStock > FieldLimits.LowStockMax))
		{
			return (false, $"Low stock level must be a whole number from {FieldLimits.LowStockMin} to {FieldLimits.LowStockMax:N0}.");
		}

		// Only the three settings go in the body (updated_at is the server's)
		var body = new
		{
			use_categories = settings.UseCategories,
			use_subcategories = settings.UseSubcategories,
			low_stock_default = settings.LowStockDefault,   // null is sent as null = "no low-stock warnings"
		};
		return await SendAndCacheAsync<AccountSettingsModel>(
			() => _http.PutJsonAsync("account/settings/update/", body), SaveSettingsToCacheAsync, "account settings");
	}

	public async Task<(bool Success, string? Error)> SaveProfileAsync(string displayName, string businessName, string businessType)
	{
		var cleanDisplayName = (displayName ?? "").Trim();
		var cleanBusinessName = (businessName ?? "").Trim();

		var problem = FieldLimits.CheckText(cleanDisplayName, "Display name", FieldLimits.DisplayNameMin, FieldLimits.DisplayNameMax)
			?? FieldLimits.CheckText(cleanBusinessName, "Business name", 0, FieldLimits.BusinessNameMax);
		if (problem is not null) return (false, problem);

		var body = new UpdateBusinessProfileRequest
		{
			DisplayName = cleanDisplayName,
			BusinessName = cleanBusinessName,
			BusinessType = businessType ?? "",
		};
		return await SendAndCacheAsync<BusinessProfileModel>(
			() => _http.PutJsonAsync("account/profile/update/", body), SaveProfileToCacheAsync, "business profile");
	}

	public async Task<(bool Success, string? Error)> UploadLogoAsync(byte[] bytes, string fileName, string contentType)
	{
		// Multipart form, field "image" (what business_logo_upload reads), like the product photo upload in SyncEngine
		var fileContent = new ByteArrayContent(bytes);
		fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(contentType) ? "application/octet-stream" : contentType);
		var content = new MultipartFormDataContent();
		content.Add(fileContent, "image", string.IsNullOrEmpty(fileName) ? "logo" : fileName);

		return await SendAndCacheAsync<BusinessProfileModel>(
			() => _http.PostAsync("account/profile/logo/", content), SaveProfileToCacheAsync, "logo upload");
	}

	public async Task<(bool Success, string? Error)> RemoveLogoAsync()
	{
		return await SendAndCacheAsync<BusinessProfileModel>(
			() => _http.DeleteAsync("account/profile/logo/remove/"), SaveProfileToCacheAsync, "logo remove");
	}

	// Shared by every write: send, and on success put the server's reply in the cache and tell the pages.
	// Couldn't reach the server -> the AD-2 message. The server said no -> its own message.
	private async Task<(bool Success, string? Error)> SendAndCacheAsync<TReply>(
		Func<Task<HttpResponseMessage>> send, Func<TReply, Task> saveToCache, string what) where TReply : class
	{
		_log.Info("Saving {0}.", what);
		HttpResponseMessage response;
		try
		{
			response = await send();
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't reach the server to save {0}.", what);
			return (false, OfflineMessage);
		}

		try
		{
			if (!response.IsSuccessStatusCode)
			{
				var error = await response.Content.ReadJsonAsync<ApiErrorResponse>();
				return (false, FriendlyMessages.ForReply((int)response.StatusCode, error?.Code, error?.Error));
			}

			var saved = await response.Content.ReadJsonAsync<TReply>();
			if (saved is not null)
			{
				await saveToCache(saved);
				Changed?.Invoke();
			}
			return (true, null);
		}
		catch (Exception ex)
		{
			// The server already saved it; only reading its answer failed. The next refresh brings it.
			_log.Warn(ex, "Saved {0}, but couldn't read the server's answer.", what);
			return (true, null);
		}
	}

	// ═══════════════════════════════════════════════════════════════
	//  CACHE (one row each, Id = 1)
	// ═══════════════════════════════════════════════════════════════

	private async Task<AccountSettingsModel> LoadSettingsFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var row = await connection.FindAsync<AccountSettingsCacheEntry>(1);
		if (row is null) return new AccountSettingsModel();   // never downloaded yet: the defaults (the same as the server's)

		return new AccountSettingsModel
		{
			UseCategories = row.UseCategories,
			UseSubcategories = row.UseSubcategories,
			LowStockDefault = row.LowStockDefault,
			// Review fix: SQLite forgets a date was UTC (MarketCacheEntries.cs). Without this the cached copy never "matched" the
			// server's in IsSame, so every refresh saved + fired Changed, which started another refresh: an endless loop.
			UpdatedAt = DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc),
		};
	}

	private async Task SaveSettingsToCacheAsync(AccountSettingsModel settings)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.InsertOrReplaceAsync(new AccountSettingsCacheEntry
		{
			Id = 1,
			UseCategories = settings.UseCategories,
			UseSubcategories = settings.UseSubcategories,
			LowStockDefault = settings.LowStockDefault,
			UpdatedAt = settings.UpdatedAt,
		});
	}

	private async Task<BusinessProfileModel> LoadProfileFromCacheAsync()
	{
		var connection = await _localDb.GetConnectionAsync();
		var row = await connection.FindAsync<BusinessProfileCacheEntry>(1);
		if (row is null) return new BusinessProfileModel();   // DisplayName "" -> the top-left shows the username until it arrives

		return new BusinessProfileModel
		{
			DisplayName = row.DisplayName,
			BusinessName = row.BusinessName,
			BusinessType = row.BusinessType,
			LogoUrl = row.LogoUrl,
			// Review fix: SQLite forgets a date was UTC (MarketCacheEntries.cs). Without this the cached copy never "matched" the
			// server's in IsSame, so every refresh saved + fired Changed, which started another refresh: an endless loop.
			UpdatedAt = DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc),
		};
	}

	private async Task SaveProfileToCacheAsync(BusinessProfileModel profile)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.InsertOrReplaceAsync(new BusinessProfileCacheEntry
		{
			Id = 1,
			DisplayName = profile.DisplayName,
			BusinessName = profile.BusinessName,
			BusinessType = profile.BusinessType,
			LogoUrl = profile.LogoUrl,
			UpdatedAt = profile.UpdatedAt,
		});
	}
}
