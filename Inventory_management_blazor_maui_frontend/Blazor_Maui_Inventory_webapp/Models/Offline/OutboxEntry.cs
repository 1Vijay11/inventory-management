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

	// F4: how many server errors (500 and above) IN A ROW this row has had. Any other reply sets it back to 0.
	// At 5 the row turns Failed and shows on Sync Issues. Kept apart from AttemptCount, which also counts
	// network failures (those say nothing about the change itself). New column: old rows get 0.
	public int ServerErrorCount { get; set; }

	// F4: after a server error the row waits until this time before it is sent again (30 s, 2 min, 5 min, 15 min).
	// null = no wait, send it whenever its turn comes. Saved in UTC. New column: old rows get null.
	public DateTime? NextAttemptAt { get; set; }

	// B-23 (DATA-1): how many times the server said yes but the app couldn't read its answer. Counted apart from
	// ServerErrorCount, because every non-5xx reply resets that one to 0. At 5 the row turns Failed (Sync Issues).
	public int UnreadableReplyCount { get; set; }
}