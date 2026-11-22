namespace Blazor_Maui_Inventory_webapp.Services.Offline;

// A photo that was picked on the phone but has not reached the server yet has no server path, so we invent one:
// "pending:<random>.png". It is used like any other image path (the image cache can find the file by it),
// and the "pending:" start tells everyone it must never be downloaded.
public static class PendingImageKey
{
	public const string Prefix = "pending:";

	public static bool IsPending(string? imagePath)
	{
		return imagePath is not null && imagePath.StartsWith(Prefix, StringComparison.Ordinal);
	}

	// A fresh key every time, so two photos for the same product never share a file.
	// The extension is kept because the image cache uses it to pick the right image type for the <img> tag.
	public static string New(string? fileName)
	{
		var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
		if (string.IsNullOrEmpty(extension)) extension = ".jpg";   // unknown type: the cache treats it as jpeg

		return $"{Prefix}{Guid.NewGuid():N}{extension}";
	}
}
