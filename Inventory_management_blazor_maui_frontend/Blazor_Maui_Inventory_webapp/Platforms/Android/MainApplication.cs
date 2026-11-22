using Android.App;
using Android.Runtime;

namespace Blazor_Maui_Inventory_webapp
{
#if DEBUG
	// Debug builds: use network_security_config.xml, which allows plain http to the PC running Django
	// (runserver has no https). Same #if DEBUG idea as ApiConfig.BaseUrl.
	[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
	// Release builds: no config at all, so Android's default applies, which blocks ALL plain http.
	// The real app only ever talks to the server over https.
	[Application]
#endif
	public class MainApplication : MauiApplication
	{
		public MainApplication(IntPtr handle, JniHandleOwnership ownership)
			: base(handle, ownership)
		{
		}

		protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
	}
}
