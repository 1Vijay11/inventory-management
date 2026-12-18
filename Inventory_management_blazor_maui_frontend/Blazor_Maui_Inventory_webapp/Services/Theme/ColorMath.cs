using System.Globalization;

namespace Blazor_Maui_Inventory_webapp.Services.Theme;

// Phase 2 (design system): the small bit of colour maths the theme needs. No library: it's only a few formulas.
//
// Colours are kept as (R, G, B) with each part from 0 to 1 (not 0 to 255), because the formulas below are written that way.
// HSL = hue (0-360 degrees round the colour wheel), saturation (0-1, grey to vivid) and lightness (0 black - 1 white).
// We use HSL to make a colour lighter or darker while it stays "the same colour".
// The minitest claude-notes/app-v2/minitests/p2/themecheck checks all of this.
public static class ColorMath
{
	/// <summary>
	/// Reads "#RRGGBB" or the short "#RGB" (any case). Anything else ("blue", "", null, "E8927C" without #) is refused,
	/// so a broken saved colour can never break the theme: the caller falls back to the default.
	/// </summary>
	public static bool TryParseHex(string? text, out (double R, double G, double B) rgb)
	{
		rgb = (0, 0, 0);
		if (text == null) return false;
		var value = text.Trim();
		if (!value.StartsWith("#")) return false;

		var digits = value.Substring(1);
		if (digits.Length == 3)
		{
			// "#ABC" means "#AABBCC": each digit is doubled
			digits = new string(new[] { digits[0], digits[0], digits[1], digits[1], digits[2], digits[2] });
		}
		if (digits.Length != 6) return false;
		// every character must be 0-9 or A-F (int.TryParse would also let a space through: "#AB CDE")
		foreach (var character in digits)
		{
			if (!Uri.IsHexDigit(character)) return false;
		}

		if (!int.TryParse(digits.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red)) return false;
		if (!int.TryParse(digits.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green)) return false;
		if (!int.TryParse(digits.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue)) return false;

		rgb = (red / 255.0, green / 255.0, blue / 255.0);
		return true;
	}

	/// <summary>Writes a colour as "#RRGGBB" in capitals (the form CSS and the server both accept).</summary>
	public static string ToHex((double R, double G, double B) rgb)
	{
		return "#" + ToByte(rgb.R).ToString("X2") + ToByte(rgb.G).ToString("X2") + ToByte(rgb.B).ToString("X2");
	}

	// 0-1 -> 0-255, rounded, and kept inside the range (maths can wander a tiny bit past 0 or 1)
	private static int ToByte(double part)
	{
		var value = (int)Math.Round(part * 255.0);
		if (value < 0) return 0;
		if (value > 255) return 255;
		return value;
	}

	/// <summary>RGB -> HSL (hue 0-360, saturation 0-1, lightness 0-1). The standard formula.</summary>
	public static (double H, double S, double L) ToHsl((double R, double G, double B) rgb)
	{
		var max = Math.Max(rgb.R, Math.Max(rgb.G, rgb.B));
		var min = Math.Min(rgb.R, Math.Min(rgb.G, rgb.B));
		var lightness = (max + min) / 2.0;

		// a grey: no hue, no saturation
		if (max - min < 0.0000001) return (0, 0, lightness);

		var spread = max - min;
		var saturation = lightness > 0.5 ? spread / (2.0 - max - min) : spread / (max + min);

		// the hue depends on which of red, green, blue is strongest
		double hue;
		if (max == rgb.R)
		{
			hue = (rgb.G - rgb.B) / spread;
			if (rgb.G < rgb.B) hue += 6;
		}
		else if (max == rgb.G)
		{
			hue = (rgb.B - rgb.R) / spread + 2;
		}
		else
		{
			hue = (rgb.R - rgb.G) / spread + 4;
		}
		return (hue * 60.0, saturation, lightness);
	}

