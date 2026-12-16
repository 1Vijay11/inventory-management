// Phase 3.3: checks the Home page's logic without opening the app.
// Step 1: the list builder carries every product field to the Home list, and the low / out of stock rule (StockLevels).
// Step 2: HomeFilter (search + filters) and HomeSort, moved out of Home.razor, plus only-low-stock and the price range.
// Run: dotnet run      Exit code: 0 all passed, 1 a check failed.
using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Home;
using Blazor_Maui_Inventory_webapp.Services.Products;

var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
    total++;
    if (ok) passed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

// ===== Step 1a: ProductListBuilder copies the new fields =====

var added = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc);

var standalone = new ProductDetailResponse
{
    Id = 1, Name = "Bunny", Sku = "BUN-01", Price = 18m, StockQuantity = 4,
    Categories = new List<CategoryModel> { new CategoryModel { Id = 5, Name = "Plushies" } },
    LowStockLevel = 3, Cost = 6.5m, Colour = "Pink", Size = "Large", CreatedAt = added,
    CustomValues = new Dictionary<string, string> { { "17", "Chunky" } },
};
var inGroupA = new ProductDetailResponse
{
    Id = 2, Name = "Keychain A", Price = 6m, StockQuantity = 10, SubCategoryId = 9, SubCategoryName = "Keychains",
    LowStockLevel = 2, Cost = 1.25m, Colour = "Blue", Size = "Small", CreatedAt = added,
    CustomValues = new Dictionary<string, string> { { "18", "4.5" } },
};
var inGroupB = new ProductDetailResponse
{
    Id = 3, Name = "Keychain B", Price = 7m, StockQuantity = 1, SubCategoryId = 9, SubCategoryName = "Keychains",
};

var list = ProductListBuilder.Build(new List<ProductDetailResponse> { standalone, inGroupA, inGroupB });

ProductListItem? bunny = null;
ProductListItem? group = null;
foreach (var row in list.Products)
{
    if (row.Type == "product" && row.Id == 1) bunny = row;
    if (row.Type == "subcategory" && row.Id == 9) group = row;
}

Check("standalone product row is there", bunny is not null);
Check("subcategory group row is there", group is not null);

if (bunny is not null)
{
    Check($"standalone LowStockLevel copied -> {bunny.LowStockLevel}", bunny.LowStockLevel == 3);
    Check($"standalone Cost copied -> {bunny.Cost}", bunny.Cost == 6.5m);
    Check($"standalone Colour copied -> {bunny.Colour}", bunny.Colour == "Pink");
    Check($"standalone Size copied -> {bunny.Size}", bunny.Size == "Large");
    Check($"standalone CreatedAt copied -> {bunny.CreatedAt}", bunny.CreatedAt == added);
    Check("standalone own field value copied", bunny.CustomValues.TryGetValue("17", out var chunky) && chunky == "Chunky");

    // The list must hold its OWN dictionary: changing it must not change the product it came from (the cache's object)
    bunny.CustomValues["17"] = "Changed";
    Check("own field values are a copy, not the same dictionary", standalone.CustomValues["17"] == "Chunky");
}

if (group is not null)
{
    ProductListItem? childA = null;
    ProductListItem? childB = null;
    foreach (var child in group.Children)
    {
        if (child.Id == 2) childA = child;
        if (child.Id == 3) childB = child;
    }

    Check("both products are inside the group", childA is not null && childB is not null);
    if (childA is not null)
    {
        Check($"child LowStockLevel copied -> {childA.LowStockLevel}", childA.LowStockLevel == 2);
        Check($"child Cost copied -> {childA.Cost}", childA.Cost == 1.25m);
        Check($"child Colour / Size copied -> {childA.Colour} / {childA.Size}", childA.Colour == "Blue" && childA.Size == "Small");
        Check($"child CreatedAt copied -> {childA.CreatedAt}", childA.CreatedAt == added);
        Check("child own field value copied", childA.CustomValues.TryGetValue("18", out var thick) && thick == "4.5");
    }
    if (childB is not null)
    {
        Check("a product with nothing filled in: empty, not made up",
            childB.LowStockLevel is null && childB.Cost is null && childB.Colour == "" && childB.Size == ""
            && childB.CreatedAt is null && childB.CustomValues.Count == 0);
    }

    // A group has no cost / colour of its own, so those stay empty on the group row
    Check("group row has no fields of its own",
        group.LowStockLevel is null && group.Cost is null && group.Colour == "" && group.Size == ""
        && group.CreatedAt is null && group.CustomValues.Count == 0);
}

