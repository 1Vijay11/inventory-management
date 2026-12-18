using System.Text.Json;
using System.Text.RegularExpressions;
using Blazor_Maui_Inventory_webapp.Services.Theme;

// Phase 2 Task 5: any brand colour the user picks (even pure yellow or near-white) must give a palette where every piece of
// text is readable, in light AND dark. The coral default must be exactly the colours the user picked in the mockups.
// Run from this folder: dotnet run
var passed = 0;
var total = 0;

void Check(string name, bool ok)
{
	total++;
	if (ok) passed++;
	Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
}

// ── 1. the contrast formula itself (WCAG 2.x) ──
var blackOnWhite = ColorMath.ContrastRatio("#000000", "#FFFFFF");
Check($"black on white is 21.0 [got {blackOnWhite:0.00}]", Math.Abs(blackOnWhite - 21.0) < 0.01);
var greyOnWhite = ColorMath.ContrastRatio("#777777", "#FFFFFF");
Check($"#777777 on white is 4.48 [got {greyOnWhite:0.00}]", Math.Abs(greyOnWhite - 4.48) < 0.01);
var sameEitherWay = ColorMath.ContrastRatio("#FFFFFF", "#777777");
Check("the order of the two colours doesn't matter", Math.Abs(sameEitherWay - greyOnWhite) < 0.0001);

// ── 2. reading and writing hex ──
Check("#E8927C reads", ColorMath.TryParseHex("#E8927C", out var coral) && ColorMath.ToHex(coral) == "#E8927C");
Check("lower case reads, comes back in capitals", ColorMath.TryParseHex("#e8927c", out var lower) && ColorMath.ToHex(lower) == "#E8927C");
Check("#ABC (short form) reads as #AABBCC", ColorMath.TryParseHex("#ABC", out var shortForm) && ColorMath.ToHex(shortForm) == "#AABBCC");
Check("'blue' is refused", !ColorMath.TryParseHex("blue", out _));
Check("'' is refused", !ColorMath.TryParseHex("", out _));
Check("null is refused", !ColorMath.TryParseHex(null, out _));
Check("#GGGGGG is refused", !ColorMath.TryParseHex("#GGGGGG", out _));
Check("E8927C without # is refused", !ColorMath.TryParseHex("E8927C", out _));
Check("#E8927C0 (7 digits) is refused", !ColorMath.TryParseHex("#E8927C0", out _));
Check("'#AB CDE' (a space inside) is refused", !ColorMath.TryParseHex("#AB CDE", out _));

// HSL there and back gives the same colour
var roundTripOk = true;
foreach (var hex in new[] { "#E8927C", "#000000", "#FFFFFF", "#0000FF", "#FFFF00", "#808080", "#2C1A0E" })
{
	ColorMath.TryParseHex(hex, out var rgb);
	var back = ColorMath.ToHex(ColorMath.FromHsl(ColorMath.ToHsl(rgb)));
	if (back != hex)
	{
		roundTripOk = false;
		Console.WriteLine($"     {hex} -> HSL -> {back}");
	}
}
Check("HSL there and back gives the same colour (7 colours)", roundTripOk);

