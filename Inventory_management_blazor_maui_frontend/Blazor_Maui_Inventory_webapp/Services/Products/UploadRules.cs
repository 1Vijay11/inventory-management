using System.IO.Compression;
using System.Text;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

/// <summary>
/// The server's upload rules, checked IN THE APP before a file is queued or sent.
///
/// Why: uploads go through the outbox. If the app accepted a file the server then refused, the user would only find
/// out a few seconds later, as a "Sync Issue" they have to discard. Checking the same rules here means a bad file is
/// refused straight away, on the spot, with a clear message, and never reaches the outbox.
///
/// These MUST match the server (inventory/files.py: check_image_upload, check_pattern_upload). Change both together.
/// Like the server, the type is decided by what's INSIDE the file (its first bytes), not just by its name.
/// </summary>
public static class UploadRules
{
	public const long MaxImageBytes = 15 * 1024 * 1024;      // photos + pattern images
	public const long MaxPdfBytes = 25 * 1024 * 1024;
	public const long MaxDocumentBytes = 25 * 1024 * 1024;   // Word, Excel, text...
	public const long MaxPatternFileBytes = 25 * 1024 * 1024; // the biggest of the above, for reading the file at all

	// For the file picker, so it mostly offers files that will work. Only a convenience: the checks below are what count.
	public const string PatternFileAccept = ".pdf,.docx,.xlsx,.pptx,.odt,.ods,.odp,.rtf,.txt,.md,.csv,.jpg,.jpeg,.png,.webp";

	private const string AllowedPatternTypesText =
		"PDF, Word (.docx), Excel (.xlsx), PowerPoint (.pptx), OpenDocument (.odt, .ods, .odp), " +
		"RTF, text (.txt, .md, .csv) or an image (JPEG, PNG, WebP)";

	// Modern Office files are zip containers with a known main part inside
	private static readonly Dictionary<string, string> OfficeTypes = new()
	{
		{ ".docx", "word/document.xml" },
		{ ".xlsx", "xl/workbook.xml" },
		{ ".pptx", "ppt/presentation.xml" },
	};

	// OpenDocument files are zip containers with a tiny "mimetype" entry saying what they are
	private static readonly Dictionary<string, string> OpenDocumentTypes = new()
	{
		{ ".odt", "application/vnd.oasis.opendocument.text" },
		{ ".ods", "application/vnd.oasis.opendocument.spreadsheet" },
		{ ".odp", "application/vnd.oasis.opendocument.presentation" },
	};

	private static readonly string[] TextTypes = { ".txt", ".md", ".csv" };

	// ── Photos ──────────────────────────────────────────────────────────────────────────

	/// <summary>null = fine; otherwise the message to show (same words as the server).</summary>
	public static string? CheckPhoto(byte[] bytes)
	{
		if (bytes.Length > MaxImageBytes)
			return "That photo is too big. The limit is 15 MB.";
		if (!IsAllowedImage(bytes))
			return "That file isn't a photo we can use. Please choose a JPEG, PNG or WebP image.";
		return null;
	}

	public static bool IsAllowedImage(byte[] bytes)
	{
		return IsJpeg(bytes) || IsPng(bytes) || IsWebp(bytes);
	}

	// ── Pattern files ───────────────────────────────────────────────────────────────────

	/// <summary>null = fine; otherwise the message to show. Same order as the server: PDF, then image, then documents.</summary>
	public static string? CheckPatternFile(byte[] bytes, string fileName)
	{
		var extension = Path.GetExtension(fileName).ToLowerInvariant();

		// Step 1: a PDF?
		if (StartsWith(bytes, Encoding.ASCII.GetBytes("%PDF")))
		{
			if (bytes.Length > MaxPdfBytes) return "That PDF is too big. The limit is 25 MB.";
			return null;
		}

		// Step 2: an image?
		if (IsAllowedImage(bytes))
		{
			if (bytes.Length > MaxImageBytes) return "That image is too big. The limit is 15 MB.";
			return null;
		}

		// Step 3: a document? Its extension must be on the list AND its content must match it.
		bool isDocument = OfficeTypes.ContainsKey(extension) || OpenDocumentTypes.ContainsKey(extension)
			|| TextTypes.Contains(extension) || extension == ".rtf";
		if (isDocument)
		{
			if (bytes.Length > MaxDocumentBytes) return "That file is too big. The limit is 25 MB.";
			return CheckDocumentContent(bytes, extension);
		}

		return $"That type of file can't be saved. Pattern files can be a {AllowedPatternTypesText}.";
	}

