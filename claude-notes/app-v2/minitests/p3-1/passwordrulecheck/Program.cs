// Phase 3.1 Step 2: the app's PasswordRules (the green ticks under a new password, DS-14) must agree with the server.
// The "server" column below was copied from server_answers.py's output on 2026-12-15 (min length 12 + PasswordCharacterRules).
// Run: dotnet run      Exit code: 0 all passed, 1 a check failed.
using Blazor_Maui_Inventory_webapp.Services.Offline;

var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
    total++;
    if (ok) passed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
}

// (sample password, what the server says: true = accepted by the length + character rules)
var samples = new List<(string Password, bool Server)>
{
    ("", false),
    ("a", false),
    ("Abcdefgh1!", false),                  // 10 characters: too short
    ("Abcdefghij1!", true),
    ("abcdefghij1!", false),                // no capital
    ("ABCDEFGHIJ1!", false),                // no lowercase
    ("Abcdefghijk!", false),                // no number
    ("Abcdefghijk1", false),                // no special character
    ("Abcdefghij1 ", true),                 // a space counts as special
    ("Ébcdéfghij1!", true),       // accented letters are letters
    ("ÉBCDÉFGHIJ1!", false),      // ... so no lowercase here
    ("Abcdefghij٣!", true),            // an Arabic-Indic three is a number
    ("Abcdefghijk²", false),           // a small raised 2 is a number on the server, so there's no special character
    ("Abcdefghij1²", false),           // same: number yes, special no
    ("Short1!A", false),
    ("Correct-Horse-Battery-9", true),
    ("aaaaaaaaaaaa", false),
    ("AAAAAAAAAAA1", false),
    ("!!!!!!!!!!!!", false),
    ("Pässwörd1234#", true),
    // Review fix: an emoji is ONE character for the server (Python len) but two for C# string.Length
    ("Abcdef1!\U0001F600\U0001F600", false),    // 10 characters for the server: too short
    ("Abcdefgh1!\U0001F600", false),            // 11: still too short
    ("Abcdefghi1!\U0001F600", true),            // 12: enough
};

foreach (var sample in samples)
{
    var app = PasswordRules.AllMet(sample.Password);
    Check($"\"{sample.Password}\": app {(app ? "yes" : "no")}, server {(sample.Server ? "yes" : "no")}", app == sample.Server);
}

// AllMet must be exactly "every tick is green": check it against the list the page shows
foreach (var sample in samples)
{
    var everyTick = true;
    foreach (var rule in PasswordRules.LiveRules)
    {
        if (!rule.Met(sample.Password)) everyTick = false;
    }
    Check($"\"{sample.Password}\": every tick green = AllMet", everyTick == PasswordRules.AllMet(sample.Password));
}

// The ticks the page shows, in the same order and words as the server's message
var texts = new List<string>();
foreach (var rule in PasswordRules.LiveRules)
{
    texts.Add(rule.Text);
}
Check($"5 ticks: {string.Join(" / ", texts)}", texts.Count == 5 && texts[0] == "At least 12 characters"
    && texts[4] == "A special character (like ! # or $)");

// One tick at a time
Check("\"abc\" has a lowercase letter but no capital", PasswordRules.HasLowercase("abc") && !PasswordRules.HasCapital("abc"));
Check("12 characters is enough, 11 isn't", PasswordRules.HasEnoughCharacters("123456789012") && !PasswordRules.HasEnoughCharacters("12345678901"));
Check("null counts as empty (no crash)", !PasswordRules.AllMet(null));

Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;
