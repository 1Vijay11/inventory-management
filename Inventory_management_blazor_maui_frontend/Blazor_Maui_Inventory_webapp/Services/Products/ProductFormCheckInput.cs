using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4: what ProductFormChecks needs besides the typed values. The page fills it in when it loads.
public class ProductFormCheckInput
{
	// The form as it is drawn (ProductFormLayout.Sections): only boxes that are shown get checked
	public List<ProductFormSection> Sections { get; set; } = new();

	// The account's product fields (to know each More fields box's kind and label)
	public List<FieldDefinitionModel> Fields { get; set; } = new();

	// SKUs other products already use (exact text, like the server). Edit leaves the product's own SKU out.
	public HashSet<string> TakenSkus { get; set; } = new(StringComparer.Ordinal);

	// The next free SKU, named in the "already taken" sentence
	public string SuggestedSku { get; set; } = "";

	// The product's own field values when the page opened ({} on Add). An unchanged one is never a problem.
	public Dictionary<string, string> LoadedCustomValues { get; set; } = new();
}
