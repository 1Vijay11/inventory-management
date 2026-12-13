namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2: the account's product field list (built-in + custom). Read from the cache first (works offline), refreshed in the
// background. Changing the list needs the internet (AD-2): it changes the form on every device.
public interface IFieldService
{
	// Something new came from the server (a background refresh or a change): pages re-read and redraw.
	event Action? Changed;

	// Every field in form order (Position, then Id). Also remembers the list for IsOn.
	Task<List<FieldDefinitionModel>> GetFieldsAsync();

	// Is this built-in field ("sku", "cost"...) switched on? Uses the list GetFieldsAsync last read, so call that first.
	bool IsOn(string key);

	Task<(bool Success, string? Error)> CreateAsync(string label, string kind, List<string>? choices);
	Task<(bool Success, string? Error)> UpdateAsync(int fieldId, UpdateFieldRequest changes);
	Task<(bool Success, string? Error)> MoveAsync(int fieldId, bool up);
	Task<(bool Success, string? Error)> DeleteAsync(int fieldId);

	// D13: how many products have a value for this custom field, counted from the product cache (for "this removes 4 values").
	Task<int> CountValuesAsync(int fieldId);
}
