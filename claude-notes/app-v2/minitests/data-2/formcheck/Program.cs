using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-2 Task 7: what Add / Edit Product do with the field boxes (ProductFormFields).
var passed = 0;
var total = 0;
void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
}

FieldDefinitionModel Builtin(int id, string key, string label, string kind, bool on, int position) =>
	new FieldDefinitionModel { Id = id, Key = key, Label = label, Kind = kind, Enabled = on, Position = position, IsBuiltin = true };
FieldDefinitionModel Custom(int id, string label, string kind, bool on, int position, params string[] choices) =>
	new FieldDefinitionModel { Id = id, Key = "", Label = label, Kind = kind, Enabled = on, Position = position, Choices = choices.ToList() };

var fields = new List<FieldDefinitionModel>
{
	Builtin(1, "sku", "SKU", "text", true, 1),
	Builtin(2, "description", "Description", "long_text", true, 2),
	Builtin(3, "photo", "Photo", "photo", true, 3),
	Builtin(4, "patterns", "Patterns", "patterns", false, 4),
	Builtin(5, "low_stock_level", "Low stock level", "whole_number", true, 5),
	Builtin(6, "cost", "Cost", "money", false, 6),     // switched OFF
	Builtin(7, "colour", "Colour", "text", true, 7),
	Builtin(8, "size", "Size", "text", false, 8),
	Builtin(9, "created_at", "Created at", "date", true, 9),
	Custom(17, "Yarn weight", "choice", true, 10, "DK", "Chunky"),
	Custom(18, "Hook size", "decimal", true, 11),
	Custom(19, "Old notes", "text", false, 12),          // switched OFF
};

// ── which boxes go in "More fields" ──
var more = ProductFormFields.MoreFields(fields, isEdit: true);
var keys = string.Join(",", more.Select(ProductFormFields.ValueKey));
Check($"Edit: enabled new built-ins + custom, in order, no old blocks [{keys}]", keys == "low_stock_level,colour,created_at,17,18");
var moreOnAdd = string.Join(",", ProductFormFields.MoreFields(fields, isEdit: false).Select(ProductFormFields.ValueKey));
Check($"Add: no 'Created at' (it's set by itself) [{moreOnAdd}]", moreOnAdd == "low_stock_level,colour,17,18");

// ── loading a product: EVERY value, also for switched-off fields ──
var product = new ProductDetailResponse
{
	Id = 5, Name = "Bunny", LowStockLevel = 3, Cost = 4.5m, Colour = "Blue", Size = "L",
	CreatedAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc),
	CustomValues = new Dictionary<string, string> { ["17"] = "Aran", ["18"] = "4.5", ["19"] = "keep me" },
};
var values = ProductFormFields.ValuesFrom(product);
Check($"values loaded [{string.Join(", ", values.Select(p => p.Key + "=" + p.Value))}]",
	values["low_stock_level"] == "3" && values["cost"] == "4.50" && values["colour"] == "Blue" && values["size"] == "L"
	&& values["17"] == "Aran" && values["18"] == "4.5" && values["19"] == "keep me" && values["created_at"] == "2026-12-01");

// ── the per-box checks (same sentences as the server) ──
Check("low stock 'abc'", ProductFormFields.CheckValue(fields[4], "abc") == "Low stock level must be a whole number from 0 to 100,000.");
Check("low stock 100001", ProductFormFields.CheckValue(fields[4], "100001") == "Low stock level must be a whole number from 0 to 100,000.");
Check("low stock empty is fine", ProductFormFields.CheckValue(fields[4], "") == null);
Check("cost 'free'", ProductFormFields.CheckValue(fields[5], "free") == "Cost must be from 0.00 to 9,999.99.");
Check("cost 10000", ProductFormFields.CheckValue(fields[5], "10000") == "Cost must be from 0.00 to 9,999.99.");
Check("colour 51 characters", ProductFormFields.CheckValue(fields[6], new string('c', 51)) == "Colour must be 50 characters or fewer.");
Check("custom decimal uses FieldValueRules", ProductFormFields.CheckValue(fields[10], "0.1255") ==
	"Hook size must be a number from -1,000,000 to 1,000,000 with at most 3 decimal places.");
