using System.Globalization;
using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Account;

/// <summary>
/// Gets the Privacy Policy / Terms / "Delete your account" text for the app to show INSIDE itself (LegalDocumentPanel).
///
/// The text always comes from the server (GET /api/legal/...), the same place that decides which version people must
/// accept, so the app can never show an old policy while asking to accept a new one. Each download is also saved on the
/// device, so the documents can still be read offline (e.g. at a market with no signal).
/// The saved copies aren't personal (the same text for everyone), so they're kept for everyone on the device and not
/// deleted at sign-out: they're needed on the sign-up screen, before anyone is signed in.
/// </summary>
public class LegalDocumentService : ILegalDocumentService
{
	private readonly HttpClient _http;
	private readonly Logger _log;

	public LegalDocumentService(HttpClient http, LogService logService)
	{
		_http = http;
		_log = logService.GetLogger(nameof(LegalDocumentService));
	}

	public async Task<(LegalDocumentResponse? Document, bool FromSavedCopy)> GetDocumentAsync(string page)
	{
		// French device → the French document
		var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : "en";
		var savedPath = Path.Combine(FileSystem.AppDataDirectory, "legal", $"{page}.{language}.json");

		// Step 1: try the server (short timeout: if there's no signal, fall back to the saved copy quickly)
		try
		{
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			var response = await _http.GetAsync($"legal/{page}/?lang={language}", timeout.Token);
			if (response.IsSuccessStatusCode)
			{
				var document = await response.Content.ReadJsonAsync<LegalDocumentResponse>();
				if (document is not null)
				{
					await SaveCopyAsync(savedPath, document);
					return (document, false);
				}
			}
			else
			{
				_log.Warn("Legal document {0} ({1}) returned status {2}.", page, language, (int)response.StatusCode);
			}
		}
		catch (Exception ex)
		{
			_log.Info("Couldn't download legal document {0} ({1}): {2}. Using the saved copy if there is one.", page, language, ex.Message);
		}

		// Step 2: offline (or the server had a problem) → the last copy saved on this device
		var saved = await ReadCopyAsync(savedPath);
		return (saved, saved is not null);
	}

	private async Task SaveCopyAsync(string path, LegalDocumentResponse document)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			// Write a .tmp file first so a half-written copy is never mistaken for a whole one (same as the photo cache)
			var tempPath = path + ".tmp";
			await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(document));
			File.Move(tempPath, path, overwrite: true);
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't save legal document copy {0}.", path);   // not fatal: it just won't be there offline
		}
	}

	private async Task<LegalDocumentResponse?> ReadCopyAsync(string path)
	{
		try
		{
			if (!File.Exists(path)) return null;
			return JsonSerializer.Deserialize<LegalDocumentResponse>(await File.ReadAllTextAsync(path));
		}
		catch (Exception ex)
		{
			_log.Warn(ex, "Couldn't read saved legal document {0}.", path);
			return null;
		}
	}
}
