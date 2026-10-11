namespace Blazor_Maui_Inventory_webapp.Models.Products;

// Client-side only — holds one queued pattern (file or link) before the product is created
// and the pattern is actually uploaded. Never serialized as JSON; goes out as multipart form data.
public class PatternQueueItem
{
	public string Name { get; set; } = "";
	public string Type { get; set; } = "file"; // "file" or "link"
	public string? Url { get; set; }
	public byte[]? FileBytes { get; set; }
	public string? FileName { get; set; }
	public string? ContentType { get; set; }
}
