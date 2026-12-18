# App v2: start here

This folder holds the big "version 2" round of work: the full UI revamp, themes, setup pages, optional fields, optional SKU,
Excel import/export, notifications, admin, subscriptions, Square, tests, and the website.

It started on **2026-12-11** from the user's notes app dump. Nothing in here is built yet.

## Where we are

| Stage | What | Status |
|---|---|---|
| 1 | Clean up the user's notes into one tidy wishlist (`01-wishlist.md`) | ✅ draft written 2026-12-11, user to check |
| 2 | Go through the project, find gaps, ask questions, make suggestions (`02-gaps-and-questions.md`) | ✅ rounds 1 + 2 answered 2026-12-11. **Round 3 open: Q28–Q34 + concerns C-new-1…5 (Part E/F)** |
| 3 | Design research: skills to install, motion rules, design rules (`03-design-and-skills.md`) | ✅ draft written 2026-12-11 |
| 4 | The full plan: order of work, one plan file per feature | ✅ written 2026-12-11, **waiting for the user's OK**: `06-master-plan.md` + `features/P1-prep.md`, `features/DATA-1-optional-sku.md` (detailed) + `features/DATA-4-…`, `features/DATA-2-…` (design level) |

## Files

| File | What it is |
|---|---|
| `01-wishlist.md` | **Everything the user wants**, cleaned up and grouped, each with an id (e.g. `DATA-1`). The user's words, tidied. Claude's suggestions are marked ⭐. |
| `02-gaps-and-questions.md` | What Claude found in the code that changes the plan, numbered questions (with Claude's pick for each), push-back, and new ideas. |
| `03-design-and-skills.md` | Design skills worth installing (and a warning about them), how each motion / UX law from the user's list applies to this app, and the "never again" design rules from the user's bad-UI list. |
| `04-carried-over.md` | Everything still open from the old roadmap, audit and known issues: steps, questions, concerns, where test ideas live. |
| `05-bug-and-test-log.md` | **Running log: every bug found during v2 gets a row the same day**, so a test can be written for it later. Plus test ideas from planning. |
| `06-master-plan.md` | **The order of work**: the build loop, phases 0–7, architecture decisions AD-1…AD-14, where every wishlist id lands, risks. |
| `features/` | One plan file per feature, written when its turn comes. Now: `P1-prep.md` + `DATA-1-optional-sku.md` (step by step), `DATA-4-settings-and-profiles.md` + `DATA-2-product-fields.md` (design + open questions). |
| `features/P3-3-home-page-plan.md` | **3.3 Home page plan** (built, merged 2026-12-16). |
| `design/accent-idea-*.md` + `-mockup.html` | **Contrast / button colour experiments** (2026-12-18). Idea 1 (same hue, coral's strength) is **applied** (2026-12-18); idea 2 (a totally different contrast colour) is an experiment page. |
| `features/P3-4-add-edit-product-plan.md` | **3.4 Add / Edit Product plan** (2026-12-16, all picks) + mockups `design/product-form-mockups.html`. |
| `flows/` | *(as features get built)* Plain-English flow doc per feature, for the user to read later. |
| `snippets/` | Every code change of a feature, with where / what / why (working rules §8). Now: `P1-prep-snippets.md`. |
| `minitests/` | *(as features get built)* Every mini test script, kept so it can become a real test in TEST-1 / TEST-2. |

## ⏰ Reminders for Claude

- **When the UI refactor (DS) starts:** remind the user to install the design skills listed in `03-design-and-skills.md` §1
  (Claude reads each one fully first), and write our own project design skill.
- **Every bug found:** add it to `05-bug-and-test-log.md` the same day (user, 2026-12-11).
- **Apple is published first** (Q2): every plan says how it works on iPhone, even before the Mac arrives.

## How to add a new idea at any time

1. Add it to `01-wishlist.md` under the right group, with the next free id for that group (e.g. `HOME-6`).
2. Mark it `💡 new, not discussed` until we've talked about it.
3. If it raises a question, add the question to the bottom of `02-gaps-and-questions.md`.
4. Once it's planned, its row points at its file in `features/`.

Nothing in here is set in stone. The user said so, and suggestions are welcome both ways.

## How this fits with the older notes

- The old `roadmap-to-launch.md` (2026-11-28) said "only files + legal are planned, nothing else". **This folder brings back**
  things that were removed from that plan on purpose (admin dashboard, Square, testing phase, Apple). See question Q1.
- Still open from before: the user's Phase 4 app tests (`audit/08-phase4-checklist.md`), K4 (R2 storage), K5 (old pattern files),
  the legal / publishing steps L1–L8, and the known issues KI-1…KI-5 (`known-issues.md`). KI-1 (settings shared between accounts) is
  folded into `DATA-4` here because the new settings work has to fix it anyway.
