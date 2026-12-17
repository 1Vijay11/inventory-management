// Phase 3.4: checks the Add / Edit Product logic without opening the app.
// Step 1: ProductFormLayout (which sections and boxes, in what order) and SubcategoryPrices (the DATA-5 question).
// Step 2: ProductFormChecks (the problem under each box, the same sentences as before).
// Step 4: NameListRows (the Categories / Subcategories tabs: rows, counts, the delete sheet's words).
// Step 6: SubcategoryPrices' words (the DATA-5 sheet and its toast).
// Run: dotnet run      Exit code: 0 all passed, 1 a check failed.

// Money shows the way this computer shows it in the app; fixed to en-US here so "$6.00" is the same on every machine.
System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");

var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
    total++;
    if (ok) passed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

// A field the way the server sends it
FieldDefinitionModel Field(int id, string key, string label, string kind, bool enabled, int position)
{
    return new FieldDefinitionModel
    {
        Id = id, Key = key, Label = label, Kind = kind, Enabled = enabled, Position = position, IsBuiltin = key != "",
    };
}

// The account in the mockup: SKU, photo, description, patterns on; an own field at position 3, Cost at 7, Created at on.
// FieldService hands them over already in Settings order (position), so the list is in that order here too.
List<FieldDefinitionModel> MockupFields()
{
    return new List<FieldDefinitionModel>
    {
        Field(1, "sku", "SKU", "text", true, 0),
        Field(2, "description", "Description", "long_text", true, 1),
        Field(3, "photo", "Photo", "photo", true, 2),
        Field(17, "", "Yarn weight", "choice", true, 3),
        Field(4, "patterns", "Patterns", "patterns", true, 4),
        Field(5, "low_stock_level", "Low stock level", "whole_number", false, 5),
        Field(18, "", "Hook size", "text", true, 6),
        Field(6, "cost", "Cost", "money", true, 7),
        Field(7, "colour", "Colour", "text", false, 8),
        Field(8, "size", "Size", "text", false, 9),
        Field(9, "created_at", "Created at", "date", true, 10),
    };
}

ProductFormChoices Choices(bool isEdit, List<FieldDefinitionModel> fields, bool categoriesOn = true, bool subcategoriesOn = true)
{
    return new ProductFormChoices
    {
        IsEdit = isEdit, CategoriesOn = categoriesOn, SubcategoriesOn = subcategoriesOn, Fields = fields,
    };
}

// "details, more, photo" : the section keys in order
string Order(List<ProductFormSection> sections)
{
    var keys = new List<string>();
    foreach (var section in sections) keys.Add(section.Key);
    return string.Join(", ", keys);
}

ProductFormSection? Find(List<ProductFormSection> sections, string key)
{
    foreach (var section in sections)
    {
        if (section.Key == key) return section;
    }
    return null;
}

string Boxes(ProductFormSection? section)
{
    return section is null ? "(no section)" : string.Join(", ", section.Boxes);
}

// ===== 1b · ProductFormLayout =====

var add = ProductFormLayout.Sections(Choices(false, MockupFields()));
var edit = ProductFormLayout.Sections(Choices(true, MockupFields()));

Check("Add order: details, more, photo, patterns  (got " + Order(add) + ")", Order(add) == "details, more, photo, patterns");
Check("Edit order: photo, patterns, details, more  (got " + Order(edit) + ")", Order(edit) == "photo, patterns, details, more");

Check("details boxes: name, sku, price, stock, discontinued, categories, subcategory  (got " + Boxes(Find(add, "details")) + ")",
    Boxes(Find(add, "details")) == "name, sku, price, stock, discontinued, categories, subcategory");

// More fields: Settings order (own field 17 at 3, own 18 at 6, cost at 7), switched-off ones out, the old blocks never in it
Check("Add more fields: 17, 18, cost (Settings order, no created_at)  (got " + Boxes(Find(add, "more")) + ")",
    Boxes(Find(add, "more")) == "17, 18, cost");
Check("Edit more fields: 17, 18, cost, created_at  (got " + Boxes(Find(edit, "more")) + ")",
    Boxes(Find(edit, "more")) == "17, 18, cost, created_at");

Check("photo section: photo, description  (got " + Boxes(Find(add, "photo")) + ")", Boxes(Find(add, "photo")) == "photo, description");
Check("patterns section: patterns  (got " + Boxes(Find(add, "patterns")) + ")", Boxes(Find(add, "patterns")) == "patterns");

