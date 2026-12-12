"""
A10c / G-e: python manage.py cleanup_auth_rows

Deletes rows that are past their keep-by date (the list and the numbers live in inventory/cleanup.py):
  - audit log rows older than 90 days
  - expired one-time codes, links, Google attempts and tickets
  - saved replies (idempotency) older than 90 days
  - old django-axes rows
  - F8e: accounts never activated, 7+ days old, never signed in and holding nothing

You normally don't need to run this: since G-e the server runs the same clean-up by itself once a day
(DailyCleanupMiddleware). This command is for running it right now and seeing the numbers.
"""
from django.core.management.base import BaseCommand

from inventory.cleanup import delete_old_rows


class Command(BaseCommand):
    help = "Deletes old audit log rows, expired one-time codes/links/tickets, old saved replies and old axes rows."

    def handle(self, *args, **options):
        counts = delete_old_rows()
        for what, how_many in counts.items():
            self.stdout.write(f"{what}: {how_many}")
        self.stdout.write(self.style.SUCCESS("Done."))
