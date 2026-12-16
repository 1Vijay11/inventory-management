namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 Step 5 (HOME-2, HOME-3): one row of a picker sheet (the stat cards sheet or the table columns sheet).
// HomePicker makes the list; the sheet only draws it.
public class HomePickerRow
{
	public string Key { get; set; } = "";     // what the layout saves: "price", "field_17", "low_stock"
	public string Title { get; set; } = "";   // what the row says: "Price", "Low stock"
	public bool On { get; set; }              // shown on Home now
	public bool Locked { get; set; }          // Name: always shown, can't be turned off (it still moves, Step 5b)
	public bool CanMoveUp { get; set; }       // the ↑ button works (on, and not the first one)
	public bool CanMoveDown { get; set; }     // the ↓ button works (on, and not the last one)
}
