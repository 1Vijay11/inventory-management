using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class PendingFileService : IPendingFileService
{
	private readonly IUserSession _session;
	private readonly Logger _log;

	public PendingFileService(IUserSession session, LogService logService)
	{
		_session = session;
		_log = logService.GetLogger(nameof(PendingFileService));
	}

	// One folder per user (pending_files_u5), a property so it follows the user when they change.
	private string Folder => Path.Combine(FileSystem.AppDataDirectory, $"pending_files_{_session.CacheKey}");

	public async Task<string> SaveAsync(byte[] bytes, string? originalFileName)
	{
		// Keep the original extension (.pdf) so the file stays recognisable, but only if it looks safe.
		var extension = Path.GetExtension(originalFileName ?? "").ToLowerInvariant();
		if (extension.Length > 10 || !extension.Skip(1).All(char.IsLetterOrDigit)) extension = "";

		var key = $"{Guid.NewGuid():N}{extension}";   // random name: no clashes, and nothing the user typed ends up in a path

		Directory.CreateDirectory(Folder);             // does nothing if it already exists
		var path = PathFor(key);

		// Write to a .tmp file first so a half-written file is never mistaken for a whole one.
		var tempPath = path + ".tmp";
		await File.WriteAllBytesAsync(tempPath, bytes);
		File.Move(tempPath, path, overwrite: true);

		return key;
	}

	public bool Exists(string key)
	{
		return File.Exists(PathFor(key));
	}

	public byte[]? TryRead(string key)
	{
		try
		{
			var path = PathFor(key);
			return File.Exists(path) ? File.ReadAllBytes(path) : null;
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read pending file {0}.", key);
			return null;
		}
	}

	public void Delete(string? key)
	{
		if (string.IsNullOrEmpty(key)) return;

		try
		{
			var path = PathFor(key);
			if (File.Exists(path)) File.Delete(path);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't delete pending file {0}.", key);
		}
	}

	public void DeleteAll()
	{
		try
		{
			if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't clear the pending files folder.");
		}
	}

	// Path.GetFileName strips any folder part, so a bad key can never point outside our folder.
	private string PathFor(string key)
	{
		return Path.Combine(Folder, Path.GetFileName(key));
	}
}
