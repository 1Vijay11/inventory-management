namespace Blazor_Maui_Inventory_webapp.Services.App;

// FIX-1 (Phase 2 Task 14): every sentence the app shows when something goes wrong, in ONE place.
// The list the user approved is claude-notes/app-v2/messages-table.md (2026-12-14). The rule (never-again 1): plain words,
// what happened and what to do next. Never "server", "HTTP", "cache", "sync" or a status number like 404.
// The log file still keeps the numbers (they help find bugs); only what the user SEES comes from here.
// Checked by claude-notes/app-v2/minitests/p2/messagecheck (it links this file, so keep it free of app types).
public static class FriendlyMessages
{
	// ── Section 3: the app's own sentences ──
	public const string CouldNotConnect = "Couldn't connect. Check your internet and try again.";

	// DATA-4 / AD-2: settings that change on every device can't be changed offline. Was in AccountSettingsService + FieldService.
	public const string ChangesOnAllDevicesOffline = "Connect to the internet to change this. It changes it on all your devices.";

	// ── Section 1 + 2: when the API says no ──
	public const string CheckWhatYouEntered = "That didn't work. Check what you entered and try again.";
	public const string SignInAgain = "Please sign in again.";
	public const string NotAllowed = "You can't do that with this account.";
	public const string NotFound = "We couldn't find that. It may have been deleted on another device.";
	public const string ChangedElsewhere = "This was changed on another device. Go back, open it again and retry.";
	public const string TooBig = "That's too big to send. If it's a photo, try a smaller one.";
	public const string UpdateApp = "Please update the app to keep going.";
	public const string TooManyTries = "Too many tries. Please wait a minute and try again.";
	public const string OurSide = "Something went wrong on our side. Please try again in a moment.";
	public const string DidNotGoThrough = "That didn't go through. Please try again.";
	public const string TryAgain = "That didn't work. Please try again.";

	// ── Section 4: the Sync problems page (why a change couldn't be sent yet) ──
	public const string WillRetry = "Couldn't send this yet. It will try again by itself.";
	public const string OurSideWillRetry = "Something went wrong on our side. It will try again by itself.";
	public const string NoConnectionWillRetry = "Couldn't connect. It will send by itself when you're back online.";
	public const string SavedButReplyUnreadable = "This change was saved, but the app couldn't read the reply. Updating the app should fix it.";
	public const string ReplyUnreadableWillRetry = "The reply couldn't be read. It will try again by itself.";
	public const string ProductDeleted = "This product was deleted on another device.";
	public const string CategoryDeleted = "This category was deleted on another device.";
	public const string SubCategoryDeleted = "This subcategory was deleted on another device.";
	public const string MarketDeleted = "This market was deleted on another device.";
	public const string SaleDeleted = "This sale (or its market) was deleted on another device.";
	public const string SomethingDeleted = "This was deleted on another device.";

	// The API's own catch-all sentences. They are plain but say nothing useful, so the table's sentence is shown instead.
	// (inventory/error_views.py and api_exception_handler in the backend.)
	private static readonly string[] ApiGenericSentences =
	{
		"That request couldn't be understood.",
		"That request wasn't valid.",
		"Not found.",
		"Something went wrong on our side. Please try again.",   // the API's own 500 catch-all: ours says "in a moment"
	};

	// The words that must never reach the screen (whole words, any capitals)
	private static readonly string[] BannedWords =
	{
		"server", "servers", "http", "https", "cache", "cached", "sync", "synced", "syncing",
	};