// ── 3. the coral default is exactly the table the user picked (the mockup page's /*THEMES*/ block) ──
// app token name -> the mockup's name for it
var mockupName = new Dictionary<string, string>
{
	{ "color-bg", "bg" }, { "color-surface", "surface" }, { "color-border", "line" }, { "color-text", "ink" },
	{ "color-text-muted", "ink-2" }, { "color-accent", "accent" }, { "color-accent-hover", "accent-hover" },
	{ "color-on-accent", "accent-ink" }, { "color-accent-soft", "hover" }, { "color-focus", "accent-text" },
	{ "color-success", "success" }, { "color-success-soft", "success-soft" }, { "color-warning", "warning" },
	{ "color-warning-soft", "warning-soft" }, { "color-danger", "danger" }, { "color-danger-soft", "danger-soft" },
	{ "color-border-soft", "line-soft" }, { "color-accent-text", "accent-text" }, { "color-accent-line", "accent-line" },
	{ "color-bar", "bar" }, { "color-row-group", "sub" }, { "color-row-group-child", "sub-child" }, { "color-tag", "cat" },
	{ "color-tag-border", "cat-line" }, { "color-card-1", "card-1" }, { "color-card-2", "card-2" }, { "color-card-3", "card-3" },
	{ "color-toast", "toast" }, { "color-on-toast", "toast-ink" }, { "color-toast-action", "toast-act" }
};
var mockupPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "design", "direction-mockups.html");
var mockupHtml = File.ReadAllText(mockupPath);
var tableText = mockupHtml.Split("/*THEMES*/const THEMES = ")[1].Split("/*END*/")[0];
using var table = JsonDocument.Parse(tableText);
foreach (var dark in new[] { false, true })
{
	var mode = dark ? "dark" : "light";
	var mockup = table.RootElement.GetProperty("coral").GetProperty(mode);
	var built = ThemePalette.Build(ThemePalette.DefaultBrand, dark);
	var differences = new List<string>();
	foreach (var pair in mockupName)
	{
		var wanted = mockup.GetProperty(pair.Value).GetString()!.ToUpperInvariant();
		var got = built.ContainsKey(pair.Key) ? built[pair.Key] : "(missing)";
		if (got != wanted) differences.Add($"{pair.Key} {got}, mockup {wanted}");
	}
	Check($"coral {mode} = the mockup's colours ({mockupName.Count} checked){(differences.Count > 0 ? ": " + string.Join("; ", differences) : "")}", differences.Count == 0);
}
// surface-raised isn't in the mockup: light = white, dark = the top bar's colour (Task 4, tokens.md)
Check("coral light surface-raised is #FFFFFF", ThemePalette.Build(ThemePalette.DefaultBrand, false)["color-surface-raised"] == "#FFFFFF");
Check("coral dark surface-raised is #2B201C", ThemePalette.Build(ThemePalette.DefaultBrand, true)["color-surface-raised"] == "#2B201C");
Check("DefaultBrand is today's coral #E8927C", ThemePalette.DefaultBrand == "#E8927C");
var savedDefault = new Blazor_Maui_Inventory_webapp.Models.Settings.ThemeLayout().Brand;
Check($"a new layout profile's brand is the same coral [got {savedDefault}]", savedDefault == ThemePalette.DefaultBrand);

// ── 3b. tokens.css starts with the same coral colours (so the first frame, before the script runs, is already right) ──
// tokens.css has two marked blocks: /*LIGHT*/ ... /*END LIGHT*/ and /*DARK*/ ... /*END DARK*/, each "--color-x: #RRGGBB;" lines
var tokensPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "..",
	"Inventory_management_blazor_maui_frontend", "Blazor_Maui_Inventory_webapp", "wwwroot", "css", "tokens.css");
if (!File.Exists(tokensPath))
{
	Check("tokens.css exists", false);
}
else
{
	var tokensText = File.ReadAllText(tokensPath);
	foreach (var dark in new[] { false, true })
	{
		var mode = dark ? "DARK" : "LIGHT";
		var start = tokensText.IndexOf($"/*{mode}*/");
		var end = tokensText.IndexOf($"/*END {mode}*/");
		var differences = new List<string>();
		if (start < 0 || end < start)
		{
			differences.Add($"no /*{mode}*/ ... /*END {mode}*/ block");
		}
		else
		{
			var block = tokensText.Substring(start, end - start);
			var built = ThemePalette.Build(ThemePalette.DefaultBrand, dark);
			var found = 0;
			foreach (Match line in Regex.Matches(block, @"--(color-[a-z0-9-]+):\s*(#[0-9A-Fa-f]{6})\s*;"))
			{
				found++;
				var key = line.Groups[1].Value;
				var value = line.Groups[2].Value.ToUpperInvariant();
				if (!built.ContainsKey(key)) differences.Add($"{key} isn't a palette colour");
				else if (built[key] != value) differences.Add($"{key} {value}, palette {built[key]}");
			}
			if (found != built.Count) differences.Add($"{found} colours in the block, the palette has {built.Count}");
		}
		Check($"tokens.css {mode.ToLowerInvariant()} colours = ThemePalette.Build(coral){(differences.Count > 0 ? ": " + string.Join("; ", differences.Take(5)) : "")}", differences.Count == 0);
	}
}

