// DATA-4 mini test for LayoutSettings (the layout profile's settings JSON as C# classes).
// Run from this folder: dotnet run
using Blazor_Maui_Inventory_webapp.Models.Settings;
using Blazor_Maui_Inventory_webapp.Services.Settings;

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

// ── P3-3 Step 5 (HOME-8): "colour low and out-of-stock numbers", on unless switched off ──
Check("mark_stock: missing -> on", empty.Home.MarkStock);
var markOff = LayoutSettings.FromJson("{\"home\":{\"mark_stock\":false,\"sort\":\"price\"}}");
Check("mark_stock: false is read (and the rest still read)", !markOff.Home.MarkStock && markOff.Home.Sort == "price");
Check("mark_stock: wrong type (\"no\") -> stays on", LayoutSettings.FromJson("{\"home\":{\"mark_stock\":\"no\"}}").Home.MarkStock);
Check("mark_stock: written back as \"mark_stock\":false", markOff.ToJson().Contains("\"mark_stock\":false"));

// ── Task 5: first time on a device ──
var windows = LayoutSettings.DefaultsFor("WinUI");
var android = LayoutSettings.DefaultsFor("Android");
Check($"Windows defaults show every column [{windows.Home.Columns.Count}]", windows.Home.Columns.SequenceEqual(LayoutSettings.AllHomeColumns));
Check($"Android defaults show name, sku, price, stock [{string.Join(",", android.Home.Columns)}]",
	android.Home.Columns.SequenceEqual(new[] { "name", "sku", "price", "stock_quantity" }));
Check("changing one platform's defaults doesn't change the master column list",
	LayoutSettings.DefaultsFor("WinUI").Home.Columns.Count == LayoutSettings.AllHomeColumns.Count);
Check("platform names: WinUI -> Windows, iOS -> iPhone, Android -> Android",
	LayoutSettings.ProfileNameFor("WinUI") == "Windows" && LayoutSettings.ProfileNameFor("iOS") == "iPhone"
	&& LayoutSettings.ProfileNameFor("Android") == "Android");

var carried = LayoutSettings.WithOldAppSettings(android, "sku", showOutOfStock: false, showDiscontinued: true, pageSize: 5000);
Check("old AppSettings.json values copied in (page size kept inside 10-500)",
	carried.Home.Sort == "sku" && !carried.Home.ShowOutOfStock && carried.Home.ShowDiscontinued && carried.Home.PageSize == 500);
Check("...and the original defaults are left alone", android.Home.Sort == "name" && android.Home.ShowOutOfStock);
Check("an empty old sort keeps the default", LayoutSettings.WithOldAppSettings(android, "", true, false, 100).Home.Sort == "name");

LayoutProfileModel P(int id, string name) => new() { Id = id, Name = name };
var list = new List<LayoutProfileModel> { P(3, "Desktop"), P(5, "android"), P(9, "Shop") };
Check("no saved id, a profile named like the platform (capitals ignored) -> that one",
	LayoutProfilePicker.Pick(list, savedId: null, "Android") == 5);
Check("no saved id, no match -> null (make a new one)", LayoutProfilePicker.Pick(list, null, "Windows") is null);
Check("saved id still there -> it", LayoutProfilePicker.Pick(list, 9, "Android") == 9);
Check("saved id deleted elsewhere -> the first one left (lowest id, D5)", LayoutProfilePicker.Pick(list, 4, "Android") == 3);
Check("no profiles at all -> null", LayoutProfilePicker.Pick(new List<LayoutProfileModel>(), 4, "Android") is null);
var full = new List<LayoutProfileModel>();
for (var i = 10; i > 0; i--) full.Add(P(i, $"P{i}"));
Check("no match but already 10 profiles -> the first one (can't make an 11th)", LayoutProfilePicker.Pick(full, null, "Windows") == 1);

// ── Review fix #2: a refresh must not put older settings back ──
var older = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
var newer = older.AddSeconds(2);
Check("a change still queued -> keep the cached settings", LayoutCacheRules.KeepCachedSettings(older, newer, changeStillQueued: true));
Check("cached copy is NEWER than the server's answer (slow GET landed after the PUT) -> keep it",
	LayoutCacheRules.KeepCachedSettings(newer, older, changeStillQueued: false));
Check("server's copy is newer (changed on another device) -> take it", !LayoutCacheRules.KeepCachedSettings(older, newer, false));
Check("same time -> take the server's", !LayoutCacheRules.KeepCachedSettings(older, older, false));

