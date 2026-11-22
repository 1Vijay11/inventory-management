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

			// Stock, create/edit/delete product, and (later) photo and pattern operations are all "about a product".
			_ => OutboxEntityKind.Product,
		};
	}

	// A create is the operation that turns a phone-only (negative) id into a real one.
	public static bool IsCreate(OutboxOperation operation)
	{
		return operation is OutboxOperation.CreateProduct
			or OutboxOperation.CreateCategory
			or OutboxOperation.CreateSubCategory;
	}
}
