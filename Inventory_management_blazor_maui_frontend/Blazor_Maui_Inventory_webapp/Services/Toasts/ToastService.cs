namespace Blazor_Maui_Inventory_webapp.Services.Toasts;

// Phase 2 (Task 11). Each toast counts its own time on screen in small steps, skipping the steps while it's paused (the
// pointer or keyboard is on it), and leaves after 4 s. At most 3 show at once: a 4th pushes the oldest out.
// Safe from any thread: every change to the list happens inside lock (_messages), and Messages hands out a copy.
// (Checked by claude-notes/app-v2/minitests/p2/toastcheck.)
public class ToastService : IToastService
{
	private const int ShowForMilliseconds = 4000;
	private const int StepMilliseconds = 100;       // how often each toast checks its clock
	private const int LeaveMilliseconds = 160;      // the "leave" animation in ToastHost.razor.css (140 ms) plus a little
	private const int MostAtOnce = 3;

	private readonly List<ToastMessage> _messages = new();
	private int _lastId;

	public event Action? Changed;

	public IReadOnlyList<ToastMessage> Messages
	{
		get
		{
			lock (_messages)
			{
				return new List<ToastMessage>(_messages);
			}
		}
	}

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
		ToastMessage? pushedOut = null;
		lock (_messages)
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
						pushedOut = old;
						break;
					}
				}
			}
		}

		if (pushedOut != null)
		{
			_ = DismissAsync(pushedOut);
		}
		Changed?.Invoke();
		_ = HideLaterAsync(toast);   // runs on its own; the toast leaves when its time is up
	}

	// Call only inside lock (_messages)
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
			if (!IsShowing(toast) || toast.Leaving)
			{
				return;   // already gone (Undo, or pushed out)
			}
			if (!toast.Paused)
			{
				toast.ShownMilliseconds += StepMilliseconds;
			}
		}
		await DismissAsync(toast);
	}

	private bool IsShowing(ToastMessage toast)
	{
		lock (_messages)
		{
			return _messages.Contains(toast);
		}
	}

	public async Task RunActionAsync(ToastMessage toast)
	{
		// A second tap while the first is still running (or after it) does nothing: "Undo" must not undo twice
		lock (_messages)
		{
			if (toast.Running || toast.Leaving)
			{
				return;
			}
			toast.Running = true;
		}

		var failed = false;
		try
		{
			if (toast.OnAction != null)
			{
				await toast.OnAction();
			}
		}
		catch (Exception)
		{
			// The page that asked for the toast may be gone by now, so its error can't go back there. Say it here.
			failed = true;
		}

		await DismissAsync(toast);
		if (failed)
		{
			Show("Couldn't do that. Try again.", ToastTone.Problem);
		}
	}

	public async Task DismissAsync(ToastMessage toast)
	{
		lock (_messages)
		{
			if (toast.Leaving || !_messages.Contains(toast))
			{
				return;
			}
			toast.Leaving = true;
		}

		Changed?.Invoke();
		await Task.Delay(LeaveMilliseconds);
		lock (_messages)
		{
			_messages.Remove(toast);
		}
		Changed?.Invoke();
	}
}
