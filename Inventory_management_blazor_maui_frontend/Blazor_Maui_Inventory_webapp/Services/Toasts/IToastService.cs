namespace Blazor_Maui_Inventory_webapp.Services.Toasts;

// Phase 2 (Task 11): short messages at the bottom of the screen ("Product saved", "Bee keychain deleted  Undo").
// Any page calls Show; <ToastHost /> in MainLayout draws them. Replaces MessageBar for new pages.
// Safe to call from any thread (the sync engine works in the background).
public interface IToastService
{
	// The toasts on screen now, oldest first (a copy: the list can change while the screen draws it)
	IReadOnlyList<ToastMessage> Messages { get; }

	// Something changed (a toast came, left or started leaving): ToastHost redraws
	event Action? Changed;

	void Show(string text, ToastTone tone);

	// With a button, e.g. Show("Bee keychain deleted", ToastTone.Success, "Undo", UndoDeleteAsync)
	void Show(string text, ToastTone tone, string actionText, Func<Task> onAction);

	// The button on a toast was tapped: run it (once, even if tapped twice), then take the toast away.
	// If it fails, a "Couldn't do that" toast says so instead of the page crashing.
	Task RunActionAsync(ToastMessage toast);

	Task DismissAsync(ToastMessage toast);
}
