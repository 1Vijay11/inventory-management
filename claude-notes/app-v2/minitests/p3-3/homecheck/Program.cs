// Phase 3.3: checks the Home page's logic without opening the app.
// Step 1: the list builder carries every product field to the Home list, and the low / out of stock rule (StockLevels).
// Step 2: HomeFilter (search + filters) and HomeSort, moved out of Home.razor, plus only-low-stock and the price range.
// Step 3: HomeColumns (every column + its text), HomeSort by any column, HomeStats (every stat card).
// Run: dotnet run      Exit code: 0 all passed, 1 a check failed.
using System.Globalization;
using Blazor_Maui_Inventory_webapp.Models.Categories;
using Blazor_Maui_Inventory_webapp.Models.Products;
using Blazor_Maui_Inventory_webapp.Services.Home;
using Blazor_Maui_Inventory_webapp.Services.Products;

// One fixed culture, so "$" and dates read the same on every machine
CultureInfo.CurrentCulture = new CultureInfo("en-US");
CultureInfo.CurrentUICulture = new CultureInfo("en-US");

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
// Step 3: Sort takes the columns on offer instead of "SKUs on?": SKUs off = the sku column isn't offered
var allBuiltInsOn = new HashSet<string> { "sku", "cost", "colour", "size", "low_stock_level", "created_at" };
var offeredAll = HomeColumns.Offered(allBuiltInsOn, new List<FieldDefinitionModel>(), true, true);
var noSkuOn = new HashSet<string>(allBuiltInsOn);
noSkuOn.Remove("sku");
var offeredSkuOff = HomeColumns.Offered(noSkuOn, new List<FieldDefinitionModel>(), true, true);

Check($"sort name -> {Names(HomeSort.Sort(sortRows, "name", offeredAll))}", Names(HomeSort.Sort(sortRows, "name", offeredAll)) == "apple, Banana, cherry");
Check($"sort -name -> {Names(HomeSort.Sort(sortRows, "-name", offeredAll))}", Names(HomeSort.Sort(sortRows, "-name", offeredAll)) == "cherry, Banana, apple");
Check($"sort price, equal prices by name -> {Names(HomeSort.Sort(sortRows, "price", offeredAll))}", Names(HomeSort.Sort(sortRows, "price", offeredAll)) == "cherry, apple, Banana");
Check($"sort -price, equal prices still by name -> {Names(HomeSort.Sort(sortRows, "-price", offeredAll))}", Names(HomeSort.Sort(sortRows, "-price", offeredAll)) == "apple, Banana, cherry");
Check($"sort stock -> {Names(HomeSort.Sort(sortRows, "stock_quantity", offeredAll))}", Names(HomeSort.Sort(sortRows, "stock_quantity", offeredAll)) == "Banana, apple, cherry");
Check($"sort -stock -> {Names(HomeSort.Sort(sortRows, "-stock_quantity", offeredAll))}", Names(HomeSort.Sort(sortRows, "-stock_quantity", offeredAll)) == "cherry, apple, Banana");
Check($"sort sku: natural order, no SKU last -> {Names(HomeSort.Sort(sortRows, "sku", offeredAll))}", Names(HomeSort.Sort(sortRows, "sku", offeredAll)) == "Banana, apple, cherry");
Check($"sort -sku: SKUs flip, no SKU still last -> {Names(HomeSort.Sort(sortRows, "-sku", offeredAll))}", Names(HomeSort.Sort(sortRows, "-sku", offeredAll)) == "apple, Banana, cherry");
Check($"sort sku with SKUs off -> by name -> {Names(HomeSort.Sort(sortRows, "sku", offeredSkuOff))}", Names(HomeSort.Sort(sortRows, "sku", offeredSkuOff)) == "apple, Banana, cherry");
Check($"sort by an unknown key -> by name -> {Names(HomeSort.Sort(sortRows, "nonsense", offeredAll))}", Names(HomeSort.Sort(sortRows, "nonsense", offeredAll)) == "apple, Banana, cherry");
Check($"empty sort key -> order unchanged -> {Names(HomeSort.Sort(sortRows, "", offeredAll))}", Names(HomeSort.Sort(sortRows, "", offeredAll)) == "cherry, Banana, apple");
Check("Sort returns a new list (the one passed in is left alone)", Names(sortRows) == "cherry, Banana, apple");

// ===== Step 3a: HomeColumns.Offered + ToShow =====

string Keys(List<HomeColumn> columns)
{
    var keys = new List<string>();
    foreach (var column in columns) keys.Add(column.Key);
    return string.Join(", ", keys);
}

FieldDefinitionModel OwnField(int id, string label, string kind, bool enabled = true)
{
    return new FieldDefinitionModel { Id = id, Label = label, Kind = kind, Enabled = enabled, IsBuiltin = false };
}

// Own fields arrive in their Settings order (FieldService sorts them); a built-in in the list is ignored (built-ins come from builtInsOn)
var ownFields = new List<FieldDefinitionModel>
{
    OwnField(18, "Kit price", FieldValueRules.KindMoney),
    OwnField(17, "Yarn", FieldValueRules.KindText),
    OwnField(19, "Hidden one", FieldValueRules.KindText, enabled: false),
    new FieldDefinitionModel { Id = 2, Key = "cost", Label = "Cost", Kind = FieldValueRules.KindMoney, Enabled = true, IsBuiltin = true },
};
var everything = HomeColumns.Offered(allBuiltInsOn, ownFields, true, true);
var allKeys = "name, sku, price, stock_quantity, total_value, categories, subcategory, discontinued, cost, profit, colour, size, "
    + "low_stock_level, created_at, field_18, field_17";
Check($"Offered, everything on -> {Keys(everything)}", Keys(everything) == allKeys);