Check("titles: details = Product details", Find(add, "details")?.Title == "Product details");
Check("titles: more = More fields", Find(add, "more")?.Title == "More fields");
Check("titles: photo = Photo & description", Find(add, "photo")?.Title == "Photo & description");
Check("titles: patterns on Add = Pattern files (optional)", Find(add, "patterns")?.Title == "Pattern files (optional)");
Check("titles: patterns on Edit = Add pattern", Find(edit, "patterns")?.Title == "Add pattern");

// SKU off
var skuOff = MockupFields();
skuOff[0].Enabled = false;
Check("SKU off: no sku box  (got " + Boxes(Find(ProductFormLayout.Sections(Choices(false, skuOff)), "details")) + ")",
    Boxes(Find(ProductFormLayout.Sections(Choices(false, skuOff)), "details")) == "name, price, stock, discontinued, categories, subcategory");

// Categories / subcategories off (account settings)
var catsOff = ProductFormLayout.Sections(Choices(false, MockupFields(), categoriesOn: false));
Check("categories off: no categories box  (got " + Boxes(Find(catsOff, "details")) + ")",
    Boxes(Find(catsOff, "details")) == "name, sku, price, stock, discontinued, subcategory");
var subsOff = ProductFormLayout.Sections(Choices(false, MockupFields(), subcategoriesOn: false));
Check("subcategories off: no subcategory box  (got " + Boxes(Find(subsOff, "details")) + ")",
    Boxes(Find(subsOff, "details")) == "name, sku, price, stock, discontinued, categories");

// Photo off, description on: the section stays with only the description
var photoOff = MockupFields();
photoOff[2].Enabled = false;
Check("photo off: photo section has description only  (got " + Boxes(Find(ProductFormLayout.Sections(Choices(false, photoOff)), "photo")) + ")",
    Boxes(Find(ProductFormLayout.Sections(Choices(false, photoOff)), "photo")) == "description");

// Photo AND description off: no photo section at all
var bothOff = MockupFields();
bothOff[1].Enabled = false;
bothOff[2].Enabled = false;
Check("photo + description off: no photo section", Find(ProductFormLayout.Sections(Choices(false, bothOff)), "photo") is null);

// Patterns off: no patterns section
var patternsOff = MockupFields();
patternsOff[4].Enabled = false;
Check("patterns off: no patterns section", Find(ProductFormLayout.Sections(Choices(true, patternsOff)), "patterns") is null);

// Nothing for More fields: no section
var onlyBlocks = new List<FieldDefinitionModel>
{
    Field(1, "sku", "SKU", "text", true, 0),
    Field(9, "created_at", "Created at", "date", true, 1),
};
Check("Add with only SKU + Created at: no More fields section (created_at is Edit only)",
    Find(ProductFormLayout.Sections(Choices(false, onlyBlocks)), "more") is null);
Check("Edit with only SKU + Created at: More fields = created_at",
    Boxes(Find(ProductFormLayout.Sections(Choices(true, onlyBlocks)), "more")) == "created_at");

// No fields downloaded yet (first start offline): like FieldService.IsOn, SKU / description / photo / patterns show
var noFields = ProductFormLayout.Sections(Choices(false, new List<FieldDefinitionModel>()));
Check("no fields yet: details has sku  (got " + Boxes(Find(noFields, "details")) + ")",
    Boxes(Find(noFields, "details")) == "name, sku, price, stock, discontinued, categories, subcategory");
Check("no fields yet: details, photo, patterns (no More fields)  (got " + Order(noFields) + ")", Order(noFields) == "details, photo, patterns");

// A kind only a newer app knows still gets its box (FieldEditor shows it read-only)
var newer = MockupFields();
newer.Add(Field(19, "", "Barcode", "barcode", true, 11));
Check("unknown kind still gets its box", Boxes(Find(ProductFormLayout.Sections(Choices(false, newer)), "more")) == "17, 18, cost, 19");

// ===== 1c · SubcategoryPrices (DATA-5) =====

ProductDetailResponse Product(int id, string name, decimal price, int? subId)
{
    return new ProductDetailResponse
    {
        Id = id, Name = name, Price = price, StockQuantity = 5, SubCategoryId = subId, SubCategoryName = subId is null ? null : "Keychains",
    };
}

