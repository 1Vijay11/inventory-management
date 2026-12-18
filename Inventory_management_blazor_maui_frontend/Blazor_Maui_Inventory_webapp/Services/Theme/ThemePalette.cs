namespace Blazor_Maui_Inventory_webapp.Services.Theme;

// Phase 2 (design system): turns ONE brand colour into the app's 31 theme colours, for light or dark mode.
//
// - The default brand (today's coral) returns the exact colours the user picked in the mockups (hand-tuned and checked,
//   claude-notes/app-v2/design/direction-mockups.html). Every other brand colour goes through the maths below.
// - The maths (Q8 answer): backgrounds are very light tints of the brand's hue (light mode) or very dark shades (dark mode);
//   text is near-black / near-white with a hint of the hue; anything that is read is made a little darker (or lighter) step by
//   step until it is readable (4.5:1) on every background it can sit on. So even pure yellow or near-white gives a usable theme.
// - Status colours (success / warning / danger) never change with the brand (Q8): green, amber and red always mean the same.
// - A broken saved colour ("blue", "", null) gives the default palette, never an error.
// Where each colour may be used: .claude/skills/app-design-system/reference/tokens.md.
// The minitest claude-notes/app-v2/minitests/p2/themecheck checks every brand below, light and dark.
public static class ThemePalette
{
	// Today's coral, picked in the Phase 2 mockups (2026-12-13). Same value as ThemeLayout.Brand's default.
	public const string DefaultBrand = "#E8927C";

	/// <summary>
	/// The 8 one-tap brand colours for the Settings page, default first. Soft pastels in the coral look's family: the user found
	/// the first set (rose #E88FAF, teal, clay...) too vibrant and wants them closer to the old app's light pinks (2026-12-13).
	/// A starting point: the user and Claude tune these together later (themecheck checks they stay soft and readable).
	/// A new list each time, so a page can't change it for everyone else.
	/// </summary>
	public static List<string> Swatches
	{
		get
		{
			return new List<string>
			{
				DefaultBrand,   // coral (today's)
				"#EFA9B3",      // blush: a light, warm pink
				"#F0B497",      // peach
				"#E9C48E",      // honey
				"#B5C9A5",      // sage
				"#9FCAC0",      // mint
				"#A9C2E2",      // powder blue
				"#C4B3E3"       // lilac (well away from the old placeholder #B9A5E8, which means "never chosen")
			};
		}
	}

	/// <summary>
	/// The name of one of the swatches above, for screen readers and the tooltip ("Coral"). Phase 3.2 (SwatchPicker).
	/// A colour that isn't one of the 8 gets its hex code back. Keep these in the same order as Swatches when tuning them.
	/// </summary>
	public static string SwatchName(string hex)
	{
		var names = new List<string> { "Coral", "Blush", "Peach", "Honey", "Sage", "Mint", "Powder blue", "Lilac" };
		var swatches = Swatches;
		for (var index = 0; index < swatches.Count; index++)
		{
			if (string.Equals(swatches[index], hex, StringComparison.OrdinalIgnoreCase))
			{
				return names[index];
			}
		}
		return hex;
	}

	/// <summary>
	/// The 31 colours for one brand colour, light or dark. Keys are the CSS variable names without "--" ("color-bg"),
	/// values are "#RRGGBB". Each call returns a new dictionary, so changing it can't affect anyone else.
	/// </summary>
	public static Dictionary<string, string> Build(string? brandHex, bool dark)
	{
		// a colour we can't read falls back to the default, so a broken saved setting never breaks the app
		if (!ColorMath.TryParseHex(brandHex, out var rgb)) return dark ? CoralDark() : CoralLight();

		// the default brand gets the exact colours the user picked (written as "#e8927c" or "#E8927C" alike)
		if (ColorMath.ToHex(rgb) == DefaultBrand) return dark ? CoralDark() : CoralLight();

		var hsl = ColorMath.ToHsl(rgb);
		// the button colour is worked out in OKLCH (accent idea 1): see AddAccent
		var brandOklch = ColorMath.ToOklch(rgb);
		var palette = dark ? WorkOutDark(hsl.H, hsl.S, brandOklch) : WorkOutLight(hsl.H, hsl.S, brandOklch);

		// status colours are the same for every brand (Q8): copy them from the default palette
		var defaults = dark ? CoralDark() : CoralLight();
		foreach (var key in StatusKeys)
		{
			palette[key] = defaults[key];
		}
		KeepStatusReadable(palette, dark);
		return palette;
	}