// ===== Step 1b: StockLevels =====

ProductListItem Product(int stock, int? ownLevel, bool discontinued = false)
{
    return new ProductListItem
    {
        Type = "product", Name = "Test", StockQuantity = stock, LowStockLevel = ownLevel, Discontinued = discontinued,
    };
}

// LevelFor: the product's own level wins, else the account's, else none
Check("LevelFor: own level only -> 3", StockLevels.LevelFor(Product(5, 3), null) == 3);
Check("LevelFor: account default only -> 4", StockLevels.LevelFor(Product(5, null), 4) == 4);
Check("LevelFor: both -> the product's own (3)", StockLevels.LevelFor(Product(5, 3), 4) == 3);
Check("LevelFor: neither -> none", StockLevels.LevelFor(Product(5, null), null) is null);

// IsOut
Check("IsOut: stock 0 -> out", StockLevels.IsOut(Product(0, null)));
Check("IsOut: stock 1 -> not out", !StockLevels.IsOut(Product(1, null)));

// IsLow: 0 < stock <= level
Check("IsLow: stock 3, level 3 -> low", StockLevels.IsLow(Product(3, 3), null));
Check("IsLow: stock 1, level 3 -> low", StockLevels.IsLow(Product(1, 3), null));
Check("IsLow: stock 4, level 3 -> not low", !StockLevels.IsLow(Product(4, 3), null));
Check("IsLow: stock 0, level 3 -> not low (that's out)", !StockLevels.IsLow(Product(0, 3), null));
Check("IsLow: level 0 -> never low", !StockLevels.IsLow(Product(1, 0), null));
Check("IsLow: no level anywhere -> never low", !StockLevels.IsLow(Product(1, null), null));
Check("IsLow: uses the account default (stock 2, default 3)", StockLevels.IsLow(Product(2, null), 3));
Check("IsLow: own level beats the default (stock 2, own 1, default 3) -> not low", !StockLevels.IsLow(Product(2, 1), 3));
Check("IsLow: discontinued is still low here (the table colours it; the cards skip it)", StockLevels.IsLow(Product(2, 3, true), null));
Check("IsOut: discontinued is still out here", StockLevels.IsOut(Product(0, null, true)));

// A subcategory group row is never low or out: its number is a sum of several products
var groupRow = new ProductListItem { Type = "subcategory", Name = "Keychains", StockQuantity = 0, LowStockLevel = 3 };
Check("group row with 0 stock -> not out", !StockLevels.IsOut(groupRow));
groupRow.StockQuantity = 2;
Check("group row with 2 stock and a default of 3 -> not low", !StockLevels.IsLow(groupRow, 3));

// ===== Step 2a: HomeFilter, today's rules (moved out of Home.razor, must give the same answers) =====

ProductListItem Item(string name, int stock, decimal price = 10m, bool discontinued = false, string sku = "",
    List<string>? categories = null, int? lowLevel = null)
{
    return new ProductListItem
    {
        Type = "product", Name = name, StockQuantity = stock, Price = price, Discontinued = discontinued, Sku = sku,
        Categories = categories ?? new List<string>(), LowStockLevel = lowLevel,
    };
}

HomeFilterChoices Choices()
{
    return new HomeFilterChoices();   // the defaults: show out of stock, hide discontinued, nothing else on
}

var inStock = Item("Bunny", 4);
var outOfStock = Item("Bear", 0);
var stopped = Item("Old hat", 2, discontinued: true);

Check("defaults: in-stock product shows", HomeFilter.IsVisible(inStock, null, Choices()));
Check("defaults: out-of-stock product shows (Show out of stock is on by default)", HomeFilter.IsVisible(outOfStock, null, Choices()));
Check("defaults: discontinued product hidden (Show discontinued is off by default)", !HomeFilter.IsVisible(stopped, null, Choices()));

var hideOut = Choices();
hideOut.ShowOutOfStock = false;
Check("Show out of stock off: out-of-stock hidden", !HomeFilter.IsVisible(outOfStock, null, hideOut));
Check("Show out of stock off: in-stock still shows", HomeFilter.IsVisible(inStock, null, hideOut));

var showStopped = Choices();
showStopped.ShowDiscontinued = true;
Check("Show discontinued on: discontinued shows", HomeFilter.IsVisible(stopped, null, showStopped));

