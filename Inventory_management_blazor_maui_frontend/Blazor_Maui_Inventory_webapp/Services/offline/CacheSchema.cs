namespace Blazor_Maui_Inventory_webapp.Services.Offline;

/// <summary>
/// AD-5 (app v2, P1-prep Task 2): the "shape number" of the phone's cache file.
///
/// Why it exists: sqlite-net's CreateTableAsync can ADD a new column to an old table, but it can never change a column's type.
/// Example (DATA-1): the SKU column holds whole numbers today. If the app simply started saving text like "0009" into it,
/// SQLite would quietly turn it into the number 9. So when the cache's shape changes in a way sqlite-net can't handle, we raise
/// CurrentVersion by 1, and every cache file with a smaller number is rebuilt from the server the next time it opens.
///
/// SQLite keeps this number INSIDE each cache file ("PRAGMA user_version"), so every user's file is checked on its own.
///
/// ⚠ The rule changes at the first public release:
///   - BEFORE release (now): a rebuild may drop unsent changes (the outbox). The user allowed wiping local data (Q28).
///   - AFTER release: an upgrade must KEEP the outbox (convert its rows if needed). Never drop someone's unsent sales.
/// </summary>
public static class CacheSchema
{
	// 1 = the first numbered version (P1-prep). Files made before this have the number 0, so they are rebuilt once.
	// DATA-1 raises it to 2 (SKU becomes text).
	public const int CurrentVersion = 2;   // 2 = DATA-1: SKU columns became text ("0009" must not turn into 9)

	// Every table LocalDatabaseService creates. A rebuild drops all of them; CreateTableAsync then makes them again, empty,
	// and the normal cache-first reads fill them from the server. Add a new table's name here when you add the table.
	public static readonly string[] CacheTableNames =
	{
		"ProductCacheV2",
		"CategoryCache",
		"SubCategoryCache",
		"OutboxEntry",
		"MarketCache",
		"SaleCache",
		"SaleItemCache",
		"StockSnapshotCache",
		"MarketExpenseCache",
		"CartLine",
		"AccountSettingsCache",      // DATA-4 (new tables only, so no version bump: CreateTableAsync just adds them)
		"BusinessProfileCache",
		"LayoutProfileCache",
		"FieldDefinitionCache",      // DATA-2 (a new table + new nullable columns, so no version bump either: D15)
	};
}
