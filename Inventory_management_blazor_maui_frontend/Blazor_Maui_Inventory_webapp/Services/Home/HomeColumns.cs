using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 (HOME-3, HOME-5): every column Home's table can show, and what each cell says.
//   Offered  -> the columns you can pick right now (a column whose field is switched off isn't offered)
//   ToShow   -> this device's saved list turned into the columns to draw
//   TextFor  -> what one cell says;  NumberFor / DateFor -> what HomeSort compares
// Plain C#, no MAUI, so homecheck can test every rule.
public static class HomeColumns
{
	// Width kinds, in px. The table adds them up (TableWidth) to know whether it has to scroll sideways.
	private const int NameWidth = 180;
	private const int ShortTextWidth = 100;
	private const int TextWidth = 140;
	private const int LongTextWidth = 200;
	private const int MoneyWidth = 110;
	private const int NumberWidth = 90;
	private const int StockWidth = 140;   // room for the - 4 + stepper
	private const int DateWidth = 120;

	// Own fields are saved in the layout as "field_" + their id ("field_17")
	private const string OwnFieldPrefix = "field_";

	// ═══════════════════════════════════════════════════════════════
	//  Which columns
	// ═══════════════════════════════════════════════════════════════

	// builtInsOn = the built-in field keys switched on in Settings ("sku", "cost"...); the page asks FieldService.IsOn for each.
	// ownFields  = the field list from FieldService, already in Settings order. Built-ins in it are ignored here.
	public static List<HomeColumn> Offered(HashSet<string> builtInsOn, List<FieldDefinitionModel> ownFields, bool categoriesOn, bool subcategoriesOn)
	{
		var columns = new List<HomeColumn>();

		// The built-ins, in a fixed order (the order the picker sheet lists them)
		columns.Add(Make("name", "Name", NameWidth, false, "text"));
		if (builtInsOn.Contains("sku")) columns.Add(Make("sku", "SKU", ShortTextWidth, false, "sku"));
		columns.Add(Make("price", "Price", MoneyWidth, true, "number"));
		columns.Add(Make("stock_quantity", "Stock", StockWidth, true, "number"));
		columns.Add(Make("total_value", "Value", MoneyWidth, true, "number"));
		if (categoriesOn)
		{
			// A product can have several categories, so there's no one value to sort by
			var categories = Make("categories", "Categories", LongTextWidth, false, "text");
			categories.Sortable = false;
			columns.Add(categories);
		}
		if (subcategoriesOn)
		{
			// Can't sort: the list's rows are groups and single products, and neither has a subcategory of its own (a group IS
			// one), so sorting by it changed nothing (user asked, 2026-12-15). The column still shows a product's group.
			var subcategory = Make("subcategory", "Subcategory", TextWidth, false, "text");
			subcategory.Sortable = false;
			columns.Add(subcategory);
		}
		columns.Add(Make("discontinued", "Discontinued", ShortTextWidth, false, "text"));
		if (builtInsOn.Contains("cost"))
		{
			// Profit needs the cost, so it goes with it
			columns.Add(Make("cost", "Cost", MoneyWidth, true, "number"));
			columns.Add(Make("profit", "Profit", MoneyWidth, true, "number"));
		}
		if (builtInsOn.Contains("colour")) columns.Add(Make("colour", "Colour", TextWidth, false, "text"));
		if (builtInsOn.Contains("size")) columns.Add(Make("size", "Size", ShortTextWidth, false, "text"));
		if (builtInsOn.Contains("low_stock_level")) columns.Add(Make("low_stock_level", "Low at", NumberWidth, true, "number"));
		if (builtInsOn.Contains("created_at")) columns.Add(Make("created_at", "Added", DateWidth, false, "date"));

		// Then every own field that is switched on
		foreach (var field in ownFields)
		{
			if (field.IsBuiltin) continue;
			if (!field.Enabled) continue;
			columns.Add(MakeOwnField(field));
		}

		return columns;
	}

