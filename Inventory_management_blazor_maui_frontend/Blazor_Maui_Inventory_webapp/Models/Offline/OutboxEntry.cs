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

	// True when the server answered 404: the thing this row changes was deleted somewhere else (e.g. on the website).
	// Retrying can never work. Such a row stays Failed, blocks everything that uses the same thing, and on
	// Discard the thing is removed from the phone too. (New column: SQLite adds it to the existing table by itself.)
	public bool IsGoneOnServer { get; set; }
}