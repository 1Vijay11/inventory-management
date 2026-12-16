using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// P3-4, DATA-5: "editing a subcategory's price offers to change all its products' prices".
// A subcategory has no price of its own (the server works it out as its cheapest product), so the place you change it is
// Edit Product on one of its products. When you save a NEW price there, the page asks whether the other products in the
// same subcategory should get it too. "Change all" sends each of them a normal product update (UpdateProductAsync), so the
// outbox, offline and the phone-only id swap work exactly as for any edit. No new server endpoint (working rules §4).
// Everything here reads the phone's cache, so it works offline.
// Checked by claude-notes/app-v2/minitests/p3-4/productformcheck.
public static class SubcategoryPrices
{
	// The other products in the same subcategory (not the product being edited). Empty when it has no subcategory.
	// Products with a phone-only (negative) id count too: they're real products, just not sent yet.
	public static List<ProductDetailResponse> OthersInSubcategory(int productId, int? subCategoryId, List<ProductDetailResponse> cached)
	{
		var others = new List<ProductDetailResponse>();
		if (subCategoryId is null) return others;

		foreach (var product in cached)
		{
			if (product.Id == productId) continue;
			if (product.SubCategoryId != subCategoryId) continue;
			others.Add(product);
		}
		return others;
	}

	// Ask only when ALL of these are true:
	//   1. the price really changed;
	//   2. the product stays in the SAME subcategory (moving it into / out of one isn't "changing that subcategory's price");
	//   3. there is at least one other product in it.
	public static bool ShouldAsk(decimal oldPrice, decimal newPrice, int? oldSubCategoryId, int? newSubCategoryId, int othersCount)
	{
		if (oldPrice == newPrice) return false;
		if (oldSubCategoryId is null) return false;
		if (oldSubCategoryId != newSubCategoryId) return false;
		if (othersCount == 0) return false;
		return true;
	}

	// The ones that would actually change: a product already at the new price isn't sent again. The sheet lists these.
	public static List<ProductDetailResponse> NeedChanging(List<ProductDetailResponse> others, decimal newPrice)
	{
		var result = new List<ProductDetailResponse>();
		foreach (var product in others)
		{
			if (product.Price != newPrice) result.Add(product);
		}
		return result;
	}

	// The update for one other product: everything copied from the cache, ONLY the price new. Filled the same way Edit
	// Product fills its request, with three things left out on purpose:
	//   StockQuantity null: the server leaves the stock alone, so sales made on another phone aren't undone (F3a-2)
	//   CustomValues null:  your own fields count as unchanged (D6)
	//   CreatedAt null:     an edit never changes when the product was made
	// Known limit: the cached name, description, categories... are sent back. If another device changed one of them a moment
	// ago and this phone hasn't heard yet, that change is overwritten (the same as editing the products one by one here).
	public static CreateProductRequest PriceOnlyRequest(ProductDetailResponse product, decimal newPrice)
	{
		var categoryIds = new List<int>();
		foreach (var category in product.Categories)
		{
			categoryIds.Add(category.Id);
		}

		return new CreateProductRequest
		{
			Name = product.Name,
			Sku = product.Sku,
			Price = newPrice,
			StockQuantity = null,
			Discontinued = product.Discontinued,
			Description = product.Description ?? "",
			PatternDescription = product.PatternDescription ?? "",
			Categories = categoryIds,
			SubCategory = product.SubCategoryId,
			LowStockLevel = product.LowStockLevel,
			Cost = product.Cost,
			Colour = product.Colour,
			Size = product.Size,
			CustomValues = null,
			CreatedAt = null,
		};
	}
}
