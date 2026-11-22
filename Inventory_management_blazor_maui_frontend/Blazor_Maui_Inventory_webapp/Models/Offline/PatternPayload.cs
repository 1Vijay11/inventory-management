namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// The JSON saved in an outbox row for AddPattern (a pattern file or link waiting to be sent).
public class PatternPayload
{
	public int LocalPatternId { get; set; }       // the negative id the pattern has on the phone until the server answers
	public string Name { get; set; } = "";
	public string Type { get; set; } = "file";    // "file" or "link"
	public string? Url { get; set; }              // links only
	public string? PendingFileKey { get; set; }   // files only: the file waiting in IPendingFileService
	public string? FileName { get; set; }         // files only: original name, sent along with the file
	public string? ContentType { get; set; }      // files only, e.g. application/pdf
}

// The JSON saved in an outbox row for DeletePattern (a server pattern the user removed).
public class PatternDeletePayload
{
	public int PatternId { get; set; }            // the server's id for the pattern
}
