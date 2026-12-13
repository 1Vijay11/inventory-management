using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

// DATA-2: what the phone sends to the field list endpoints. Field changes are online only (AD-2), never queued.

// POST fields/create/
public class CreateFieldRequest
{
	public string Label { get; set; } = "";
	public string Kind { get; set; } = "";

	// Only a pick-list field has options; for every other kind the key is left out
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public List<string>? Choices { get; set; }
}

// PUT fields/<id>/update/. The server only changes what was sent (D16: partial), so everything left null is left out
// of the JSON and stays as it is. A field's kind can never change (it would make the stored values wrong).
public class UpdateFieldRequest
{
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Label { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public bool? Enabled { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public List<string>? Choices { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public int? Position { get; set; }
}