HashSet<string> OnWithout(string key)
{
    var on = new HashSet<string>(allBuiltInsOn);
    on.Remove(key);
    return on;
}
bool Has(List<HomeColumn> columns, string key)
{
    foreach (var column in columns) if (column.Key == key) return true;
    return false;
}
var noOwn = new List<FieldDefinitionModel>();
Check("Offered: SKU off -> no sku column", !Has(HomeColumns.Offered(OnWithout("sku"), noOwn, true, true), "sku"));
var costOff = HomeColumns.Offered(OnWithout("cost"), noOwn, true, true);
Check("Offered: Cost off -> no cost and no profit column", !Has(costOff, "cost") && !Has(costOff, "profit"));
Check("Offered: Colour off -> no colour column", !Has(HomeColumns.Offered(OnWithout("colour"), noOwn, true, true), "colour"));
Check("Offered: Size off -> no size column", !Has(HomeColumns.Offered(OnWithout("size"), noOwn, true, true), "size"));
Check("Offered: Low stock level off -> no low_stock_level column", !Has(HomeColumns.Offered(OnWithout("low_stock_level"), noOwn, true, true), "low_stock_level"));
Check("Offered: Date added off -> no created_at column", !Has(HomeColumns.Offered(OnWithout("created_at"), noOwn, true, true), "created_at"));
Check("Offered: categories off -> no categories column", !Has(HomeColumns.Offered(allBuiltInsOn, noOwn, false, true), "categories"));
Check("Offered: subcategories off -> no subcategory column", !Has(HomeColumns.Offered(allBuiltInsOn, noOwn, true, false), "subcategory"));
Check("Offered: a disabled own field is left out", !Has(everything, "field_19"));

HomeColumn Column(string key)
{
    foreach (var column in everything) if (column.Key == key) return column;
    throw new Exception("no column " + key);
}
Check("own field title = the field's name", Column("field_17").Title == "Yarn");
Check("own field keeps its kind", Column("field_18").FieldKind == FieldValueRules.KindMoney);
Check("money sits on the right, text on the left", Column("price").AlignEnd && !Column("name").AlignEnd);
Check("categories can't be sorted, everything else can", !Column("categories").Sortable && Column("cost").Sortable && Column("field_17").Sortable);
// Step 4b (user asked what Subcategory sort does): nothing useful. A top-level row has no subcategory of its own (a group IS
// one, a single product isn't in one), so every row compared "" and the list stayed in name order. Off, like categories.
Check("subcategory can't be sorted (every top-level row would compare empty)", !Column("subcategory").Sortable);
Check("sort kinds: sku / number / date / text", Column("sku").SortAs == "sku" && Column("price").SortAs == "number"
    && Column("created_at").SortAs == "date" && Column("colour").SortAs == "text" && Column("field_18").SortAs == "number");
Check("short titles (Q-H10): Value, Low at, Added", Column("total_value").Title == "Value" && Column("low_stock_level").Title == "Low at"
    && Column("created_at").Title == "Added");

var shown = HomeColumns.ToShow(new List<string> { "price", "name", "field_17", "nonsense", "price", "sku" }, everything);
// Step 5b (user): Name moves like any column, so it sits where it's saved (it was forced first before)
Check($"ToShow: saved order (Name where it's saved), unknown + doubled skipped -> {Keys(shown)}", Keys(shown) == "price, name, field_17, sku");
var noName = HomeColumns.ToShow(new List<string> { "price", "stock_quantity" }, everything);
Check($"ToShow: Name added FIRST when it's missing (a row needs a name) -> {Keys(noName)}", Keys(noName) == "name, price, stock_quantity");
var nameLast = HomeColumns.ToShow(new List<string> { "sku", "price", "name" }, everything);
Check($"ToShow: Name saved last stays last -> {Keys(nameLast)}", Keys(nameLast) == "sku, price, name");
var savedWithSku = new List<string> { "name", "sku", "price" };
var skuOffShown = HomeColumns.ToShow(savedWithSku, HomeColumns.Offered(OnWithout("sku"), noOwn, true, true));
Check($"ToShow: SKU off -> skipped -> {Keys(skuOffShown)}", Keys(skuOffShown) == "name, price");
Check("ToShow: ...but the saved list still has it (turning SKU on brings it back)", savedWithSku.Contains("sku"));

var phoneDefault = HomeColumns.ToShow(new List<string> { "name", "sku", "price", "stock_quantity" }, everything);
Check($"TableWidth of the phone default -> {HomeColumns.TableWidth(phoneDefault)}", HomeColumns.TableWidth(phoneDefault) == 530);

// ===== Step 3b: HomeColumns.TextFor =====

var addedAt = new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);   // mid-day, so the local date is the 1st everywhere nearby
var full = new ProductListItem
{
    Type = "product", Name = "Bunny", Sku = "BUN-01", Price = 18m, StockQuantity = 4, TotalValue = 72m, Discontinued = true,
    Categories = new List<string> { "Plushies", "Gifts" }, Cost = 6.5m, Colour = "Pink", Size = "L", LowStockLevel = 3,
    CreatedAt = addedAt,
    CustomValues = new Dictionary<string, string> { { "17", "Chunky" }, { "18", "4.5" } },
};
var bare = new ProductListItem { Type = "product", Name = "Plain", Price = 2m, StockQuantity = 0, TotalValue = 0m };

