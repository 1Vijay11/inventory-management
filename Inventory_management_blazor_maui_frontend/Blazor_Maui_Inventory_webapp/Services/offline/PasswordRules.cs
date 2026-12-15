using System.Globalization;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

/// <summary>
/// Phase 3.1 (DS-14): the rules a NEW password must meet, for the green ticks under the password box (Signup, Forgot password).
///
/// These copy the server's rules (inventory/password_rules.py PasswordCharacterRules + the minimum length of 12 in settings.py),
/// in the same order and words as the server's message. Change both together.
///
/// The ticks are only a help while typing: nothing is refused because of them. The server still checks every new password
/// (and also checks things the app can't, like "too like your username"), and its sentence is what the page shows.
/// minitests/p3-1/passwordrulecheck checks this file gives the same answers as the server.
/// </summary>
public static class PasswordRules
{
	public const int MinLength = 12;   // the server's MinimumLengthValidator (A10e)

	// The list the password box shows (TextField LiveRules): each line turns green when its check says yes
	public static readonly List<(string Text, Func<string, bool> Met)> LiveRules = new()
	{
		("At least 12 characters", HasEnoughCharacters),
		("A capital letter", HasCapital),
		("A lowercase letter", HasLowercase),
		("A number", HasNumber),
		("A special character (like ! # or $)", HasSpecial)
	};

	public static bool HasEnoughCharacters(string text)
	{
		// Counted as typed: passwords are never trimmed (a space is part of the password).
		// Count real characters, not text.Length: an emoji is ONE character for the server (Python's len) but TWO in a C#
		// string, so text.Length would give a green tick the server then refuses. EnumerateRunes walks one real character at a time.
		var count = 0;
		foreach (var character in text.EnumerateRunes())
		{
			count++;
		}
		return count >= MinLength;
	}

	public static bool HasCapital(string text)
	{
		foreach (var character in text)
		{
			if (char.IsUpper(character)) return true;
		}
		return false;
	}

	public static bool HasLowercase(string text)
	{
		foreach (var character in text)
		{
			if (char.IsLower(character)) return true;
		}
		return false;
	}

	public static bool HasNumber(string text)
	{
		foreach (var character in text)
		{
			if (IsNumber(character)) return true;
		}
		return false;
	}

	// Special = anything that isn't a letter or a number (! # $ % a space ...), the same as the server
	public static bool HasSpecial(string text)
	{
		foreach (var character in text)
		{
			if (char.IsUpper(character)) continue;
			if (char.IsLower(character)) continue;
			if (IsNumber(character)) continue;
			return true;
		}
		return false;
	}

	// True when every rule is met (every tick green)
	public static bool AllMet(string? password)
	{
		var text = password ?? "";
		foreach (var rule in LiveRules)
		{
			if (!rule.Met(text)) return false;
		}
		return true;
	}

	// The server (Python's isdigit) also counts digits like "²" as numbers; char.IsDigit doesn't. GetDigitValue gives a digit's
	// value (0-9) for both kinds and -1 for anything else, so the app and the server agree.
	private static bool IsNumber(char character)
	{
		return CharUnicodeInfo.GetDigitValue(character) >= 0;
	}
}
