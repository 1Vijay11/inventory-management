using System.Text.Json;
using Blazor_Maui_Inventory_webapp.Models.Settings;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Settings;

public class AppSettingsService : IAppSettingsService
{
	private readonly Logger _log;
	private readonly string _filePath;

	public AppSettings Current { get; private set; } = new();

	public AppSettingsService(LogService logService)
	{
		_log = logService.GetLogger(nameof(AppSettingsService));
		_filePath = Path.Combine(FileSystem.AppDataDirectory, "AppSettings.json");
	}

	public async Task LoadAsync()
	{
		try
		{
			if (File.Exists(_filePath))
			{
				var json = await File.ReadAllTextAsync(_filePath).ConfigureAwait(false);
				Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
				_log.Info("Loaded settings from {0}.", _filePath);
			}
			else
			{
				Current = new AppSettings();
				_log.Info("No settings file found at {0} — writing defaults.", _filePath);
				await SaveAsync();
			}
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Failed to load settings from {0}. Falling back to defaults.", _filePath);
			Current = new AppSettings();
		}

		LogCurrentSettings();
	}

	public async Task SaveAsync()
	{
		try
		{
			var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });

			// Write-to-temp-then-move avoids a half-written file if the app dies mid-save.
			var tempPath = _filePath + ".tmp";
			await File.WriteAllTextAsync(tempPath, json).ConfigureAwait(false);
			File.Move(tempPath, _filePath, overwrite: true);

			_log.Info("Saved settings to {0}.", _filePath);
		}
		catch (Exception ex)
		{
			_log.Error(ex, "Failed to save settings to {0}.", _filePath);
		}
	}

	private void LogCurrentSettings()
	{
		_log.Debug("Current settings: {0}", JsonSerializer.Serialize(Current));
	}
}