string Text(string key, ProductListItem row, string? groupName = null)
{
    return HomeColumns.TextFor(Column(key), row, groupName);
}
Check($"name -> {Text("name", full)}", Text("name", full) == "Bunny");
Check($"sku -> {Text("sku", full)}", Text("sku", full) == "BUN-01");
Check($"price -> {Text("price", full)}", Text("price", full) == "$18.00");
Check($"stock -> {Text("stock_quantity", full)}", Text("stock_quantity", full) == "4");
Check($"value -> {Text("total_value", full)}", Text("total_value", full) == "$72.00");
Check($"categories joined -> {Text("categories", full)}", Text("categories", full) == "Plushies, Gifts");
Check($"subcategory of a product in a group -> {Text("subcategory", full, "Keychains")}", Text("subcategory", full, "Keychains") == "Keychains");
Check("subcategory of a standalone product -> empty", Text("subcategory", full) == "");
Check($"discontinued -> {Text("discontinued", full)}", Text("discontinued", full) == "Yes");
Check("not discontinued -> empty", Text("discontinued", bare) == "");
Check($"cost -> {Text("cost", full)}", Text("cost", full) == "$6.50");
Check("no cost -> empty", Text("cost", bare) == "");
Check($"profit = price - cost -> {Text("profit", full)}", Text("profit", full) == "$11.50");
Check("no cost -> no profit", Text("profit", bare) == "");
Check($"colour -> {Text("colour", full)}", Text("colour", full) == "Pink");
Check($"size -> {Text("size", full)}", Text("size", full) == "L");
Check($"low at: own level -> {Text("low_stock_level", full)}", Text("low_stock_level", full) == "3");
Check("low at: no own level -> empty (it uses the account's, Q-H8)", Text("low_stock_level", bare) == "");
Check($"added: the device's short date -> {Text("created_at", full)}", Text("created_at", full) == "12/1/2026");
Check("added: none -> empty", Text("created_at", bare) == "");
Check($"own text field -> {Text("field_17", full)}", Text("field_17", full) == "Chunky");
Check($"own money field 4.5 -> {Text("field_18", full)}", Text("field_18", full) == "$4.50");
Check("own field with no value -> empty", Text("field_17", bare) == "");

var kinds = new List<FieldDefinitionModel>
{
    OwnField(30, "Ready", FieldValueRules.KindYesNo),
    OwnField(31, "Due", FieldValueRules.KindDate),
    OwnField(32, "Weight", FieldValueRules.KindDecimal),
    OwnField(33, "Pieces", FieldValueRules.KindWholeNumber),
    OwnField(34, "Notes", FieldValueRules.KindLongText),
    OwnField(35, "Shape", FieldValueRules.KindChoice),
    OwnField(36, "Price 2", FieldValueRules.KindMoney),
};
var kindColumns = HomeColumns.Offered(allBuiltInsOn, kinds, true, true);
HomeColumn KindColumn(string key)
{
    foreach (var column in kindColumns) if (column.Key == key) return column;
    throw new Exception("no column " + key);
}
var kindRow = new ProductListItem
{
    Type = "product", Name = "K",
    CustomValues = new Dictionary<string, string>
    {
        { "30", "true" }, { "31", "2026-12-31" }, { "32", "4.5" }, { "33", "12" }, { "34", "Long words" }, { "35", "Round" },
        { "36", "not money" },
    },
};
Check("yes/no true -> Yes", HomeColumns.TextFor(KindColumn("field_30"), kindRow, null) == "Yes");
kindRow.CustomValues["30"] = "false";
Check("yes/no false -> No", HomeColumns.TextFor(KindColumn("field_30"), kindRow, null) == "No");
Check($"date -> {HomeColumns.TextFor(KindColumn("field_31"), kindRow, null)}", HomeColumns.TextFor(KindColumn("field_31"), kindRow, null) == "12/31/2026");
Check("decimal -> as saved", HomeColumns.TextFor(KindColumn("field_32"), kindRow, null) == "4.5");
Check("whole number -> as saved", HomeColumns.TextFor(KindColumn("field_33"), kindRow, null) == "12");
Check("long text -> as saved", HomeColumns.TextFor(KindColumn("field_34"), kindRow, null) == "Long words");
Check("pick list -> as saved", HomeColumns.TextFor(KindColumn("field_35"), kindRow, null) == "Round");
Check("a money value that can't be read -> shown as saved, no crash", HomeColumns.TextFor(KindColumn("field_36"), kindRow, null) == "not money");
Check("widths by kind: long text 200, yes/no 100, date 120, number 90",
    KindColumn("field_34").Width == 200 && KindColumn("field_30").Width == 100 && KindColumn("field_31").Width == 120
    && KindColumn("field_32").Width == 90);

var groupForText = new ProductListItem
{
    Type = "subcategory", Name = "Keychains", Price = 6m, StockQuantity = 11, TotalValue = 67m,
    Children = new List<ProductListItem> { full },
};
Check("group row: name", Text("name", groupForText) == "Keychains");
Check("group row: price = cheapest (already on the row)", Text("price", groupForText) == "$6.00");
Check("group row: stock = sum", Text("stock_quantity", groupForText) == "11");
Check("group row: value = sum", Text("total_value", groupForText) == "$67.00");
Check("group row: other cells empty (sku, cost, profit, discontinued, subcategory)",
    Text("sku", groupForText) == "" && Text("cost", groupForText) == "" && Text("profit", groupForText) == ""
    && Text("discontinued", groupForText) == "" && Text("subcategory", groupForText) == "");

// ===== Step 3c: HomeSort by any column =====

ProductListItem SortItem(string name, decimal? cost, string colour, string yarn, string pieces, DateTime? added2)
{
    var item = Item(name, 1);
    item.Cost = cost;
    item.Colour = colour;
    item.CreatedAt = added2;
    if (yarn != "") item.CustomValues["17"] = yarn;
    if (pieces != "") item.CustomValues["40"] = pieces;
    return item;
}
var day1 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
var day2 = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
var s1 = SortItem("one", 5m, "red", "chunky", "9", day2);
var s2 = SortItem("two", null, "", "", "", null);
var s3 = SortItem("three", 2m, "Blue", "Aran", "10", day1);
var sortSet = new List<ProductListItem> { s1, s2, s3 };
var sortFields = new List<FieldDefinitionModel> { OwnField(17, "Yarn", FieldValueRules.KindText), OwnField(40, "Pieces", FieldValueRules.KindWholeNumber) };
var sortOffered = HomeColumns.Offered(allBuiltInsOn, sortFields, true, true);
string SortNames(string key)
{
    return Names(HomeSort.Sort(sortSet, key, sortOffered));
}
Check($"cost, empty last -> {SortNames("cost")}", SortNames("cost") == "three, one, two");
Check($"-cost, empty still last -> {SortNames("-cost")}", SortNames("-cost") == "one, three, two");
Check($"colour, capitals ignored, empty last -> {SortNames("colour")}", SortNames("colour") == "three, one, two");
Check($"-colour, empty still last -> {SortNames("-colour")}", SortNames("-colour") == "one, three, two");
Check($"added (dates), empty last -> {SortNames("created_at")}", SortNames("created_at") == "three, one, two");
Check($"-added -> {SortNames("-created_at")}", SortNames("-created_at") == "one, three, two");
Check($"own text field -> {SortNames("field_17")}", SortNames("field_17") == "three, one, two");
Check($"own number field as numbers (9 before 10) -> {SortNames("field_40")}", SortNames("field_40") == "one, three, two");
Check($"-own number field -> {SortNames("-field_40")}", SortNames("-field_40") == "three, one, two");
Check($"profit (price - cost) -> {SortNames("profit")}", SortNames("profit") == "one, three, two");
Check($"a column not offered (field_99) -> by name -> {SortNames("field_99")}", SortNames("field_99") == "one, three, two");
var offeredNoCost = HomeColumns.Offered(OnWithout("cost"), sortFields, true, true);
Check("cost off -> sort by cost = by name", Names(HomeSort.Sort(sortSet, "cost", offeredNoCost)) == "one, three, two");

