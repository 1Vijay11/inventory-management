using System.Text.Json;
using Blazor_Maui_Inventory_webapp.Models.Markets;
using Blazor_Maui_Inventory_webapp.Models.Offline;
using Blazor_Maui_Inventory_webapp.Models.Products;
using SQLite;

// D15: no cache version bump. This proves an old cache file opens fine with the new classes.
var passed = 0;
var total = 0;
void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
}

var path = args[0];

// Step 1: what the old file has BEFORE the new code touches it
var before = new SQLiteAsyncConnection(path);
var productsBefore = await before.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ProductCacheV2");
var outboxBefore = await before.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM OutboxEntry");
var itemsBefore = await before.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM SaleItemCache");
await before.CloseAsync();
Console.WriteLine($"before: {productsBefore} products, {outboxBefore} outbox rows, {itemsBefore} sale lines");

// Step 2: the same calls LocalDatabaseService makes when the app starts
var db = new SQLiteAsyncConnection(path);
await db.CreateTableAsync<ProductCacheEntry>();
await db.CreateTableAsync<SaleItemCacheEntry>();
await db.CreateTableAsync<OutboxEntry>();
await db.CreateTableAsync<FieldDefinitionCacheEntry>();

// Step 3: the new columns and table exist
async Task<List<string>> ColumnsOf(string table)
{
	var names = new List<string>();
	foreach (var column in db.GetConnection().GetTableInfo(table)) names.Add(column.Name);
	return names;
}
var productColumns = await ColumnsOf("ProductCacheV2");
foreach (var column in new[] { "LowStockLevel", "Cost", "Colour", "Size", "CreatedAt", "CustomValuesJson" })
{
	Check($"ProductCacheV2 has {column}", productColumns.Contains(column));
}
Check("SaleItemCache has UnitCostSnapshot", (await ColumnsOf("SaleItemCache")).Contains("UnitCostSnapshot"));
Check("FieldDefinitionCache table exists", (await ColumnsOf("FieldDefinitionCache")).Count == 9);

// Step 4: nothing was lost, and the old rows read fine with the new class
var products = await db.Table<ProductCacheEntry>().ToListAsync();
Check($"same number of products ({products.Count})", products.Count == productsBefore);
foreach (var product in products)
{
	Check($"product {product.Id} '{product.Name}' readable, new columns empty " +
		$"[cost {product.Cost}, colour '{product.Colour}', custom '{product.CustomValuesJson}']",
		product.Name != "" && product.Cost == null && product.LowStockLevel == null && product.CustomValuesJson == null);
}
var outbox = await db.Table<OutboxEntry>().ToListAsync();
Check($"same number of outbox rows ({outbox.Count})", outbox.Count == outboxBefore);
Check($"same number of sale lines", await db.Table<SaleItemCacheEntry>().CountAsync() == itemsBefore);

// Step 5: a queued product create / edit made by the OLD app still reads with the new request class.
// Show what the new app would send for it, so the new keys can be seen.
var snakeCase = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
foreach (var row in outbox)
{
	Console.WriteLine($"     outbox {row.Id}: {row.Operation} for {row.EntityId}, status {row.Status}");
	if (row.Operation == OutboxOperation.CreateProduct || row.Operation == OutboxOperation.UpdateProduct)
	{
		var request = JsonSerializer.Deserialize<CreateProductRequest>(row.PayloadJson);
		Check($"outbox {row.Id} payload reads with the new class", request is not null);
		Console.WriteLine("     would send: " + JsonSerializer.Serialize(request, snakeCase));
	}
}

// Step 6: the real file has no queued product edit, so try one written the way the OLD app wrote them (no DATA-2 keys)
var oldPayload = "{\"Name\":\"Bunny\",\"Sku\":\"7\",\"Price\":12.5,\"Discontinued\":false,\"Description\":\"\"," +
	"\"patternDescription\":\"\",\"Categories\":[],\"SubCategory\":null}";
var oldRequest = JsonSerializer.Deserialize<CreateProductRequest>(oldPayload)!;
var sent = JsonSerializer.Serialize(oldRequest, snakeCase);
Console.WriteLine("     old-style edit would send: " + sent);
Check("old edit: no created_at and no custom_values sent", !sent.Contains("created_at") && !sent.Contains("custom_values"));

await db.CloseAsync();
Console.WriteLine($"{passed}/{total} passed");
