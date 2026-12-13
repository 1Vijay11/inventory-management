namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// Small lookups about an operation, kept in one place so the outbox and the sync engine always agree.
public static class OutboxOperationInfo
{
	// Which kind of entity does this operation belong to? (Its EntityId is an id of THAT kind.)
	public static OutboxEntityKind KindOf(OutboxOperation operation)
	{
		return operation switch
		{
			OutboxOperation.CreateCategory or OutboxOperation.RenameCategory or OutboxOperation.DeleteCategory
				=> OutboxEntityKind.Category,

			OutboxOperation.CreateSubCategory or OutboxOperation.RenameSubCategory or OutboxOperation.DeleteSubCategory
				=> OutboxEntityKind.SubCategory,

			OutboxOperation.StartMarket or OutboxOperation.EndMarket or OutboxOperation.UpdateMarketNotes
				=> OutboxEntityKind.Market,

			OutboxOperation.CreateExpense or OutboxOperation.DeleteExpense
				=> OutboxEntityKind.Expense,

			OutboxOperation.CreateSale or OutboxOperation.UpdateSale or OutboxOperation.DeleteSale or OutboxOperation.RemoveSaleItem
				=> OutboxEntityKind.Sale,

			OutboxOperation.UpdateLayoutProfile => OutboxEntityKind.LayoutProfile,   // DATA-4

			// Stock, create/edit/delete product, photo and pattern operations are all "about a product".
			_ => OutboxEntityKind.Product,
		};
	}

	// A create is the operation that turns a phone-only (negative) id into a real one.
	public static bool IsCreate(OutboxOperation operation)
	{
		return operation is OutboxOperation.CreateProduct
			or OutboxOperation.CreateCategory
			or OutboxOperation.CreateSubCategory
			or OutboxOperation.StartMarket
			or OutboxOperation.CreateExpense
			or OutboxOperation.CreateSale;
	}

	// An operation that REMOVES something. If the server answers 404 ("not found") to one of these,
	// the thing is already gone, which is exactly what we wanted, so the sync engine counts it as done.
	// (A 404 for any OTHER operation means "the thing you're changing was deleted somewhere else" — that
	// needs the user, see SyncEngine.)
	public static bool IsDelete(OutboxOperation operation)
	{
		return operation is OutboxOperation.DeleteProduct
			or OutboxOperation.DeleteCategory
			or OutboxOperation.DeleteSubCategory
			or OutboxOperation.RemoveProductImage
			or OutboxOperation.DeletePattern
			or OutboxOperation.DeleteExpense
			or OutboxOperation.DeleteSale
			or OutboxOperation.RemoveSaleItem;
	}
}
