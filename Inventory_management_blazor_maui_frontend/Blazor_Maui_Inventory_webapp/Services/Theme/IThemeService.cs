namespace Blazor_Maui_Inventory_webapp.Services.Theme;

// Phase 2 (Task 6): puts a theme (brand colour, light / dark / system, reduce motion) on the page.
// MainLayout calls ApplyAsync with the layout profile's theme when the app opens and whenever the profile changes.
public interface IThemeService
{
	// The theme on the page right now (a copy; changing it changes nothing until ApplyAsync)
	ThemeLayout Current { get; }

	// Another theme was put on the page (the /design page redraws its colour labels)
	event Action? Changed;

	// Works out the colours (ThemePalette) and hands them to wwwroot/js/theme.js. Doesn't save anything:
	// saving a theme is saving the layout profile (ILayoutProfileService.SaveSettingsAsync).
	Task ApplyAsync(ThemeLayout theme);
}