// ── 4. every brand, light and dark: a full, readable palette ──
var allKeys = new List<string>
{
	"color-bg", "color-surface", "color-surface-raised", "color-border", "color-text", "color-text-muted", "color-accent",
	"color-accent-hover", "color-on-accent", "color-accent-soft", "color-focus", "color-success", "color-success-soft",
	"color-warning", "color-warning-soft", "color-danger", "color-danger-soft", "color-border-soft", "color-accent-text",
	"color-accent-line", "color-bar", "color-row-group", "color-row-group-child", "color-tag", "color-tag-border", "color-card-1",
	"color-card-2", "color-card-3", "color-toast", "color-on-toast", "color-toast-action"
};
// every background text can sit on
var backgrounds = new List<string>
{
	"color-bg", "color-surface", "color-surface-raised", "color-bar", "color-accent-soft", "color-row-group",
	"color-row-group-child", "color-card-1", "color-card-2", "color-card-3"
};
// [text, background, minimum]: text 4.5, things you must see (focus ring) 3.0
var pairs = new List<(string Text, string Back, double Minimum)>();
foreach (var back in backgrounds)
{
	pairs.Add(("color-text", back, 4.5));
	pairs.Add(("color-text-muted", back, 4.5));
	pairs.Add(("color-accent-text", back, 4.5));
	pairs.Add(("color-focus", back, 3.0));
}
pairs.Add(("color-text-muted", "color-tag", 4.5));      // category pill and SKU badge text
pairs.Add(("color-on-accent", "color-accent", 4.5));
pairs.Add(("color-on-accent", "color-accent-hover", 4.5));
pairs.Add(("color-on-toast", "color-toast", 4.5));
pairs.Add(("color-toast-action", "color-toast", 4.5));
foreach (var status in new[] { "color-success", "color-warning", "color-danger" })
{
	pairs.Add((status, status + "-soft", 4.5));          // a status icon on its own tint
	// Review fix: the stock number, "Low stock" stat card etc. can sit on ANY background (a row, a bar, a stat card),
	// so each status colour must read on every one of them, like the text colours above
	foreach (var back in backgrounds)
	{
		pairs.Add((status, back, 4.5));
	}
}

var swatches = ThemePalette.Swatches;
Check($"8 swatches [got {swatches.Count}]", swatches.Count == 8);
Check("the first swatch is the default", swatches.Count > 0 && swatches[0] == ThemePalette.DefaultBrand);
// a saved #B9A5E8 means "never chosen" (Task 6), so no swatch may be exactly that colour
Check("no swatch is the old placeholder #B9A5E8", !swatches.Contains(Blazor_Maui_Inventory_webapp.Models.Settings.ThemeLayout.OldPlaceholderBrand));
// The user (2026-12-13): the swatches must feel like the coral look: soft pastels like the old app's light pinks, nothing
// "too vibrant". As numbers: light (HSL lightness 0.69 or more, coral's own) and no stronger than coral (its fill against white is 2.38:1;
// every swatch between 1.6 and 2.4, so a button still shows against white).
var loudSwatches = new List<string>();
foreach (var swatch in swatches)
{
	ColorMath.TryParseHex(swatch, out var swatchRgb);
	var swatchLightness = ColorMath.ToHsl(swatchRgb).L;
	var fillOnWhite = ColorMath.ContrastRatio(swatch, "#FFFFFF");
	if (swatchLightness < 0.69 || fillOnWhite < 1.6 || fillOnWhite > 2.4)
	{
		loudSwatches.Add($"{swatch} (lightness {swatchLightness:0.00}, fill {fillOnWhite:0.00}:1)");
	}
}
Check($"every swatch is a soft pastel like coral [{(loudSwatches.Count == 0 ? "all soft" : string.Join(", ", loudSwatches))}]", loudSwatches.Count == 0);
var swatchesValid = true;
foreach (var swatch in swatches)
{
	if (!ColorMath.TryParseHex(swatch, out var parsed) || ColorMath.ToHex(parsed) != swatch) swatchesValid = false;
}
Check("every swatch is a #RRGGBB colour in capitals", swatchesValid);

var brands = new List<string?>();
brands.Add(ThemePalette.DefaultBrand);
foreach (var swatch in swatches) brands.Add(swatch);
brands.AddRange(new string?[] { "#FFFF00", "#FAFAFA", "#050505", "#0000FF", "#FF0000", "#00FF00", "#808080", "#e8927c", "#ABC", "blue", "", null });

