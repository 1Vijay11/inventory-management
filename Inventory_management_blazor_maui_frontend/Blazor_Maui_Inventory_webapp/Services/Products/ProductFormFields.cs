using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Offline;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2 Task 7: what Add Product and Edit Product both do with the "More fields" boxes, in one place (and testable:
// claude-notes/app-v2/minitests/data-2/formcheck).
//
// Every box holds TEXT while the person types, in one Dictionary:
//   built-in fields under their key   ("low_stock_level" -> "3", "cost" -> "4.50", "colour" -> "Blue")
//   custom fields under their id      ("17" -> "Chunky", "18" -> "4.5")
// On Save, FillRequest turns that text back into the request: real numbers for the built-ins, and only the CHANGED custom values (D6).
public static class ProductFormFields
{
	// The four built-ins that already have their own place on the form (D11): they're shown or hidden there, never in "More fields"
	private static readonly string[] OwnBlockKeys = { "sku", "description", "photo", "patterns" };

	// The boxes for the "More fields" section: switched-on fields that aren't one of the four above, in form order (the list
	// already comes sorted from FieldService). "Created at" only on Edit: on Add it's filled in by itself when saving.
	public static List<FieldDefinitionModel> MoreFields(List<FieldDefinitionModel> allFields, bool isEdit)
	{
		var result = new List<FieldDefinitionModel>();
		foreach (var field in allFields)
		{
			if (!field.Enabled) continue;
			if (field.IsBuiltin && OwnBlockKeys.Contains(field.Key)) continue;
			if (field.IsBuiltin && field.Key == "created_at" && !isEdit) continue;
			result.Add(field);
		}
		return result;
	}

	// Where a field's text lives in the Dictionary
	public static string ValueKey(FieldDefinitionModel field)
	{
		return field.IsBuiltin ? field.Key : field.Id.ToString();
	}

	// Edit Product: EVERY value of the product, also for switched-off fields. So a hidden box keeps its value and Save sends
	// it back unchanged (nothing is wiped just because a field is off).
	public static Dictionary<string, string> ValuesFrom(ProductDetailResponse product)
	{
		var values = new Dictionary<string, string>();
		values["low_stock_level"] = product.LowStockLevel?.ToString(CultureInfo.InvariantCulture) ?? "";
		values["cost"] = product.Cost?.ToString("0.00", CultureInfo.InvariantCulture) ?? "";
		values["colour"] = product.Colour ?? "";
		values["size"] = product.Size ?? "";
		// Only shown, never sent. The local date, written the same way as a date field ("2026-12-01").
		values["created_at"] = product.CreatedAt?.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

		foreach (var pair in product.CustomValues)
		{
			values[pair.Key] = pair.Value;
		}
		return values;
	}

	// The problem with one box (null = fine). The same sentences as the server.
	public static string? CheckValue(FieldDefinitionModel field, string? text)
	{
		if (field.IsBuiltin)
		{
			if (field.Key == "low_stock_level")
			{
				var (_, problem) = ReadLowStock(text);
				return problem;
			}
			if (field.Key == "cost")
			{
				var (_, problem) = ReadCost(text);
				return problem;
			}
			if (field.Key == "colour" || field.Key == "size")
			{
				return FieldLimits.CheckText(text, field.Key == "colour" ? "Colour" : "Size", 0, FieldLimits.ColourSizeMax);
			}
			return null;   // "Created at" is read-only; the old blocks (SKU...) have their own checks on the page
		}

		return FieldValueRules.Check(field.Kind, text, field.Label);
	}

	// The problem to show under one box on the page (null = fine). Review fix: a custom value that wasn't changed is never a
	// problem, the same rule as FillRequest (which only sends changed values). Otherwise a value the app can't check (a kind
	// only a newer app knows, shown read-only) would block Save on Edit.
	//   loadedCustomValues = the product's custom values when the page opened ({} on Add)
	public static string? CheckBox(FieldDefinitionModel field, Dictionary<string, string> values, Dictionary<string, string> loadedCustomValues)
	{
		var key = ValueKey(field);
		var text = ValueOf(values, key);
		if (!field.IsBuiltin && text.Trim() == ValueOf(loadedCustomValues, key)) return null;   // unchanged
		return CheckValue(field, text);
	}

	// Save: puts the boxes' values into the request. Returns the first problem (and then the request must not be sent), or null.
	//   loadedCustomValues = the product's custom values when the page opened ({} on Add): only values that differ are sent.
	public static string? FillRequest(CreateProductRequest request, Dictionary<string, string> values,
		List<FieldDefinitionModel> allFields, Dictionary<string, string> loadedCustomValues)
	{
		// Step 1: the four built-in values. Always sent; empty = null / "" (no value).
		var (lowStock, lowStockProblem) = ReadLowStock(ValueOf(values, "low_stock_level"));
		if (lowStockProblem is not null) return lowStockProblem;
		var (cost, costProblem) = ReadCost(ValueOf(values, "cost"));
		if (costProblem is not null) return costProblem;

		var colour = ValueOf(values, "colour").Trim();
		var problem = FieldLimits.CheckText(colour, "Colour", 0, FieldLimits.ColourSizeMax);
		if (problem is not null) return problem;
		var size = ValueOf(values, "size").Trim();
		problem = FieldLimits.CheckText(size, "Size", 0, FieldLimits.ColourSizeMax);
		if (problem is not null) return problem;

		request.LowStockLevel = lowStock;
		request.Cost = cost;
		request.Colour = colour;
		request.Size = size;

		// Step 2: the custom values that changed (D6). Unchanged ones aren't sent, so an edit can't overwrite a value
		// changed on another phone meanwhile.
		var changed = new Dictionary<string, string>();
		foreach (var field in allFields)
		{
			if (field.IsBuiltin) continue;
			var key = field.Id.ToString();
			var now = ValueOf(values, key).Trim();
			var before = ValueOf(loadedCustomValues, key);
			if (now == before) continue;

			problem = FieldValueRules.Check(field.Kind, now, field.Label);
			if (problem is not null) return problem;
			changed[key] = now;   // "" = the box was emptied: the server removes the value
		}
		request.CustomValues = changed.Count == 0 ? null : changed;   // nothing changed: the key is left out
		return null;
	}

	// ── helpers ──

	private static string ValueOf(Dictionary<string, string> values, string key)
	{
		return values.TryGetValue(key, out var value) ? value ?? "" : "";
	}

	// Low stock level: empty = none; otherwise a whole number 0-100,000 (the same as the account's low stock setting)
	private static (int? Value, string? Problem) ReadLowStock(string? text)
	{
		var clean = (text ?? "").Trim();
		if (clean == "") return (null, null);

		var sentence = $"Low stock level must be a whole number from {FieldLimits.LowStockMin} " +
			$"to {FieldLimits.LowStockMax.ToString("N0", CultureInfo.InvariantCulture)}.";
		if (!int.TryParse(clean, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)) return (null, sentence);
		if (number < FieldLimits.LowStockMin || number > FieldLimits.LowStockMax) return (null, sentence);
		return (number, null);
	}

	// Cost: empty = none; otherwise money 0.00-9,999.99, rounded to cents like the price
	private static (decimal? Value, string? Problem) ReadCost(string? text)
	{
		var clean = (text ?? "").Trim();
		if (clean == "") return (null, null);

		var sentence = $"Cost must be from {FieldLimits.CostMin.ToString("N2", CultureInfo.InvariantCulture)} " +
			$"to {FieldLimits.CostMax.ToString("N2", CultureInfo.InvariantCulture)}.";
		if (!decimal.TryParse(clean, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
		{
			return (null, sentence);
		}
		amount = Math.Round(amount, 2);
		if (amount < FieldLimits.CostMin || amount > FieldLimits.CostMax) return (null, sentence);
		return (amount, null);
	}
}
