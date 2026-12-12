using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Blazor_Maui_Inventory_webapp
{
	// When the browser opens "vividlyhooked://auth/...", Android looks for an app that says it handles that address.
	// This little Activity says "that's me", and MAUI's WebAuthenticatorCallbackActivity passes the address
	// back to the waiting WebAuthenticator.AuthenticateAsync call. No code needed inside.
	[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
	[IntentFilter(new[] { Intent.ActionView },
		Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
		DataScheme = "vividlyhooked",
		DataHost = "auth")]
	public class GoogleCallbackActivity : Microsoft.Maui.Authentication.WebAuthenticatorCallbackActivity
	{
	}
}