var hexPattern = new Regex("^#[0-9A-F]{6}$");
var defaultLight = ThemePalette.Build(ThemePalette.DefaultBrand, false);
var defaultDark = ThemePalette.Build(ThemePalette.DefaultBrand, true);
var lowest = 99.0;
var lowestName = "";
foreach (var brand in brands)
{
	foreach (var dark in new[] { false, true })
	{
		var name = $"brand {(brand == null ? "null" : "'" + brand + "'")} {(dark ? "dark" : "light")}";
		var palette = ThemePalette.Build(brand, dark);
		var problems = new List<string>();

		// exactly the 31 keys, every value #RRGGBB
		if (palette.Count != allKeys.Count) problems.Add($"{palette.Count} keys, expected {allKeys.Count}");
		foreach (var key in allKeys)
		{
			if (!palette.ContainsKey(key)) problems.Add($"missing {key}");
			else if (!hexPattern.IsMatch(palette[key])) problems.Add($"{key} = '{palette[key]}' is not #RRGGBB");
		}

		if (problems.Count == 0)
		{
			foreach (var (text, back, minimum) in pairs)
			{
				var ratio = ColorMath.ContrastRatio(palette[text], palette[back]);
				if (minimum == 4.5 && ratio < lowest)
				{
					lowest = ratio;
					lowestName = $"{name}: {text} on {back}";
				}
				if (ratio < minimum) problems.Add($"{text} on {back} is {ratio:0.00}:1 (needs {minimum})");
			}

			// the status colours never change with the brand (Q8)
			var defaults = dark ? defaultDark : defaultLight;
			foreach (var status in new[] { "color-success", "color-success-soft", "color-warning", "color-warning-soft", "color-danger", "color-danger-soft" })
			{
				if (palette[status] != defaults[status]) problems.Add($"{status} changed to {palette[status]}");
			}

			// the same input twice gives the same answer
			var again = ThemePalette.Build(brand, dark);
			foreach (var key in allKeys)
			{
				if (again[key] != palette[key]) problems.Add($"{key} differs on a second call");
			}
		}

		Check(name + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : ""), problems.Count == 0);
	}
}

// Review fix: 23 chosen brands aren't enough (the review's random sweep found pairs these missed). So also 3,000 random
// brand colours (the same ones every run: fixed seed), light and dark, against every pair above.
var random = new Random(2026);
var sweepFailures = new List<string>();
for (var n = 0; n < 3000; n++)
{
	var brand = "#" + random.Next(0, 0x1000000).ToString("X6");
	foreach (var dark in new[] { false, true })
	{
		var palette = ThemePalette.Build(brand, dark);
		foreach (var (text, back, minimum) in pairs)
		{
			var ratio = ColorMath.ContrastRatio(palette[text], palette[back]);
			if (ratio < minimum) sweepFailures.Add($"{brand} {(dark ? "dark" : "light")}: {text} on {back} {ratio:0.00}:1");
		}
	}
}
Check($"3,000 random brands, light + dark: every pair readable [{sweepFailures.Count} failed{(sweepFailures.Count > 0 ? ", e.g. " + string.Join("; ", sweepFailures.Take(3)) : "")}]",
	sweepFailures.Count == 0);

// a broken brand falls back to the coral default exactly
foreach (var broken in new string?[] { "blue", "", null, "#GGGGGG" })
{
	foreach (var dark in new[] { false, true })
	{
		var palette = ThemePalette.Build(broken, dark);
		var defaults = dark ? defaultDark : defaultLight;
		var same = palette.Count == defaults.Count;
		foreach (var key in defaults.Keys)
		{
			if (!palette.ContainsKey(key) || palette[key] != defaults[key]) same = false;
		}
		Check($"broken brand {(broken == null ? "null" : "'" + broken + "'")} {(dark ? "dark" : "light")} = the coral palette", same);
	}
}

// a different brand really changes the accent (the brand is used, not ignored)
var blue = ThemePalette.Build("#7FB2E5", false);   // a clear sky blue (any blue would do)
Check($"a blue brand gives a blue-ish accent, not coral [got {blue["color-accent"]}]", blue["color-accent"] != defaultLight["color-accent"] && IsBlueish(blue["color-accent"]));

