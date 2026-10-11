# 01 — Commands

The commands I always forget the exact syntax for. Run from the project root
(where `manage.py` lives) unless noted.

---

## Virtual environment

### Create a venv (only once, when setting up)

```bash
    python -m venv venv
```

### Activate the venv (every session)

```bash
# Windows (PowerShell)
venv\Scripts\Activate.ps1

# Windows (cmd)
venv\Scripts\activate.bat
```

Prompt should now start with `(venv)`.

### Deactivate

```bash
deactivate
```

### Install everything from requirements.txt

```bash
pip install -r requirements.txt
```

### Save current installed packages to requirements.txt

```bash
pip freeze > requirements.txt
```

---

## Django management commands

### Run the dev server

```bash
python manage.py runserver
```

Serves at `http://127.0.0.1:8000/`. Ctrl+C to stop.

### Make migrations (after changing models.py)

```bash
python manage.py makemigrations
```

This **creates** the migration files. It doesn't touch the database yet.

### Apply migrations (actually change the database)

```bash
python manage.py migrate
```

Runs any unapplied migrations against the current DB.

> If I ever add a new model, edit an existing one, add/remove a field, or
> change a field's options — I need both commands, in order:
> `makemigrations` then `migrate`.

### Create the admin superuser

```bash
python manage.py createsuperuser
```

Prompts for username, email, password. Then log in at `/admin/`.

### Open a Django shell (Python + all models pre-imported context)

```bash
python manage.py shell
```

Useful for poking at ORM queries manually. Import models first:

```python
from inventory.models import Product, Sale, Market
Product.objects.all()
```

### Collect static files (for production only)

```bash
python manage.py collectstatic
```

Not needed during dev — Django serves static files automatically when
`DEBUG=True`. Needed on Render / any production deploy.

### Show pending migrations

```bash
python manage.py showmigrations
```

Marks `[X]` for applied, `[ ]` for pending. Useful sanity check.

---

## Git basics

### Check status

```bash
git status
```

### Stage everything

```bash
git add .
```

### Commit

```bash
git commit -m "message here"
```

### Push

```bash
git push
```

### Pull latest changes

```bash
git pull
```

### See recent commits

```bash
git log --oneline -20
```

### Discard local changes to a file

```bash
git checkout -- path/to/file
```

---

## Full setup on a fresh machine

If I ever clone this repo somewhere new:

```bash
# 1. Clone
git clone <repo-url>
cd inventory_management_web_app

# 2. Make + activate venv
python -m venv venv
source venv/bin/activate      # or venv\Scripts\Activate.ps1 on Windows

# 3. Install dependencies
pip install -r requirements.txt

# 4. Create .env file at project root with:
#    DATABASE_URL=postgres://user:pass@host:port/dbname
#    DEBUG=True

# 5. Run migrations
python manage.py migrate

# 6. Create a superuser (optional, for /admin/)
python manage.py createsuperuser

# 7. Start the server
python manage.py runserver
```

---

## Common command errors and what they mean

| Error | Cause | Fix |
|---|---|---|
| `ModuleNotFoundError: No module named 'X'` | Venv not activated, or package not installed | Activate venv, then `pip install X` |
| `django.db.utils.OperationalError: could not connect to server` | Postgres isn't running / wrong `DATABASE_URL` | Check `.env`, check Postgres service |
| `You have N unapplied migration(s)` warning on runserver | Ran `makemigrations` but not `migrate` | `python manage.py migrate` |
| `column "X" of relation "Y" does not exist` | Migration file was created but not applied | `migrate` again |
| `no changes detected` on `makemigrations` | Didn't save the models file, or app isn't in `INSTALLED_APPS` | Save the file. Check settings. |