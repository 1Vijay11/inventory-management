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

## 5. Explain the flow
- The user reviews all code and needs a **detailed understanding of the flow**.
- For each feature, keep a flow doc (like `market-mode/05-cache-flow-explained.md`) in plain English:
  what calls what, where data is saved, what happens offline, and why.
- The user will read it, rewrite parts in their own words and ask questions. Update the doc when the code changes.

## 6. Out of scope until the user says so
Better auth, CSV import/export, design/theme changes, and everything in `IdeasExplanied/RandomThoughts.md`.

## 7. Keep these notes alive
After every step: update `project-status.md`, log decisions in `decisions-log.md`, update the flow doc.