// ── 5. accent idea 1 (2026-12-18): every theme's button is as light and as strong as coral's ──
// OKLCH = lightness (0 black - 1 white), strength / chroma (0 grey - about 0.3 vivid), hue (0-360). Unlike HSL, the same
// lightness LOOKS equally light for every hue, so "coral's lightness + coral's strength" gives buttons that look equally strong.
var oklchRoundTripOk = true;
foreach (var hex in new[] { "#E8927C", "#000000", "#FFFFFF", "#0000FF", "#FFFF00", "#808080", "#2C1A0E" })
{
	ColorMath.TryParseHex(hex, out var rgb);
	var back = ColorMath.ToHex(ColorMath.FromOklch(ColorMath.ToOklch(rgb)));
	if (back != hex)
	{
		oklchRoundTripOk = false;
		Console.WriteLine($"     {hex} -> OKLCH -> {back}");
	}
}
Check("OKLCH there and back gives the same colour (7 colours)", oklchRoundTripOk);
var coralOklch = ColorMath.ToOklch(coral);
Check($"coral in OKLCH is about L 0.743, C 0.110, H 35 [got {coralOklch.L:0.000}, {coralOklch.C:0.000}, {coralOklch.H:0}]",
	Math.Abs(coralOklch.L - 0.743) < 0.002 && Math.Abs(coralOklch.C - 0.110) < 0.002 && Math.Abs(coralOklch.H - 35.1) < 0.5);
Check("pure blue is on screen, L 0.5 C 0.3 green isn't", ColorMath.IsOnScreen(ColorMath.ToOklch((0, 0, 1))) && !ColorMath.IsOnScreen((0.5, 0.3, 140)));

foreach (var dark in new[] { false, true })
{
	var mode = dark ? "dark" : "light";
	// coral's own button: light #E8927C, dark #EE9C86
	var targetLightness = dark ? 0.769 : 0.743;
	var buttonProblems = new List<string>();
	foreach (var swatch in swatches)
	{
		if (swatch == ThemePalette.DefaultBrand) continue;   // coral keeps its hand-picked colours
		var palette = ThemePalette.Build(swatch, dark);
		ColorMath.TryParseHex(palette["color-accent"], out var accentRgb);
		ColorMath.TryParseHex(swatch, out var swatchRgb);
		var accent = ColorMath.ToOklch(accentRgb);
		var swatchHue = ColorMath.ToOklch(swatchRgb).H;
		var hueGap = Math.Abs(accent.H - swatchHue);
		if (hueGap > 180) hueGap = 360 - hueGap;
		if (Math.Abs(accent.L - targetLightness) > 0.02 || accent.C < 0.10 || hueGap > 5)
		{
			buttonProblems.Add($"{swatch} -> {palette["color-accent"]} (L {accent.L:0.000}, C {accent.C:0.000}, hue {hueGap:0}° off)");
		}
	}
	Check($"{mode}: every swatch's button has coral's lightness + strength, its own hue [{(buttonProblems.Count == 0 ? "all" : string.Join(", ", buttonProblems))}]",
		buttonProblems.Count == 0);
}

// the point of it: in light mode the button stands out from the top bar about as much as coral's (2.1:1), not 1.5-1.7:1
var weakButtons = new List<string>();
foreach (var swatch in swatches)
{
	var palette = ThemePalette.Build(swatch, false);
	var standsOut = ColorMath.ContrastRatio(palette["color-accent"], palette["color-bar"]);
	if (standsOut < 1.9) weakButtons.Add($"{swatch} {standsOut:0.00}:1");
}
Check($"light: every swatch's button stands out from the bar at least 1.9:1 [{(weakButtons.Count == 0 ? "all" : string.Join(", ", weakButtons))}]", weakButtons.Count == 0);

// a grey theme keeps a grey button (a grey has no real hue, so making it "as strong as coral" would invent a colour)
foreach (var dark in new[] { false, true })
{
	ColorMath.TryParseHex(ThemePalette.Build("#808080", dark)["color-accent"], out var greyAccent);
	var greyStrength = ColorMath.ToOklch(greyAccent).C;
	Check($"grey brand {(dark ? "dark" : "light")}: the button stays grey [strength {greyStrength:0.000}]", greyStrength < 0.02);
}

// changing the returned dictionary must not change the next answer (each call gets its own copy)
var first = ThemePalette.Build(ThemePalette.DefaultBrand, false);
first["color-bg"] = "#000000";
Check("editing one answer doesn't change the next", ThemePalette.Build(ThemePalette.DefaultBrand, false)["color-bg"] == "#FFFAF7");

