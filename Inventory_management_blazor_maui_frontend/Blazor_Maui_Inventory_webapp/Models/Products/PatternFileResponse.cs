namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class PatternFileResponse
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public string? File { get; set; }
	public string? Url { get; set; }
	public bool IsLink { get; set; }
	public DateTime UploadedAt { get; set; }
}
