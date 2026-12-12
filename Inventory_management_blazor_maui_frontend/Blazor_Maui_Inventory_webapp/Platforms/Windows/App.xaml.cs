using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Blazor_Maui_Inventory_webapp.WinUI
{
	/// <summary>
	/// Provides application-specific behavior to supplement the default Application class.
	/// </summary>
	public partial class App : MauiWinUIApplication
	{
		/// <summary>
		/// Initializes the singleton application object.  This is the first line of authored code
		/// executed, and as such is the logical equivalent of main() or WinMain().
		/// </summary>
		public App()
		{
			// Google sign-in on Windows: when the browser opens "vividlyhooked://...", Windows starts a SECOND copy of this app.
			// This check notices that, hands the address to the copy that's waiting for sign-in, and returns true.
			// Then this second copy stops right here (it never opens a window).
			if (WinUIEx.WebAuthenticator.CheckOAuthRedirectionActivation())
				return;

			this.InitializeComponent();
		}

		protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
	}

}
