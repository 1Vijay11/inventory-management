using Blazor_Maui_Inventory_webapp.Models.Settings;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

public interface IAppSettingsService
{
	AppSettings Current { get; }
	Task LoadAsync();
	Task SaveAsync();
}