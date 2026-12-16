namespace Blazor_Maui_Inventory_webapp.Services.Home;

// Phase 3.3 Step 5 (HOME-2, HOME-3): the rules behind the two picker sheets on Home.
//   ColumnRows / CardRows -> the rows a sheet lists: the shown ones first (saved order), then the rest (fixed order)
//   TurnOn / TurnOff      -> a new saved list with one key added at the end / taken out
//   Move                  -> a new saved list with one key swapped with its neighbour
//   CanTurnOnMore         -> is there room for one more (stat cards: at most 6)
// Plain C#, no MAUI, so homecheck can test it. Every method returns a NEW list and never changes the one it was given,
// so the page's list only changes once the new one is ready.
//
// Why keys that aren't offered are kept: a column whose field is switched off (or a key from a newer app) has no row in the
// sheet, but it stays in the saved list. Turning the field back on then brings the column back where it was (plan §3 C).
public static class HomePicker
{
	// ═══════════════════════════════════════════════════════════════
	//  The rows a sheet lists
	// ═══════════════════════════════════════════════════════════════

	// The table columns sheet. Name is always first, on and locked (a row needs a name to tap).
	public static List<HomePickerRow> ColumnRows(List<string> savedKeys, List<HomeColumn> offered)
	{
		var choices = new List<HomePickerRow>();
		foreach (var column in offered)
		{
			choices.Add(new HomePickerRow { Key = column.Key, Title = column.Title });
		}
		return BuildRows(savedKeys, choices, "name");
	}

	// The stat cards sheet. No card is locked.
	public static List<HomePickerRow> CardRows(List<string> savedKeys, List<HomeStatCard> offered)
	{
		var choices = new List<HomePickerRow>();
		foreach (var card in offered)
		{
			choices.Add(new HomePickerRow { Key = card.Key, Title = card.Label });
		}
		return BuildRows(savedKeys, choices, "");
	}

	// choices = every offered item in its fixed order (all off for now). lockedKey = "name" for columns, "" for cards.
	private static List<HomePickerRow> BuildRows(List<string> savedKeys, List<HomePickerRow> choices, string lockedKey)
	{
		var rows = new List<HomePickerRow>();

		// 1. The locked one (Name) first, whatever the saved list says
		if (lockedKey != "")
		{
			var locked = FindRow(choices, lockedKey);
			if (locked is not null)
			{
				locked.On = true;
				locked.Locked = true;
				rows.Add(locked);
			}
		}

		// 2. The shown ones, in the saved order. Skipped: a key that isn't offered, a key listed twice.
		foreach (var key in savedKeys)
		{
			if (FindRow(rows, key) is not null) continue;
			var row = FindRow(choices, key);
			if (row is null) continue;
			row.On = true;
			rows.Add(row);
		}

		// 3. The arrows, now that we know which shown one is first and last (the locked one never moves,
		//    and nothing may move above it)
		var firstMovable = -1;
		var lastOn = -1;
		for (var i = 0; i < rows.Count; i++)
		{
			if (rows[i].Locked) continue;
			if (firstMovable == -1) firstMovable = i;
			lastOn = i;
		}
		for (var i = 0; i < rows.Count; i++)
		{
			if (rows[i].Locked) continue;
			rows[i].CanMoveUp = i != firstMovable;
			rows[i].CanMoveDown = i != lastOn;
		}

		// 4. The ones that are off, in the fixed order (no arrows: moving a hidden one would change nothing you can see)
		foreach (var choice in choices)
		{
			if (FindRow(rows, choice.Key) is not null) continue;
			rows.Add(choice);
		}

		return rows;
	}

	// ═══════════════════════════════════════════════════════════════
	//  Changing the saved list
	// ═══════════════════════════════════════════════════════════════

	// A key switched on goes to the end of the shown ones
	public static List<string> TurnOn(List<string> savedKeys, string key)
	{
		var result = new List<string>(savedKeys);
		if (!result.Contains(key)) result.Add(key);
		return result;
	}

	// A key switched off is taken out (every copy). Name can't be turned off.
	public static List<string> TurnOff(List<string> savedKeys, string key)
	{
		var result = new List<string>();
		foreach (var saved in savedKeys)
		{
			if (saved == key && key != "name") continue;
			result.Add(saved);
		}
		return result;
	}

	// Swaps the key with the nearest OFFERED key above it (up = true) or below it. Keys that aren't offered are stepped over
	// and stay where they are. Never swaps with lockedKey ("name" for columns, "" for cards). Nothing to swap with = unchanged.
	public static List<string> Move(List<string> savedKeys, string key, bool up, List<string> offeredKeys, string lockedKey)
	{
		var result = new List<string>(savedKeys);
		if (key == lockedKey) return result;

		var from = result.IndexOf(key);
		if (from == -1) return result;

		var step = up ? -1 : 1;
		var to = from + step;
		while (to >= 0 && to < result.Count)
		{
			var other = result[to];
			if (other == lockedKey) return result;      // nothing goes above Name (or below it, if it was saved later)
			if (offeredKeys.Contains(other)) break;     // found the neighbour you can see
			to += step;                                 // not offered: step over it
		}
		if (to < 0 || to >= result.Count) return result;   // already at the end

		result[from] = result[to];
		result[to] = key;
		return result;
	}

	// Room for one more? (stat cards: HomeStats.MaxCards). Only rows that are offered count, so a saved key from a field
	// that's off doesn't take a place.
	public static bool CanTurnOnMore(List<HomePickerRow> rows, int max)
	{
		var on = 0;
		foreach (var row in rows)
		{
			if (row.On) on++;
		}
		return on < max;
	}

	private static HomePickerRow? FindRow(List<HomePickerRow> rows, string key)
	{
		foreach (var row in rows)
		{
			if (row.Key == key) return row;
		}
		return null;
	}
}
