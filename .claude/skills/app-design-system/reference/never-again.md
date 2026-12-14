# Never again: the 16 rules

From the user's list of bad UI in the old app (`claude-notes/app-v2/03-design-and-skills.md` section 3). Every screen follows all
of them. The ones a machine can check are checked by `uicheck` (marked "checked").

1. **Words:** no technical words in messages ("server", "HTTP", "cache", "sync", "404"). Say what happened in plain words and what
   to do next. (One exception: **"Sync problems"** is the user's own name for that page and its menu item (NOTIF-2 / 8), so it
   may be used as a name. Sentences still say it plainly: "is sent when you're back online", not "syncs".)
2. **Colours:** only the theme tokens, never a raw colour in a page. Every page uses the same tokens the same way.
   *(Checked: `node cssrules.mjs` in `claude-notes/app-v2/minitests/p2/uicheck` finds no `#`, `rgb(`, `rgba(`, `hsl(` or `hsla(`
   in `Components/UI/*.razor.css` or `wwwroot/css/ui.css`.)*
3. **Targets:** anything tappable is at least 44 x 44 px, and the whole row / card is the target, not a tiny box inside it.
   *(Checked.)*
4. **Dropdowns:** the action button (Apply) is always visible; only the options scroll, with a fade at the scroll edge.
5. **Every** input, select, multi-select and dropdown uses the shared styled component. No browser-default controls.
6. **Inline buttons stay inline:** a + next to an input never wraps onto its own line; on narrow screens the input shrinks first.
7. **Phones first:** every screen checked at phone width (390 px). Edit lists are 1 column (2 at most) on phones. Tables either fit
   with no sideways scroll (Sale History) or scroll sideways *on purpose* (the inventory table), never by accident, and an expanded
   row never stretches its card. *(Checked: no sideways page scroll.)*
8. **Menus close** when you pick something.
9. **Centring:** tab strips and toolbars span the full width of the card they belong to.
10. **No spinners:** every loading screen is a skeleton of the real layout. *(Checked.)*
11. **No emoji as icons:** use real SVG icons from one icon set (Lucide until the designer's set). *(Checked.)*
12. **Decoration earns its place:** every line, icon or badge on a card means something; if it doesn't, it goes.
13. **Charts:** times always in clock order for that market (a market past midnight runs 6 PM to 1 AM, not 12 AM first).
14. **Lists aren't capped at 10:** show everything with infinite scroll, or a clear "show all".
15. **One spacing scale** (4, 8, 12, 16, 24, 32, 48) and one type scale (13, 15, 16, 18, 20, 28, 44); nothing in between.
16. **No footer.**

Also checked (not on the list, but always): text contrast >= 4.5:1; the focus ring, icons and chevrons >= 3:1 (the soft outlines
are the user's choice: see SKILL.md).