	// Review fix (2026-12-13): the status colours are fixed, so with a strong brand (pure blue, or the sky swatch) a tinted
	// background like the bar or a stat card could end up a hair too dark for the amber "low stock" text (4.37:1).
	// So: move each background a little lighter (dark mode: darker) until all three status colours read at 4.5:1.
	// Moving a background AWAY from the text colours only makes every other text on it easier to read, so nothing
	// else has to be checked again.
	private static void KeepStatusReadable(Dictionary<string, string> palette, bool dark)
	{
		var statusColours = new List<string> { palette["color-success"], palette["color-warning"], palette["color-danger"] };
		var step = dark ? -0.005 : 0.005;

		foreach (var key in BackgroundKeys)
		{
			ColorMath.TryParseHex(palette[key], out var rgb);
			var hsl = ColorMath.ToHsl(rgb);
			var lightness = hsl.L;
			var colour = palette[key];

			// stops at white (light) / black (dark) at the latest: the status colours read on both
			for (var tries = 0; tries < 200; tries++)
			{
				var readableOnIt = true;
				foreach (var status in statusColours)
				{
					if (ColorMath.ContrastRatio(status, colour) < 4.5) readableOnIt = false;
				}
				if (readableOnIt) break;
				lightness = ClampBetween(lightness + step, 0, 1);
				colour = Shade(hsl.H, hsl.S, lightness);
			}
			palette[key] = colour;
		}
	}

	private static readonly string[] StatusKeys =
	{
		"color-success", "color-success-soft", "color-warning", "color-warning-soft", "color-danger", "color-danger-soft"
	};

	// ── working out a palette for any other brand ──

	private static Dictionary<string, string> WorkOutLight(double hue, double saturation, (double L, double C, double H) brandOklch)
	{
		var palette = new Dictionary<string, string>();

		// backgrounds: white cards on a page with a faint hint of the brand
		palette["color-bg"] = Shade(hue, Math.Min(saturation, 0.6), 0.985);
		palette["color-surface"] = "#FFFFFF";
		palette["color-surface-raised"] = "#FFFFFF";
		palette["color-bar"] = Shade(hue, Math.Min(saturation, 0.8), 0.955);
		palette["color-accent-soft"] = Shade(hue, Math.Min(saturation, 0.7), 0.965);
		palette["color-row-group"] = Shade(hue, Math.Min(saturation, 0.8), 0.97);
		palette["color-row-group-child"] = Shade(hue, Math.Min(saturation, 0.8), 0.985);
		// the three stat cards: the brand's hue, then two neighbours on the colour wheel (like coral's pink, sand, cream)
		palette["color-card-1"] = Shade(hue, Math.Min(saturation, 0.4), 0.955);
		palette["color-card-2"] = Shade(hue + 25, Math.Min(saturation, 0.4), 0.95);
		palette["color-card-3"] = Shade(hue + 45, Math.Min(saturation, 0.4), 0.955);
		palette["color-tag"] = Shade(hue, Math.Min(saturation, 0.4), 0.96);
		palette["color-tag-border"] = Shade(hue, Math.Min(saturation, 0.5), 0.86);
		palette["color-border"] = Shade(hue, Math.Min(saturation, 0.55), 0.87);
		palette["color-border-soft"] = Shade(hue, Math.Min(saturation, 0.5), 0.92);
		palette["color-accent-line"] = Shade(hue, Math.Min(saturation, 0.6), 0.80);

		// text: start dark and get darker (step -0.01) until readable on every background
		var backgrounds = Backgrounds(palette);
		palette["color-text"] = MakeReadable(hue, Math.Min(saturation, 0.5), 0.12, -0.01, backgrounds, 4.5);
		var mutedBackgrounds = new List<string>(backgrounds);
		mutedBackgrounds.Add(palette["color-tag"]);   // muted text also sits on category pills and SKU badges
		palette["color-text-muted"] = MakeReadable(hue, Math.Min(saturation, 0.3), 0.42, -0.01, mutedBackgrounds, 4.5);
		palette["color-accent-text"] = MakeReadable(hue, Math.Min(saturation, 0.65), 0.45, -0.01, backgrounds, 4.5);
		palette["color-focus"] = palette["color-accent-text"];

		AddAccent(palette, hue, saturation, brandOklch, false);

		// toast: dark bar with light text, and a light brand-coloured Undo
		palette["color-toast"] = palette["color-text"];
		palette["color-on-toast"] = Shade(hue, Math.Min(saturation, 0.6), 0.98);
		palette["color-toast-action"] = MakeReadable(hue, Math.Min(saturation, 0.8), 0.78, 0.01, new List<string> { palette["color-toast"] }, 4.5);

		AddStatusPlaceholders(palette);
		return palette;
	}

