namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// Every kind of change the outbox can hold. We only add values as we build them.
public enum OutboxOperation
{
	ChangeStock = 0,
	CreateProduct= 1,

	UpdateProduct = 2,    // edit product request 

	DeleteProduct = 3,    // delete a product (no payload needed, the product id is the EntityId)

	CreateCategory = 4,       // payload: CreateCategoryRequest, EntityId = the (maybe negative) category id
	RenameCategory = 5,       // payload: CreateCategoryRequest (just the new name)
	DeleteCategory = 6,       // no payload

	CreateSubCategory = 7,    // same three for sub categories
	RenameSubCategory = 8,
	DeleteSubCategory = 9,

	UploadProductImage = 10,   // payload: ProductImagePayload, EntityId = the product id
	RemoveProductImage = 11,   // payload: ProductImagePayload (OldImagePath only)

	AddPattern = 12,           // payload: PatternPayload (a file or a link), EntityId = the product id
	DeletePattern = 13,        // payload: PatternDeletePayload, EntityId = the product id
}