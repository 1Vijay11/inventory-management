using SQLite;

namespace Blazor_Maui_Inventory_webapp.Models.Offline;

[Table("OutboxEntry")]
public class OutboxEntry
{
	// Auto-numbered, so a bigger Id always means "happened later" (no clock needed).
	[PrimaryKey, AutoIncrement]
	public int Id { get; set; }

	public OutboxOperation Operation { get; set; }    // what kind of change this is
	public int EntityId { get; set; }                 // which product/category it is about (0 if none)
	public string PayloadJson { get; set; } = "";     // the data needed to replay it, as JSON text

	public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
	public string IdempotencyKey { get; set; } = "";  // made once, reused on every retry
	public int AttemptCount { get; set; }             // how many times we've tried to send it
	public string? LastError { get; set; }            // the server's message if it said no
	public DateTime CreatedAt { get; set; }           // for display only, never for ordering
}