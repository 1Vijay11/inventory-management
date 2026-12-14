namespace Blazor_Maui_Inventory_webapp.Services.Toasts;

// Phase 2 (Task 11): short messages at the bottom of the screen ("Product saved", "Bee keychain deleted  Undo").
// Any page calls Show; <ToastHost /> in MainLayout draws them. Replaces MessageBar for new pages.
public interface IToastService
{
	// The toasts on screen now, oldest first
	IReadOnlyList<ToastMessage> Messages { get; }

	// Something changed (a toast came, left or started leaving): ToastHost redraws
	event Action? Changed;

	// True while the pointer is on a toast or the keyboard is in one: the clock stops, so nobody loses a toast they're reading
	bool Paused { get; set; }

	void Show(string text, ToastTone tone);

	// With a button, e.g. Show("Bee keychain deleted", ToastTone.Success, "Undo", UndoDeleteAsync)
	void Show(string text, ToastTone tone, string actionText, Func<Task> onAction);

	// The button on a toast was tapped: run it, then take the toast away
	Task RunActionAsync(ToastMessage toast);

	Task DismissAsync(ToastMessage toast);
}
