using System.Text.Json;
using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class CacheMaintenanceService : ICacheMaintenanceService
{
	private readonly ILocalDatabaseService _localDb;
	private readonly IOutboxService _outbox;
	private readonly Logger _log;

	public event Action? CategoriesChanged;
	public event Action? SubCategoriesChanged;
	public event Action? ProductsChanged;

	public CacheMaintenanceService(ILocalDatabaseService localDb, IOutboxService outbox, LogService logService)
	{
		_localDb = localDb;
		_outbox = outbox;
		_log = logService.GetLogger(nameof(CacheMaintenanceService));
	}

	// ======================================================= categories

	public async Task ReplaceCategoryIdAsync(int oldId, CategoryModel real)
	{
		var connection = await _localDb.GetConnectionAsync();

		// One transaction: the temporary row disappears and the real one appears together (never both, never neither).
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<CategoryCacheEntry>(oldId);
			db.InsertOrReplace(new CategoryCacheEntry { Id = real.Id, Name = real.Name });
		});

		// Product rows keep their categories as JSON text, so swap the entry inside each one.
		await EditProductCategoriesAsync(list =>
		{
			var changed = false;
			for (var i = 0; i < list.Count; i++)
			{
				if (list[i].Id != oldId) continue;
				list[i] = new CategoryModel { Id = real.Id, Name = real.Name };
				changed = true;
			}
			return changed;
		});

		_log.Info("Category {0} is now category {1} (\"{2}\").", oldId, real.Id, real.Name);
		CategoriesChanged?.Invoke();
	}

	public async Task RenameCategoryAsync(int id, string newName)
	{
		var connection = await _localDb.GetConnectionAsync();

		var row = await connection.FindAsync<CategoryCacheEntry>(id);
		var tableChanged = row is not null && row.Name != newName;   // nothing to do (and no redraw) if the name is already right
		if (tableChanged)
		{
			row!.Name = newName;
			await connection.UpdateAsync(row);
		}

		await EditProductCategoriesAsync(list =>
		{
			var changed = false;
			foreach (var category in list.Where(c => c.Id == id && c.Name != newName))
			{
				category.Name = newName;
				changed = true;
			}
			return changed;
		});

		if (tableChanged) CategoriesChanged?.Invoke();
	}

	public async Task RemoveCategoryAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		await connection.DeleteAsync<CategoryCacheEntry>(id);   // delete by primary key (does nothing if missing)

		await EditProductCategoriesAsync(list => list.RemoveAll(c => c.Id == id) > 0);   // RemoveAll returns how many it removed

		_log.Info("Removed category {0} from the cache.", id);
		CategoriesChanged?.Invoke();
	}

	// Runs "edit" on every cached product's category list. "edit" returns true when it changed the list.
	// Only rows that really changed are written back (in one transaction), then ProductsChanged fires once.
	private async Task EditProductCategoriesAsync(Func<List<CategoryModel>, bool> edit)
	{
		var connection = await _localDb.GetConnectionAsync();
		var rows = await connection.Table<ProductCacheEntry>().ToListAsync();
		var changedRows = new List<ProductCacheEntry>();

		foreach (var row in rows)
		{
			var list = JsonSerializer.Deserialize<List<CategoryModel>>(row.CategoriesJson) ?? new();   // JSON text -> list
			if (!edit(list)) continue;

			row.CategoriesJson = JsonSerializer.Serialize(list);   // list -> JSON text again
			changedRows.Add(row);
		}

		if (changedRows.Count == 0) return;

		await connection.RunInTransactionAsync(db =>
		{
			foreach (var row in changedRows) db.Update(row);
		});

		ProductsChanged?.Invoke();
	}

	// ======================================================= sub categories

	public async Task ReplaceSubCategoryIdAsync(int oldId, SubCategoryModel real)
	{
		var connection = await _localDb.GetConnectionAsync();
		var productRows = await connection.Table<ProductCacheEntry>().Where(r => r.SubCategoryId == oldId).ToListAsync();

		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<SubCategoryCacheEntry>(oldId);
			db.InsertOrReplace(new SubCategoryCacheEntry { Id = real.Id, Name = real.Name });

			foreach (var row in productRows)
			{
				row.SubCategoryId = real.Id;       // a product stores its sub category id AND name
				row.SubCategoryName = real.Name;
				db.Update(row);
			}
		});

		_log.Info("Sub category {0} is now sub category {1} (\"{2}\"), {3} product(s) updated.", oldId, real.Id, real.Name, productRows.Count);
		SubCategoriesChanged?.Invoke();
		if (productRows.Count > 0) ProductsChanged?.Invoke();
	}

	public async Task RenameSubCategoryAsync(int id, string newName)
	{
		var connection = await _localDb.GetConnectionAsync();

		var row = await connection.FindAsync<SubCategoryCacheEntry>(id);
		var tableChanged = row is not null && row.Name != newName;
		if (tableChanged)
		{
			row!.Name = newName;
			await connection.UpdateAsync(row);
		}

		var productRows = (await connection.Table<ProductCacheEntry>().Where(r => r.SubCategoryId == id).ToListAsync())
			.Where(r => r.SubCategoryName != newName)   // filtered in C#: in SQL a NULL name would never match "!="
			.ToList();
		if (productRows.Count > 0)
		{
			await connection.RunInTransactionAsync(db =>
			{
				foreach (var product in productRows)
				{
					product.SubCategoryName = newName;
					db.Update(product);
				}
			});
		}

		if (tableChanged) SubCategoriesChanged?.Invoke();
		if (productRows.Count > 0) ProductsChanged?.Invoke();
	}

	public async Task<int> RemoveSubCategoryAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var productRows = await connection.Table<ProductCacheEntry>().Where(r => r.SubCategoryId == id).ToListAsync();

		// The server deletes a sub category's products with it (Django on_delete=CASCADE), so the cache does the same.
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<SubCategoryCacheEntry>(id);
			foreach (var row in productRows) db.Delete<ProductCacheEntry>(row.Id);
		});

		// Anything still queued for those products (stock taps, edits) points at products that are gone now.
		foreach (var row in productRows)
		{
			await _outbox.RemoveProductEntriesAsync(row.Id);
		}

		_log.Info("Removed sub category {0} and {1} product(s) from the cache.", id, productRows.Count);
		SubCategoriesChanged?.Invoke();
		if (productRows.Count > 0) ProductsChanged?.Invoke();
		return productRows.Count;
	}

	public async Task DiscardLocalSubCategoryAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		var productRows = await connection.Table<ProductCacheEntry>().Where(r => r.SubCategoryId == id).ToListAsync();

		// The server never heard of this sub category, so it can't delete anything: products just lose the link.
		await connection.RunInTransactionAsync(db =>
		{
			db.Delete<SubCategoryCacheEntry>(id);
			foreach (var row in productRows)
			{
				row.SubCategoryId = null;
				row.SubCategoryName = null;
				db.Update(row);
			}
		});

		_log.Info("Discarded phone-only sub category {0}, {1} product(s) unlinked.", id, productRows.Count);
		SubCategoriesChanged?.Invoke();
		if (productRows.Count > 0) ProductsChanged?.Invoke();
	}

	public async Task<int> CountProductsInSubCategoryAsync(int id)
	{
		var connection = await _localDb.GetConnectionAsync();
		return await connection.Table<ProductCacheEntry>().Where(r => r.SubCategoryId == id).CountAsync();
	}
}
