// Phase 3.2 Step 2: the small text helpers moved out of the Settings page into SettingsText, so they can be checked here.
// They must give exactly the same answers as the page gave before the move.
// Run: dotnet run      Exit code: 0 all passed, 1 a check failed.
using Blazor_Maui_Inventory_webapp.Services.Offline;
using Blazor_Maui_Inventory_webapp.Services.Products;

var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
    total++;
    if (ok) passed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

// Shows a list like [Red | Blue] so a failing line says what came out
string Show(List<string> list)
{
    return "[" + string.Join(" | ", list) + "]";
}

// --- OptionsFromText: the options box has one option per line ---
var simple = SettingsText.OptionsFromText("Red\nBlue");
Check($"two lines -> {Show(simple)}", Show(simple) == "[Red | Blue]");

var messy = SettingsText.OptionsFromText("  Red  \n\n Blue \n");
Check($"spaces trimmed, blank lines skipped -> {Show(messy)}", Show(messy) == "[Red | Blue]");

var windows = SettingsText.OptionsFromText("Red\r\nBlue\r\n");
Check($"Windows line ends (\\r\\n) -> {Show(windows)}", Show(windows) == "[Red | Blue]");

var inside = SettingsText.OptionsFromText("Dark red\nLight blue");
Check($"spaces inside an option are kept -> {Show(inside)}", Show(inside) == "[Dark red | Light blue]");

Check("empty box -> no options", SettingsText.OptionsFromText("").Count == 0);
Check("only blank lines -> no options", SettingsText.OptionsFromText("\n  \n\n").Count == 0);
Check("null -> no options (no crash)", SettingsText.OptionsFromText(null).Count == 0);

var repeated = SettingsText.OptionsFromText("Red\nRed");
Check($"repeats are kept (the save refuses them, not this) -> {Show(repeated)}", Show(repeated) == "[Red | Red]");

// --- KindName: the plain name under each field ---
var kinds = new List<(string Kind, string Name)>
{
    (FieldValueRules.KindText, "Short text"),
    (FieldValueRules.KindLongText, "Long text"),
    (FieldValueRules.KindWholeNumber, "Whole number"),
    (FieldValueRules.KindDecimal, "Number with decimals"),
    (FieldValueRules.KindMoney, "Money"),
    (FieldValueRules.KindYesNo, "Yes / no"),
    (FieldValueRules.KindDate, "Date"),
    (FieldValueRules.KindChoice, "Pick list"),
    ("photo", "Photo"),
    ("patterns", "Pattern files"),
    ("something_new", "something_new"),   // a kind the app doesn't know yet: show it as it is
};
foreach (var item in kinds)
{
    var name = SettingsText.KindName(item.Kind);
    Check($"kind \"{item.Kind}\" -> \"{name}\"", name == item.Name);
}

// The "add a field" list: the 8 kinds a new field can have, in this order (photo / patterns are built-in only)
var choiceValues = new List<string>();
foreach (var choice in SettingsText.KindChoices)
{
    choiceValues.Add(choice.Value);
}
Check($"8 kinds to pick from: {string.Join(", ", choiceValues)}", choiceValues.Count == 8
    && choiceValues[0] == FieldValueRules.KindText && choiceValues[7] == FieldValueRules.KindChoice
    && !choiceValues.Contains("photo") && !choiceValues.Contains("patterns"));

// --- ProductCount: "1 product" / "N products" in the delete question ---
Check($"0 -> \"{SettingsText.ProductCount(0)}\"", SettingsText.ProductCount(0) == "0 products");
Check($"1 -> \"{SettingsText.ProductCount(1)}\"", SettingsText.ProductCount(1) == "1 product");
Check($"2 -> \"{SettingsText.ProductCount(2)}\"", SettingsText.ProductCount(2) == "2 products");
Check($"250 -> \"{SettingsText.ProductCount(250)}\"", SettingsText.ProductCount(250) == "250 products");

// --- Step 3: ReadLowStock: the "Low stock level" box -> a number, "no warnings" (empty), or the sentence saying why not ---
var tooHigh = "Low stock level must be a whole number from 0 to 100,000.";
var lowStockCases = new List<(string? Typed, bool Ok, int? Level)>
{
    ("", true, null),            // empty = no low-stock warnings
    ("   ", true, null),         // only spaces counts as empty
    (null, true, null),
    ("5", true, 5),
    (" 12 ", true, 12),          // spaces around the number are fine
    ("0", true, 0),              // the lowest allowed
    ("100000", true, 100000),    // the highest allowed
    ("100001", false, null),
    ("-1", false, null),
    ("abc", false, null),
    ("2.5", false, null),        // whole numbers only
    ("1,000", false, null),      // no thousands commas (the box is a plain number)
    ("99999999999", false, null) // too big to even be an int: still the same sentence, no crash
};
foreach (var item in lowStockCases)
{
    var (ok, level, error) = SettingsText.ReadLowStock(item.Typed);
    var expectedError = item.Ok ? null : tooHigh;
    Check($"low stock \"{item.Typed}\" -> ok {ok}, level {level?.ToString() ?? "none"}, error \"{error}\"",
        ok == item.Ok && level == item.Level && error == expectedError);
}

// And back: the number the box shows for a saved level
Check($"no level -> \"{SettingsText.LowStockText(null)}\"", SettingsText.LowStockText(null) == "");
Check($"level 7 -> \"{SettingsText.LowStockText(7)}\"", SettingsText.LowStockText(7) == "7");
Check($"level 100000 -> \"{SettingsText.LowStockText(100000)}\" (no comma)", SettingsText.LowStockText(100000) == "100000");

// --- Step 4: ReadPageSize: the "Page size" box -> a number from 10 to 500 (the server's layout_settings.py limits) ---
// Unlike low stock, empty is NOT allowed: Home always needs a page size.
var pageSizeProblem = "Page size must be a whole number from 10 to 500.";
var pageSizeCases = new List<(string? Typed, bool Ok, int Size)>
{
    ("", false, 0),
    (null, false, 0),
    ("abc", false, 0),
    ("9", false, 0),           // one under the lowest
    ("10", true, 10),          // the lowest allowed
    (" 50 ", true, 50),        // spaces around are fine
    ("500", true, 500),        // the highest allowed
    ("501", false, 0),
    ("-20", false, 0),
    ("25.5", false, 0),
};
foreach (var item in pageSizeCases)
{
    var (ok, size, error) = SettingsText.ReadPageSize(item.Typed);
    var expectedError = item.Ok ? null : pageSizeProblem;
    Check($"page size \"{item.Typed}\" -> ok {ok}, size {size}, error \"{error}\"",
        ok == item.Ok && size == item.Size && error == expectedError);
}

// And back: the text the box shows for a saved page size (what ReadPageSize reads back)
Check($"page size 100 -> \"{SettingsText.PageSizeText(100)}\"", SettingsText.PageSizeText(100) == "100");
var (backOk, backSize, _) = SettingsText.ReadPageSize(SettingsText.PageSizeText(250));
Check("250 -> text -> read back = 250", backOk && backSize == 250);

Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
