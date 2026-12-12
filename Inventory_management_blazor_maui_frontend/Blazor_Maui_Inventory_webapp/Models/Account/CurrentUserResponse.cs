namespace Blazor_Maui_Inventory_webapp.Models.Account;

public class CurrentUserResponse
{
	public int UserId { get; set; }
	public string Username { get; set; } = "";
	public string Email { get; set; } = "";
	public bool HasPassword { get; set; }          // A8: JSON "has_password" (false = Google-only account)
	public bool GoogleConnected { get; set; }      // A8: JSON "google_connected"
	public string GoogleEmail { get; set; } = "";  // A8: JSON "google_email"
	public bool TermsOk { get; set; } = true;                 // A9f: JSON "terms_ok" (false = must accept new terms)
	public string TermsVersionRequired { get; set; } = "";   // A9f: JSON "terms_version_required"
	public bool TermsNeverAccepted { get; set; }              // G-g: JSON "terms_never_accepted" (true = brand-new Google account)
	public string TermsChanges { get; set; } = "";            // JSON "terms_changes": what's new in this version of the Terms
	public long StorageUsedBytes { get; set; }                // K2: JSON "storage_used_bytes" (photos + thumbnails + pattern files)
	public long StorageLimitBytes { get; set; }               // K2: JSON "storage_limit_bytes" (1 GB)
}