// DATA-4 mini test for LayoutSettings (the layout profile's settings JSON as C# classes).
// Run from this folder: dotnet run
using Blazor_Maui_Inventory_webapp.Models.Settings;

var results = new List<bool>();

void Check(string name, bool condition)
{
	results.Add(condition);
	Console.WriteLine((condition ? "PASS " : "FAIL ") + name);
}

// ── Task 4: reading the JSON ──
var empty = LayoutSettings.FromJson(null);
Check("FromJson(null) -> defaults (sort name, page 100, out of stock shown, discontinued hidden, theme system)",
	empty.Home.Sort == "name" && empty.Home.PageSize == 100 && empty.Home.ShowOutOfStock && !empty.Home.ShowDiscontinued
	&& empty.Theme.Mode == "system" && empty.Version == 1);
Check("FromJson(\"not json\") -> defaults", LayoutSettings.FromJson("not json {").Home.Sort == "name");
Check("FromJson(\"[1,2]\") -> defaults", LayoutSettings.FromJson("[1,2]").Home.PageSize == 100);

var mixed = LayoutSettings.FromJson(
	"{\"version\":1,\"made_up\":5,\"home\":{\"sort\":\"sku\",\"page_size\":\"fifty\",\"show_discontinued\":true,\"columns\":[\"name\",7,\"price\"]}," +
	"\"theme\":{\"mode\":\"dark\",\"brand\":\"#112233\"},\"market\":{\"stat_cards\":[\"revenue\"]}}");
Check("unknown key ignored, wrong-type page_size -> default 100, the rest kept",
	mixed.Home.Sort == "sku" && mixed.Home.PageSize == 100 && mixed.Home.ShowDiscontinued && mixed.Theme.Mode == "dark"
	&& mixed.Theme.Brand == "#112233" && mixed.Market.StatCards.SequenceEqual(new[] { "revenue" }));
Check("a list with a number in it keeps only its text items", mixed.Home.Columns.SequenceEqual(new[] { "name", "price" }));

var json = mixed.ToJson();
Check("ToJson uses the server's snake_case keys", json.Contains("\"show_out_of_stock\"") && json.Contains("\"page_size\"") && json.Contains("\"stat_cards\""));
Check("round trip ToJson -> FromJson -> ToJson is the same", LayoutSettings.FromJson(json).ToJson() == json);

var copy = mixed.Copy();
copy.Home.Columns.Add("extra");
Check("Copy() is a separate copy (changing it leaves the original alone)", !mixed.Home.Columns.Contains("extra"));

Console.WriteLine($"{results.Count(r => r)}/{results.Count} passed");