var onlyOut = Choices();
onlyOut.OnlyOutOfStock = true;
Check("Only out of stock: out-of-stock shows", HomeFilter.IsVisible(outOfStock, null, onlyOut));
Check("Only out of stock: in-stock hidden", !HomeFilter.IsVisible(inStock, null, onlyOut));
onlyOut.ShowOutOfStock = false;
Check("Only out of stock wins over Show out of stock off", HomeFilter.IsVisible(outOfStock, null, onlyOut));

var onlyStopped = Choices();
onlyStopped.OnlyDiscontinued = true;
Check("Only discontinued: discontinued shows even with Show discontinued off", HomeFilter.IsVisible(stopped, null, onlyStopped));
Check("Only discontinued: a normal product hidden", !HomeFilter.IsVisible(inStock, null, onlyStopped));

var both = Item("Both", 3, categories: new List<string> { "Plushies", "Gifts" });
var oneCat = Item("One", 3, categories: new List<string> { "Plushies" });
var catChoices = Choices();
catChoices.Categories.Add("Plushies");
catChoices.Categories.Add("Gifts");
Check("categories: a product with every picked category shows", HomeFilter.IsVisible(both, null, catChoices));
Check("categories: a product missing one picked category is hidden", !HomeFilter.IsVisible(oneCat, null, catChoices));

ProductListItem withSku = Item("Strawberry coaster", 3, sku: "STR-04");
HomeFilterChoices Search(string text, bool skuOn = true)
{
    var choices = Choices();
    choices.Search = text;
    choices.SkuOn = skuOn;
    return choices;
}
Check("search: part of the name, any capitals", HomeFilter.IsVisible(withSku, null, Search("STRAW")));
Check("search: the SKU", HomeFilter.IsVisible(withSku, null, Search("str-04")));
Check("search: the SKU is not searched when SKUs are off", !HomeFilter.IsVisible(withSku, null, Search("str-04", false)));
Check("search: every word must be found (coaster + str-04)", HomeFilter.IsVisible(withSku, null, Search("coaster str-04")));
Check("search: one word not found -> hidden", !HomeFilter.IsVisible(withSku, null, Search("coaster bunny")));
Check("search: the subcategory name counts", HomeFilter.IsVisible(withSku, "Kitchen", Search("kitchen")));
Check("search: only spaces = no search", HomeFilter.IsVisible(withSku, null, Search("   ")));

// VisibleRows: a group row stays when at least one of its products is visible (searched with the group's name)
var child1 = Item("Keychain A", 5);
var child2 = Item("Keychain B", 0);
var keyGroup = new ProductListItem { Type = "subcategory", Name = "Keychains", Children = new List<ProductListItem> { child1, child2 } };
var rows = new List<ProductListItem> { inStock, outOfStock, stopped, keyGroup };

string Names(List<ProductListItem> items)
{
    var names = new List<string>();
    foreach (var item in items) names.Add(item.Name);
    return string.Join(", ", names);
}

var visible = HomeFilter.VisibleRows(rows, Choices());
Check($"VisibleRows defaults -> {Names(visible)}", Names(visible) == "Bunny, Bear, Keychains");
var searchGroup = HomeFilter.VisibleRows(rows, Search("keychains"));
Check($"VisibleRows: searching the group's name keeps the group -> {Names(searchGroup)}", Names(searchGroup) == "Keychains");
var hideAllInGroup = Search("zzz");
Check("VisibleRows: a group with no visible product is dropped", HomeFilter.VisibleRows(rows, hideAllInGroup).Count == 0);
var groupOut = Choices();
groupOut.ShowOutOfStock = false;
var children = HomeFilter.VisibleChildren(keyGroup, groupOut);
Check($"VisibleChildren: only the visible products of a group -> {Names(children)}", Names(children) == "Keychain A");

// ===== Step 2b: the new filters =====

var low = Item("Low one", 2, lowLevel: 3);
var fine = Item("Fine one", 9, lowLevel: 3);
var onlyLow = Choices();
onlyLow.OnlyLowStock = true;
Check("Only low stock: a low product shows", HomeFilter.IsVisible(low, null, onlyLow));
Check("Only low stock: a product above its level is hidden", !HomeFilter.IsVisible(fine, null, onlyLow));
Check("Only low stock: out of stock is not low -> hidden", !HomeFilter.IsVisible(Item("Out", 0, lowLevel: 3), null, onlyLow));
onlyLow.LowStockDefault = 10;
Check("Only low stock: uses the account default when the product has no level", HomeFilter.IsVisible(Item("No level", 4), null, onlyLow));

