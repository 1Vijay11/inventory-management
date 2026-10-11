namespace Blazor_Maui_Inventory_webapp.Services.App;

public interface IAppStateService
{
	bool IsAuthenticated { get; }
	string Username { get; }
	string Email { get; }
	bool HasActiveMarket { get; }
	string ActiveMarketName { get; }

	Task RefreshAuthAsync();
	void SetActiveMarket(bool hasActiveMarket, string name);

	event Action? ProfileChanged;
}