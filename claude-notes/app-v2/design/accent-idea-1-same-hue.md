> **Applied 2026-12-18** (user: "lets apply idea 1"), after first parking it to try idea 2. Decisions: `decisions-log.md` 2026-12-18. Grey brands keep a grey button (open question 2). Mockup: `accent-idea-1-same-hue-mockup.html`.

# Plan: a button colour that stands out, for every theme

## The problem
- Coral uses hand-picked colours; the other 7 swatches go through `ThemePalette.AddAccent`, which just uses the swatch itself.
- The swatches are lighter (L 0.80–0.84) and weaker (strength 0.05–0.08) than coral (L 0.74, strength 0.11).
- So their buttons stand out from the tinted backgrounds only ~1.5–1.7 : 1, against coral's 2.1 : 1.

## The rule (from the research: Material You, OKLCH guides)
- Keep the hue of the picked colour. Give the button coral's lightness and strength, measured in OKLCH.
- Light mode: L 0.743, strength 0.110 (coral #E8927C). Dark mode: L 0.769, strength 0.104 (dark coral #EE9C86).
- If a hue can't get that strong on screen (some blues/greens), use the strongest it can manage at that lightness.
- The existing step-by-step "is the text on it readable (4.5 : 1)" check stays as the safety net.
- Hover: a small lightness step towards the text colour, like today.
- Backgrounds, text colours, status colours and the 8 swatches themselves do not change.
- Coral keeps its hand-picked palette (the rule gives the same colour anyway).

## Steps (after the mockup is approved)
1. Mockup page (done for review): all 8 themes, old vs new button, light and dark.
2. Write this plan into `claude-notes/` (new flow doc section + decisions-log entry).
3. `ColorMath`: add plain `ToOklch` / `FromOklch` and an "is this on screen" check, commented, no clever code.
4. `ThemePalette.AddAccent`: start from brand hue + coral's lightness + coral's strength instead of the raw swatch.
5. `themecheck` first (fails first): every theme's button stands out from the bar / page at least ~2 : 1,
   dark text on it still >= 4.5 : 1, light and dark, all 8 swatches plus odd colours (pure yellow, near-white, grey).
6. Run themecheck + uicheck (light + dark) on Settings and Home; screenshot a few themes.
7. Update project-status.md, decisions-log.md, tokens.md (how color-accent is worked out).

## Open questions for you
- Happy with every theme's buttons being exactly as strong as coral, or a touch softer for the pastel themes?
- A grey-ish picked colour (strength near 0) stays grey on buttons. OK, or should buttons always get some colour?
- Later option (not in this step): a hue-shifted button colour (e.g. powder blue theme with lilac buttons).
