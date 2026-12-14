// Phase 2 branch review: the toast service on its own (no app, no screen). Run: dotnet run
using Blazor_Maui_Inventory_webapp.Services.Toasts;

var passed = 0;
var total = 0;
void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

// 1. Undo tapped twice quickly (the second tap lands while the first is still running): it must run ONCE
{
	var toasts = new ToastService();
	var runs = 0;
	toasts.Show("Bee keychain deleted", ToastTone.Success, "Undo", async () =>
	{
		runs++;
		await Task.Delay(200);   // like a slow network call
	});
	var toast = toasts.Messages[0];
	var first = toasts.RunActionAsync(toast);
	var second = toasts.RunActionAsync(toast);
	await Task.WhenAll(first, second);
	Check($"a double-tapped Undo runs once [{runs} runs]", runs == 1);
}

// 2. An Undo that fails must not crash the page: it says so in a new toast instead
{
	var toasts = new ToastService();
	toasts.Show("Bee keychain deleted", ToastTone.Success, "Undo", () => throw new InvalidOperationException("server said no"));
	Exception? escaped = null;
	try
	{
		await toasts.RunActionAsync(toasts.Messages[0]);
	}
	catch (Exception e)
	{
		escaped = e;
	}
	var problem = false;
	foreach (var message in toasts.Messages)
	{
		if (message.Tone == ToastTone.Problem) problem = true;
	}
	Check($"a failing Undo doesn't throw, and shows a problem toast [threw: {escaped?.Message ?? "no"}, problem toast: {problem}]",
		escaped == null && problem);
}

// 3. Toasts shown from background threads (the sync engine runs on one) while the screen reads the list
{
	var toasts = new ToastService();
	var stop = false;
	Exception? readError = null;
	var reader = Task.Run(() =>
	{
		while (!stop)
		{
			try
			{
				foreach (var message in toasts.Messages)
				{
					_ = message.Text;
				}
			}
			catch (Exception e)
			{
				readError = e;
				return;
			}
		}
	});
	Exception? writeError = null;
	try
	{
		var writers = new List<Task>();
		for (var thread = 0; thread < 8; thread++)
		{
			writers.Add(Task.Run(() =>
			{
				for (var i = 0; i < 300; i++)
				{
					toasts.Show($"Synced {i}", ToastTone.Info);
				}
			}));
		}
		await Task.WhenAll(writers);
	}
	catch (Exception e)
	{
		writeError = e;
	}
	stop = true;
	await reader;
	Check($"showing toasts from 8 threads while the list is read doesn't break [read: {readError?.GetType().Name ?? "ok"}, show: {writeError?.GetType().Name ?? "ok"}]",
		readError == null && writeError == null);
}

// 4. The pointer is on toast A when 3 newer toasts push it out (no "pointer left" ever comes): the others must still hide
{
	var toasts = new ToastService();
	toasts.Show("A", ToastTone.Info);
	toasts.Messages[0].Paused = true;   // what ToastHost does when the pointer enters a toast
	toasts.Show("B", ToastTone.Info);
	toasts.Show("C", ToastTone.Info);
	toasts.Show("D", ToastTone.Info);   // 4 at once: A is pushed out
	await Task.Delay(4800);
	Check($"after a paused toast is pushed out, the rest still hide after 4 s [{toasts.Messages.Count} left]", toasts.Messages.Count == 0);
}

Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
