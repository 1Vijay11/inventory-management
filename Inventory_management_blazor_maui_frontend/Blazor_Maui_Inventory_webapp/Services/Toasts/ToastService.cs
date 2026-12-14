namespace Blazor_Maui_Inventory_webapp.Services.Toasts;

// Phase 2 (Task 11). Each toast counts its own time on screen in small steps, skipping the steps while Paused, and leaves
// after 4 s. At most 3 show at once: a 4th pushes the oldest out.
public class ToastService : IToastService
{
	private const int ShowForMilliseconds = 4000;
	private const int StepMilliseconds = 100;       // how often each toast checks its clock
	private const int LeaveMilliseconds = 160;      // the "leave" animation in ToastHost.razor.css (140 ms) plus a little
	private const int MostAtOnce = 3;

	private readonly List<ToastMessage> _messages = new();
	private int _lastId;

	public IReadOnlyList<ToastMessage> Messages => _messages;
	public event Action? Changed;
	public bool Paused { get; set; }

	public void Show(string text, ToastTone tone)
	{
		Add(new ToastMessage { Text = text, Tone = tone });
	}

	public void Show(string text, ToastTone tone, string actionText, Func<Task> onAction)
	{
		Add(new ToastMessage { Text = text, Tone = tone, ActionText = actionText, OnAction = onAction });
	}

	private void Add(ToastMessage toast)
	{
		_lastId++;
		toast.Id = _lastId;
		_messages.Add(toast);

		// too many: the oldest one that isn't already leaving goes
		if (CountNotLeaving() > MostAtOnce)
		{
			foreach (var old in _messages)
			{
				if (!old.Leaving)
				{
					_ = DismissAsync(old);
					break;
				}
			}
		}

		Changed?.Invoke();
		_ = HideLaterAsync(toast);   // runs on its own; the toast leaves when its time is up
	}

	private int CountNotLeaving()
	{
		var count = 0;
		foreach (var toast in _messages)
		{
			if (!toast.Leaving) count++;
		}
		return count;
	}

	private async Task HideLaterAsync(ToastMessage toast)
	{
		while (toast.ShownMilliseconds < ShowForMilliseconds)
		{
			await Task.Delay(StepMilliseconds);
			if (!_messages.Contains(toast) || toast.Leaving)
			{
				return;   // already gone (Undo, or pushed out)
			}
			if (!Paused)
			{
				toast.ShownMilliseconds += StepMilliseconds;
			}
		}
		await DismissAsync(toast);
	}

	public async Task RunActionAsync(ToastMessage toast)
	{
		if (toast.OnAction != null)
		{
			await toast.OnAction();
		}
		Paused = false;   // the pointer was on the toast that is now going
		await DismissAsync(toast);
	}

	public async Task DismissAsync(ToastMessage toast)
	{
		if (toast.Leaving || !_messages.Contains(toast))
		{
			return;
		}

		toast.Leaving = true;
		Changed?.Invoke();
		await Task.Delay(LeaveMilliseconds);
		_messages.Remove(toast);
		Changed?.Invoke();
	}
}
