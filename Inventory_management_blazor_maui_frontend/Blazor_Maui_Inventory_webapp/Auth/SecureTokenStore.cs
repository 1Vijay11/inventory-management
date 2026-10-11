using NLog;

namespace Blazor_Maui_Inventory_webapp.Auth;

public class SecureTokenStore : ITokenStore
{
	private const string TokenKey = "auth_token";
	private readonly Logger _log;

	public SecureTokenStore(LogService logService) => _log = logService.GetLogger(nameof(SecureTokenStore));

	public async Task SaveTokenAsync(string token)
	{
		try
		{
			await SecureStorage.Default.SetAsync(TokenKey, token);
			_log.Debug("Token saved.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Failed to save the auth token to secure storage.");
			throw;
		}
	}

	public async Task<string?> GetTokenAsync()
	{
		try
		{
			return await SecureStorage.Default.GetAsync(TokenKey);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Failed to read the auth token from secure storage.");
			return null;
		}
	}

	public Task ClearTokenAsync()
	{
		try
		{
			SecureStorage.Default.Remove(TokenKey);
			_log.Debug("Token cleared.");
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Failed to clear the auth token from secure storage.");
		}
		return Task.CompletedTask;
	}
}
