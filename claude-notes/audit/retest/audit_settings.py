# Audit-only settings: imports the real project settings, then points at a THROWAWAY database / folders.
import importlib, os
from pathlib import Path
_real = importlib.import_module("inventory-management-webapp.settings")
for _name in dir(_real):
    if _name.isupper():
        globals()[_name] = getattr(_real, _name)

import dj_database_url
_url = os.environ["DATABASE_URL"]            # the real dev DB url, only used to build the audit one
_audit = dj_database_url.parse(_url)
_audit["NAME"] = "inventory_audit"
DATABASES = {"default": _audit}

_HERE = Path(__file__).resolve().parent
EMAIL_BACKEND = "django.core.mail.backends.filebased.EmailBackend"
EMAIL_FILE_PATH = str(_HERE / "emails")
MEDIA_ROOT = _HERE / "media"
ALLOWED_HOSTS = ["127.0.0.1", "localhost", "testserver"]
ROOT_URLCONF = "audit_urls"                  # F5d: the real urls + two routes that crash on purpose (tooling only, see audit_urls.py)
DEBUG = os.getenv("AUDIT_DEBUG", "False") == "True"
REST_FRAMEWORK = dict(REST_FRAMEWORK)
REST_FRAMEWORK["NUM_PROXIES"] = int(os.getenv("TRUSTED_PROXY_HOPS", "1"))   # lets scripts choose a client IP via X-Forwarded-For
