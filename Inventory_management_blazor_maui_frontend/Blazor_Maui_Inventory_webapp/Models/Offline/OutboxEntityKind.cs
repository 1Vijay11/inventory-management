namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// WHAT KIND of thing an outbox row is about.
// Why: product 5, category 5 and subcategory 5 can all exist at once, and phone-only (negative) ids can also repeat
// between kinds (product -1 and category -1). An id only means something together with its kind.
public enum OutboxEntityKind
{
	Product = 0,       // everything about a product: stock, create/edit/delete, its photo, its patterns
	Category = 1,
	SubCategory = 2,

	// Market mode (step M9)
	Market = 3,        // start / end / notes
	Sale = 4,          // create / edit / delete a sale, remove one of its lines (lines always travel with their sale)
	Expense = 5,       // add / delete an expense

	LayoutProfile = 6, // DATA-4: a layout profile's settings changed (the only layout change that works offline, D3)
}
