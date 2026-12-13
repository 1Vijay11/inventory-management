using Blazor_Maui_Inventory_webapp.Services.Products;

var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
}

void Suggest(string[] newestFirst, string expected)
{
	var got = SkuRules.SuggestNext(newestFirst.ToList());
	Check($"[{string.Join(", ", newestFirst)}] -> {expected} (got {got})", got == expected);
}

Suggest(new string[0], "1");
Suggest(new[] { "3", "2", "1" }, "4");
Suggest(new[] { "2", "10" }, "11");
Suggest(new[] { "9" }, "10");
Suggest(new[] { "0009" }, "0010");
Suggest(new[] { "sku00001" }, "sku00002");
Suggest(new[] { "sku9" }, "sku10");
Suggest(new[] { "A-99" }, "A-100");
Suggest(new[] { "HAT-3", "SK-0012" }, "HAT-4");
Suggest(new[] { "HAT", "CAP" }, "1");
Suggest(new[] { "HAT", "2", "1" }, "3");
Suggest(new[] { "sku2", "SKU7", "sku1" }, "sku3");
Suggest(new[] { "A1", "A3", "A4" }, "A5");
Suggest(new[] { "12345678901234567890123456789012345678901234567890" }, "12345678901234567890123456789012345678901234567891");
Suggest(new[] { " 5 ", "" }, "6");

var list = new List<string> { "sku10", "sku2", "SKU3", "", "0009", "9", "a" };
list.Sort(SkuRules.Compare);
var sorted = string.Join(", ", list.Select(s => s == "" ? "\"\"" : s));
Check($"sort -> 9, 0009, a, sku2, SKU3, sku10, \"\" (got {sorted})", sorted == "9, 0009, a, sku2, SKU3, sku10, \"\"");
// review fixes
Suggest(new[] { new string('9', 50) }, "");   // the next one would be 51 characters
var tricky = new List<string> { "9a", "09", "9-" };
tricky.Sort(SkuRules.Compare);
var trickySorted = string.Join(", ", tricky);
Check($"sort 9a, 09, 9- -> 09, 9-, 9a (got {trickySorted})", trickySorted == "09, 9-, 9a");
Check("Compare(09, 9a) < 0 and Compare(9-, 9a) < 0 and Compare(09, 9-) < 0",
	SkuRules.Compare("09", "9a") < 0 && SkuRules.Compare("9-", "9a") < 0 && SkuRules.Compare("09", "9-") < 0);
Check("Matches(HAT-3, hat-3) = true", SkuRules.Matches("HAT-3", "hat-3"));
Check("Matches(\"\", a) = false", !SkuRules.Matches("", "a"));
Check("ForMessage(HAT-3) = \" (SKU HAT-3)\"", SkuRules.ForMessage("HAT-3") == " (SKU HAT-3)");
Check("ForMessage(\"\") = \"\"", SkuRules.ForMessage("") == "");

Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
