# claude-notes — start here

This folder is Claude's memory for this project. Any new chat should be able to read this folder
and know exactly what is going on, what was decided, and what to do next.

## Files

| File | What it is |
|---|---|
| `working-rules.md` | How the user wants Claude to work (style, process, review). Read every time. |
| `project-status.md` | Where we are right now. What's done, what's next. **Update after every step.** |
| `decisions-log.md` | Dated list of decisions (and why), plus open questions waiting on the user. |
| `market-mode/01-market-plan.md` | The market mode plan: phases and steps, in order. |
| `market-mode/02-backend-endpoints.md` | Exact Django endpoints for market mode: URLs, request bodies, JSON replies. |
| `market-mode/03-models-and-cache.md` | Every C# model, SQLite cache table and service for market mode. |
| `market-mode/04-stats-in-csharp.md` | Each market stat the old Python worked out, and how C# will work it out instead. |
| `market-mode/05-cache-flow-explained.md` | Plain-English walk through the market cache flow (read, online write, later offline write). For the user to read later. |
| `market-mode/06-offline-write-cache.md` | M9: every class added/changed for offline market writes, why it exists, the blocking rules, 404 handling, test steps. |
| `cache-flow-complete.md` | **The whole app's cache in one document**: storage, reads, writes, outbox, sync loop, blocking, id swaps, Sync Issues, file map. |

## Older docs (history, still useful)

These are inside the MAUI project and describe the product/category caching that is already built:

- `Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/Claude outputs/offline-caching-plan.md`
  — the big plan for the product outbox, idempotency, negative ids (§4), and a section on market mode (§8).
- `.../Claude outputs/phase-a-findings-log.md` — bugs found while building the read cache.
- `.../IdeasExplanied/RandomThoughts.md` — the user's own future-feature list. **Don't build those unless asked.**

## How to pick up in a new chat

1. Read `working-rules.md`, then `project-status.md`.
2. Find the "Next step" in `project-status.md` and open the plan doc it points to.
3. If that step has no detailed plan yet, **write the plan first** and get the user's OK, then code.
