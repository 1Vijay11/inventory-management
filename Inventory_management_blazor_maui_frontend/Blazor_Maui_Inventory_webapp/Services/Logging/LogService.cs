using NLog;
using NLog.Config;
using NLog.Layouts;
using NLog.Targets;
using System.Security.Cryptography.X509Certificates;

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
///  		<PackageReference Include = "NLog.Targets.Network" Version="5.3.5" />
/// </summary>
	private readonly string LogPath;

	public LogService()
    {
		// location of file - change to match current project/logservice    - use @ so you can add backslashes into a csharp comment
		LogPath = @"C:\StufForViv\inventory-management-webapp\Blazor_Maui_Inventory_Webapp\Blazor_Maui_Inventory_webapp\Blazor_Maui_Inventory_webapp";
		ConfigureNLog();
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

        // Setting up network targeting - use logazmic to view
        var networkTarget = new NetworkTarget("logasmic")
        {
            // port / address in which it displays - change to ipadress if using on anything but local host - ex. physical device
            Address = $"tcp4://127.0.0.1:1111",
			Layout = new Log4JXmlEventLayout(),
            OnOverflow = NetworkTargetOverflowAction.Discard  // don't block if Logasmic isn't running
        };
        config.AddTarget(networkTarget);
        config.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, networkTarget);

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

    // clear log file - useful when debuging with clients
    public void ClearLog()
    {
        LogManager.Shutdown();
        if (File.Exists(LogPath))
            File.Delete(LogPath);
        ConfigureNLog();
    }
}