	private static Dictionary<string, string> WorkOutDark(double hue, double saturation, (double L, double C, double H) brandOklch)
	{
		var palette = new Dictionary<string, string>();

		// backgrounds: warm very dark shades of the brand's hue, never plain grey
		palette["color-bg"] = Shade(hue, Math.Min(saturation, 0.25), 0.085);
		palette["color-surface"] = Shade(hue, Math.Min(saturation, 0.2), 0.12);
		palette["color-surface-raised"] = Shade(hue, Math.Min(saturation, 0.2), 0.145);   // menus sit one step lighter
		palette["color-bar"] = Shade(hue, Math.Min(saturation, 0.2), 0.145);
		palette["color-accent-soft"] = Shade(hue, Math.Min(saturation, 0.18), 0.165);
		palette["color-row-group"] = Shade(hue, Math.Min(saturation, 0.2), 0.15);
		palette["color-row-group-child"] = Shade(hue, Math.Min(saturation, 0.18), 0.135);
		palette["color-card-1"] = Shade(hue, Math.Min(saturation, 0.2), 0.15);
		palette["color-card-2"] = Shade(hue + 25, Math.Min(saturation, 0.2), 0.15);
		palette["color-card-3"] = Shade(hue + 45, Math.Min(saturation, 0.18), 0.14);
		palette["color-tag"] = Shade(hue, Math.Min(saturation, 0.22), 0.16);
		palette["color-tag-border"] = Shade(hue, Math.Min(saturation, 0.22), 0.24);
		palette["color-border"] = Shade(hue, Math.Min(saturation, 0.15), 0.23);
		palette["color-border-soft"] = Shade(hue, Math.Min(saturation, 0.15), 0.19);
		palette["color-accent-line"] = Shade(hue, Math.Min(saturation, 0.35), 0.36);

		// text: start light and get lighter (step +0.01) until readable on every background
		var backgrounds = Backgrounds(palette);
		palette["color-text"] = MakeReadable(hue, Math.Min(saturation, 0.5), 0.94, 0.01, backgrounds, 4.5);
		var mutedBackgrounds = new List<string>(backgrounds);
		mutedBackgrounds.Add(palette["color-tag"]);
		palette["color-text-muted"] = MakeReadable(hue, Math.Min(saturation, 0.25), 0.74, 0.01, mutedBackgrounds, 4.5);
		palette["color-accent-text"] = MakeReadable(hue, Math.Min(saturation, 0.8), 0.74, 0.01, backgrounds, 4.5);
		palette["color-focus"] = palette["color-accent-text"];

		// in dark mode the button is a little lighter (dark coral's lightness), so it glows instead of sinking into the dark
		AddAccent(palette, hue, saturation, brandOklch, true);

		// toast: light bar with dark text (the opposite of the page), and a dark brand-coloured Undo
		palette["color-toast"] = palette["color-text"];
		palette["color-on-toast"] = Shade(hue, Math.Min(saturation, 0.5), 0.11);
		palette["color-toast-action"] = MakeReadable(hue, Math.Min(saturation, 0.6), 0.40, -0.01, new List<string> { palette["color-toast"] }, 4.5);

		AddStatusPlaceholders(palette);
		return palette;
	}

	// Coral's own button, measured in OKLCH (accent idea 1, 2026-12-18): light #E8927C, dark #EE9C86.
	// Every other brand's button gets this lightness and strength, in its own hue, so it stands out as much as coral's.
	private const double LightButtonLightness = 0.743;
	private const double LightButtonStrength = 0.110;
	private const double DarkButtonLightness = 0.769;
	private const double DarkButtonStrength = 0.104;

