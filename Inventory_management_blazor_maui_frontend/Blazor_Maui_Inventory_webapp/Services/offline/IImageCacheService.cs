namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// Keeps product photos on the device so they still show without a connection.
// A photo is identified by the path the server gave us (e.g. "/media/products/1/5/image/pic.png").
public interface IImageCacheService
{
	// Returns the photo as a "data:" URI the <img> tag can show. Downloads it first if we don't have it.
	// Returns null if there is no photo, or we couldn't get it (offline and never downloaded).
	Task<string?> GetImageDataUriAsync(string? serverImagePath);

	// Downloads any photos we don't have yet (used after the product list refreshes).
	Task PrefetchImagesAsync(IEnumerable<string?> serverImagePaths);

	// K3: a pattern file (or any file) from the server → its path on this device; null if offline and not cached
	Task<string?> GetLocalFileAsync(string? serverFilePath);

	// Removes one saved photo (the photo was replaced or removed).
	void DeleteCachedImage(string? serverImagePath);

	// Saves a photo the user just picked, under a "pending:..." key, until it can be uploaded.
	Task SavePendingImageAsync(string pendingKey, byte[] bytes);

	// Cheap "do we have this file?" check (no reading).
	bool HasCachedImage(string imageKey);

	// The raw bytes of a saved photo (null if the file is missing). Used when the upload is finally sent.
	byte[]? TryReadCachedBytes(string imageKey);

	// The upload worked: rename the pending file to the server's path, so the photo needs no re-download.
	void PromotePendingImage(string pendingKey, string serverImagePath);

	// Removes every saved photo for the CURRENT user (used on logout when nothing is waiting to be sent).
	void ClearAllImages();
}