var lowOrOut = Choices();
lowOrOut.OnlyLowStock = true;
lowOrOut.OnlyOutOfStock = true;
Check("Only low + only out: low shows (low OR out, 'needs restocking')", HomeFilter.IsVisible(low, null, lowOrOut));
Check("Only low + only out: out shows", HomeFilter.IsVisible(outOfStock, null, lowOrOut));
Check("Only low + only out: a fine product is hidden", !HomeFilter.IsVisible(fine, null, lowOrOut));

HomeFilterChoices Price(decimal? min, decimal? max)
{
    var choices = Choices();
    choices.MinPrice = min;
    choices.MaxPrice = max;
    return choices;
}
var ten = Item("Ten", 3, price: 10m);
Check("price: inside the range shows", HomeFilter.IsVisible(ten, null, Price(5m, 15m)));
Check("price: both ends are included (10 to 10)", HomeFilter.IsVisible(ten, null, Price(10m, 10m)));
Check("price: below Min hidden", !HomeFilter.IsVisible(ten, null, Price(10.01m, null)));
Check("price: above Max hidden", !HomeFilter.IsVisible(ten, null, Price(null, 9.99m)));
Check("price: only Min set", HomeFilter.IsVisible(ten, null, Price(5m, null)));
Check("price: only Max set", HomeFilter.IsVisible(ten, null, Price(null, 50m)));
Check("price: Min more than Max -> nothing matches (the sheet says why)", !HomeFilter.IsVisible(ten, null, Price(15m, 5m)));

// ===== Step 2c: HomeSort, today's sort + ties broken by name =====

var a = Item("apple", 5, price: 3m, sku: "sku10");
var b = Item("Banana", 1, price: 3m, sku: "sku2");
var c = Item("cherry", 9, price: 1m);
var sortRows = new List<ProductListItem> { c, b, a };

Check($"sort name -> {Names(HomeSort.Sort(sortRows, "name", true))}", Names(HomeSort.Sort(sortRows, "name", true)) == "apple, Banana, cherry");
Check($"sort -name -> {Names(HomeSort.Sort(sortRows, "-name", true))}", Names(HomeSort.Sort(sortRows, "-name", true)) == "cherry, Banana, apple");
Check($"sort price, equal prices by name -> {Names(HomeSort.Sort(sortRows, "price", true))}", Names(HomeSort.Sort(sortRows, "price", true)) == "cherry, apple, Banana");
Check($"sort -price, equal prices still by name -> {Names(HomeSort.Sort(sortRows, "-price", true))}", Names(HomeSort.Sort(sortRows, "-price", true)) == "apple, Banana, cherry");
Check($"sort stock -> {Names(HomeSort.Sort(sortRows, "stock_quantity", true))}", Names(HomeSort.Sort(sortRows, "stock_quantity", true)) == "Banana, apple, cherry");
Check($"sort -stock -> {Names(HomeSort.Sort(sortRows, "-stock_quantity", true))}", Names(HomeSort.Sort(sortRows, "-stock_quantity", true)) == "cherry, apple, Banana");
Check($"sort sku: natural order, no SKU last -> {Names(HomeSort.Sort(sortRows, "sku", true))}", Names(HomeSort.Sort(sortRows, "sku", true)) == "Banana, apple, cherry");
Check($"sort -sku: SKUs flip, no SKU still last -> {Names(HomeSort.Sort(sortRows, "-sku", true))}", Names(HomeSort.Sort(sortRows, "-sku", true)) == "apple, Banana, cherry");
Check($"sort sku with SKUs off -> by name -> {Names(HomeSort.Sort(sortRows, "sku", false))}", Names(HomeSort.Sort(sortRows, "sku", false)) == "apple, Banana, cherry");
Check($"sort by an unknown key -> by name -> {Names(HomeSort.Sort(sortRows, "nonsense", true))}", Names(HomeSort.Sort(sortRows, "nonsense", true)) == "apple, Banana, cherry");
Check($"empty sort key -> order unchanged -> {Names(HomeSort.Sort(sortRows, "", true))}", Names(HomeSort.Sort(sortRows, "", true)) == "cherry, Banana, apple");
Check("Sort returns a new list (the one passed in is left alone)", Names(sortRows) == "cherry, Banana, apple");

Console.WriteLine();
Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
