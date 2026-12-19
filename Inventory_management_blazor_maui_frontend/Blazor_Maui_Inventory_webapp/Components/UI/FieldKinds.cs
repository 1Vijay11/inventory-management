namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 9): what a TextField holds. It decides the keyboard a phone shows and how the box behaves.
public enum TextFieldType
{
	Text,       // anything
	Password,   // hidden letters, with the eye button to show them (wishlist DS-15)
	Email,      // the email keyboard (with @)
	Number,     // whole numbers: the number keyboard
	Decimal,    // money and other numbers with a point: the number keyboard with "."
	LongText,   // P3-2 Step 5: several lines (a <textarea>), e.g. a pick list's options, one per line
	Date        // P3-4 (Q-S1): opens the phone's / Windows' own calendar; the value is always "2026-12-31"
}
