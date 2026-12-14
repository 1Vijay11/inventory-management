// Phase 2 Task 14 (FIX-1): every row of messages-table.md gives its sentence, and no sentence the user can see
// has a banned word ("server", "HTTP", "cache", "sync", or a status number like 404). Run: dotnet run
using Blazor_Maui_Inventory_webapp.Services.App;

var passed = 0;
var total = 0;
void Check(string name, string got, string expected)
{
	total++;
	bool ok = got == expected;
	if (ok) passed++;
	Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}" + (ok ? "" : $"\n     got:      {got}\n     expected: {expected}"));
}
void CheckTrue(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

const string CheckEntered = "That didn't work. Check what you entered and try again.";
const string NotFound = "We couldn't find that. It may have been deleted on another device.";
const string OurSide = "Something went wrong on our side. Please try again in a moment.";
const string TooBig = "That's too big to send. If it's a photo, try a smaller one.";
const string UpdateApp = "Please update the app to keep going.";
const string TooMany = "Too many tries. Please wait a minute and try again.";

// ── Section 1: by code ──
const string WaitTwo = "Too many attempts. Please wait 2 minutes and try again.";
const string LockedOut = "Too many wrong passwords. For your security, please wait 15 minutes and try again.";
Check("throttled -> the API's own sentence", FriendlyMessages.ForReply(429, "throttled", WaitTwo), WaitTwo);
Check("throttled, no sentence -> the 429 sentence", FriendlyMessages.ForReply(429, "throttled", null), TooMany);
Check("locked_out -> the API's own sentence", FriendlyMessages.ForReply(403, "locked_out", LockedOut), LockedOut);
Check("app_update_required", FriendlyMessages.ForReply(426, "app_update_required", "Please update the app."), UpdateApp);
Check("request_too_big", FriendlyMessages.ForReply(400, "request_too_big", "That request is too big."), TooBig);
Check("not_found", FriendlyMessages.ForReply(404, "not_found", "Not found."), NotFound);
Check("server_error", FriendlyMessages.ForReply(500, "server_error", "Something went wrong on our side. Please try again."), OurSide);
// You (2026-12-14): when the sign-in code email fails, the API's own sentence wins over "Something went wrong on our side"
const string CodeNotSent = "Couldn't send your sign-in code. Please try again.";
Check("server_error with a real sentence -> that sentence", FriendlyMessages.ForReply(503, "server_error", CodeNotSent), CodeNotSent);
Check("request_id_reused", FriendlyMessages.ForReply(409, "request_id_reused", "This request id was already used for something else."),
	"That didn't go through. Please try again.");
Check("invalid_request_id", FriendlyMessages.ForReply(400, "invalid_request_id", "This request id isn't valid."),
	"That didn't go through. Please try again.");
Check("invalid", FriendlyMessages.ForReply(400, "invalid", "That request wasn't valid."), CheckEntered);
Check("bad_request with the API's generic sentence", FriendlyMessages.ForReply(400, "bad_request", "That request couldn't be understood."), CheckEntered);

// The API adds "bad_request" to EVERY 400 it sends, so a 400 with its own real sentence must keep that sentence
const string NameTaken = "A category with this name already exists.";
Check("bad_request with a real sentence -> that sentence", FriendlyMessages.ForReply(400, "bad_request", NameTaken), NameTaken);

// Review (2026-12-14): the API also stamps "not_found" on EVERY 404, so a 404 with a real sentence keeps it too
const string NoGoogle = "No Google account is connected.";
Check("not_found with a real sentence -> that sentence", FriendlyMessages.ForReply(404, "not_found", NoGoogle), NoGoogle);
// Review: a limit like 100 is not a status number, so the API's sentence must be kept
const string NameLimit = "Category name must be 100 characters or fewer.";
Check("a sentence with a limit number is kept", FriendlyMessages.ForReply(400, "bad_request", NameLimit), NameLimit);
const string WholeNumber = "Columns must be a whole number from 10 to 500.";
Check("a sentence with a range up to 500 is kept", FriendlyMessages.ForReply(400, "bad_request", WholeNumber), WholeNumber);

// ── Section 1 step 2: no code, the API's own sentence ──
Check("no code, the API's sentence", FriendlyMessages.ForReply(400, null, NameTaken), NameTaken);
Check("an API sentence with a banned word is not shown", FriendlyMessages.ForReply(400, null, "The server couldn't do that."), CheckEntered);
Check("an API sentence with a status number is not shown", FriendlyMessages.ForReply(500, "error", "Error 502 upstream."), OurSide);
Check("an empty API sentence is not shown", FriendlyMessages.ForReply(403, null, "  "), "You can't do that with this account.");

// ── Section 2: by status ──
Check("400", FriendlyMessages.ForReply(400, null, null), CheckEntered);
Check("422", FriendlyMessages.ForReply(422, null, null), CheckEntered);
Check("401", FriendlyMessages.ForReply(401, null, null), "Please sign in again.");
Check("403", FriendlyMessages.ForReply(403, null, null), "You can't do that with this account.");
Check("404", FriendlyMessages.ForReply(404, null, null), NotFound);
Check("409", FriendlyMessages.ForReply(409, null, null), "This was changed on another device. Go back, open it again and retry.");
Check("413", FriendlyMessages.ForReply(413, null, null), TooBig);
Check("426", FriendlyMessages.ForReply(426, null, null), UpdateApp);
Check("429", FriendlyMessages.ForReply(429, null, null), TooMany);
Check("500", FriendlyMessages.ForReply(500, null, null), OurSide);
Check("503", FriendlyMessages.ForReply(503, null, null), OurSide);
Check("599", FriendlyMessages.ForReply(599, null, null), OurSide);
Check("418 (anything else)", FriendlyMessages.ForReply(418, null, null), "That didn't work. Please try again.");
Check("unknown code + 500 -> the generic sentence", FriendlyMessages.ForReply(500, "made_up_code", null), OurSide);

// ── Section 3 + 4: the app's own sentences ──
Check("CouldNotConnect", FriendlyMessages.CouldNotConnect, "Couldn't connect. Check your internet and try again.");
Check("ChangesOnAllDevicesOffline", FriendlyMessages.ChangesOnAllDevicesOffline,
	"Connect to the internet to change this. It changes it on all your devices.");
Check("Sync problems: will retry", FriendlyMessages.WillRetry, "Couldn't send this yet. It will try again by itself.");
Check("Sync problems: our side", FriendlyMessages.OurSideWillRetry, "Something went wrong on our side. It will try again by itself.");
Check("Sync problems: no connection", FriendlyMessages.NoConnectionWillRetry, "Couldn't connect. It will send by itself when you're back online.");
Check("Sync problems: couldn't save + reason", FriendlyMessages.CouldNotSaveChange(400, null, NameTaken), "Couldn't save this change. " + NameTaken);

// ── No banned word in ANY sentence FriendlyMessages can give ──
foreach (var sentence in FriendlyMessages.AllSentences())
	CheckTrue($"no banned word: \"{sentence}\"", !FriendlyMessages.HasBannedWord(sentence));
CheckTrue("HasBannedWord finds \"Server\"", FriendlyMessages.HasBannedWord("Server error."));
CheckTrue("HasBannedWord finds \"HTTP\"", FriendlyMessages.HasBannedWord("Failed (HTTP 500)."));
CheckTrue("HasBannedWord finds \"404\"", FriendlyMessages.HasBannedWord("Error 404."));
CheckTrue("HasBannedWord finds \"synced\"", FriendlyMessages.HasBannedWord("Not synced yet."));
CheckTrue("HasBannedWord leaves \"2 minutes\" alone", !FriendlyMessages.HasBannedWord(WaitTwo));

// ── The app's code: no sentence left over with a banned word ──
// A "sentence" = a text in quotes with a space that ends in . ? or ! (so routes, keys and file names are skipped).
// Comments and log lines are skipped: the log keeps the numbers on purpose (table section 5).
var appFolder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
	"../../../../../../../../Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp"));
