namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// The JSON saved in an outbox row for a photo change.
// UploadProductImage uses every field. RemoveProductImage only uses OldImagePath.
public class ProductImagePayload
{
	public string? PendingImageKey { get; set; }   // "pending:...png": where the photo file waits on the phone until it is sent
	public string? FileName { get; set; }          // the original file name, sent to the server with the file
	public string? ContentType { get; set; }       // e.g. image/png
	public string? OldImagePath { get; set; }      // the photo the SERVER has until this change is sent (null = none). Lets us clean up and undo.
}
