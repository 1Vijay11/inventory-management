namespace Blazor_Maui_Inventory_webapp.Services.Toasts;

// Phase 2 (Task 11): what kind of news a toast brings (it decides the round icon)
public enum ToastTone
{
	Success,    // green tick: "Product saved"
	Problem,    // red: offline, something failed
	Info        // neutral: plain news
}

// One toast on screen
public class ToastMessage
{
	public int Id { get; set; }                     // so the screen can tell two toasts with the same words apart
	public string Text { get; set; } = "";
	public ToastTone Tone { get; set; }
	public string? ActionText { get; set; }         // e.g. "Undo"; empty = no button
	public Func<Task>? OnAction { get; set; }       // what the button does
	public bool Leaving { get; set; }               // playing its short "leave" animation, then removed
	public bool Running { get; set; }               // its button's action is running (a second tap is ignored)
	public bool Paused { get; set; }                // the pointer or the keyboard is on it: its clock stops
	public int ShownMilliseconds { get; set; }      // how long it has been on screen (not counting while paused)
}