	/// <summary>HSL -> RGB. Hue may be outside 0-360 (it wraps round); saturation and lightness are kept inside 0-1.</summary>
	public static (double R, double G, double B) FromHsl((double H, double S, double L) hsl)
	{
		var hue = hsl.H % 360.0;
		if (hue < 0) hue += 360.0;
		var saturation = Clamp(hsl.S);
		var lightness = Clamp(hsl.L);

		if (saturation < 0.0000001) return (lightness, lightness, lightness);

		var upper = lightness < 0.5 ? lightness * (1 + saturation) : lightness + saturation - lightness * saturation;
		var lower = 2 * lightness - upper;
		var hueAsFraction = hue / 360.0;
		return (HueToPart(lower, upper, hueAsFraction + 1.0 / 3.0),
			HueToPart(lower, upper, hueAsFraction),
			HueToPart(lower, upper, hueAsFraction - 1.0 / 3.0));
	}

	// one step of the standard HSL -> RGB formula, for one of red / green / blue
	private static double HueToPart(double lower, double upper, double t)
	{
		if (t < 0) t += 1;
		if (t > 1) t -= 1;
		if (t < 1.0 / 6.0) return lower + (upper - lower) * 6 * t;
		if (t < 1.0 / 2.0) return upper;
		if (t < 2.0 / 3.0) return lower + (upper - lower) * (2.0 / 3.0 - t) * 6;
		return lower;
	}

	// ── OKLCH (accent idea 1, 2026-12-18) ──
	// OKLCH describes a colour the way the eye sees it: L = lightness (0 black - 1 white), C = strength / chroma (0 grey,
	// about 0.3 is very vivid), H = hue (0-360 round the colour wheel). In HSL a yellow and a blue with the same "lightness"
	// look very different; in OKLCH the same L really looks equally light. We use it to give every theme's button the same
	// lightness and strength as coral's. The numbers below are the published OKLab formulas (Björn Ottosson, 2020):
	// screen colour -> "linear" light -> how the eye's three cone types react -> lightness + two colour axes (a, b).

	/// <summary>RGB (0-1) -> OKLCH (lightness 0-1, strength 0 and up, hue 0-360).</summary>
	public static (double L, double C, double H) ToOklch((double R, double G, double B) rgb)
	{
		var red = ToLinear(rgb.R);
		var green = ToLinear(rgb.G);
		var blue = ToLinear(rgb.B);

		// how strongly each of the eye's three cone types (long, medium, short) reacts, then a cube root (the eye's response)
		var longCone = Math.Cbrt(0.4122214708 * red + 0.5363325363 * green + 0.0514459929 * blue);
		var mediumCone = Math.Cbrt(0.2119034982 * red + 0.6806995451 * green + 0.1073969566 * blue);
		var shortCone = Math.Cbrt(0.0883024619 * red + 0.2817188376 * green + 0.6299787005 * blue);

		// lightness, and two colour axes: a = green to red, b = blue to yellow
		var lightness = 0.2104542553 * longCone + 0.7936177850 * mediumCone - 0.0040720468 * shortCone;
		var a = 1.9779984951 * longCone - 2.4285922050 * mediumCone + 0.4505937099 * shortCone;
		var b = 0.0259040371 * longCone + 0.7827717662 * mediumCone - 0.8086757660 * shortCone;

		// strength = how far from grey (distance from the middle), hue = which direction (the angle)
		var strength = Math.Sqrt(a * a + b * b);
		var hue = Math.Atan2(b, a) * 180.0 / Math.PI;
		if (hue < 0) hue += 360.0;
		return (lightness, strength, hue);
	}

	/// <summary>
	/// OKLCH -> RGB (0-1). A strong colour can land outside what a screen can show (a part below 0 or above 1): check
	/// IsOnScreen first. ToHex keeps the parts inside 0-1 anyway, so a slip shows as a slightly wrong colour, never a crash.
	/// </summary>
	public static (double R, double G, double B) FromOklch((double L, double C, double H) oklch)
	{
		var linear = OklchToLinear(oklch);
		return (FromLinear(linear.R), FromLinear(linear.G), FromLinear(linear.B));
	}

