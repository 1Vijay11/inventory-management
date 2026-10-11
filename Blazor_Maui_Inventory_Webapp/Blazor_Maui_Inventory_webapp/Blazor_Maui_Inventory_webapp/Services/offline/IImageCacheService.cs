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

	// Removes one saved photo (the photo was replaced or removed).
	void DeleteCachedImage(string? serverImagePath);

	// Removes every saved photo (used on logout).
	void ClearAllImages();
}