	/// <summary>
	/// The coral button colour, its hover colour, and the text on them.
	/// Accent idea 1 (2026-12-18): the picked swatches are soft pastels, lighter and weaker than coral, so using the swatch
	/// itself made buttons that hardly stood out from the tinted backgrounds. Now the button keeps the brand's hue but gets
	/// coral's lightness and strength (in OKLCH, where the same lightness looks equally light for every hue).
	/// The text is near-black or white, whichever reads better. Then, as a safety net, the button moves away from the text
	/// (lighter under dark text, darker under white text) one small step at a time until BOTH the button and its hover
	/// colour are readable (4.5:1). With coral's lightness the dark text already reads, so that rarely moves anything.
	/// </summary>
	private static void AddAccent(Dictionary<string, string> palette, double hue, double saturation, (double L, double C, double H) brandOklch, bool dark)
	{
		var lightness = dark ? DarkButtonLightness : LightButtonLightness;
		var strength = dark ? DarkButtonStrength : LightButtonStrength;
		// a grey (or nearly grey) brand has no real hue: keep its own small strength, so the button stays grey
		// instead of the maths inventing a colour nobody picked
		if (brandOklch.C < 0.02) strength = brandOklch.C;

		var darkInk = Shade(hue, Math.Min(saturation, 0.5), 0.11);
		var whiteInk = "#FFFFFF";
		var startColour = ButtonColour(lightness, strength, brandOklch.H);
		var inkIsDark = ColorMath.ContrastRatio(darkInk, startColour) >= ColorMath.ContrastRatio(whiteInk, startColour);
		var ink = inkIsDark ? darkInk : whiteInk;

		// hover goes a little towards the ink (a touch darker under dark text, lighter under white), like coral's hover
		var hoverShift = inkIsDark ? -0.03 : 0.03;
		var step = inkIsDark ? 0.01 : -0.01;

		var accent = startColour;
		var hover = ButtonColour(lightness + hoverShift, strength, brandOklch.H);
		// at most 100 steps: lightness runs out (pure white or black) long before that, and those always read
		for (var tries = 0; tries < 100; tries++)
		{
			accent = ButtonColour(lightness, strength, brandOklch.H);
			hover = ButtonColour(lightness + hoverShift, strength, brandOklch.H);
			if (ColorMath.ContrastRatio(ink, accent) >= 4.5 && ColorMath.ContrastRatio(ink, hover) >= 4.5) break;
			lightness = ClampBetween(lightness + step, 0, 1);
		}
		palette["color-accent"] = accent;
		palette["color-accent-hover"] = hover;
		palette["color-on-accent"] = ink;
	}

	/// <summary>
	/// One OKLCH colour as "#RRGGBB". If a screen can't show the hue that strong at this lightness (some light blues and
	/// greens), the strength comes down in small steps to the strongest it can show, so the hue never shifts.
	/// </summary>
	private static string ButtonColour(double lightness, double strength, double hue)
	{
		lightness = ClampBetween(lightness, 0, 1);
		while (strength > 0 && !ColorMath.IsOnScreen((lightness, strength, hue)))
		{
			strength -= 0.002;
		}
		if (strength < 0) strength = 0;
		return ColorMath.ToHex(ColorMath.FromOklch((lightness, strength, hue)));
	}

	/// <summary>
	/// Starts at one lightness and moves it step by step until the colour is readable on every background in the list.
	/// Gives up after 100 steps (pure black or white is reached well before that).
	/// </summary>
	private static string MakeReadable(double hue, double saturation, double startLightness, double step, List<string> backgrounds, double minimum)
	{
		var lightness = startLightness;
		var colour = Shade(hue, saturation, lightness);
		for (var tries = 0; tries < 100; tries++)
		{
			colour = Shade(hue, saturation, lightness);
			var readableOnAll = true;
			foreach (var background in backgrounds)
			{
				if (ColorMath.ContrastRatio(colour, background) < minimum) readableOnAll = false;
			}
			if (readableOnAll) return colour;
			lightness = ClampBetween(lightness + step, 0, 1);
		}
		return colour;
	}

	// every background that text can sit on
	private static readonly string[] BackgroundKeys =
	{
		"color-bg", "color-surface", "color-surface-raised", "color-bar", "color-accent-soft", "color-row-group",
		"color-row-group-child", "color-card-1", "color-card-2", "color-card-3"
	};

