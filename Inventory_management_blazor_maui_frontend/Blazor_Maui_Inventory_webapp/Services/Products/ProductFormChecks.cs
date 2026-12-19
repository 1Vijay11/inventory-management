using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Offline;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: the problem to show under each box of the Add / Edit Product form. Before P3-4 both pages had their own copy of
// these checks (ComputeNameError, ComputeSkuError...); now there's one, and the console check can test it.
// The sentences are the same as before (and as the server's), so nothing changes for the user except WHERE the description
// and pattern notes problems show: under their own box now, not in the red message at the top.
// Checked by claude-notes/app-v2/minitests/p3-4/productformcheck.
public static class ProductFormChecks
{
	// box key -> the sentence. An empty dictionary means everything is fine and Save may go ahead.
	// Keys: "name", "sku", "price", "stock", "description", "patterns" (the pattern notes) or a field's ValueKey ("cost", "17").
	public static Dictionary<string, string> Problems(ProductFormValues values, ProductFormCheckInput input)
	{
		var problems = new Dictionary<string, string>();

		// Only the boxes that are on the form get checked: a box that isn't shown can't be fixed by the user
		foreach (var section in input.Sections)
		{
			foreach (var box in section.Boxes)
			{
				var problem = CheckOneBox(box, values, input);
				if (problem is not null) problems[box] = problem;
			}
		}

		return problems;
	}

	// The problem with one box, or null when it's fine (or the box has nothing to check, like Discontinued)
	private static string? CheckOneBox(string box, ProductFormValues values, ProductFormCheckInput input)
	{
		if (box == "name") return FieldLimits.CheckText(values.Name, "Product name", FieldLimits.ProductNameMin, FieldLimits.ProductNameMax);
		if (box == "sku") return CheckSku(values.Sku, input);
		if (box == "price") return CheckPrice(values.PriceText);
		if (box == "stock") return CheckStock(values.StockText);
		if (box == "description") return FieldLimits.CheckText(values.Description, "Description", 0, FieldLimits.DescriptionMax);
		if (box == "patterns") return FieldLimits.CheckText(values.PatternNotes, "Pattern notes", 0, FieldLimits.DescriptionMax);

		// The fixed boxes with nothing to check
		if (box == "discontinued" || box == "categories" || box == "subcategory" || box == "photo") return null;

		// Anything else is a More fields box: find its field and use the DATA-2 check (same as before P3-4)
		foreach (var field in input.Fields)
		{
			if (ProductFormFields.ValueKey(field) == box)
			{
				return ProductFormFields.CheckBox(field, values.FieldValues, input.LoadedCustomValues);
			}
		}
		return null;
	}

	// DATA-1: empty = no SKU, that's allowed. Filled in = at most 50 characters and not used by another product.
	private static string? CheckSku(string text, ProductFormCheckInput input)
	{
		var sku = text.Trim();
		var problem = FieldLimits.CheckText(sku, "SKU", 0, FieldLimits.SkuMaxLength);
		if (problem is not null) return problem;

		if (sku != "" && input.TakenSkus.Contains(sku))
		{
			return $"SKU {sku} is already taken. Next available: {input.SuggestedSku}.";
		}
		return null;
	}

	private static string? CheckPrice(string text)
	{
		if (text.Trim() == "") return "Price is required.";

		var price = ReadPrice(text);
		if (price is null)
		{
			// Not a number at all: the same sentence as a number out of range, so it says what IS allowed
			return $"Price must be from {FieldLimits.FormatMoney(FieldLimits.PriceMin)} to {FieldLimits.FormatMoney(FieldLimits.PriceMax)}.";
		}
		return FieldLimits.CheckMoney(price.Value, "Price", FieldLimits.PriceMin, FieldLimits.PriceMax);
	}

	private static string? CheckStock(string text)
	{
		var stock = ReadStock(text);
		if (stock is null)
		{
			return $"Stock must be a whole number from {FieldLimits.FormatWholeNumber(FieldLimits.StockMin)} " +
				$"to {FieldLimits.FormatWholeNumber(FieldLimits.StockMax)}.";
		}
		return FieldLimits.CheckWholeNumber(stock.Value, "Stock", FieldLimits.StockMin, FieldLimits.StockMax);
	}

	// The price typed, as a number ("6", "6.5", "6.00"), or null when it isn't one. Only a point for decimals, whatever
	// language the phone is set to (like every other money box in the app). The page uses this on Save too.
	public static decimal? ReadPrice(string text)
	{
		var clean = text.Trim();
		if (decimal.TryParse(clean, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price))
		{
			return price;
		}
		return null;
	}

	// The quantity typed, as a whole number, or null when it isn't one. Empty counts as 0 (like before P3-4).
	public static int? ReadStock(string text)
	{
		var clean = text.Trim();
		if (clean == "") return 0;
		if (int.TryParse(clean, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var stock))
		{
			return stock;
		}
		return null;
	}
}
