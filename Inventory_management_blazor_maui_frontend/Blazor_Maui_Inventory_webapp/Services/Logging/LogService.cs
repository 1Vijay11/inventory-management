using NLog;
using NLog.Config;
using NLog.Layouts;
using NLog.Targets;

namespace Blazor_Maui_Inventory_webapp.Services.Logging;

public class LogService
{
/// <summary>
/// In Order to Setup NLOG
/// donwload 2 dotnet Nugget Packages
///
/// Nlog
/// Nlog.Targets.network
///
/// 		<PackageReference Include="NLog" Version="6.2.0" />
///  		<PackageReference Include = "NLog.Targets.Network" Version="6.0.0" />
///
/// F10e: its one user, the Logazmic target below, is inside #if DEBUG, so a Release build never sends the log anywhere.
/// </summary>
	// G-b: the log lives in its own "logs" folder inside the app's private data folder, on EVERY platform.
	// (Windows used to write to a hard-coded folder on the developer's C:\ drive, which would have created
	//  C:\StufForViv\... on every user's PC.) Its own folder means ClearLog can delete the log AND its backup
	// copy (NLog keeps one old file when the log passes 2 MB) by deleting one folder.
	private readonly string LogFolder;
	private readonly string LogPath;

	public LogService()
    {
		LogFolder = Path.Combine(FileSystem.AppDataDirectory, "logs");
		LogPath = Path.Combine(LogFolder, "app.log");
		ConfigureNLog();

#if DEBUG
		// So you can find the file while developing (the folder is different on each platform)
		LogManager.GetLogger(nameof(LogService)).Info("Log file: {0}", LogPath);
#endif
    }

    private void ConfigureNLog()
    {
        var config = new LoggingConfiguration();

    // The file target in which the log will write
        var fileTarget = new FileTarget("file")
        {
            FileName = LogPath,
            Layout = "${longdate} | ${level:uppercase=true:padding=-5} | ${logger} | ${message}${onexception:inner=${newline}  ${exception:format=Message,StackTrace}}",
            ArchiveAboveSize = 2_000_000,   // MAX SIZE 2MB
            MaxArchiveFiles = 1,
            KeepFileOpen = true,
        };

        // add the file
        config.AddTarget(fileTarget);
        config.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, fileTarget);

#if DEBUG
        // G-b: Debug builds ONLY. Sends each log line to Logazmic on this PC so you can watch it live.
        // A released app must never send its log anywhere: the log stays on the user's device (Privacy Policy).
        var networkTarget = new NetworkTarget("logasmic")
        {
            // port / address in which it displays - change to ipadress if using on anything but local host - ex. physical device
            Address = $"tcp4://127.0.0.1:1111",
			Layout = new Log4JXmlEventLayout(),
            OnOverflow = NetworkTargetOverflowAction.Discard  // don't block if Logasmic isn't running
        };
        config.AddTarget(networkTarget);
        config.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, networkTarget);
#endif

        LogManager.Configuration = config;
    }

    /// <summary>
    /// Get a logger scoped to the calling class name.
    /// Usage: private readonly Logger _log = logService.GetLogger(nameof(MyClass));
    /// </summary>
    public Logger GetLogger(string name) => LogManager.GetLogger(name);

    // copies log to clipboard - optional however sugested as people who dont use logazmic wont see logs any other way - useful for getting logs from consultants and clients
    public async Task<bool> CopyLogToClipboardAsync()
    {
        try
        {
            if (!File.Exists(LogPath))
                return false;

            LogManager.Flush();

            string text = await File.ReadAllTextAsync(LogPath);
            if (string.IsNullOrWhiteSpace(text))
                return false;

            await Clipboard.Default.SetTextAsync(text);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Deletes the log file and its backup copy, then starts a fresh empty log.
    // G-b: called on sign out and after deleting the account, because the log mentions usernames and product names.
    public void ClearLog()
    {
        try
        {
            LogManager.Shutdown();               // closes the file first (KeepFileOpen = true holds it open, Windows won't delete an open file)
            if (Directory.Exists(LogFolder))
                Directory.Delete(LogFolder, true);   // true = also delete the files inside (app.log + the backup)
        }
        catch (Exception ex)
        {
            // Never let clearing the log break sign out. Worst case the old log stays until the next sign out.
            System.Diagnostics.Debug.WriteLine($"Couldn't clear the log: {ex.Message}");
        }
        ConfigureNLog();                         // start logging again (NLog makes the folder + file on the first line)
    }
}
