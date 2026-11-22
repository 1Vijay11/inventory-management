namespace Blazor_Maui_Inventory_webapp.Services.App;

public interface IAppStateService
{
	bool IsAuthenticated { get; }
	string Username { get; }
	string Email { get; }
	bool HasActiveMarket { get; }
	int? ActiveMarketId { get; }      // the running market's id (null = no market running). Used for the nav links.
	string ActiveMarketName { get; }

	Task RefreshAuthAsync();
	void SetActiveMarket(int? marketId, string name);   // null = no market running

	event Action? ProfileChanged;
	event Action? ActiveMarketChanged;   // MainLayout listens so the "live market" pill appears / disappears
}