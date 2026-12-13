namespace Blazor_Maui_Inventory_webapp.Components.UI;

// Phase 2 (Task 8): the colours a Badge can have. What each is for: the design skill, components.md.
public enum BadgeTone
{
	Neutral,   // a category, a SKU, a plain label (today's pill look)
	Accent,    // something the user picked or that's "on"
	Success,   // done, in stock, synced
	Warning,   // low stock, waiting to send
	Danger     // out of stock, a problem
}

// Phase 2 (Task 8): the shape of a loading placeholder
public enum SkeletonShape
{
	Line,      // a line of text (round ends)
	Box,       // a picture or a block (rounded corners)
	Circle     // an avatar or a round icon (Width is used for both sides)
}
