namespace Blazor_Maui_Inventory_webapp.Models.Account;

// One legal document from GET /api/legal/<page>/?lang=en|fr (Privacy Policy, Terms of Service, Delete your account).
// Also the shape saved on the device, so the last copy can be shown offline.
public class LegalDocumentResponse
{
	public string Page { get; set; } = "";       // "privacy", "terms" or "delete-account"
	public string Language { get; set; } = "";   // "en" or "fr"
	public string Title { get; set; } = "";
	public string Version { get; set; } = "";    // = the server's TERMS_VERSION
	public bool IsDraft { get; set; }            // true until the lawyer review (shows a "Draft" note)
	public string Html { get; set; } = "";       // the document, already turned into HTML by the server
}
