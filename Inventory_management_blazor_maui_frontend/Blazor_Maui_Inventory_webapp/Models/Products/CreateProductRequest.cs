using System.Text.Json.Serialization;

namespace Blazor_Maui_Inventory_webapp.Models.Products;

public class CreateProductRequest
{
	public string Name { get; set; } = "";
	public string Sku { get; set; } = "";   // DATA-1: optional text ("" = no SKU)
	public decimal Price { get; set; }
	// F3a-2: null = "the user didn't change the stock". Then the key is left out of the JSON completely
	// (WhenWritingNull), and the server leaves the stock alone. Why: an edit queued on this phone must not
	// overwrite sales made on another phone in the meantime. Add Product always fills it in.
	// (Leave the key out, don't send null: the server answers 400 to "stock_quantity": null.)
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public int? StockQuantity { get; set; }
	public bool Discontinued { get; set; }
	public string? Description { get; set; }

	// snake_case like everything else — override the naming policy just for this one.
	[JsonPropertyName("patternDescription")]
	public string? PatternDescription { get; set; } = "";

	public List<int> Categories { get; set; } = new();
	public int? SubCategory { get; set; }

	// DATA-2: the built-in suggested fields. Always sent: null / "" clears the value (like the description).
	public int? LowStockLevel { get; set; }
	public decimal? Cost { get; set; }
	public string Colour { get; set; } = "";
	public string Size { get; set; } = "";

	// DATA-2: when the product was made. Add Product only (ProductService fills it in); an edit leaves it null, so the key
	// is left out and the server never changes it.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public DateTime? CreatedAt { get; set; }

	// DATA-2 (D6): ONLY the custom values the person changed, keyed by field id: {"18": "5"}. "" = remove that value.
	// The server mixes them into what it has, so an edit made offline can't wipe a value changed on another phone.
	// null (nothing changed) = the key is left out.
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Dictionary<string, string>? CustomValues { get; set; }
}