	/// <summary>
	/// Can a screen show this colour? Some hues can't be very strong at some lightnesses (a strong light blue, for example).
	/// Checked on the "linear" values: each of red, green, blue must be between 0 and 1 (with a hair of room for rounding).
	/// </summary>
	public static bool IsOnScreen((double L, double C, double H) oklch)
	{
		var linear = OklchToLinear(oklch);
		var lowest = -0.0001;
		var highest = 1.0001;
		if (linear.R < lowest || linear.R > highest) return false;
		if (linear.G < lowest || linear.G > highest) return false;
		if (linear.B < lowest || linear.B > highest) return false;
		return true;
	}

	// the formulas of ToOklch run backwards, stopping at "linear" light (not yet screen colour)
	private static (double R, double G, double B) OklchToLinear((double L, double C, double H) oklch)
	{
		// the angle + distance back into the two colour axes
		var hueInRadians = oklch.H * Math.PI / 180.0;
		var a = oklch.C * Math.Cos(hueInRadians);
		var b = oklch.C * Math.Sin(hueInRadians);

		// back to the three cone reactions (cubed: undoes the cube root)
		var longCone = Math.Pow(oklch.L + 0.3963377774 * a + 0.2158037573 * b, 3);
		var mediumCone = Math.Pow(oklch.L - 0.1055613458 * a - 0.0638541728 * b, 3);
		var shortCone = Math.Pow(oklch.L - 0.0894841775 * a - 1.2914855480 * b, 3);

		var red = 4.0767416621 * longCone - 3.3077115913 * mediumCone + 0.2309699292 * shortCone;
		var green = -1.2684380046 * longCone + 2.6097574011 * mediumCone - 0.3413193965 * shortCone;
		var blue = -0.0041960863 * longCone - 0.7034186147 * mediumCone + 1.7076147010 * shortCone;
		return (red, green, blue);
	}

	// the opposite of ToLinear: "linear" light back to the gamma-encoded value a screen stores.
	// A value a hair outside 0-1 is kept inside first (Math.Pow can't take a negative number).
	private static double FromLinear(double part)
	{
		var value = Clamp(part);
		if (value <= 0.0031308) return value * 12.92;
		return 1.055 * Math.Pow(value, 1.0 / 2.4) - 0.055;
	}

	/// <summary>
	/// How readable one colour is on the other (WCAG 2.x): 1 = invisible, 21 = black on white.
	/// Text needs 4.5 or more; the focus ring and icons need 3 or more. The order of the two colours doesn't matter.
	/// A colour that can't be read counts as black, so a mistake shows up as a failed check rather than a crash.
	/// </summary>
	public static double ContrastRatio(string hexA, string hexB)
	{
		TryParseHex(hexA, out var a);
		TryParseHex(hexB, out var b);
		var lumA = RelativeLuminance(a);
		var lumB = RelativeLuminance(b);
		var lighter = Math.Max(lumA, lumB);
		var darker = Math.Min(lumA, lumB);
		return (lighter + 0.05) / (darker + 0.05);
	}

	// How bright a colour looks to the eye (0 black - 1 white). Green looks brightest, blue darkest, hence the weights.
	private static double RelativeLuminance((double R, double G, double B) rgb)
	{
		return 0.2126 * ToLinear(rgb.R) + 0.7152 * ToLinear(rgb.G) + 0.0722 * ToLinear(rgb.B);
	}

	// screens store colours "gamma-encoded"; this undoes that so brightness can be added up fairly
	private static double ToLinear(double part)
	{
		if (part <= 0.03928) return part / 12.92;
		return Math.Pow((part + 0.055) / 1.055, 2.4);
	}

	private static double Clamp(double value)
	{
		if (value < 0) return 0;
		if (value > 1) return 1;
		return value;
	}
}
