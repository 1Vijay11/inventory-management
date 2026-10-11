using Microsoft.Maui.Devices;

namespace Blazor_Maui_Inventory_webapp.Configuration;

public static class ApiConfig
{
#if DEBUG
	public static string BaseUrl =>
		DeviceInfo.Current.DeviceType == DeviceType.Virtual
			? "http://10.0.2.2:8000/api/"        // emulator — fixed address, always works
			: "http://127.0.0.1:8000/api/";   // physical device — update to your PC's actual LAN IP
#else
    public const string BaseUrl = "https://your-deployed-domain.com/api/";
#endif

	/// <summary>
	/// BaseUrl minus the trailing "api/" segment — use this to resolve relative media URLs
	/// Django returns (e.g. "/media/products/1/5/image/photo.png") into something the WebView can load.
	/// </summary>
	public static string MediaBaseUrl =>
		BaseUrl.EndsWith("api/") ? BaseUrl[..^4] : BaseUrl;
}
