using Blazor_Maui_Inventory_webapp.Models.Products;

namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 (HOME-7): the ONE rule for "low on stock" and "out of stock", so the table colours, the "only low stock" filter
// and the stat cards always agree. (The market pages can use it later too.)
//   - out = stock 0
//   - low = 0 < stock <= the low stock level (the product's own level, else the account's default)
//   - no level anywhere = never low (the person didn't ask for warnings)
// A subcategory group row is never low or out: its number is the sum of several products, so colouring it would point at the
// wrong thing. Discontinued products still count here (the table colours them); the stat cards leave them out (plan Q-H1).
public static class StockLevels
{
	// The product's own low stock level, or else the account's default, or else none (null)
	public static int? LevelFor(ProductListItem product, int? accountDefault)
	{
		if (product.LowStockLevel is not null) return product.LowStockLevel;
		return accountDefault;
	}

	public static bool IsOut(ProductListItem product)
	{
		if (product.Type == "subcategory") return false;
		return product.StockQuantity <= 0;
	}

	public static bool IsLow(ProductListItem product, int? accountDefault)
	{
		if (product.Type == "subcategory") return false;

		var level = LevelFor(product, accountDefault);
		if (level is null) return false;

		// 0 is "out", not "low", so a level of 0 means it is never low
		return product.StockQuantity > 0 && product.StockQuantity <= level.Value;
	}
}
