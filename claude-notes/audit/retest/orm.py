"""Gives audit scripts direct read/write access to the THROWAWAY database (inventory_audit) through Django's ORM."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
BACKEND = r"C:\StufForViv\inventory-management-webapp\inventory_management_web_app\Inventory_management_django_backend"
sys.path.insert(0, BACKEND)
sys.path.insert(0, HERE)
os.environ.setdefault("DJANGO_SETTINGS_MODULE", "audit_settings")
os.chdir(BACKEND)
import django
django.setup()
from django.conf import settings
assert settings.DATABASES["default"]["NAME"] == "inventory_audit", "refusing to run: not the audit database"
