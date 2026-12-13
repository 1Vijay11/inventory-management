using Microsoft.JSInterop;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Theme;

// Phase 2 (Task 6): see IThemeService. The colour maths is all in C# (ThemePalette, checked by themecheck);
// theme.js only writes the finished values onto the page.
// Registered as Scoped, not Singleton like most services: it needs IJSRuntime, which belongs to the app's web view
// (one per window). The app has one window, so in practice there is still just one ThemeService.
public class ThemeService : IThemeService
{
	private readonly IJSRuntime _js;
	private readonly Logger _log;

	public ThemeService(IJSRuntime js, LogService logService)
	{
		_js = js;
		_log = logService.GetLogger(nameof(ThemeService));
	}

	private ThemeLayout _current = new();
	public ThemeLayout Current => CopyOf(_current);

	public event Action? Changed;

	public async Task ApplyAsync(ThemeLayout theme)
	{
		// Both palettes at once, so theme.js can switch light <-> dark by itself when the computer's setting changes
		// ("system") without asking C# again. A broken brand colour gives coral (ThemePalette.Build never fails).
		var lightColours = ThemePalette.Build(theme.Brand, false);
		var darkColours = ThemePalette.Build(theme.Brand, true);

		await _js.InvokeVoidAsync("appTheme.apply", lightColours, darkColours, theme.Mode, theme.ReduceMotion);

		_current = CopyOf(theme);
		_log.Debug($"Theme applied: brand {theme.Brand}, mode {theme.Mode}, reduce motion {theme.ReduceMotion}.");
		Changed?.Invoke();
	}

	// A separate copy, so whoever passed the theme in can change theirs without changing ours (and the other way round)
	private static ThemeLayout CopyOf(ThemeLayout theme)
	{
		return new ThemeLayout
		{
			Brand = theme.Brand,
			Mode = theme.Mode,
			ReduceMotion = theme.ReduceMotion
		};
	}
}
