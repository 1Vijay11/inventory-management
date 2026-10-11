namespace Blazor_Maui_Inventory_webapp.Auth;

public interface ITokenStore
{
	Task SaveTokenAsync(string token);
	Task<string?> GetTokenAsync();
	Task ClearTokenAsync();
}