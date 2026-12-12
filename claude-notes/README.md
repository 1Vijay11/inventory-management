# claude-notes — start here

This folder is Claude's memory for this project. Any new chat should be able to read this folder
and know exactly what is going on, what was decided, and what to do next.

## Files

| File | What it is |
|---|---|
| `working-rules.md` | How the user wants Claude to work (style, process, review). Read every time. |
| `app-v2/` | **App v2 (started 2026-12-11): the big next round.** UI revamp + themes, optional SKU, optional fields, setup wizard, Excel import/export, notifications, admin, subscription, Square, tests, website. Start at `app-v2/README.md`. |
| `project-status.md` | Where we are right now. What's done, what's next. **Update after every step.** |
| `decisions-log.md` | Dated list of decisions (and why), plus open questions waiting on the user. |
| `known-issues.md` | **Bugs and ideas written down to fix LATER** (not in a plan yet): KI-1 account switch keeps the old account's market / filters / settings, and smaller items. |
| `market-mode/01-market-plan.md` | The market mode plan: phases and steps, in order. |
| `market-mode/02-backend-endpoints.md` | Exact Django endpoints for market mode: URLs, request bodies, JSON replies. |
| `market-mode/03-models-and-cache.md` | Every C# model, SQLite cache table and service for market mode. |
| `market-mode/04-stats-in-csharp.md` | Each market stat the old Python worked out, and how C# will work it out instead. |
| `market-mode/05-cache-flow-explained.md` | Plain-English walk through the market cache flow (read, online write, later offline write). For the user to read later. |
| `market-mode/06-offline-write-cache.md` | M9: every class added/changed for offline market writes, why it exists, the blocking rules, 404 handling, test steps. |
| `cache-flow-complete.md` | **The whole app's cache in one document**: storage, reads, writes, outbox, sync loop, blocking, id swaps, Sync Issues, file map. |
| `auth/01-auth-plan.md` | **Auth plan** (Google sign-in, verified email, linking, 2FA, legal, security, Apple later): steps A0–A12, app side + backend steps. |
| `auth/02-backend-auth.md` | Auth backend detail: packages, settings, models, every endpoint body/reply, limits, tests. |
| `auth/03-auth-flow-explained.md` | Plain-English auth flow: sign in, code, every request, logout, 401, devices, Google, linking, Account page (A1–A9). For the user to read. |
| `auth/04-a10-security-plan.md` | A10 security sweep split into mini-steps (A10a–A10k), each with what changes, why, and a mini test. |
| `roadmap-to-launch.md` | **The plan now (trimmed 2026-11-28)**: Part 1 files (compression + private R2 storage, K1–K5) and Part 2 legal & publishing (L1–L8 + the 3 server prerequisites). Nothing else is planned. |
| `legal/01-legal-security-audit-plan.md` | **Legal + security audit (Canada only, 2026-11-28)**: laws that apply, full data map, 24 gaps (G1–G24) with fixes, contents of every legal document, full step order, decisions D-1–D-7, launch checklist. Adds to the roadmap. |
| `legal/03-legal-pages-plan.md` | Legal pages served by Django + app links, Terms check as the default for every view (W001 safety net), "What's changed" on re-accept. **How to publish a policy change.** |
| `legal/drafts/` | **L2 notes** (the documents themselves moved to `Inventory_management_django_backend/legal_documents/`): Privacy Policy, Terms, delete-account, home page (English + French) + README (placeholders, `needs K` sentences, claim → code, lawyer questions). |
| `legal/internal/` | **L3 internal documents** (not public): privacy management, breach plan + register, request procedures + log, service providers, Quebec assessment. |
| `auth/06-stage-a-test-checklist.md` | **Stage A**: one checklist to test all built-but-untested auth (A9b–A9f, A10). Next thing the user does. |
| `auth/05-a10k-private-media-plan.md` | A10k: making photos + pattern files private (download views, R2 vs Render disk, upload limits, K1–K4). |
| `audit/01-auth-architecture-review.md` | **Security audit Phase 1 (2026-11-30)**: strict review of auth / 2FA / Google: what's good (W1–W12), findings A-1…A-19, every auth table judged, proposed cleaner design. |
| `audit/02-audit-plan.md` | **Security audit plan**: phases 1–6, the launch checklist filtered for this stack, test catalogue, tooling, questions Q1–Q20 (answered 2026-11-30). |
| `audit/03-findings-log.md` | **Audit results (Phases 2+3)**: 64 checks, 41 held, 22 proven bugs, severity table, what still needs the user (Phase 4). |
| `audit/04-change-plan.md` | **What to change and how (no code)**: workstreams W1–W13, each with problem, why, the new flow step by step, data/app changes, re-tests, build order. |
| `audit/06-fix-plan.md` | **The fix plan**: 12 stages / ~30 tasks (F0–F12), each with files, function names, mini-steps and a mini test; 12 decisions (D1–D12) to confirm first. |
| `audit/07-f6-snippets.md` | **Stage 6 (Google) code, every snippet** with where / what it replaced / why, copied straight from the files (2026-12-01). |
| `audit/08-phase4-checklist.md` | **Phase 4: the tests only the user can do** (admin account A-11, every open app test from Stages 3–11, real Google, app behaviour T-CLI-1…8), with "you should see" for each. |
| `audit/05-suggested-tests.md` | **Test ideas** for the future backend + frontend suites (hundreds, by area, ★ = run in the audit, ⚠ = fails today). |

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
