namespace Blazor_Maui_Inventory_webapp.Models.Products;

// DATA-2: one product field, exactly as the server sends it (GET fields/ and every field write). The pages use it as-is.
// Built-in fields ("sku", "cost"...) have a Key and keep their values in real product columns.
// Custom fields have Key "" and keep their values in the product's CustomValues, under this field's Id ("17": "Chunky").
public class FieldDefinitionModel
{
	public int Id { get; set; }
	public string Key { get; set; } = "";            // "sku", "cost"... for built-ins; "" for custom fields
	public string Label { get; set; } = "";          // the name shown on the form ("Yarn weight")
	public string Kind { get; set; } = "";           // FieldValueRules.KindText, KindMoney... (built-ins also "photo", "patterns")
	public List<string> Choices { get; set; } = new();   // the pick-list options (empty for other kinds)
	public bool Enabled { get; set; }
	public int Position { get; set; }                // the place on the form, smallest first
	public bool IsBuiltin { get; set; }
	public DateTime UpdatedAt { get; set; }
}

// DELETE fields/<id>/delete/ answers {"success": true, "values_removed": 4}
public class FieldDeleteResponse
{
	public bool Success { get; set; }
	public int ValuesRemoved { get; set; }
}