var mini = Product(10, "Mini keychain", 6m, 9);
var star = Product(11, "Star keychain", 6m, 9);
var heart = Product(12, "Heart keychain", 6.5m, 9);
var waiting = Product(-3, "Moon keychain", 5.5m, 9);     // made offline, still has its phone-only id
var bunny = Product(13, "Bunny", 18m, 4);                // another subcategory
var loose = Product(14, "Coaster", 14m, null);           // no subcategory
var cache = new List<ProductDetailResponse> { mini, star, heart, waiting, bunny, loose };

var others = SubcategoryPrices.OthersInSubcategory(10, 9, cache);
var otherIds = new List<int>();
foreach (var p in others) otherIds.Add(p.Id);
Check("others in Keychains: 11, 12, -3 (not itself, not other / no subcategory; phone-only id kept)  (got " + string.Join(", ", otherIds) + ")",
    string.Join(", ", otherIds) == "11, 12, -3");
Check("no subcategory: no others", SubcategoryPrices.OthersInSubcategory(14, null, cache).Count == 0);

Check("ShouldAsk: price changed + others = yes", SubcategoryPrices.ShouldAsk(6m, 7m, 9, 9, 3));
Check("ShouldAsk: same price = no", !SubcategoryPrices.ShouldAsk(6m, 6m, 9, 9, 3));
Check("ShouldAsk: moved to another subcategory = no", !SubcategoryPrices.ShouldAsk(6m, 7m, 9, 4, 3));
Check("ShouldAsk: moved INTO a subcategory = no", !SubcategoryPrices.ShouldAsk(6m, 7m, null, 9, 3));
Check("ShouldAsk: no subcategory = no", !SubcategoryPrices.ShouldAsk(6m, 7m, null, null, 0));
Check("ShouldAsk: alone in its subcategory = no", !SubcategoryPrices.ShouldAsk(6m, 7m, 9, 9, 0));

var need = SubcategoryPrices.NeedChanging(others, 6.5m);
var needIds = new List<int>();
foreach (var p in need) needIds.Add(p.Id);
Check("NeedChanging to $6.50: 11 and -3 (Heart is already $6.50)  (got " + string.Join(", ", needIds) + ")",
    string.Join(", ", needIds) == "11, -3");

// PriceOnlyRequest: everything copied from the cached product, only the price new; stock / own values / created_at left out
var full = new ProductDetailResponse
{
    Id = 11, Name = "Star keychain", Sku = "KEY-02", Price = 6m, StockQuantity = 8, Discontinued = true,
    Description = "Yellow star", PatternDescription = "4 mm hook",
    Categories = new List<CategoryModel> { new CategoryModel { Id = 5, Name = "Keychains" }, new CategoryModel { Id = 6, Name = "Gifts" } },
    SubCategoryId = 9, SubCategoryName = "Keychains",
    LowStockLevel = 2, Cost = 1.2m, Colour = "Yellow", Size = "Small", CreatedAt = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc),
    CustomValues = new Dictionary<string, string> { { "17", "DK" } },
};
var request = SubcategoryPrices.PriceOnlyRequest(full, 7m);
Check("request: new price 7", request.Price == 7m);
Check("request: name / SKU copied", request.Name == "Star keychain" && request.Sku == "KEY-02");
Check("request: discontinued / description / pattern notes copied",
    request.Discontinued && request.Description == "Yellow star" && request.PatternDescription == "4 mm hook");
Check("request: categories 5, 6 copied", string.Join(", ", request.Categories) == "5, 6");
Check("request: subcategory 9 copied", request.SubCategory == 9);
Check("request: low stock / cost / colour / size copied",
    request.LowStockLevel == 2 && request.Cost == 1.2m && request.Colour == "Yellow" && request.Size == "Small");
Check("request: stock left out (null), so sales on another phone aren't undone", request.StockQuantity is null);
Check("request: own values left out (null = unchanged)", request.CustomValues is null);
Check("request: created_at left out", request.CreatedAt is null);

// Nulls in the cache don't turn into a crash or "null" text
var bare = Product(15, "Plain", 3m, 9);
bare.Description = null;
bare.PatternDescription = null;
var bareRequest = SubcategoryPrices.PriceOnlyRequest(bare, 4m);
Check("request from a product with no description: both texts \"\" (what Edit Product sends too)",
    bareRequest.Description == "" && bareRequest.PatternDescription == "");

