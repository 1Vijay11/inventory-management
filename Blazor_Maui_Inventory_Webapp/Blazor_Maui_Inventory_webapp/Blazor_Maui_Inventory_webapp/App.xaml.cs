namespace Blazor_Maui_Inventory_webapp
{
	public partial class App : Application
	{
		public App()
		{
			InitializeComponent();
		}

		protected override Window CreateWindow(IActivationState? activationState)
		{
			var window = new Window(new MainPage()) { Title = "Blazor_Maui_Inventory_webapp" };

#if WINDOWS
			// MauiIcon/Package.appxmanifest only reliably sets the .exe's file icon for an
			// unpackaged Windows app (WindowsPackageType=None) — it does not reliably drive
			// what the taskbar/title bar actually render at runtime. Setting it explicitly
			// here via AppWindow.SetIcon() is the documented, reliable path for that case.
			window.Created += (s, e) =>
			{
				if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
				{
					var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow);
					var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
					var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

					var iconPath = Path.Combine(AppContext.BaseDirectory, "Resources", "AppIcon", "appicon.ico");
					if (File.Exists(iconPath))
					{
						appWindow.SetIcon(iconPath);
					}
				}
			};
#endif

			return window;
		}
	}
}