	// The saved keys, in their saved order, turned into columns. Name can be anywhere (Step 5b, user: "maybe they want SKU
	// first"); it's only added FIRST when it's missing, because every row needs its name.
	// A key that isn't offered (its field is off, a deleted own field, a key from a newer app) is skipped HERE only:
	// the saved list keeps it, so switching the field back on brings the column back.
	public static List<HomeColumn> ToShow(List<string> savedKeys, List<HomeColumn> offered)
	{
		var columns = new List<HomeColumn>();

		var name = Find(offered, "name");
		if (name is not null && !savedKeys.Contains("name")) columns.Add(name);

		foreach (var key in savedKeys)
		{
			if (Find(columns, key) is not null) continue;   // listed twice: show it once

			var column = Find(offered, key);
			if (column is not null) columns.Add(column);
		}

		return columns;
	}

	// All the widths added up. The page uses it as the table's smallest width, so the box scrolls sideways when it doesn't fit.
	public static int TableWidth(List<HomeColumn> columns)
	{
		var total = 0;
		foreach (var column in columns) total += column.Width;
		return total;
	}

	// The column with this key, or null
	public static HomeColumn? Find(List<HomeColumn> columns, string key)
	{
		foreach (var column in columns)
		{
			if (column.Key == key) return column;
		}
		return null;
	}

	// ═══════════════════════════════════════════════════════════════
	//  What a cell says
	// ═══════════════════════════════════════════════════════════════

	// groupName = the subcategory this product sits in (null for a standalone product, or for a group row itself).
	// Never throws: a saved own value that can't be read is shown as it was saved.
	public static string TextFor(HomeColumn column, ProductListItem row, string? groupName)
	{
		if (row.Type == "subcategory") return GroupRowText(column, row);

		var key = column.Key;
		if (key == "name") return row.Name;
		if (key == "sku") return row.Sku;
		if (key == "price") return Money(row.Price);
		if (key == "stock_quantity") return row.StockQuantity.ToString(CultureInfo.CurrentCulture);
		if (key == "total_value") return Money(row.TotalValue);
		if (key == "categories") return string.Join(", ", row.Categories);
		if (key == "subcategory") return groupName ?? "";
		if (key == "discontinued") return row.Discontinued ? "Yes" : "";
		if (key == "cost") return row.Cost is null ? "" : Money(row.Cost.Value);
		if (key == "profit") return row.Cost is null ? "" : Money(row.Price - row.Cost.Value);
		if (key == "colour") return row.Colour;
		if (key == "size") return row.Size;
		// Only the product's OWN level: an empty cell means it uses the account's level (Q-H8)
		if (key == "low_stock_level") return row.LowStockLevel is null ? "" : row.LowStockLevel.Value.ToString(CultureInfo.CurrentCulture);
		if (key == "created_at") return row.CreatedAt is null ? "" : ShortDate(row.CreatedAt.Value.ToLocalTime());

		if (column.FieldId != "") return OwnFieldText(column, row);
		return "";
	}

	// A group row is several products, so only the columns that make sense for a group say something:
	// its name, price (the cheapest product, worked out by ProductListBuilder), stock and value (sums).
	private static string GroupRowText(HomeColumn column, ProductListItem group)
	{
		if (column.Key == "name") return group.Name;
		if (column.Key == "price") return Money(group.Price);
		if (column.Key == "stock_quantity") return group.StockQuantity.ToString(CultureInfo.CurrentCulture);
		if (column.Key == "total_value") return Money(group.TotalValue);
		return "";
	}

