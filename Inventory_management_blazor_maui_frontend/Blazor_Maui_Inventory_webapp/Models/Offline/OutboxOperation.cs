namespace Blazor_Maui_Inventory_webapp.Models.Offline;

// Every kind of change the outbox can hold. We only add values as we build them.
public enum OutboxOperation
{
	ChangeStock = 0,
}