// ===== Step 3d: HomeStats =====

ProductListItem StatItem(string name, decimal price, int stock, decimal? cost = null, bool discontinued = false, int? lowLevel = null)
{
    var item = Item(name, stock, price: price, discontinued: discontinued, lowLevel: lowLevel);
    item.TotalValue = price * stock;
    item.Cost = cost;
    return item;
}
var p1 = StatItem("Apple", 10m, 2, cost: 4m, lowLevel: 3);        // low
var p2 = StatItem("Pear", 5m, 0);                                 // out
var p3 = StatItem("Old", 8m, 1, discontinued: true, lowLevel: 5);  // discontinued, low (not counted low)
var p4 = StatItem("Old empty", 8m, 0, discontinued: true);         // discontinued, out (not counted out)
var g1 = StatItem("Key red", 3m, 4, cost: 1m);
var g2 = StatItem("Key blue", 3m, 1, lowLevel: 2);                 // low, inside a group
var statGroup = new ProductListItem
{
    Type = "subcategory", Name = "Keychains", Price = 3m, StockQuantity = 5, TotalValue = 15m,
    Children = new List<ProductListItem> { g1, g2 },
};
var statRows = new List<ProductListItem> { p1, p2, p3, p4, statGroup };
var offeredCards = HomeStats.Offered(allBuiltInsOn, true, true);
var allCardKeys = new List<string> { "total_value", "total_stock", "total_items", "low_stock", "out_of_stock", "discontinued",
    "categories", "subcategories", "total_cost", "potential_profit" };

string CardKeys(List<HomeStatCard> cards)
{
    var keys = new List<string>();
    foreach (var card in cards) keys.Add(card.Key);
    return string.Join(", ", keys);
}
Check($"Offered cards, everything on -> {CardKeys(offeredCards)}", CardKeys(offeredCards) == string.Join(", ", allCardKeys));
var cardsNoCost = HomeStats.Offered(OnWithout("cost"), true, true);
Check("Offered cards: Cost off -> no cost / profit cards", CardKeys(cardsNoCost) == "total_value, total_stock, total_items, low_stock, out_of_stock, discontinued, categories, subcategories");
bool HasCard(List<HomeStatCard> cards, string key)
{
    foreach (var card in cards) if (card.Key == key) return true;
    return false;
}
Check("Offered cards: categories off -> no categories card", !HasCard(HomeStats.Offered(allBuiltInsOn, false, true), "categories"));
Check("Offered cards: subcategories off -> no subcategories card", !HasCard(HomeStats.Offered(allBuiltInsOn, true, false), "subcategories"));

Dictionary<string, HomeStatCard> CardsBy(List<string> keys, HomeFilterChoices choices)
{
    var byKey = new Dictionary<string, HomeStatCard>();
    foreach (var card in HomeStats.Cards(keys, offeredCards, statRows, choices, 4, 2)) byKey[card.Key] = card;
    return byKey;
}
// Default choices hide discontinued products (Show discontinued is off), so "shown" = Apple, Pear, Keychains group
var first6 = allCardKeys.GetRange(0, 6);
var last4 = allCardKeys.GetRange(6, 4);
var cardsA = CardsBy(first6, Choices());
var cardsB = CardsBy(last4, Choices());
Check($"total_value, shown rows -> {cardsA["total_value"].Value}", cardsA["total_value"].Value == "$35.00");
Check($"total_stock, shown rows -> {cardsA["total_stock"].Value}", cardsA["total_stock"].Value == "7");
Check($"total_items, a group counts 1 -> {cardsA["total_items"].Value}", cardsA["total_items"].Value == "3");
Check($"low_stock, everything, discontinued skipped -> {cardsA["low_stock"].Value}", cardsA["low_stock"].Value == "2");
Check($"out_of_stock, everything, discontinued skipped -> {cardsA["out_of_stock"].Value}", cardsA["out_of_stock"].Value == "1");
Check($"discontinued, everything (even while hidden) -> {cardsA["discontinued"].Value}", cardsA["discontinued"].Value == "2");
Check($"categories = the count passed in -> {cardsB["categories"].Value}", cardsB["categories"].Value == "4");
Check($"subcategories = the count passed in -> {cardsB["subcategories"].Value}", cardsB["subcategories"].Value == "2");
Check($"total_cost, only products with a cost -> {cardsB["total_cost"].Value}", cardsB["total_cost"].Value == "$12.00");
Check($"potential_profit -> {cardsB["potential_profit"].Value}", cardsB["potential_profit"].Value == "$20.00");

var searchApple = Search("apple");
var cardsSearch = CardsBy(first6, searchApple);
Check($"search hides rows -> total_value follows it -> {cardsSearch["total_value"].Value}", cardsSearch["total_value"].Value == "$20.00");
Check($"search hides rows -> total_items follows it -> {cardsSearch["total_items"].Value}", cardsSearch["total_items"].Value == "1");
Check("search hides rows -> low / out / discontinued don't change", cardsSearch["low_stock"].Value == "2"
    && cardsSearch["out_of_stock"].Value == "1" && cardsSearch["discontinued"].Value == "2");
