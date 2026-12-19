using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: which sections and boxes the Add / Edit Product form shows, and in what order (user, 2026-12-16, mockups round 2).
//   Add:  Product details -> More fields -> Photo & description -> Pattern files
//         (the normal fields first, then your own fields, the photo and patterns at the very bottom)
//   Edit: Photo & description -> Add pattern -> Product details -> More fields
//         (Edit is also how you VIEW a product, so the photo and description come first, like the old page)
// A box whose field is switched off is left out; a section with nothing left in it isn't shown at all.
// Replaced ProductFormFields.MoreFields (removed in Step 5, once both pages used this).
// Checked by claude-notes/app-v2/minitests/p3-4/productformcheck.
public static class ProductFormLayout
{
	// The built-ins that have their own place on the form (not in More fields)
	private static readonly string[] OwnPlaceKeys = { "sku", "description", "photo", "patterns" };

	public static List<ProductFormSection> Sections(ProductFormChoices choices)
	{
		var details = DetailsSection(choices);
		var more = MoreSection(choices);
		var photo = PhotoSection(choices);
		var patterns = PatternsSection(choices);

		// The order is the only difference between Add and Edit
		var ordered = new List<ProductFormSection?>();
		if (choices.IsEdit)
		{
			ordered.Add(photo);
			ordered.Add(patterns);
			ordered.Add(details);
			ordered.Add(more);
		}
		else
		{
			ordered.Add(details);
			ordered.Add(more);
			ordered.Add(photo);
			ordered.Add(patterns);
		}

		// Leave out the sections that have nothing in them (null)
		var result = new List<ProductFormSection>();
		foreach (var section in ordered)
		{
			if (section is not null) result.Add(section);
		}
		return result;
	}

	// The normal fields. Name, price, stock and discontinued are always there (a product can't exist without them).
	private static ProductFormSection DetailsSection(ProductFormChoices choices)
	{
		var section = new ProductFormSection { Key = "details", Title = "Product details" };
		section.Boxes.Add("name");
		if (IsOn(choices, "sku")) section.Boxes.Add("sku");   // sits next to the name
		section.Boxes.Add("price");
		section.Boxes.Add("stock");
		section.Boxes.Add("discontinued");
		if (choices.CategoriesOn) section.Boxes.Add("categories");
		if (choices.SubcategoriesOn) section.Boxes.Add("subcategory");
		return section;
	}

	// Your own fields and the extra built-ins (cost, colour...), in Settings order. null when there are none.
	private static ProductFormSection? MoreSection(ProductFormChoices choices)
	{
		var section = new ProductFormSection { Key = "more", Title = "More fields" };
		foreach (var field in choices.Fields)
		{
			if (!field.Enabled) continue;
			if (field.IsBuiltin && OwnPlaceKeys.Contains(field.Key)) continue;
			// "Created at" only on Edit: on Add it's filled in by itself when the product is saved
			if (field.IsBuiltin && field.Key == "created_at" && !choices.IsEdit) continue;

			section.Boxes.Add(ProductFormFields.ValueKey(field));
		}

		if (section.Boxes.Count == 0) return null;
		return section;
	}

	// The photo and the description, side by side (the old page's "hero"). null when both are off.
	private static ProductFormSection? PhotoSection(ProductFormChoices choices)
	{
		var section = new ProductFormSection { Key = "photo", Title = "Photo & description" };
		if (IsOn(choices, "photo")) section.Boxes.Add("photo");
		if (IsOn(choices, "description")) section.Boxes.Add("description");

		if (section.Boxes.Count == 0) return null;
		return section;
	}

	// The pattern files / links / notes. null when Patterns is off.
	private static ProductFormSection? PatternsSection(ProductFormChoices choices)
	{
		if (!IsOn(choices, "patterns")) return null;

		var section = new ProductFormSection { Key = "patterns" };
		section.Title = choices.IsEdit ? "Add pattern" : "Pattern files (optional)";   // the old pages' headings
		section.Boxes.Add("patterns");
		return section;
	}

	// Is this built-in field switched on? The same rule as FieldService.IsOn, so the form and the rest of the app agree:
	// the field's switch, or, when the list was never downloaded on this device yet (first start offline), what the app
	// always showed (SKU, description, photo, patterns).
	private static bool IsOn(ProductFormChoices choices, string key)
	{
		foreach (var field in choices.Fields)
		{
			if (field.IsBuiltin && field.Key == key) return field.Enabled;
		}
		return key == "sku" || key == "description" || key == "photo" || key == "patterns";
	}
}