Check("created at is never checked (read-only)", ProductFormFields.CheckValue(fields[8], "nonsense") == null);

// ── saving an edit: hidden built-ins keep their value, only CHANGED custom values are sent (D6) ──
values["18"] = "5";          // changed
values["17"] = "Aran";       // unchanged (not in the list any more, still kept)
values["colour"] = "  Red ";
var request = new CreateProductRequest();
var problem = ProductFormFields.FillRequest(request, values, fields, product.CustomValues);
Check($"edit fills without a problem [{problem}]", problem == null);
Check($"hidden Cost keeps 4.50 [{request.Cost}]", request.Cost == 4.50m);
Check($"hidden Size keeps L [{request.Size}]", request.Size == "L");
Check($"low stock 3, colour trimmed [{request.LowStockLevel}, '{request.Colour}']", request.LowStockLevel == 3 && request.Colour == "Red");
var sent = request.CustomValues is null ? "null" : string.Join(", ", request.CustomValues.Select(p => p.Key + "=" + p.Value));
Check($"only the changed custom value is sent [{sent}]", request.CustomValues is not null && request.CustomValues.Count == 1 && request.CustomValues["18"] == "5");

// emptying a box sends "" (= remove)
values["18"] = "  ";
request = new CreateProductRequest();
ProductFormFields.FillRequest(request, values, fields, product.CustomValues);
Check("an emptied box sends \"\"", request.CustomValues is not null && request.CustomValues["18"] == "");

// nothing changed -> null (the key is left out)
values["18"] = "4.5";
request = new CreateProductRequest();
ProductFormFields.FillRequest(request, values, fields, product.CustomValues);
Check("nothing changed -> CustomValues null", request.CustomValues is null);

// ── Add: everything filled in is new ──
var addValues = new Dictionary<string, string> { ["17"] = "DK", ["18"] = "", ["low_stock_level"] = "", ["cost"] = "" };
request = new CreateProductRequest();
problem = ProductFormFields.FillRequest(request, addValues, fields, new Dictionary<string, string>());
Check($"add: empty built-ins are null / \"\" [{request.LowStockLevel}, {request.Cost}, '{request.Colour}']",
	problem == null && request.LowStockLevel == null && request.Cost == null && request.Colour == "");
Check("add: only the filled custom value is sent", request.CustomValues is not null && request.CustomValues.Count == 1 && request.CustomValues["17"] == "DK");

// a bad value stops the save, with its sentence
addValues["low_stock_level"] = "-1";
problem = ProductFormFields.FillRequest(new CreateProductRequest(), addValues, fields, new Dictionary<string, string>());
Check($"bad low stock stops the save [{problem}]", problem == "Low stock level must be a whole number from 0 to 100,000.");

// ── review fix: an UNCHANGED value is never a problem (e.g. a kind this app version doesn't know yet) ──
var unknownKind = Custom(40, "Website", "url", true, 13);
var withUnknown = new List<FieldDefinitionModel>(fields) { unknownKind };
var loaded = new Dictionary<string, string> { ["40"] = "x" };
var boxValues = new Dictionary<string, string> { ["40"] = "x" };
Check("unchanged value of an unknown kind -> no problem (Save works)",
	ProductFormFields.CheckBox(unknownKind, boxValues, loaded) == null);
Check("a CHANGED value is still checked",
	ProductFormFields.CheckBox(fields[10], new Dictionary<string, string> { ["18"] = "0.1255" }, new Dictionary<string, string>()) != null);
Check("built-ins are always checked",
	ProductFormFields.CheckBox(fields[4], new Dictionary<string, string> { ["low_stock_level"] = "abc" }, new Dictionary<string, string>()) != null);
request = new CreateProductRequest();
problem = ProductFormFields.FillRequest(request, boxValues, withUnknown, loaded);
Check($"edit with an unknown-kind field saves [{problem}]", problem == null && request.CustomValues is null);

Console.WriteLine($"{passed}/{total} passed");
