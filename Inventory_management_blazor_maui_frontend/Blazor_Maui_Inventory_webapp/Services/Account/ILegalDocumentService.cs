namespace Blazor_Maui_Inventory_webapp.Services.Account;

public interface ILegalDocumentService
{
	// page = "privacy", "terms" or "delete-account". Returns the newest copy it can get:
	// from the server when online (and saves it), otherwise the last saved copy (FromSavedCopy = true).
	// Document is null only when offline AND it has never been downloaded on this device.
	Task<(LegalDocumentResponse? Document, bool FromSavedCopy)> GetDocumentAsync(string page);
}