var searchKey = CardsBy(first6, Search("blue"));
Check($"search inside a group: only the matching product counts -> {searchKey["total_value"].Value}", searchKey["total_value"].Value == "$3.00");
var cardsPear = CardsBy(last4, Search("pear"));
Check("no shown product has a cost -> cost card says — (Q-H9)", cardsPear["total_cost"].Value == "—");
Check("no shown product has a cost -> profit card says —", cardsPear["potential_profit"].Value == "—");

Check("hints: shown vs everything", cardsA["total_value"].Hint == "of what's shown" && cardsA["low_stock"].Hint == "in your inventory");
Check("status cards know their 'only' filter (Q-H3)", cardsA["low_stock"].OnlyFilter == "low" && cardsA["out_of_stock"].OnlyFilter == "out"
    && cardsA["discontinued"].OnlyFilter == "discontinued" && cardsA["total_value"].OnlyFilter == "");

var ordered = HomeStats.Cards(new List<string> { "low_stock", "nonsense", "total_value", "total_cost" }, cardsNoCost, statRows, Choices(), 4, 2);
Check($"Cards: saved order kept, unknown and not-offered skipped -> {CardKeys(ordered)}", CardKeys(ordered) == "low_stock, total_value");
var seven = HomeStats.Cards(new List<string> { "total_value", "total_stock", "total_items", "low_stock", "out_of_stock", "discontinued", "categories" },
    offeredCards, statRows, Choices(), 4, 2);
// Step 5b (user): no limit any more (Q-H6 dropped)
Check($"Cards: no limit, 7 saved -> 7 shown [{seven.Count}]", seven.Count == 7);
Check("CardsPerRow: 1-5 = all in one row", HomeStats.CardsPerRow(1) == 1 && HomeStats.CardsPerRow(3) == 3 && HomeStats.CardsPerRow(5) == 5);
Check($"CardsPerRow: 6 -> 3 (3 + 3) [{HomeStats.CardsPerRow(6)}]", HomeStats.CardsPerRow(6) == 3);
Check($"CardsPerRow: 7 -> 4 (4 + 3) [{HomeStats.CardsPerRow(7)}]", HomeStats.CardsPerRow(7) == 4);
Check($"CardsPerRow: 8 -> 4 (4 + 4) [{HomeStats.CardsPerRow(8)}]", HomeStats.CardsPerRow(8) == 4);
Check($"CardsPerRow: 9 -> 5, 10 -> 5 [{HomeStats.CardsPerRow(9)}, {HomeStats.CardsPerRow(10)}]", HomeStats.CardsPerRow(9) == 5 && HomeStats.CardsPerRow(10) == 5);
Check($"CardsPerRow: 11 -> 4 (4 + 4 + 3) [{HomeStats.CardsPerRow(11)}]", HomeStats.CardsPerRow(11) == 4);
Check("CardsPerRow: 0 -> 1 (never 0 grid columns)", HomeStats.CardsPerRow(0) == 1);

// Step 4: phones show money in whole dollars on the cards (components.md "Stat cards"), so "$67,112.50" fits
Check($"ShortValue: money in whole dollars -> {cardsA["total_value"].ShortValue}", cardsA["total_value"].ShortValue == "$35");
Check($"ShortValue: cost / profit too -> {cardsB["total_cost"].ShortValue} / {cardsB["potential_profit"].ShortValue}",
    cardsB["total_cost"].ShortValue == "$12" && cardsB["potential_profit"].ShortValue == "$20");
Check("ShortValue: a count is the same as Value", cardsA["total_stock"].ShortValue == "7" && cardsA["low_stock"].ShortValue == "2");
Check("ShortValue: no cost stays —", cardsPear["total_cost"].ShortValue == "—");
var bigRows = new List<ProductListItem> { new ProductListItem { Id = 1, Type = "product", Name = "Big", Price = 67112.5m, StockQuantity = 1, TotalValue = 67112.5m } };
var bigCards = HomeStats.Cards(new List<string> { "total_value" }, offeredCards, bigRows, Choices(), 0, 0);
Check($"ShortValue: $67,112.50 -> {bigCards[0].ShortValue} (10,000 and up: thousands, one decimal)", bigCards[0].ShortValue == "$67.1K" && bigCards[0].Value == "$67,112.50");
string ShortFor(decimal amount)
{
    var oneRow = new List<ProductListItem> { new ProductListItem { Id = 1, Type = "product", Name = "X", Price = amount, StockQuantity = 1, TotalValue = amount } };
    return HomeStats.Cards(new List<string> { "total_value" }, offeredCards, oneRow, Choices(), 0, 0)[0].ShortValue;
}
Check($"ShortValue: $9,999.40 -> {ShortFor(9999.4m)} (under 10,000: whole dollars)", ShortFor(9999.4m) == "$9,999");
Check($"ShortValue: $9,999.60 rounds to 10,000 -> {ShortFor(9999.6m)}", ShortFor(9999.6m) == "$10.0K");
Check($"ShortValue: $1,234,567 -> {ShortFor(1234567m)} (millions)", ShortFor(1234567m) == "$1.2M");

// ===== Step 4: HomeRows (what the table draws: groups, open groups, flat search, page size) + HomeFilterText =====

ProductListItem P(int id, string name, int stock = 1)
{
    return new ProductListItem { Id = id, Type = "product", Name = name, Price = 1m, StockQuantity = stock, TotalValue = stock };
}
var ringGroup = new ProductListItem { Id = 50, Type = "subcategory", Name = "Keyrings" };
ringGroup.Children.Add(P(51, "Red ring"));
ringGroup.Children.Add(P(52, "Blue ring"));
var tableRows = new List<ProductListItem> { P(1, "Apple"), ringGroup, P(2, "Bear"), P(3, "Cat") };