	// What to show when the API answered "no".
	//   status      = the HTTP status number (only used to pick a sentence, never shown)
	//   code        = the API's short word ("throttled", "not_found"...), or null if it sent none
	//   apiSentence = the API's own "error" sentence, or null
	// The order is the table's: 1. the code, 2. the API's own sentence, 3. the kind of answer (status).
	public static string ForReply(int status, string? code, string? apiSentence)
	{
		// The API's sentence, but only if it's safe to show (not empty, no banned word, not a useless catch-all)
		string? usableSentence = null;
		if (!string.IsNullOrWhiteSpace(apiSentence) && !HasBannedWord(apiSentence) && !IsApiGenericSentence(apiSentence))
			usableSentence = apiSentence.Trim();

		// 1. By code
		if (code == "throttled" || code == "locked_out")
		{
			// The API's own sentence says HOW LONG to wait, which is better than ours
			if (usableSentence != null) return usableSentence;
			return TooManyTries;
		}
		if (code == "app_update_required") return UpdateApp;
		if (code == "request_too_big") return TooBig;
		if (code == "request_id_reused" || code == "invalid_request_id") return DidNotGoThrough;
		if (code == "invalid") return CheckWhatYouEntered;

		// "bad_request", "not_found" and "server_error" are special: the API puts them on EVERY 400 / 404 / 5xx with no code of its own,
		// including the useful ones like "A category with this name already exists." or "No Google account is connected."
		// So the API's own sentence still wins (step 2 below), and these codes only give our sentence (step 3, by status)
		// when the API's was missing or one of its catch-alls like "Not found."
		// (You, 2026-12-14: "Couldn't send your sign-in code. Please try again." must show, not "went wrong on our side".)
		// (Ruling 2026-12-14, see decisions-log: the table's own example in section 4 shows that sentence being kept.)

		// 2. The API's own sentence
		if (usableSentence != null) return usableSentence;

		// 3. By the kind of answer
		return ForStatus(status);
	}

	// Section 2: no code and no usable sentence, so pick by the status number
	public static string ForStatus(int status)
	{
		if (status == 400 || status == 422) return CheckWhatYouEntered;
		if (status == 401) return SignInAgain;
		if (status == 403) return NotAllowed;
		if (status == 404) return NotFound;
		if (status == 409) return ChangedElsewhere;
		if (status == 413) return TooBig;
		if (status == 426) return UpdateApp;
		if (status == 429) return TooManyTries;
		if (status >= 500 && status <= 599) return OurSide;
		return TryAgain;
	}

	// "Couldn't load your devices." + why. Used where the app says WHAT failed before the reason.
	public static string WithReason(string whatFailed, int status, string? code, string? apiSentence)
	{
		return whatFailed + " " + ForReply(status, code, apiSentence);
	}

	// Sync problems page: a change the API refused (or kept failing on) -> "Couldn't save this change. <why>"
	public static string CouldNotSaveChange(int status, string? code, string? apiSentence)
	{
		return WithReason("Couldn't save this change.", status, code, apiSentence);
	}

	// True when the sentence has a word the user must never see, or a status number like "HTTP 404" / "error 500".
	// A number only counts right after "http", "error" or "status": "must be 100 characters or fewer" is a limit, not a status.
	public static bool HasBannedWord(string sentence)
	{
		// Cut the sentence into words: anything that isn't a letter or a digit ends a word
		var words = new List<string>();
		var current = "";
		foreach (char c in sentence)
		{
			if (char.IsLetterOrDigit(c))
			{
				current += c;
			}
			else
			{
				if (current != "") words.Add(current);
				current = "";
			}
		}
		if (current != "") words.Add(current);

		var previous = "";   // the word before this one, lower case
		foreach (var word in words)
		{
			var lower = word.ToLowerInvariant();
			foreach (var banned in BannedWords)
			{
				if (lower == banned) return true;
			}

			// A status number: three digits, 100 to 599, right after "error" or "status" ("http" is already banned above)
			bool afterStatusWord = previous == "error" || previous == "status";
			if (afterStatusWord && int.TryParse(word, out int number) && word.Length == 3 && number >= 100 && number <= 599) return true;

			previous = lower;
		}
		return false;
	}

	// Every fixed sentence above, so messagecheck can prove none has a banned word
	public static List<string> AllSentences()
	{
		return new List<string>
		{
			CouldNotConnect, ChangesOnAllDevicesOffline,
			CheckWhatYouEntered, SignInAgain, NotAllowed, NotFound, ChangedElsewhere, TooBig, UpdateApp, TooManyTries,
			OurSide, DidNotGoThrough, TryAgain,
			WillRetry, OurSideWillRetry, NoConnectionWillRetry, SavedButReplyUnreadable, ReplyUnreadableWillRetry,
			ProductDeleted, CategoryDeleted, SubCategoryDeleted, MarketDeleted, SaleDeleted, SomethingDeleted,
		};
	}

	private static bool IsApiGenericSentence(string sentence)
	{
		foreach (var generic in ApiGenericSentences)
		{
			if (sentence.Trim() == generic) return true;
		}
		return false;
	}
}
