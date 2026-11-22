namespace Blazor_Maui_Inventory_webapp.Services.Products;

// Turns the flat list of products from the server/cache into the grouped list the Home page shows.
// This used to be done by Django (build_combined_products); now the app does it itself.
//   - products with no subcategory   -> one "product" row each
//   - products sharing a subcategory -> one "subcategory" group row, with the products as its Children
public static class ProductListBuilder
{
	public static ProductListResponse Build(List<ProductDetailResponse> products)
	{
		var rows = new List<ProductListItem>();

		// 1. Standalone products (no subcategory) go straight in as normal rows.
		foreach (var product in products.Where(p => p.SubCategoryId is null))
		{
			rows.Add(ToListItem(product));
		}

		// 2. Products that DO have a subcategory are grouped together by subcategory id.
		var groups = products
			.Where(p => p.SubCategoryId is not null)
			.GroupBy(p => p.SubCategoryId!.Value);

		foreach (var group in groups)
		{
			var children = group.Select(ToListItem).ToList();

			rows.Add(new ProductListItem
			{
				Id = group.Key,                                   // the SUBCATEGORY id
				Type = "subcategory",
				Name = group.First().SubCategoryName ?? "",
				Sku = children.Min(c => c.Sku),                   // lowest child SKU, same as Django did
				Price = children.Min(c => c.Price),               // cheapest child, same as Django did
				StockQuantity = children.Sum(c => c.StockQuantity),
				TotalValue = children.Sum(c => c.TotalValue),
				Children = children,
			});
		}

		// 3. The three numbers at the top of the Home page.
		//    "Unique items" = every non-discontinued standalone product + one per subcategory group.
		return new ProductListResponse
		{
			Products = rows,
			TotalStockValue = rows.Sum(r => r.TotalValue),
			TotalStockAmount = rows.Sum(r => r.StockQuantity),
			TotalUniqueItems = rows.Count(r => r.Type == "product" && !r.Discontinued)
							 + rows.Count(r => r.Type == "subcategory"),
		};
	}

	// One flat product -> one display row.
	private static ProductListItem ToListItem(ProductDetailResponse product)
	{
		return new ProductListItem
		{
			Id = product.Id,
			Type = "product",
			Name = product.Name,
			Sku = product.Sku,
			Price = product.Price,
			StockQuantity = product.StockQuantity,
			TotalValue = product.Price * product.StockQuantity,
			Discontinued = product.Discontinued,
			Categories = product.Categories.Select(c => c.Name).ToList(),
		};
	}


}
