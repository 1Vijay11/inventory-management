using System.Security.Cryptography;
using System.Text;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class ImageCacheService : IImageCacheService
{
	private readonly HttpClient _http;
	private readonly Logger _log;
	private readonly string _imageFolder;

	public ImageCacheService(HttpClient http, LogService logService)
	{
		_http = http;
		_log = logService.GetLogger(nameof(ImageCacheService));
		// Our own folder inside the app's data folder, so it is easy to wipe on logout.
		_imageFolder = Path.Combine(FileSystem.AppDataDirectory, "image_cache");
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

	public void ClearAllImages()
	{
		try
		{
			if (Directory.Exists(_imageFolder)) Directory.Delete(_imageFolder, recursive: true);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't clear the image cache folder.");
		}
	}

	private async Task<bool> DownloadImageAsync(string serverImagePath, string localPath)
	{
		try
		{
			var bytes = await _http.GetByteArrayAsync(ToFullUrl(serverImagePath));

			Directory.CreateDirectory(_imageFolder);   // does nothing if it already exists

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
		return Path.Combine(_imageFolder, hash + Path.GetExtension(serverImagePath));
	}

	private static string ToFullUrl(string serverImagePath)
	{
		// Same rule the Edit page's old ResolveMediaUrl used.
		if (serverImagePath.StartsWith("http://") || serverImagePath.StartsWith("https://"))
			return serverImagePath;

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
