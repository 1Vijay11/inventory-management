using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

// One row = one REAL product, with everything the list AND the edit page need.
// (The old version of this table mixed products and subcategory summary rows —
// now subcategory groups are rebuilt from these rows by ProductListBuilder instead.)
//
// The table name ends in V2 on purpose: the old ProductCache table had a different shape,
// and SQLite can't change a primary key in place. LocalDatabaseService drops the old tables.
[Table("ProductCacheV2")]
public class ProductCacheEntry
{
	// This is Django's product id, copied as-is. No AutoIncrement — we never make our own ids.
	[PrimaryKey]
	public int Id { get; set; }

	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public string Name { get; set; } = "";
	public decimal Price { get; set; }
	public int StockQuantity { get; set; }
	public bool Discontinued { get; set; }

	// Which subcategory this product belongs to (null = standalone product).
	public int? SubCategoryId { get; set; }
	public string? SubCategoryName { get; set; }

	// The edit page fields.
	public string? Image { get; set; }
	public string? Description { get; set; }
	public string? PatternDescription { get; set; }

	// SQLite columns can't hold a List<...>, so these two lists are saved as JSON text
	// and turned back into lists when we read the row.
	public string CategoriesJson { get; set; } = "[]";
	public string PatternsJson { get; set; } = "[]";

	// DATA-2: the built-in suggested fields, and the custom field values as JSON text ({"17": "Chunky"}).
	// New columns: sqlite-net adds them to an old cache file, and old rows read null here (ToDetailResponse turns that into
	// "" / {}), which is what the server has for those products anyway (D15: no cache rebuild).
	public int? LowStockLevel { get; set; }
	public decimal? Cost { get; set; }
	public string? Colour { get; set; }
	public string? Size { get; set; }
	public DateTime? CreatedAt { get; set; }
	public string? CustomValuesJson { get; set; }

	// TotalValue is NOT stored — it is always Price * StockQuantity, so we work it out on read.
}
