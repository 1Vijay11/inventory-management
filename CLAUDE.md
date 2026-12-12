# CLAUDE.md — read this first, every chat

This repo is an inventory + market-sales app being moved from a Django web app to a
**Blazor MAUI app** (C#) that talks to a **Django REST API**.

- `Inventory_management_django_backend/` — Django. Only `api_views.py` / `api_url.py` / `serializers.py` matter for the app.
- `Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/` — the MAUI app.

## Before doing ANYTHING, read these (in order)

1. `claude-notes/README.md` — index of every note, and where we are right now.
2. `claude-notes/working-rules.md` — how the user wants Claude to work. **Not optional.**
3. `claude-notes/project-status.md` — what is done, what step is next.

## The 4 rules that matter most (full list in working-rules.md)

1. **Plan first, then code.** No code until a written plan for that step exists in `claude-notes/` and the user agreed to it.
2. **Simple, readable code over clever code.** The user is learning and must understand and be able to rewrite every line.
   No fancy LINQ chains, no clever generics, no one-liners that hide logic. Comment the *why*.
3. **Copy existing patterns.** Products / categories / subcategories already solved caching, the outbox, negative ids,
   and grouping (`ProductListBuilder`). New code should look like that code.
4. **Keep the notes current.** After each step: update `project-status.md`, add to `decisions-log.md`,
   and update the matching flow doc so the user can look back and understand it.
5. **Never touch the old Django web app** (its HTML pages: `inventory/views.py`, `inventory/urls.py`, `forms.py`,
   `templates/inventory/`). It's being discontinued; only the MAUI app + the API exist. Don't change it, plan around it,
   test it, or use it as a reason for anything. (User, 2026-11-28.)
