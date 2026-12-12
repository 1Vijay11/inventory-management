using System.Security.Cryptography;
using System.Text;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class ImageCacheService : IImageCacheService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly IUserSession _session;
	private bool _legacyChecked;   // the old shared folder is only looked at once per app run

	public ImageCacheService(HttpClient http, IUserSession session, LogService logService)
	{
		_http = http;
		_session = session;   // tells us which user's folder to use
		_log = logService.GetLogger(nameof(ImageCacheService));
	}

	// One folder PER USER inside the app's data folder (image_cache_u5, ...), so users never see each other's photos
	// and signing out can wipe just this user's photos. A property (not a field) so it follows the user when they change.
	private string ImageFolder
	{
		get
		{
			var key = _session.CacheKey;
			var folder = Path.Combine(FileSystem.AppDataDirectory, $"image_cache_{key}");
			if (key != "none") TryAdoptLegacyFolder(folder);
			return folder;
		}
	}

	// Older versions used one shared folder called "image_cache". Rename it for the first known user so already
	// downloaded photos aren't thrown away (they matter when the phone starts offline right after the update).
	private void TryAdoptLegacyFolder(string userFolder)
	{
		if (_legacyChecked) return;
		_legacyChecked = true;

		try
		{
			var legacyFolder = Path.Combine(FileSystem.AppDataDirectory, "image_cache");
			if (Directory.Exists(legacyFolder) && !Directory.Exists(userFolder))
			{
				Directory.Move(legacyFolder, userFolder);
			}
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't hand the old image folder to the current user.");   // not fatal: photos just download again
		}
	}

	public async Task<string?> GetImageDataUriAsync(string? serverImagePath)
	{
		if (string.IsNullOrEmpty(serverImagePath)) return null;

		var localPath = GetLocalFilePath(serverImagePath);

		// Not on disk yet? Download it once.
		if (!File.Exists(localPath))
		{
			var downloaded = await DownloadImageAsync(serverImagePath, localPath);
			if (!downloaded) return null;   // offline and never cached: show no image
		}

		try
		{
			// The WebView can't load a raw file path, so turn the file into a data: URI.
			var bytes = await File.ReadAllBytesAsync(localPath);
			return $"data:{GetMimeType(serverImagePath)};base64,{Convert.ToBase64String(bytes)}";
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read cached image {0}.", serverImagePath);
			return null;
		}
	}

	// K3: the same cache, used for PATTERN files: returns the downloaded file's path on this device (downloading it first
	// if needed, with the login token like photos), or null when it isn't cached and can't be downloaded (offline).
	// Kept in the same per-user folder on purpose, so signing out / deleting the account clears pattern files too.
	public async Task<string?> GetLocalFileAsync(string? serverFilePath)
	{
		if (string.IsNullOrEmpty(serverFilePath)) return null;

		var localPath = GetLocalFilePath(serverFilePath);
		if (!File.Exists(localPath))
		{
			var downloaded = await DownloadImageAsync(serverFilePath, localPath);   // works for any file, not only images
			if (!downloaded) return null;
		}
		return localPath;
	}

	public async Task PrefetchImagesAsync(IEnumerable<string?> serverImagePaths)
	{
		foreach (var path in serverImagePaths.Where(p => !string.IsNullOrEmpty(p)).Distinct())
		{
			var localPath = GetLocalFilePath(path!);
			if (File.Exists(localPath)) continue;   // already have it

			var downloaded = await DownloadImageAsync(path!, localPath);
			if (!downloaded) return;   // probably offline — stop here, the next refresh will try again
		}
	}

	public void DeleteCachedImage(string? serverImagePath)
	{
		if (string.IsNullOrEmpty(serverImagePath)) return;

		try
		{
			var localPath = GetLocalFilePath(serverImagePath);
			if (File.Exists(localPath)) File.Delete(localPath);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't delete cached image {0}.", serverImagePath);
		}
	}

	public async Task SavePendingImageAsync(string pendingKey, byte[] bytes)
	{
		Directory.CreateDirectory(ImageFolder);               // does nothing if it already exists
		var localPath = GetLocalFilePath(pendingKey);

		// Same trick as downloads: write a .tmp file first so a half-written photo is never mistaken for a whole one.
		var tempPath = localPath + ".tmp";
		await File.WriteAllBytesAsync(tempPath, bytes);
		File.Move(tempPath, localPath, overwrite: true);
	}

	public bool HasCachedImage(string imageKey)
	{
		return File.Exists(GetLocalFilePath(imageKey));
	}

	public byte[]? TryReadCachedBytes(string imageKey)
	{
		try
		{
			var localPath = GetLocalFilePath(imageKey);
			return File.Exists(localPath) ? File.ReadAllBytes(localPath) : null;
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read cached image {0}.", imageKey);
			return null;
		}
	}

	public void PromotePendingImage(string pendingKey, string serverImagePath)
	{
		try
		{
			var from = GetLocalFilePath(pendingKey);
			var to = GetLocalFilePath(serverImagePath);
			if (!File.Exists(from)) return;                   // already moved (this runs again if the app died half way): nothing to do

			Directory.CreateDirectory(ImageFolder);
			File.Move(from, to, overwrite: true);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't move pending image {0} to {1}.", pendingKey, serverImagePath);   // not fatal: the photo just downloads again
		}
	}

	public void ClearAllImages()
	{
		try
		{
			var folder = ImageFolder;   // the CURRENT user's folder only
			if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);

			// Nobody known = we may still be on the old shared folder from before the update, so wipe that too.
			var legacyFolder = Path.Combine(FileSystem.AppDataDirectory, "image_cache");
			if (_session.UserId is null && Directory.Exists(legacyFolder)) Directory.Delete(legacyFolder, recursive: true);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't clear the image cache folder.");
		}
	}

	private async Task<bool> DownloadImageAsync(string serverImagePath, string localPath)
	{
		// A "pending:" photo only exists on this phone. There is nothing on the server to download.
		if (PendingImageKey.IsPending(serverImagePath)) return false;

		// F10d: only download addresses the server could have sent. Anything else counts as "no image".
		var fullUrl = ToFullUrl(serverImagePath);
		if (fullUrl is null)
		{
			_log.Warn("Not downloading {0}: the server only sends addresses that start with one '/', so this one isn't from our server.", serverImagePath);
			return false;
		}

		try
		{
			var bytes = await _http.GetByteArrayAsync(fullUrl);

			Directory.CreateDirectory(ImageFolder);   // does nothing if it already exists

			// Write to a .tmp file first so a half-finished download is never mistaken for a cached image.
			var tempPath = localPath + ".tmp";
			await File.WriteAllBytesAsync(tempPath, bytes);
			File.Move(tempPath, localPath, overwrite: true);

			return true;
		}
		catch (Exception ex)
		{
			_log.Debug(ex, "Couldn't download image {0}.", serverImagePath);
			return false;
		}
	}

	private string GetLocalFilePath(string serverImagePath)
	{
		// Hash the server path so the file name is always safe, and the same path always gives the same file.
		var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serverImagePath)));
		return Path.Combine(ImageFolder, hash + Path.GetExtension(serverImagePath));
	}

	// F10d: turn the server's address into a full one, or null = "don't download this".
	// The server only ever sends addresses that start with ONE "/" (e.g. "/api/files/product-image/12/....webp").
	// Before F10d a full "https://other-site/..." address was used as it was, and the download goes through the app's
	// HttpClient, so it would have reached another site (with the login token, before AuthHeaderHandler's F10d check).
	// So anything that doesn't start with exactly one "/" ("https://...", "//other-site/...", "ftp:...", "photo.png") is refused.
	private static string? ToFullUrl(string serverImagePath)
	{
		bool startsWithOneSlash = serverImagePath.StartsWith('/') && !serverImagePath.StartsWith("//");
		if (!startsWithOneSlash)
			return null;

		return ApiConfig.MediaBaseUrl.TrimEnd('/') + serverImagePath;
	}

	private static string GetMimeType(string serverImagePath)
	{
		return Path.GetExtension(serverImagePath).ToLowerInvariant() switch
		{
			".png" => "image/png",
			".gif" => "image/gif",
			".webp" => "image/webp",
			_ => "image/jpeg",   // .jpg / .jpeg and anything unexpected
		};
	}
}
