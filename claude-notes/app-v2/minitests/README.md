# Mini tests (app v2)

Every v2 step ends with a **mini test**: a small script or a short "you should see" check that proves the step works. They live here,
one folder per feature, so they **survive** (Claude's scratchpad gets wiped: the audit's phone-side checks were lost that way) and so
they can be turned into real tests when the test suites are built (TEST-1 backend, TEST-2 xUnit).

| Folder | Feature |
|---|---|
| `p1-prep/` | Seed data, cache versions, "please update" check, bugs B-2 / B-3 |
| `data-1/` | Optional text SKU |

## How to run the server-side ones

From `Inventory_management_django_backend/` (the venv's Python):

```bash
# scripts that use Django directly (models, call_command): run them inside the Django shell
venv/Scripts/python.exe manage.py shell -c "exec(open('../claude-notes/app-v2/minitests/p1-prep/t_seed.py').read())"

# scripts that talk to a running server over HTTP: start the server first, then
venv/Scripts/python.exe ../claude-notes/app-v2/minitests/p1-prep/t_app_version.py
```

Each script prints one line per check (`PASS` / `FAIL`) and a total at the end. A script never touches the production database
(the seed command refuses anything that isn't on this computer).