	// the colours of those backgrounds
	private static List<string> Backgrounds(Dictionary<string, string> palette)
	{
		var colours = new List<string>();
		foreach (var key in BackgroundKeys)
		{
			colours.Add(palette[key]);
		}
		return colours;
	}

	// the status keys are filled in by Build (copied from the default); adding them here keeps every palette's keys in one order
	private static void AddStatusPlaceholders(Dictionary<string, string> palette)
	{
		foreach (var key in StatusKeys)
		{
			palette[key] = "";
		}
	}

	private static string Shade(double hue, double saturation, double lightness)
	{
		return ColorMath.ToHex(ColorMath.FromHsl((hue, saturation, lightness)));
	}

	private static double ClampBetween(double value, double lowest, double highest)
	{
		if (value < lowest) return lowest;
		if (value > highest) return highest;
		return value;
	}

	// ── the default coral palette: the user's pick, copied from the mockup's checked colour table ──

	private static Dictionary<string, string> CoralLight()
	{
		return new Dictionary<string, string>
		{
			{ "color-bg", "#FFFAF7" },
			{ "color-surface", "#FFFFFF" },
			{ "color-surface-raised", "#FFFFFF" },
			{ "color-bar", "#FFECEB" },
			{ "color-accent-soft", "#FDF1EE" },
			{ "color-row-group", "#FFF1EE" },
			{ "color-row-group-child", "#FFF9F7" },
			{ "color-card-1", "#FAF1EF" },
			{ "color-card-2", "#F9F2E9" },
			{ "color-card-3", "#FAF6EF" },
			{ "color-tag", "#FAF0F0" },
			{ "color-tag-border", "#F2DCC4" },
			{ "color-border", "#F0D6CC" },
			{ "color-border-soft", "#F6E6E0" },
			{ "color-accent-line", "#E8B4A8" },
			{ "color-text", "#2C1A0E" },
			{ "color-text-muted", "#7F5646" },
			{ "color-accent-text", "#A64B35" },
			{ "color-focus", "#A64B35" },
			{ "color-accent", "#E8927C" },
			{ "color-accent-hover", "#E2836B" },
			{ "color-on-accent", "#2C1A0E" },
			{ "color-toast", "#2C1A0E" },
			{ "color-on-toast", "#FFF6F2" },
			{ "color-toast-action", "#F4B19F" },
			{ "color-success", "#25704A" },
			{ "color-success-soft", "#E3F3E9" },
			{ "color-warning", "#9A6000" },
			{ "color-warning-soft", "#FCF0D6" },
			{ "color-danger", "#B3261E" },
			{ "color-danger-soft", "#FBE9E7" }
		};
	}

	private static Dictionary<string, string> CoralDark()
	{
		return new Dictionary<string, string>
		{
			{ "color-bg", "#1A1311" },
			{ "color-surface", "#241B18" },
			{ "color-surface-raised", "#2B201C" },
			{ "color-bar", "#2B201C" },
			{ "color-accent-soft", "#33271F" },
			{ "color-row-group", "#2E221E" },
			{ "color-row-group-child", "#281E1B" },
			{ "color-card-1", "#2C201D" },
			{ "color-card-2", "#2C231B" },
			{ "color-card-3", "#29241C" },
			{ "color-tag", "#33251F" },
			{ "color-tag-border", "#4B3A2D" },
			{ "color-border", "#45352E" },
			{ "color-border-soft", "#382A24" },
			{ "color-accent-line", "#7A4A3C" },
			{ "color-text", "#F7EBE5" },
			{ "color-text-muted", "#CDB2A6" },
			{ "color-accent-text", "#F3A992" },
			{ "color-focus", "#F3A992" },
			{ "color-accent", "#EE9C86" },
			{ "color-accent-hover", "#F2AA96" },
			{ "color-on-accent", "#2C1A0E" },
			{ "color-toast", "#F7EBE5" },
			{ "color-on-toast", "#2C1A0E" },
			{ "color-toast-action", "#A64B35" },
			{ "color-success", "#7FD4A0" },
			{ "color-success-soft", "#1D3326" },
			{ "color-warning", "#F2C26B" },
			{ "color-warning-soft", "#3A2E15" },
			{ "color-danger", "#F4A49C" },
			{ "color-danger-soft", "#3F201D" }
		};
	}
}