// ===== 2a · ProductFormChecks (Step 2: the checks both pages repeated, now in one place) =====

ProductFormValues GoodValues()
{
    var values = new ProductFormValues { Name = "Bunny", Sku = "", PriceText = "6.00", StockText = "3" };
    values.FieldValues["17"] = "DK";
    values.FieldValues["18"] = "3 mm";
    values.FieldValues["cost"] = "1.20";
    return values;
}

ProductFormCheckInput CheckInput(bool isEdit, List<FieldDefinitionModel> fields)
{
    var input = new ProductFormCheckInput
    {
        Sections = ProductFormLayout.Sections(Choices(isEdit, fields)),
        Fields = fields,
        SuggestedSku = "KEY-05",
    };
    input.TakenSkus.Add("KEY-01");
    return input;
}

string Problem(Dictionary<string, string> problems, string key)
{
    return problems.TryGetValue(key, out var text) ? text : "(none)";
}

var addInput = CheckInput(false, MockupFields());
Check("good values: no problems", ProductFormChecks.Problems(GoodValues(), addInput).Count == 0);

var noName = GoodValues();
noName.Name = "  ";
Check("empty name: the too-short sentence, like before  (got " + Problem(ProductFormChecks.Problems(noName, addInput), "name") + ")",
    Problem(ProductFormChecks.Problems(noName, addInput), "name") == $"Product name must be at least {FieldLimits.ProductNameMin} characters.");

var longName = GoodValues();
longName.Name = new string('a', FieldLimits.ProductNameMax + 1);
Check("name too long: refused", Problem(ProductFormChecks.Problems(longName, addInput), "name") ==
    $"Product name must be {FieldLimits.ProductNameMax} characters or fewer.");

var takenSku = GoodValues();
takenSku.Sku = " KEY-01 ";
Check("SKU taken: names the next free one  (got " + Problem(ProductFormChecks.Problems(takenSku, addInput), "sku") + ")",
    Problem(ProductFormChecks.Problems(takenSku, addInput), "sku") == "SKU KEY-01 is already taken. Next available: KEY-05.");

var freeSku = GoodValues();
freeSku.Sku = "KEY-05";
Check("SKU free: fine", !ProductFormChecks.Problems(freeSku, addInput).ContainsKey("sku"));

var skuOffFields = MockupFields();
skuOffFields[0].Enabled = false;
Check("SKU off: a taken SKU is no problem (its box isn't shown)",
    !ProductFormChecks.Problems(takenSku, CheckInput(false, skuOffFields)).ContainsKey("sku"));

var noPrice = GoodValues();
noPrice.PriceText = "";
Check("empty price: \"Price is required.\"", Problem(ProductFormChecks.Problems(noPrice, addInput), "price") == "Price is required.");

var wordPrice = GoodValues();
wordPrice.PriceText = "abc";
Check("price \"abc\": the price range sentence  (got " + Problem(ProductFormChecks.Problems(wordPrice, addInput), "price") + ")",
    Problem(ProductFormChecks.Problems(wordPrice, addInput), "price") == "Price must be from 0.00 to 9,999.99.");

var bigPrice = GoodValues();
bigPrice.PriceText = "10000";
Check("price 10000: too big", Problem(ProductFormChecks.Problems(bigPrice, addInput), "price") == "Price must be from 0.00 to 9,999.99.");

var shortPrice = GoodValues();
shortPrice.PriceText = "6.5";
Check("price \"6.5\": fine", !ProductFormChecks.Problems(shortPrice, addInput).ContainsKey("price"));
Check("ReadPrice(\"6.5\") = 6.5", ProductFormChecks.ReadPrice("6.5") == 6.5m);
Check("ReadPrice(\"abc\") = null", ProductFormChecks.ReadPrice("abc") is null);

var noStock = GoodValues();
noStock.StockText = "";
Check("empty quantity: fine (counts as 0, like today)", !ProductFormChecks.Problems(noStock, addInput).ContainsKey("stock"));
Check("ReadStock(\"\") = 0", ProductFormChecks.ReadStock("") == 0);
Check("ReadStock(\" 12 \") = 12", ProductFormChecks.ReadStock(" 12 ") == 12);

