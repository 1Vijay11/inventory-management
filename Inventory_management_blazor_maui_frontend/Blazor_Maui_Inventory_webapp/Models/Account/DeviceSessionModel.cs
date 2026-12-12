namespace Blazor_Maui_Inventory_webapp.Models.Account;

// A9: one row from GET sessions/ (a device this account is signed in on)
public class DeviceSessionModel
{
	public int Id { get; set; }
	public string DeviceName { get; set; } = "";      // JSON "device_name"
	public string Platform { get; set; } = "";
	public DateTimeOffset SignedInAt { get; set; }      // JSON "signed_in_at" (DateTimeOffset keeps the server's time zone info)
	public DateTimeOffset? ExpiresAt { get; set; }      // JSON "expires_at": moves forward every time that device uses the app
	public bool IsThisDevice { get; set; }              // JSON "is_this_device"
}