var leftovers = new List<string>();
foreach (var folder in new[] { "Services", "Components" })
{
	foreach (var file in Directory.GetFiles(Path.Combine(appFolder, folder), "*.*", SearchOption.AllDirectories))
	{
		if (!file.EndsWith(".cs") && !file.EndsWith(".razor")) continue;
		var lines = File.ReadAllLines(file);
		for (int i = 0; i < lines.Length; i++)
		{
			var line = lines[i].Trim();
			if (line.StartsWith("//") || line.StartsWith("@*") || line.StartsWith("*") || line.StartsWith("<!--")) continue;
			// "HTTP {" is checked on log lines too: the log says "status 500" now (table section 5)
			if (line.Contains("HTTP {")) leftovers.Add($"{Path.GetFileName(file)}:{i + 1} HTTP {{");
			if (line.Contains("_log")) continue;

			// Walk the line and pull out each "..." text
			var parts = line.Split('"');
			for (int p = 1; p < parts.Length; p += 2)
			{
				var text = parts[p].Replace("\\n", " ").Trim();   // "...can't be sold.\n\n" counts as a sentence too
				bool looksLikeSentence = text.Contains(' ') && (text.EndsWith(".") || text.EndsWith("?") || text.EndsWith("!"));
				if (text.Contains("{0}")) looksLikeSentence = false;     // a log line carried onto a second line
				if (text.Contains("://")) looksLikeSentence = false;     // "Link must start with http:// or https://." is about links
				if (looksLikeSentence && FriendlyMessages.HasBannedWord(text))
					leftovers.Add($"{Path.GetFileName(file)}:{i + 1} \"{text}\"");
			}
		}
	}
}
foreach (var leftover in leftovers) Console.WriteLine("     left over: " + leftover);
CheckTrue($"no technical sentence left in Services/ or Components/ [{leftovers.Count} found]", leftovers.Count == 0);

Console.WriteLine($"{passed}/{total} passed");
