namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 (HOME-3, HOME-5): one column Home's table can show. HomeColumns makes the list of them.
// No UI types in here on purpose (homecheck links this file without the app); the page turns it into the Table's
// TableColumn in Step 4.
public class HomeColumn
{
	public string Key { get; set; } = "";        // what the layout saves: "price", or "field_17" for an own field
	public string Title { get; set; } = "";      // what the header says: "Price", "Yarn weight"
	public int Width { get; set; }               // in px (see the width kinds in HomeColumns)
	public bool AlignEnd { get; set; }           // numbers and money sit on the right, so their digits line up
	public bool Sortable { get; set; } = true;   // the header sorts (every column but categories and subcategory)

	// How HomeSort compares two rows in this column: "text", "number", "date" or "sku"
	public string SortAs { get; set; } = "text";

	// Own fields only: the field's kind (FieldValueRules.KindMoney...), which says how to read its saved text. "" for built-ins.
	public string FieldKind { get; set; } = "";

	// Own fields only: the field's id as text ("17"), the key its value has in a product's CustomValues. "" for built-ins.
	public string FieldId { get; set; } = "";
}
