using System.Numerics;

namespace Blazor_Maui_Inventory_webapp.Services.Products;

// DATA-1 (app v2): everything the app needs to know about SKUs, now that a SKU is optional TEXT ("sku00001", "HAT-3", "0009", "77"
// or nothing). The server only stores and checks them (backend rule): suggesting the next one, sorting and searching all happen here,
// because the app has every product in its cache.
public static class SkuRules
{
	// = FieldLimits.SkuMaxLength (written here too so this file stands on its own; the skucheck mini test links only this file)
	private const int MaxSkuLength = 50;

	// The next SKU to suggest on Add Product.
	// skusNewestFirst: every SKU this account has, the newest product first (ProductService builds that order).
	// The newest product's style is followed: after "sku00001" comes "sku00002", after "0009" comes "0010", after "A-99" comes "A-100".
	public static string SuggestNext(List<string> skusNewestFirst)
	{
		// Step 1: trim each one and drop the empty ones (a product without a SKU says nothing about the style). Order is kept.
		var skus = new List<string>();
		foreach (var sku in skusNewestFirst)
		{
			var clean = (sku ?? "").Trim();
			if (clean != "") skus.Add(clean);
		}
		if (skus.Count == 0) return "1";   // no SKUs yet

		// Step 2: the "pattern" = the newest SKU that has a number in it. None has a number -> "1" (can't be taken: it has a digit).
		string? pattern = null;
		foreach (var sku in skus)
		{
			if (HasDigit(sku))
			{
				pattern = sku;
				break;
			}
		}
		if (pattern is null) return "1";

		// Step 3: split it around its LAST run of digits: "sku00001" -> "sku" + "00001" + "", "A-99-L" -> "A-" + "99" + "-L"
		var lastDigit = pattern.Length - 1;
		while (!IsDigit(pattern[lastDigit])) lastDigit--;
		var firstDigit = lastDigit;
		while (firstDigit > 0 && IsDigit(pattern[firstDigit - 1])) firstDigit--;
		var prefix = pattern.Substring(0, firstDigit);
		var digits = pattern.Substring(firstDigit, lastDigit - firstDigit + 1);
		var suffix = pattern.Substring(lastDigit + 1);

		// Step 4: over ALL SKUs with exactly this prefix and suffix and only digits in between, find the biggest number.
		// BigInteger: a SKU can be up to 50 digits, far too big for int or long.
		var biggest = BigInteger.Zero;
		foreach (var sku in skus)
		{
			if (sku.Length <= prefix.Length + suffix.Length) continue;
			if (!sku.StartsWith(prefix, StringComparison.Ordinal) || !sku.EndsWith(suffix, StringComparison.Ordinal)) continue;

			var middle = sku.Substring(prefix.Length, sku.Length - prefix.Length - suffix.Length);
			if (!AllDigits(middle)) continue;

			var number = BigInteger.Parse(middle);
			if (number > biggest) biggest = number;
		}

		// Step 5 + 6: biggest + 1, padded with zeros to the pattern's length ("0009" + 1 = "0010"; "99" + 1 = "100", it just grows).
		// If that exact text is taken (e.g. by another style), keep counting up. Give up after 1,000 tries (an empty box is fine).
		var taken = new HashSet<string>(skus, StringComparer.Ordinal);
		var next = biggest + 1;
		for (var tries = 0; tries < 1000; tries++)
		{
			var candidate = prefix + next.ToString().PadLeft(digits.Length, '0') + suffix;
			if (candidate.Length > MaxSkuLength) return "";   // review fix: "999...9" + 1 would be 51 characters, which can't be saved
			if (!taken.Contains(candidate)) return candidate;
			next += 1;
		}
		return "";
	}

	// "Natural" order for sorting by SKU: 2 before 10, "sku2" before "sku10", capitals ignored, products with no SKU last.
	// Returns < 0 when a comes first, > 0 when b comes first, 0 when they're equal (like string.Compare).
	public static int Compare(string? a, string? b)
	{
		a ??= "";
		b ??= "";
		if (a == "" && b == "") return 0;
		if (a == "") return 1;    // no SKU -> at the bottom
		if (b == "") return -1;

		// Walk both texts one chunk at a time. A chunk = a run of digits, or a run of anything else.
		var i = 0;
		var j = 0;
		while (i < a.Length && j < b.Length)
		{
			var aIsNumber = IsDigit(a[i]);
			var bIsNumber = IsDigit(b[j]);
			var aChunk = ReadChunk(a, ref i);
			var bChunk = ReadChunk(b, ref j);

			int result;
			if (aIsNumber && bIsNumber)
			{
				result = CompareNumberText(aChunk, bChunk);   // as numbers: "9" == "0009", "2" < "10"
			}
			else if (aIsNumber != bIsNumber)
			{
				result = aIsNumber ? -1 : 1;                   // a number comes before letters
			}
			else
			{
				result = string.Compare(aChunk, bChunk, StringComparison.OrdinalIgnoreCase);
			}

			if (result != 0) return result;   // the first difference decides
		}

		// Review fix: if only ONE text still has chunks left, the one that ran out comes first ("09" before "9a"). Comparing the
		// whole lengths here instead made "09" == "9a" while "9-" < "9a", an order List.Sort can't work with.
		var aHasMore = i < a.Length;
		var bHasMore = j < b.Length;
		if (aHasMore && !bHasMore) return 1;
		if (!aHasMore && bHasMore) return -1;

		// Everything matched ("9" and "0009", "sku2" and "SKU2"): the shorter text first
		return a.Length.CompareTo(b.Length);
	}

	// Search: does this SKU contain what was typed? Capitals ignored ("hat-3" finds "HAT-3").
	// lowerTerm: the search box text, already trimmed and lowercased by the page.
	public static bool Matches(string? sku, string lowerTerm)
	{
		if (string.IsNullOrEmpty(sku)) return false;
		return sku.ToLowerInvariant().Contains(lowerTerm);
	}

	// For messages and log lines: " (SKU HAT-3)", or nothing at all when the product has no SKU.
	public static string ForMessage(string? sku)
	{
		if (string.IsNullOrWhiteSpace(sku)) return "";
		return $" (SKU {sku})";
	}

	// ── small helpers ──

	// Only 0-9 (char.IsDigit would also say yes to other scripts' digits, which BigInteger can't read)
	private static bool IsDigit(char c)
	{
		return c >= '0' && c <= '9';
	}

	private static bool HasDigit(string text)
	{
		foreach (var c in text)
		{
			if (IsDigit(c)) return true;
		}
		return false;
	}

	private static bool AllDigits(string text)
	{
		if (text == "") return false;
		foreach (var c in text)
		{
			if (!IsDigit(c)) return false;
		}
		return true;
	}

	// Reads one chunk starting at position, and moves position to just after it
	private static string ReadChunk(string text, ref int position)
	{
		var start = position;
		var isNumber = IsDigit(text[position]);
		while (position < text.Length && IsDigit(text[position]) == isNumber)
		{
			position++;
		}
		return text.Substring(start, position - start);
	}

	// Two runs of digits compared as numbers, without turning them into numbers (they can be 50 digits long):
	// leading zeros off, then the longer one is bigger, then digit by digit.
	private static int CompareNumberText(string a, string b)
	{
		var aTrimmed = a.TrimStart('0');
		var bTrimmed = b.TrimStart('0');
		if (aTrimmed.Length != bTrimmed.Length) return aTrimmed.Length.CompareTo(bTrimmed.Length);
		return string.CompareOrdinal(aTrimmed, bTrimmed);
	}
}
