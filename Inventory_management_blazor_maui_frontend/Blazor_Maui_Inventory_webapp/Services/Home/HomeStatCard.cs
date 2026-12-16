namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 (HOME-1, HOME-2): one stat card on Home. HomeStats makes the list and fills in Value.
public class HomeStatCard
{
	public string Key { get; set; } = "";     // what the layout saves: "total_value", "low_stock"...
	public string Label { get; set; } = "";   // "Stock value"
	public string Hint { get; set; } = "";    // "of what's shown" or "in your inventory" (Windows shows it under the number)

	// false = counts only the rows search and filters leave (totals); true = counts the whole inventory (status counts).
	// Why two kinds: "Out of stock: 0" must not show just because out-of-stock rows are hidden (plan Q-H2).
	public bool CountsEverything { get; set; }

	// What tapping the card turns on (Q-H3): "low", "out", "discontinued", or "" = tapping does nothing
	public string OnlyFilter { get; set; } = "";

	// The number as text, ready to show ("$1,284.50", "3", or "—" when there's nothing to add up)
	public string Value { get; set; } = "";

	// Step 4: the same number for a phone's small card: money in whole dollars ("$9,999"), from 10,000 shortened ("$67.1K"),
	// so it fits three to a row
	// (components.md "Stat cards"). Counts and "—" are the same as Value.
	public string ShortValue { get; set; } = "";
}
