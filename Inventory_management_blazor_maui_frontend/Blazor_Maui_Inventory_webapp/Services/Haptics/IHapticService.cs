namespace Blazor_Maui_Inventory_webapp.Services.Haptics;

// Phase 2 (Task 7, plan P2-D10): a tiny buzz when a button is pressed (only buttons with Haptic="true").
// Does nothing on Windows or with the app's reduce motion switch on (HapticRules).
public interface IHapticService
{
	void Click();
}
