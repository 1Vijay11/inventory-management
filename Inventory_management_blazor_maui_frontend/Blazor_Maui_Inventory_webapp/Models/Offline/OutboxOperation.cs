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

	// ── Market mode (step M9). The numbers are saved in the database, so never renumber them. ──
	StartMarket = 14,          // payload: StartMarketRequest,  EntityId = the (maybe negative) market id
	EndMarket = 15,            // no payload,                   EntityId = the market id
	UpdateMarketNotes = 16,    // payload: SaveNotesRequest,    EntityId = the market id

	CreateExpense = 17,        // payload: CreateExpenseRequest (holds the market id), EntityId = the (maybe negative) expense id
	DeleteExpense = 18,        // no payload,                   EntityId = the expense id

	CreateSale = 19,           // payload: SalePayload (the request + the phone-only line ids), EntityId = the (maybe negative) sale id
	UpdateSale = 20,           // payload: UpdateSaleRequest,   EntityId = the sale id
	DeleteSale = 21,           // no payload,                   EntityId = the sale id
	RemoveSaleItem = 22,       // payload: SaleItemPayload (which line), EntityId = the sale id

	UpdateLayoutProfile = 23,  // DATA-4. payload: UpdateLayoutSettingsRequest (the WHOLE settings), EntityId = the profile id
}