namespace Blazor_Maui_Inventory_webapp.Services.Settings;

public interface ITemporaryFilterService
{
	TemporaryFilterSettings Current { get; }
	void Reset();   // DATA-4 (KI-1): back to "no search, no filters" (sign-out / another person signs in)
}