string RowNames(List<HomeRow> rows)
{
    var names = new List<string>();
    foreach (var row in rows) names.Add((row.IsChild ? ">" : "") + row.Item.Name);
    return string.Join(", ", names);
}
HomeFilterChoices Plain()
{
    return new HomeFilterChoices { ShowOutOfStock = true, ShowDiscontinued = true, SkuOn = true };
}

var noneOpen = new HashSet<int>();
var built = HomeRows.Build(tableRows, Plain(), noneOpen, 100, "", offeredAll);
Check($"Rows: a shut group shows only its group row -> {RowNames(built)}", RowNames(built) == "Apple, Keyrings, Bear, Cat");
var openOne = new HashSet<int> { 50 };
built = HomeRows.Build(tableRows, Plain(), openOne, 100, "", offeredAll);
Check($"Rows: an open group shows its products under it -> {RowNames(built)}", RowNames(built) == "Apple, Keyrings, >Red ring, >Blue ring, Bear, Cat");
Check("Rows: a product under its group knows the group's name", built[2].GroupName == "Keyrings" && built[0].GroupName is null);

var searchRing = Plain();
searchRing.Search = "ring";
built = HomeRows.Build(tableRows, searchRing, noneOpen, 100, "", offeredAll);
Check($"Rows: searching shows matches flat, no group row, even when shut -> {RowNames(built)}", RowNames(built) == "Red ring, Blue ring");
Check("Rows: a flat match still knows its group (Subcategory column)", built[0].GroupName == "Keyrings" && !built[0].IsChild);
var searchSpaces = Plain();
searchSpaces.Search = "   ";
Check("Rows: only spaces typed = not searching (groups stay)", RowNames(HomeRows.Build(tableRows, searchSpaces, noneOpen, 100, "", offeredAll)) == "Apple, Keyrings, Bear, Cat");

built = HomeRows.Build(tableRows, Plain(), openOne, 2, "", offeredAll);
Check($"Rows: page size counts a group as 1, its open products don't count -> {RowNames(built)}", RowNames(built) == "Apple, Keyrings, >Red ring, >Blue ring");
Check($"Rows: CountAll = rows the page size counts -> {HomeRows.CountAll(tableRows, Plain())}", HomeRows.CountAll(tableRows, Plain()) == 4);
Check("Rows: CountAll while searching counts each match", HomeRows.CountAll(tableRows, searchRing) == 2);
built = HomeRows.Build(tableRows, searchRing, noneOpen, 1, "", offeredAll);
Check($"Rows: page size while searching counts each match -> {RowNames(built)}", RowNames(built) == "Red ring");
Check("Rows: page size 0 or less = shows nothing, never crashes", HomeRows.Build(tableRows, Plain(), noneOpen, 0, "", offeredAll).Count == 0);

var hideOutRows = Plain();
hideOutRows.ShowOutOfStock = false;
var withOut = new List<ProductListItem> { P(1, "Apple"), P(9, "Gone", 0) };
Check("Rows: uses the filters (out of stock hidden)", RowNames(HomeRows.Build(withOut, hideOutRows, noneOpen, 100, "", offeredAll)) == "Apple");

// Step 4b: the price slider and the Windows filter buttons' words
var priced = new List<ProductListItem> { P(1, "Cheap"), ringGroup };
priced[0].Price = 12.40m;
ringGroup.Children[1].Price = 37.20m;
Check($"HighestPrice: looks inside groups too -> {HomeFilterText.HighestPrice(priced)}", HomeFilterText.HighestPrice(priced) == 37.20m);
Check("HighestPrice: no products -> 0", HomeFilterText.HighestPrice(new List<ProductListItem>()) == 0m);
// Step 4b (user): the slider ends at the dearest price rounded UP to a whole dollar, and moves in $1 steps
Check($"SliderTop: $37.20 -> $38 [{HomeFilterText.SliderTop(37.2m)}]", HomeFilterText.SliderTop(37.2m) == 38);
Check($"SliderTop: $1,234.56 -> $1,235 (not $1,240) [{HomeFilterText.SliderTop(1234.56m)}]", HomeFilterText.SliderTop(1234.56m) == 1235);
Check($"SliderTop: exactly $2,000 -> $2,000 [{HomeFilterText.SliderTop(2000m)}]", HomeFilterText.SliderTop(2000m) == 2000);
Check($"SliderTop: no products ($0) -> $1, so the slider still has room [{HomeFilterText.SliderTop(0m)}]", HomeFilterText.SliderTop(0m) == 1);

var fromSlider = HomeFilterText.FromSlider(0, 38, 38);
Check("FromSlider: both handles at their ends -> no limits", fromSlider.Min is null && fromSlider.Max is null);
fromSlider = HomeFilterText.FromSlider(5, 20, 38);
Check("FromSlider: 5 and 20 -> min 5, max 20", fromSlider.Min == 5m && fromSlider.Max == 20m);
fromSlider = HomeFilterText.FromSlider(5, 38, 38);
Check("FromSlider: right handle at the end -> no highest", fromSlider.Min == 5m && fromSlider.Max is null);

Check("PriceText: no limits -> \"Price\"", HomeFilterText.PriceText(null, null) == "Price");
Check($"PriceText: both -> {HomeFilterText.PriceText(5m, 20m)}", HomeFilterText.PriceText(5m, 20m) == "$5 – $20");
Check($"PriceText: only min -> {HomeFilterText.PriceText(5m, null)}", HomeFilterText.PriceText(5m, null) == "From $5");
Check($"PriceText: only max -> {HomeFilterText.PriceText(null, 20m)}", HomeFilterText.PriceText(null, 20m) == "Up to $20");

