namespace Blazor_Maui_Inventory_webapp.Models.Common;

// Every error reply from the API: {"error": "<a sentence>", "code": "<a short word>"} (backend F5d).
// FriendlyMessages.ForReply picks what the user sees from these two.
public class ApiErrorResponse
{
	public string? Error { get; set; }
	public string? Code { get; set; }   // FIX-1: "throttled", "not_found", "bad_request"...
}