var halfStock = GoodValues();
halfStock.StockText = "2.5";
Check("quantity \"2.5\": refused  (got " + Problem(ProductFormChecks.Problems(halfStock, addInput), "stock") + ")",
    Problem(ProductFormChecks.Problems(halfStock, addInput), "stock") == "Stock must be a whole number from 0 to 1,000,000.");

var minusStock = GoodValues();
minusStock.StockText = "-1";
Check("quantity -1: refused", Problem(ProductFormChecks.Problems(minusStock, addInput), "stock") == "Stock must be a whole number from 0 to 1,000,000.");

var badCost = GoodValues();
badCost.FieldValues["cost"] = "abc";
Check("More fields: a bad Cost shows under the cost box", ProductFormChecks.Problems(badCost, addInput).ContainsKey("cost"));

var longDescription = GoodValues();
longDescription.Description = new string('a', FieldLimits.DescriptionMax + 1);
Check("description too long: under the description box",
    Problem(ProductFormChecks.Problems(longDescription, addInput), "description") == $"Description must be {FieldLimits.DescriptionMax} characters or fewer.");

var longNotes = GoodValues();
longNotes.PatternNotes = new string('a', FieldLimits.DescriptionMax + 1);
Check("pattern notes too long: under the patterns box",
    Problem(ProductFormChecks.Problems(longNotes, addInput), "patterns") == $"Pattern notes must be {FieldLimits.DescriptionMax} characters or fewer.");

// Edit: an own value that wasn't changed is never a problem (the DATA-2 review fix), even one the app can't check
var newerFields = MockupFields();
newerFields.Add(Field(19, "", "Rating", "stars", true, 11));
var editInput = CheckInput(true, newerFields);
editInput.LoadedCustomValues["19"] = "5";
var unchanged = GoodValues();
unchanged.FieldValues["19"] = "5";
Check("Edit: an unchanged value of an unknown kind is no problem", !ProductFormChecks.Problems(unchanged, editInput).ContainsKey("19"));
var changed = GoodValues();
changed.FieldValues["19"] = "4";
Check("Edit: a changed value of an unknown kind is refused", ProductFormChecks.Problems(changed, editInput).ContainsKey("19"));

// ===== 4 · NameListRows (Step 4: the Categories / Subcategories tabs) =====

ProductDetailResponse InCategories(int id, int? subId, params int[] categoryIds)
{
    var product = new ProductDetailResponse { Id = id, Name = "P" + id, Price = 5m, SubCategoryId = subId };
    foreach (var categoryId in categoryIds) product.Categories.Add(new CategoryModel { Id = categoryId, Name = "C" + categoryId });
    return product;
}

var nameCache = new List<ProductDetailResponse>
{
    InCategories(1, 9, 5, 6),
    InCategories(2, 9, 5),
    InCategories(-4, 9, -2),        // made offline: phone-only product in a phone-only category
    InCategories(3, -7),            // in a phone-only subcategory, no categories
    InCategories(4, null),          // nothing at all
};
var categoryList = new List<CategoryModel>
{
    new CategoryModel { Id = 6, Name = "plushies" },     // small p: sorting must ignore capitals
    new CategoryModel { Id = 5, Name = "Gifts" },
    new CategoryModel { Id = -2, Name = "Seasonal" },
    new CategoryModel { Id = 8, Name = "Baby" },
};
var categoryRows = NameListRows.ForCategories(categoryList, nameCache);

string RowText(List<NameListRow> rows)
{
    var parts = new List<string>();
    foreach (var row in rows) parts.Add(row.Name + " " + row.ProductCount);
    return string.Join(", ", parts);
}

Check("category rows: A to Z ignoring capitals, with counts  (got " + RowText(categoryRows) + ")",
    RowText(categoryRows) == "Baby 0, Gifts 2, plushies 1, Seasonal 1");
Check("category rows keep their ids", categoryRows.Count == 4 && categoryRows[1].Id == 5 && categoryRows[3].Id == -2);

var subList = new List<SubCategoryModel>
{
    new SubCategoryModel { Id = 9, Name = "Keychains" },
    new SubCategoryModel { Id = -7, Name = "Coasters" },
    new SubCategoryModel { Id = 4, Name = "bunnies" },
};
var subRows = NameListRows.ForSubcategories(subList, nameCache);
Check("subcategory rows: A to Z ignoring capitals, with counts (phone-only ids count)  (got " + RowText(subRows) + ")",
    RowText(subRows) == "bunnies 0, Coasters 1, Keychains 3");