// ── Phase 2 Task 6: the reduce motion switch, and the old placeholder brand ──
Check("a new profile: reduce motion off", !new LayoutSettings().Theme.ReduceMotion);
Check("no reduce_motion in the JSON -> off", !LayoutSettings.FromJson("{\"theme\":{\"mode\":\"dark\"}}").Theme.ReduceMotion);
Check("reduce_motion true -> on", LayoutSettings.FromJson("{\"theme\":{\"reduce_motion\":true}}").Theme.ReduceMotion);
Check("reduce_motion \"yes\" (wrong type) -> keeps off", !LayoutSettings.FromJson("{\"theme\":{\"reduce_motion\":\"yes\"}}").Theme.ReduceMotion);
var reduceJson = LayoutSettings.FromJson("{\"theme\":{\"reduce_motion\":true}}").ToJson();
Check("ToJson writes it as \"reduce_motion\"", reduceJson.Contains("\"reduce_motion\":true"));
// No brand picker existed before Phase 2, but every Home save stored the whole theme, so profiles hold the old placeholder
// lavender #B9A5E8 without anyone choosing it. It reads as "never chosen" = today's coral. Only that exact value: one step away is a real pick.
Check("a saved #B9A5E8 (old placeholder) reads as coral #E8927C",
	LayoutSettings.FromJson("{\"theme\":{\"brand\":\"#B9A5E8\"}}").Theme.Brand == "#E8927C");
Check("... in lower case too", LayoutSettings.FromJson("{\"theme\":{\"brand\":\"#b9a5e8\"}}").Theme.Brand == "#E8927C");
Check("a colour one step away is kept (#B8A4E8)", LayoutSettings.FromJson("{\"theme\":{\"brand\":\"#B8A4E8\"}}").Theme.Brand == "#B8A4E8");

// ── P3-2 Step 4, B-29: saving settings must only write the settings column ──
// A real SQLite file (deleted at the end), the same table the app uses.
var dbPath = Path.Combine(Path.GetTempPath(), $"layoutcheck_{Guid.NewGuid():N}.db3");
var db = new SQLite.SQLiteConnection(dbPath);
db.CreateTable<LayoutProfileCacheEntry>();
var firstTime = new DateTime(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc);
var refreshTime = firstTime.AddMinutes(5);

// What happens on the phone, in order:
//  1. the page saves a setting: the service reads the cached row ("Phone", 9:00)
//  2. a background refresh lands: the profile was renamed on another device ("Shop phone", 9:05)
//  3. the save writes to the cache
void StartRow()
{
	db.DeleteAll<LayoutProfileCacheEntry>();
	db.Insert(new LayoutProfileCacheEntry { Id = 1, Name = "Phone", SettingsJson = "{}", UpdatedAt = firstTime });
}
void RefreshRenamesIt()
{
	var fresh = db.Find<LayoutProfileCacheEntry>(1);
	fresh.Name = "Shop phone";
	fresh.UpdatedAt = refreshTime;
	db.Update(fresh);
}
var savedJson = "{\"theme\":{\"mode\":\"dark\"}}";

// Today's way (before the fix), replayed: the row read in step 1 is written back whole
StartRow();
var readFirst = db.Find<LayoutProfileCacheEntry>(1);
RefreshRenamesIt();
readFirst.SettingsJson = savedJson;
db.Update(readFirst);
Check("(the bug, replayed) writing the whole row puts the old name back", db.Find<LayoutProfileCacheEntry>(1).Name == "Phone");

// The fix: only the settings column is written
StartRow();
RefreshRenamesIt();
var wrote = LayoutCacheWrites.SaveSettingsJson(db, 1, savedJson);
var after = db.Find<LayoutProfileCacheEntry>(1);
Check("SaveSettingsJson saves the settings", wrote && after.SettingsJson == savedJson);
Check("... and keeps the name the refresh brought", after.Name == "Shop phone");
Check("... and its time", DateTime.SpecifyKind(after.UpdatedAt, DateTimeKind.Utc) == refreshTime);
Check("a profile that's gone -> false, nothing written", !LayoutCacheWrites.SaveSettingsJson(db, 99, savedJson)
	&& db.Table<LayoutProfileCacheEntry>().Count() == 1);

db.Close();
File.Delete(dbPath);

Console.WriteLine($"{results.Count(r => r)}/{results.Count} passed");