// dotnet run -- --preview preview.html : also writes a page showing each swatch as a tiny Home screen, light and dark,
// so the user can see the 8 suggested brand colours before OKing them (the file is git-ignored, like screenshots)
if (args.Length == 2 && args[0] == "--preview")
{
	var page = new System.Text.StringBuilder();
	page.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Brand colours</title><style>");
	page.Append("body{margin:0;padding:24px;font:15px/1.4 system-ui,sans-serif;background:#f6f6f4;display:grid;grid-template-columns:repeat(auto-fill,minmax(270px,1fr));gap:16px}");
	page.Append(".m{border-radius:16px;overflow:hidden;box-shadow:0 0 0 1px #0001}.b{padding:10px 14px;font-weight:700}.c{padding:12px 14px;display:flex;flex-direction:column;gap:8px}");
	page.Append(".r{display:flex;justify-content:space-between;align-items:center;padding:8px 10px;border-radius:10px}.btn{border-radius:10px;padding:8px 14px;font-weight:600;text-align:center}");
	page.Append("</style></head><body>");
	foreach (var swatch in swatches)
	{
		foreach (var dark in new[] { false, true })
		{
			var p = ThemePalette.Build(swatch, dark);
			page.Append($"<div class=\"m\" style=\"background:{p["color-bg"]};color:{p["color-text"]}\">");
			page.Append($"<div class=\"b\" style=\"background:{p["color-bar"]}\">{swatch} {(dark ? "dark" : "light")}</div><div class=\"c\">");
			page.Append($"<div class=\"r\" style=\"background:{p["color-surface"]}\"><span>Pink bunny</span><span style=\"color:{p["color-warning"]};font-weight:600\">2</span></div>");
			page.Append($"<div class=\"r\" style=\"background:{p["color-row-group"]}\"><span style=\"color:{p["color-accent-text"]}\">Bunnies</span><span style=\"color:{p["color-text-muted"]}\">3 items</span></div>");
			page.Append($"<div style=\"display:flex;gap:8px\"><span class=\"r\" style=\"flex:1;background:{p["color-card-1"]}\">$498</span><span class=\"r\" style=\"flex:1;background:{p["color-card-2"]}\">25</span><span class=\"r\" style=\"flex:1;background:{p["color-card-3"]}\">7</span></div>");
			page.Append($"<div class=\"btn\" style=\"background:{p["color-accent"]};color:{p["color-on-accent"]}\">Save product</div>");
			page.Append($"<div class=\"r\" style=\"background:{p["color-toast"]};color:{p["color-on-toast"]}\"><span>Bee keychain deleted</span><b style=\"color:{p["color-toast-action"]}\">Undo</b></div>");
			page.Append("</div></div>");
		}
	}
	page.Append("</body></html>");
	File.WriteAllText(args[1], page.ToString());
	Console.WriteLine($"preview written: {args[1]}");
}

Console.WriteLine($"lowest text pair: {lowest:0.00}:1 ({lowestName})");
// ── Task 7: when a button may buzz the phone (P2-D10) ──
Check("haptics: Android buzzes", Blazor_Maui_Inventory_webapp.Services.Haptics.HapticRules.ShouldBuzz("Android", reduceMotion: false));
Check("haptics: iPhone buzzes", Blazor_Maui_Inventory_webapp.Services.Haptics.HapticRules.ShouldBuzz("iOS", reduceMotion: false));
Check("haptics: never on Windows", !Blazor_Maui_Inventory_webapp.Services.Haptics.HapticRules.ShouldBuzz("WinUI", reduceMotion: false));
Check("haptics: never with reduce motion on", !Blazor_Maui_Inventory_webapp.Services.Haptics.HapticRules.ShouldBuzz("Android", reduceMotion: true));
Check("haptics: an unknown platform doesn't buzz", !Blazor_Maui_Inventory_webapp.Services.Haptics.HapticRules.ShouldBuzz("Tizen", reduceMotion: false));

Console.WriteLine($"{passed}/{total} passed");
return passed == total ? 0 : 1;

static bool IsBlueish(string hex)
{
	ColorMath.TryParseHex(hex, out var rgb);
	var hsl = ColorMath.ToHsl(rgb);
	return hsl.H > 180 && hsl.H < 240;
}