Check("warning: no products", NameListRows.DeleteWarning(false, 8, 0) == "No products use it.");
Check("warning: no products (subcategory)", NameListRows.DeleteWarning(true, 4, 0) == "No products use it.");
Check("warning: category with 12  (got " + NameListRows.DeleteWarning(false, 6, 12) + ")",
    NameListRows.DeleteWarning(false, 6, 12) == "12 products use it. They keep everything else.");
Check("warning: category with 1", NameListRows.DeleteWarning(false, 6, 1) == "1 product uses it. It keeps everything else.");
Check("warning: subcategory on the server with 4  (got " + NameListRows.DeleteWarning(true, 9, 4) + ")",
    NameListRows.DeleteWarning(true, 9, 4) == "This also deletes its 4 products. This can't be undone.");
Check("warning: subcategory on the server with 1", NameListRows.DeleteWarning(true, 9, 1) == "This also deletes its 1 product. This can't be undone.");
Check("warning: phone-only subcategory with 4  (got " + NameListRows.DeleteWarning(true, -7, 4) + ")",
    NameListRows.DeleteWarning(true, -7, 4) == "Its 4 products stay, they just lose the subcategory.");
Check("warning: phone-only subcategory with 1", NameListRows.DeleteWarning(true, -7, 1) == "Its 1 product stays, it just loses the subcategory.");

Check("button: category = Delete", NameListRows.DeleteButtonLabel(false, 6, "Plushies", 12) == "Delete");
Check("button: server subcategory with products names them  (got " + NameListRows.DeleteButtonLabel(true, 9, "Keychains", 4) + ")",
    NameListRows.DeleteButtonLabel(true, 9, "Keychains", 4) == "Delete Keychains and 4 products");
Check("button: server subcategory with 1 product", NameListRows.DeleteButtonLabel(true, 9, "Keychains", 1) == "Delete Keychains and 1 product");
Check("button: empty subcategory = Delete", NameListRows.DeleteButtonLabel(true, 9, "Keychains", 0) == "Delete");
Check("button: phone-only subcategory = Delete", NameListRows.DeleteButtonLabel(true, -7, "Coasters", 4) == "Delete");

// ===== 6 · The DATA-5 sheet's words and the toast after "Change all" =====
// Everyone else already at the new price: NeedChanging is empty, so the page doesn't ask
var allSame = SubcategoryPrices.NeedChanging(new List<ProductDetailResponse> { star }, 6m);
Check("everyone already at $6.00: nothing to change, so no sheet", !SubcategoryPrices.ShouldAsk(5m, 6m, 9, 9, allSame.Count));

Check("sheet text, 3 others  (got " + SubcategoryPrices.SheetText("Keychains", 3, 6m) + ")",
    SubcategoryPrices.SheetText("Keychains", 3, 6m) == "Keychains has 3 other products. Set them all to $6.00?");
Check("sheet text, 1 other  (got " + SubcategoryPrices.SheetText("Keychains", 1, 6.5m) + ")",
    SubcategoryPrices.SheetText("Keychains", 1, 6.5m) == "Keychains has 1 other product. Set it to $6.50 too?");
Check("button counts this one too: 3 others = Change all 4", SubcategoryPrices.ChangeAllLabel(3) == "Change all 4");
Check("button with 1 other = Change both", SubcategoryPrices.ChangeAllLabel(1) == "Change both");
Check("money text $1,234.50", SubcategoryPrices.MoneyText(1234.5m) == "$1,234.50");

Check("toast, all worked  (got " + SubcategoryPrices.DoneMessage("Mini keychain", 6m, 3, 0) + ")",
    SubcategoryPrices.DoneMessage("Mini keychain", 6m, 3, 0) == "Saved 4 products at $6.00.");
Check("toast, some failed  (got " + SubcategoryPrices.DoneMessage("Mini keychain", 6m, 3, 2) + ")",
    SubcategoryPrices.DoneMessage("Mini keychain", 6m, 3, 2) == "Saved Mini keychain. 2 of 3 other prices couldn't be changed.");
Check("toast, the only other one failed  (got " + SubcategoryPrices.DoneMessage("Mini keychain", 6m, 1, 1) + ")",
    SubcategoryPrices.DoneMessage("Mini keychain", 6m, 1, 1) == "Saved Mini keychain. 1 of 1 other price couldn't be changed.");

Console.WriteLine();
Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
