# Working rules — how the user wants Claude to work

These come straight from the user. Follow them in every chat.

## 1. Plan, then write
- Never start coding without a written plan in `claude-notes/`. Without a plan, Claude drifts off and does its own thing.
- Plans should explain the **ideas and reasons**, not just the list of files.
- Work in small steps the user can review one at a time. Finish a step, let the user review it, then move on.

## 2. Simple language, simple code
- The user is still learning and wants to understand and **be able to rewrite every line** Claude writes.
- Readable beats advanced. Prefer:
  - plain `foreach` loops and `if` statements over long LINQ chains (a short `.Where(...)` or `.Sum(...)` is fine)
  - one job per method, with a clear name
  - normal classes over records/tuples/generics tricks (the existing `(bool Success, X? Result, string? Error)` return shape is fine, it's already used everywhere)
  - comments that say **why**, in plain words, like the existing code does
- Don't merge things together just to save lines.

## 3. Copy what already exists
- Products / categories / subcategories already have: cache-first reads, background refresh, an outbox ("entry box"),
  negative ids for new things (`-1`, `-2` ...), id swap after sync, and C#-side grouping (`ProductListBuilder`).
- New features (market mode) should **reuse the same ideas, names and layout** so everything reads the same.

## 4. Backend rule (current direction)
- The API only hands out **model data** — one GET per model, only the fields that model actually has. No stats, no totals, no grouping.
- **All stats/totals/grouping are done in C#**, not Django.
- One exception kind is fine: when the C# model is shaped differently on purpose (e.g. Product + SubCategory grouping), the C# side owns that logic.
- Endpoints that only existed to feed the old stats pages can be removed once the C# version is proven.
- **Applies to plans too (user, 2026-12-11):** Claude's first DATA-1 plan kept a `suggested-sku` endpoint and DATA-4 had a combined
  "everything at start-up" GET; both were wrong. The app is fully cached, so it works these out itself. For a data change, the server
  side is normally just: **model + migration, serializer, view checks**. Before planning any new endpoint, ask: "could the app work
  this out from its cache?" If yes, no endpoint.

## 5. Explain the flow
- The user reviews all code and needs a **detailed understanding of the flow**.
- For each feature, keep a flow doc (like `market-mode/05-cache-flow-explained.md`) in plain English:
  what calls what, where data is saved, what happens offline, and why.
- The user will read it, rewrite parts in their own words and ask questions. Update the doc when the code changes.

## 6. Out of scope until the user says so
~~Better auth~~ (now planned: `auth/`). ~~CSV import/export, design/theme changes, RandomThoughts.md~~: all brought into scope by
`app-v2/` on 2026-12-11 (still plan-first, step by step).

## 6b. The old web app does not exist for Claude (user, 2026-11-28)
Never change the old Django web app (the HTML pages: `inventory/views.py`, `inventory/urls.py`, `forms.py`, `templates/inventory/`), and
don't plan, test or reason around it. The user is discontinuing it; only the MAUI app and the API matter. Public pages the APP needs
(legal pages, activation link, Google sign-in steps) belong to the app's backend, not to the old web app.

## 6c. Git (user, 2026-12-11)
- Claude may **commit and create branches whenever** (pushing still needs the user's OK).
- **Risky features are built on their own branch** until they're proven to work, so going back is easy. `main` stays the
  known-good version.
- Never commit secrets (`.env`), uploaded media, or Visual Studio's `.vs/` cache (all in `.gitignore`).
- **Merging into `main` (user, 2026-12-11, updated):** once a feature branch is finished, **reviewed by ONE review agent on that branch's diff only** (full multi-agent sweep ~monthly, user 2026-12-12: cost)
  its findings fixed, and it **compiles and passes its checks**, Claude merges it into `main` without
  asking. The user is the final check after that; the commit history is the way back if something's wrong.
- Branches that are **not finished stay open** until the feature is done; never merge half a feature.
- **One branch at a time.** Finish and merge the current branch before starting the next (the exception: a mock/test feature the
  user is trying outside the plan). This keeps merges conflict-free and nothing gets lost.
- Pushing to GitHub still needs the user's OK.

## 6d. App v2 working mode (user, 2026-12-11)
- Small steps + mini tests stay. For **big rewrites** (whole pages, the stylesheet) Claude explains the new structure in the flow doc
  and walks through the important parts, instead of pasting every line as a snippet.
- Later (once features are done) the user writes a **short summary of each file entirely in their own words**. Claude never writes
  these.
- **Every bug found goes into `app-v2/05-bug-and-test-log.md` the same day.** Tests come after the main changes.
- Each feature's plan includes its Privacy Policy update (EN + FR) when it adds new data.

## 7. Keep these notes alive
After every step: update `project-status.md`, log decisions in `decisions-log.md`, update the flow doc.

## 8. Auth work: snippets only, tiny steps (user, 2026-11-22)
- **Claude never changes code on the user's device.** The only files Claude may write there are its own planning/notes
  markdown in `claude-notes/`.
- Code is sent as **snippets** with where it goes and what it replaces. The user adds it himself, to learn it.
- **Small steps, each with a mini test**, so the user sees progress and how the pieces connect, and can ask questions.
- This is the user's first auth build: keep the logic as basic as possible (plain `if`s, numbered steps, no clever code), and
  explain what each snippet does and why. Use something more advanced only when there's no simple way, and say why.
- **Update 2026-11-22 (from A8a):** the user said Claude may now **apply code changes directly on the device**, but must **still
  send every snippet it wrote** (what changed, where, and why), exactly like before, so the user can read and learn it.
  Small steps + mini tests stay the same.