// Step 4b (user): Stock sits inside the Categories drop-down (at the top, a line, then the categories), so ONE button says it all
var bf = new Blazor_Maui_Inventory_webapp.Models.Settings.TemporaryFilterSettings();
Check("CategoryButtonText: nothing on -> Categories", HomeFilterText.CategoryButtonText(bf, true) == "Categories");
Check("CategoryButtonText: categories switched off -> Stock (the drop-down only has stock left)", HomeFilterText.CategoryButtonText(bf, false) == "Stock");
bf.OnlyOutOfStock = true;
Check($"CategoryButtonText: one stock filter -> its name [{HomeFilterText.CategoryButtonText(bf, true)}]", HomeFilterText.CategoryButtonText(bf, true) == "Out of stock");
bf.OnlyOutOfStock = false;
bf.SelectedCategories.Add("Plushies");
Check($"CategoryButtonText: one category -> its name [{HomeFilterText.CategoryButtonText(bf, true)}]", HomeFilterText.CategoryButtonText(bf, true) == "Plushies");
bf.OnlyLowStock = true;
Check($"CategoryButtonText: two things -> 2 filters [{HomeFilterText.CategoryButtonText(bf, true)}]", HomeFilterText.CategoryButtonText(bf, true) == "2 filters");
Check("CategoryButtonText: categories off -> their picks don't count", HomeFilterText.CategoryButtonText(bf, false) == "Low stock");
bf.OnlyDiscontinued = true;
bf.SelectedCategories.Add("Gifts");
Check($"CategoryButtonText: four -> 4 filters [{HomeFilterText.CategoryButtonText(bf, true)}]", HomeFilterText.CategoryButtonText(bf, true) == "4 filters");

var temp = new Blazor_Maui_Inventory_webapp.Models.Settings.TemporaryFilterSettings();
Check("ActiveCount: nothing on -> 0", HomeFilterText.ActiveCount(temp, true) == 0);
temp.OnlyLowStock = true;
temp.OnlyOutOfStock = true;
temp.OnlyDiscontinued = true;
Check("ActiveCount: 3 'only' chips -> 3", HomeFilterText.ActiveCount(temp, true) == 3);
temp.SelectedCategories.Add("Plushies");
temp.SelectedCategories.Add("Gifts");
Check("ActiveCount: + 2 categories -> 5", HomeFilterText.ActiveCount(temp, true) == 5);
Check("ActiveCount: categories switched off -> their picks don't count (4 less 2 = 3)", HomeFilterText.ActiveCount(temp, false) == 3);
temp.MinPrice = 5m;
temp.MaxPrice = 10m;
Check("ActiveCount: a price range counts once -> 6", HomeFilterText.ActiveCount(temp, true) == 6);
temp.MaxPrice = null;
Check("ActiveCount: only a min price still counts once -> 6", HomeFilterText.ActiveCount(temp, true) == 6);
Check("ActiveCount: search doesn't count (it's in its own box)", HomeFilterText.ActiveCount(new Blazor_Maui_Inventory_webapp.Models.Settings.TemporaryFilterSettings { CurrentSearch = "x" }, true) == 0);

// ===== Step 5: the picker sheets' rules (HomePicker) =====

string RowKeys(List<HomePickerRow> rows)
{
    var parts = new List<string>();
    foreach (var row in rows) parts.Add((row.On ? "+" : "-") + row.Key);
    return string.Join(" ", parts);
}
string JoinKeys(List<string> keys) => string.Join(" ", keys);
HomePickerRow? RowFor(List<HomePickerRow> rows, string key)
{
    foreach (var row in rows) if (row.Key == key) return row;
    return null;
}

// Columns: everything offered, a phone-ish saved list with an unknown key and a doubled key
var pickSaved = new List<string> { "price", "made_up", "name", "sku", "price" };
var colRows = HomePicker.ColumnRows(pickSaved, offeredAll);
Check($"ColumnRows: the shown ones in saved order, Name too (once each), then the rest in fixed order -> {RowKeys(colRows)}",
    RowKeys(colRows) == "+price +name +sku -stock_quantity -total_value -categories -subcategory -discontinued -cost -profit -colour -size -low_stock_level -created_at");
Check("ColumnRows: a saved key that isn't offered gets no row", RowFor(colRows, "made_up") is null);
var nameRow = RowFor(colRows, "name")!;
Check("ColumnRows: Name is locked on (can't be turned off) but moves like the others", nameRow.Locked && nameRow.On && nameRow.CanMoveUp && nameRow.CanMoveDown);
Check("ColumnRows: the first one can't move up, can move down", !RowFor(colRows, "price")!.CanMoveUp && RowFor(colRows, "price")!.CanMoveDown);
Check("ColumnRows: the last shown one can move up, not down", RowFor(colRows, "sku")!.CanMoveUp && !RowFor(colRows, "sku")!.CanMoveDown);
Check("ColumnRows: an off one has no arrows", !RowFor(colRows, "cost")!.CanMoveUp && !RowFor(colRows, "cost")!.CanMoveDown);
Check("ColumnRows: titles come from the columns", RowFor(colRows, "total_value")!.Title == "Value");
Check("ColumnRows: Name missing from the saved list is still first and on",
    RowKeys(HomePicker.ColumnRows(new List<string> { "sku" }, offeredAll)).StartsWith("+name +sku -price"));
Check("ColumnRows: a column whose field is off gets no row (SKU off)", RowFor(HomePicker.ColumnRows(pickSaved, offeredSkuOff), "sku") is null);

// TurnOn / TurnOff
var before = new List<string> { "name", "sku", "price" };
var turnedOn = HomePicker.TurnOn(before, "cost");
Check($"TurnOn: added at the end -> {JoinKeys(turnedOn)}", JoinKeys(turnedOn) == "name sku price cost");
Check("TurnOn: the list given isn't changed", JoinKeys(before) == "name sku price");
Check("TurnOn: already there -> unchanged", JoinKeys(HomePicker.TurnOn(before, "sku")) == "name sku price");
var turnedOff = HomePicker.TurnOff(new List<string> { "name", "sku", "price", "sku" }, "sku");
Check($"TurnOff: every copy removed -> {JoinKeys(turnedOff)}", JoinKeys(turnedOff) == "name price");
Check("TurnOff: Name can't be turned off", JoinKeys(HomePicker.TurnOff(before, "name")) == "name sku price");
Check("TurnOff: the list given isn't changed", JoinKeys(before) == "name sku price");