	// Own values are saved as text ("4.5", "true", "2026-12-31"); the field's kind says how to show them
	private static string OwnFieldText(HomeColumn column, ProductListItem row)
	{
		if (!row.CustomValues.TryGetValue(column.FieldId, out var saved)) return "";

		if (column.FieldKind == FieldValueRules.KindMoney)
		{
			var amount = ReadDecimal(saved);
			if (amount is null) return saved;   // can't read it: show it as saved
			return Money(amount.Value);
		}

		if (column.FieldKind == FieldValueRules.KindYesNo)
		{
			if (saved == "true") return "Yes";
			if (saved == "false") return "No";
			return saved;
		}

		if (column.FieldKind == FieldValueRules.KindDate)
		{
			var date = ReadDate(saved);
			if (date is null) return saved;
			return ShortDate(date.Value);
		}

		// text, long text, pick list, whole number, decimal: as saved ("4.5")
		return saved;
	}

	// ═══════════════════════════════════════════════════════════════
	//  What HomeSort compares (null = no value: it always goes last)
	// ═══════════════════════════════════════════════════════════════

	public static decimal? NumberFor(HomeColumn column, ProductListItem row)
	{
		var key = column.Key;
		if (key == "price") return row.Price;
		if (key == "stock_quantity") return row.StockQuantity;
		if (key == "total_value") return row.TotalValue;
		if (key == "cost") return row.Cost;
		if (key == "profit") return row.Cost is null ? null : row.Price - row.Cost.Value;
		if (key == "low_stock_level") return row.LowStockLevel;

		if (column.FieldId != "" && row.CustomValues.TryGetValue(column.FieldId, out var saved))
		{
			return ReadDecimal(saved);
		}
		return null;
	}

	public static DateTime? DateFor(HomeColumn column, ProductListItem row)
	{
		if (column.Key == "created_at") return row.CreatedAt;

		if (column.FieldId != "" && row.CustomValues.TryGetValue(column.FieldId, out var saved))
		{
			return ReadDate(saved);
		}
		return null;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Small helpers
	// ═══════════════════════════════════════════════════════════════

	private static HomeColumn Make(string key, string title, int width, bool alignEnd, string sortAs)
	{
		return new HomeColumn { Key = key, Title = title, Width = width, AlignEnd = alignEnd, SortAs = sortAs };
	}

	// An own field's width, side and sort come from its kind
	private static HomeColumn MakeOwnField(FieldDefinitionModel field)
	{
		var id = field.Id.ToString(CultureInfo.InvariantCulture);
		var column = Make(OwnFieldPrefix + id, field.Label, TextWidth, false, "text");
		column.FieldId = id;
		column.FieldKind = field.Kind;

		if (field.Kind == FieldValueRules.KindLongText)
		{
			column.Width = LongTextWidth;
		}
		else if (field.Kind == FieldValueRules.KindWholeNumber || field.Kind == FieldValueRules.KindDecimal)
		{
			column.Width = NumberWidth;
			column.AlignEnd = true;
			column.SortAs = "number";
		}
		else if (field.Kind == FieldValueRules.KindMoney)
		{
			column.Width = MoneyWidth;
			column.AlignEnd = true;
			column.SortAs = "number";
		}
		else if (field.Kind == FieldValueRules.KindYesNo)
		{
			column.Width = ShortTextWidth;
		}
		else if (field.Kind == FieldValueRules.KindDate)
		{
			column.Width = DateWidth;
			column.SortAs = "date";
		}
		// text, pick list (and any kind a newer app adds): the plain text column made above
		return column;
	}

	// The device's own currency format, same as the old page ("$18.00")
	private static string Money(decimal amount)
	{
		return amount.ToString("C", CultureInfo.CurrentCulture);
	}

	// The device's own short date (Q-H11): "12/1/2026" or "01/12/2026", whatever the phone / Windows is set to
	private static string ShortDate(DateTime date)
	{
		return date.ToString("d", CultureInfo.CurrentCulture);
	}

	// Saved numbers are always written the plain way ("4.5", never "4,5"), so read them the plain way too
	private static decimal? ReadDecimal(string saved)
	{
		if (decimal.TryParse(saved, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)) return number;
		return null;
	}

	// Saved dates are always "2026-12-31"
	private static DateTime? ReadDate(string saved)
	{
		if (DateTime.TryParseExact(saved, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
		return null;
	}
}
