using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

// DATA-2: the phone's copy of the account's product field list, one row per field (like LayoutProfileCacheEntry).
// A new table, so no cache version bump: CreateTableAsync just adds it (D15).
[Table("FieldDefinitionCache")]
public class FieldDefinitionCacheEntry
{
	[PrimaryKey]
	public int Id { get; set; }   // always the server's id: fields are only made online (AD-2)
	public string Key { get; set; } = "";
	public string Label { get; set; } = "";
	public string Kind { get; set; } = "";
	public string ChoicesJson { get; set; } = "[]";   // SQLite can't hold a List, so the options are saved as JSON text
	public bool Enabled { get; set; }
	public int Position { get; set; }
	public bool IsBuiltin { get; set; }
	public DateTime UpdatedAt { get; set; }
}