	private static string? CheckDocumentContent(byte[] bytes, string extension)
	{
		if (OfficeTypes.ContainsKey(extension) || OpenDocumentTypes.ContainsKey(extension))
			return CheckZipDocument(bytes, extension);

		if (extension == ".rtf")
			return StartsWith(bytes, Encoding.ASCII.GetBytes("{\\rtf")) ? null : "That file isn't a real RTF document.";

		// Plain text: real text never contains a "zero" byte; programs, images and zips always do
		return Array.IndexOf(bytes, (byte)0) >= 0 ? "That file isn't plain text." : null;
	}

	// .docx/.xlsx/.pptx/.odt/.ods/.odp are zips inside. A renamed plain zip, or a document with macros, isn't allowed.
	// Only the list of names is read (plus the tiny "mimetype" entry), never everything inside.
	private static string? CheckZipDocument(byte[] bytes, string extension)
	{
		var notReal = $"That file isn't a real {extension.TrimStart('.').ToUpperInvariant()} document.";
		const string hasMacros = "That document contains macros, which can't be saved. Save it without macros and try again.";
		try
		{
			using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);

			// Every name inside the zip
			var names = new List<string>();
			foreach (var entry in archive.Entries)
				names.Add(entry.FullName);

			if (OfficeTypes.ContainsKey(extension))
			{
				if (!names.Contains("[Content_Types].xml") || !names.Contains(OfficeTypes[extension]))
					return notReal;
				foreach (var name in names)
				{
					if (name.ToLowerInvariant().EndsWith("vbaproject.bin"))   // where Office keeps macros
						return hasMacros;
				}
				return null;
			}

			// OpenDocument
			var mimetype = archive.GetEntry("mimetype");
			if (mimetype is null || mimetype.Length > 100)
				return notReal;
			using (var reader = new StreamReader(mimetype.Open(), Encoding.ASCII))
			{
				if (reader.ReadToEnd().Trim() != OpenDocumentTypes[extension])
					return notReal;
			}
			foreach (var name in names)
			{
				if (name.StartsWith("Basic/") || name.StartsWith("Scripts/"))   // where OpenDocument keeps macros
					return hasMacros;
			}
			return null;
		}
		catch (Exception)
		{
			return notReal;   // not a zip at all, or a broken one
		}
	}

	// ── Storage (the 1 GB) ──────────────────────────────────────────────────────────────

	/// <summary>
	/// Uses the numbers the Account page shows (from the last profile refresh). The server shrinks photos, so this can
	/// only ever be stricter than the server, never let something through that the server would refuse for space.
	/// </summary>
	public static string? CheckStorage(long newBytes, long usedBytes, long limitBytes)
	{
		if (limitBytes <= 0) return null;   // not known yet (never online): let the server decide
		if (usedBytes + newBytes <= limitBytes) return null;
		long usedMb = (long)Math.Round(usedBytes / (1024.0 * 1024.0));
		return $"Your storage is full ({usedMb} MB of 1 GB used). Delete some photos or pattern files to make room.";
	}

	// ── File signatures (the first bytes each kind of file always starts with) ─────────────

	private static bool IsJpeg(byte[] b) => StartsWith(b, new byte[] { 0xFF, 0xD8, 0xFF });
	private static bool IsPng(byte[] b) => StartsWith(b, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

	// WebP = "RIFF", 4 size bytes, then "WEBP"
	private static bool IsWebp(byte[] b) =>
		b.Length >= 12 && StartsWith(b, Encoding.ASCII.GetBytes("RIFF")) && Encoding.ASCII.GetString(b, 8, 4) == "WEBP";

	private static bool StartsWith(byte[] bytes, byte[] start)
	{
		if (bytes.Length < start.Length) return false;
		for (int i = 0; i < start.Length; i++)
		{
			if (bytes[i] != start[i]) return false;
		}
		return true;
	}
}
