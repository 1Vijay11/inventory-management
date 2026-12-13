using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Haptics;

// Phase 2 (Task 7): see IHapticService. Scoped like ThemeService, because it reads the theme on the page (reduce motion).
public class HapticService : IHapticService
{
	private readonly IThemeService _theme;
	private readonly Logger _log;

	public HapticService(IThemeService theme, LogService logService)
	{
		_theme = theme;
		_log = logService.GetLogger(nameof(HapticService));
	}

	public void Click()
	{
		var platform = DeviceInfo.Current.Platform.ToString();
		if (!HapticRules.ShouldBuzz(platform, _theme.Current.ReduceMotion)) return;

		try
		{
			HapticFeedback.Default.Perform(HapticFeedbackType.Click);
		}
		catch (Exception ex)
		{
			// A phone without a vibration motor (or one that refuses): the button still works, it just doesn't buzz
			_log.Debug(ex, "No haptic buzz on this device.");
		}
	}
}
