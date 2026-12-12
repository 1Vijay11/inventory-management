from django.apps import AppConfig


class InventoryConfig(AppConfig):
    default_auto_field = 'django.db.models.BigAutoField'
    name = 'inventory'

    def ready(self):
        # Registers the "every API view requires the Terms" safety net (inventory/checks.py) when Django starts
        from inventory import checks  # noqa: F401  (importing it is what registers the check)
