// Phase 3.3: checks the Home page's logic without opening the app.
// Step 1: the list builder carries every product field to the Home list, and the low / out of stock rule (StockLevels).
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

Console.WriteLine();
Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
