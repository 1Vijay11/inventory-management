namespace Blazor_Maui_Inventory_webapp.Models.Offline;

public enum OutboxStatus
{
	Pending = 0,    // waiting to be sent (also used again after a failed network try)
	InFlight = 1,   // being sent right now
	Failed = 2,     // the server said no — needs the user's attention
	Blocked = 3,    // waiting on another failed change (used in later phases)
}