// Move: swaps with the nearest OFFERED key; keys not offered stay where they are; Name moves too (Step 5b)
var offeredKeysAll = new List<string>();
foreach (var column in offeredAll) offeredKeysAll.Add(column.Key);
var moveList = new List<string> { "name", "sku", "field_99", "price", "stock_quantity" };   // field_99 = a field that's off
var moved = HomePicker.Move(moveList, "price", true, offeredKeysAll);
Check($"Move up: jumps over a key that isn't offered, which stays put -> {JoinKeys(moved)}", JoinKeys(moved) == "name price field_99 sku stock_quantity");
Check("Move: the list given isn't changed", JoinKeys(moveList) == "name sku field_99 price stock_quantity");
moved = HomePicker.Move(moveList, "sku", false, offeredKeysAll);
Check($"Move down -> {JoinKeys(moved)}", JoinKeys(moved) == "name price field_99 sku stock_quantity");
Check($"Move up: swaps with Name too -> {JoinKeys(HomePicker.Move(moveList, "sku", true, offeredKeysAll))}",
    JoinKeys(HomePicker.Move(moveList, "sku", true, offeredKeysAll)) == "sku name field_99 price stock_quantity");
Check("Move down at the end -> unchanged", JoinKeys(HomePicker.Move(moveList, "stock_quantity", false, offeredKeysAll)) == JoinKeys(moveList));
Check("Move: a key not in the list -> unchanged", JoinKeys(HomePicker.Move(moveList, "cost", true, offeredKeysAll)) == JoinKeys(moveList));
Check($"Move: Name itself moves down -> {JoinKeys(HomePicker.Move(moveList, "name", false, offeredKeysAll))}",
    JoinKeys(HomePicker.Move(moveList, "name", false, offeredKeysAll)) == "sku name field_99 price stock_quantity");
Check("Move up at the top -> unchanged", JoinKeys(HomePicker.Move(moveList, "name", true, offeredKeysAll)) == JoinKeys(moveList));

// Stat cards: no locked card, no limit (Step 5b)
var cardsOffered = HomeStats.Offered(allBuiltInsOn, true, true);
var cardSaved = new List<string> { "low_stock", "total_value" };
var cardRows = HomePicker.CardRows(cardSaved, cardsOffered);
Check($"CardRows: shown first in saved order, then the rest -> {RowKeys(cardRows)}",
    RowKeys(cardRows) == "+low_stock +total_value -total_stock -total_items -out_of_stock -discontinued -categories -subcategories -total_cost -potential_profit");
Check("CardRows: no card is locked; the first can't move up, can move down",
    !RowFor(cardRows, "low_stock")!.Locked && !RowFor(cardRows, "low_stock")!.CanMoveUp && RowFor(cardRows, "low_stock")!.CanMoveDown);
Check("CardRows: labels come from the cards", RowFor(cardRows, "low_stock")!.Title == "Low stock");
var cardKeysAll = new List<string>();
foreach (var card in cardsOffered) cardKeysAll.Add(card.Key);
Check("Move works for cards (no locked key)", JoinKeys(HomePicker.Move(cardSaved, "total_value", true, cardKeysAll)) == "total_value low_stock");

// ===== Review fixes (before merge) =====

// Fix 1 (review #2): a group's own products follow the chosen sort too, and so does the flat list while searching
var sortGroup = new ProductListItem { Id = 60, Type = "subcategory", Name = "Rings" };
sortGroup.Children.Add(Item("Dear ring", 1, price: 9m));
sortGroup.Children.Add(Item("Cheap ring", 1, price: 2m));
var withGroup = new List<ProductListItem> { Item("Mid apple", 1, price: 5m), sortGroup };
var sortedWithGroup = HomeSort.Sort(withGroup, "price", offeredAll);
ProductListItem? sortedGroup = null;
foreach (var row in sortedWithGroup) if (row.Type == "subcategory") sortedGroup = row;
Check($"Sort: a group's products follow the sort -> {Names(sortedGroup!.Children)}", Names(sortedGroup!.Children) == "Cheap ring, Dear ring");
var reversedWithGroup = HomeSort.Sort(withGroup, "-price", offeredAll);
foreach (var row in reversedWithGroup) if (row.Type == "subcategory") sortedGroup = row;
Check($"Sort: -price flips them too -> {Names(sortedGroup!.Children)}", Names(sortedGroup!.Children) == "Dear ring, Cheap ring");
var searchFlat = Plain();
searchFlat.Search = "i";   // matches "Mid apple", "Dear ring" and "Cheap ring"
var flat = HomeRows.Build(withGroup, searchFlat, noneOpen, 100, "price", offeredAll);
Check($"Rows: flat search follows the sort across groups -> {RowNames(flat)}", RowNames(flat) == "Cheap ring, Mid apple, Dear ring");
flat = HomeRows.Build(withGroup, searchFlat, noneOpen, 2, "-price", offeredAll);
Check($"Rows: flat search sorts BEFORE the page size cuts -> {RowNames(flat)}", RowNames(flat) == "Dear ring, Mid apple");
Check("Rows: a flat match keeps its group's name after sorting", flat[0].GroupName == "Rings" && flat[1].GroupName is null);

// Fix 2 (review #1): columns of fields that no longer exist are dropped before saving (the server keeps at most 60 per list)
var existing = new List<FieldDefinitionModel> { OwnField(17, "Yarn", FieldValueRules.KindText), OwnField(19, "Off one", FieldValueRules.KindText, enabled: false) };
var withGone = new List<string> { "name", "field_17", "field_18", "price", "field_19", "field_x" };
Check($"DropMissingFields: deleted field 18 goes, off field 19 stays -> {JoinKeys(HomePicker.DropMissingFields(withGone, existing))}",
    JoinKeys(HomePicker.DropMissingFields(withGone, existing)) == "name field_17 price field_19 field_x");
Check("DropMissingFields: the list given isn't changed", withGone.Count == 6);
Check("DropMissingFields: no fields read (empty list) -> nothing dropped",
    JoinKeys(HomePicker.DropMissingFields(withGone, new List<FieldDefinitionModel>())) == JoinKeys(withGone));

Console.WriteLine();
Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
