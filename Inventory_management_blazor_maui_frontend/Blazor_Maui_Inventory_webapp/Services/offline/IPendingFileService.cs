namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// Keeps files that were picked on the phone (pattern PDFs, ...) until they can be uploaded.
// The bytes live on disk, the outbox row only remembers the file's key. One folder per user.
public interface IPendingFileService
{
	// Saves the bytes and returns a key (a made-up file name) to find them again.
	Task<string> SaveAsync(byte[] bytes, string? originalFileName);

	bool Exists(string key);              // cheap "is the file still there?" check
	byte[]? TryRead(string key);          // the bytes, or null if the file is missing
	void Delete(string? key);             // forget one file (does nothing for null / missing)
	void DeleteAll();                     // forget every file of the CURRENT user (sign-out with nothing unsent)
}
