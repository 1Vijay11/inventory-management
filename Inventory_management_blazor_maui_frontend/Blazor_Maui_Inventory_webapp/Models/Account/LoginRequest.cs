public class LoginRequest
{
	public string Username { get; set; } = "";
	public string Password { get; set; } = "";
	public string DeviceName { get; set; } = "";   // sent as "device_name", shown in the signed-in devices list
	public string Platform { get; set; } = "";     // sent as "platform", e.g. "Android"
}