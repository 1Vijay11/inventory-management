namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 9): what a TextField holds. It decides the keyboard a phone shows and how the box behaves.
public enum TextFieldType
{
	Text,       // anything
	Password,   // hidden letters, with the eye button to show them (wishlist DS-15)
	Email,      // the email keyboard (with @)
	Number,     // whole numbers: the number keyboard
	Decimal     // money and other numbers with a point: the number keyboard with "."
}
