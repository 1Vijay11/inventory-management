namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: everything typed or picked in the Add / Edit Product form. The page owns one of these and hands it to ProductForm,
// which changes it as you type. On Save the page checks it (ProductFormChecks) and turns it into a request.
// Price and quantity are kept as TEXT, exactly as typed: the boxes are text boxes (a browser number box changes its value
// when the mouse wheel scrolls over it), so "abc" must be kept to be able to say what's wrong with it.
public class ProductFormValues
{
	public string Name { get; set; } = "";
	public string Sku { get; set; } = "";             // DATA-1: optional, "" = no SKU
	public string PriceText { get; set; } = "";
	public string StockText { get; set; } = "";       // "" counts as 0, like before
	public bool Discontinued { get; set; }
	public string Description { get; set; } = "";
	public string PatternNotes { get; set; } = "";    // the Notes box of the patterns panel (the product's patternDescription)

	public List<int> CategoryIds { get; set; } = new();
	public string SubCategoryId { get; set; } = "";   // "" = no subcategory (the Select works in text)

	// DATA-2: the More fields boxes, keyed by ProductFormFields.ValueKey ("cost", "17"), always as text
	public Dictionary<string, string> FieldValues { get; set; } = new();
}
