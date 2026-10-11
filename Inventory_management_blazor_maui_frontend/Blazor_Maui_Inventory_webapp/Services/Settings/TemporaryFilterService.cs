namespace Blazor_Maui_Inventory_webapp.Services.Settings;

public class TemporaryFilterService : ITemporaryFilterService
{
	public TemporaryFilterSettings Current { get; } = new();
}