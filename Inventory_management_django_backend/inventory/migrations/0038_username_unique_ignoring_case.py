# F8a (audit A-15, decision V2): usernames are unique IGNORING CAPITALS, and the database enforces it.
#
# Why the database: the signup view checks "is this username taken?" and then creates the account, in two steps. Two signups
# at the same moment ("Bob" and "bob") could both pass the check and both be created (test T-AUTH-6 proved it). A unique
# index on lower(username) makes the database refuse the second one, however close together they arrive.
#
# Why plain SQL (RunSQL): auth_user is Django's own table (django.contrib.auth), not one of ours, so we can't add a
# constraint to its model. An index made with SQL works the same, and the reverse SQL removes it again.

from django.conf import settings
from django.db import migrations
from django.db.models import Count
from django.db.models.functions import Lower


def check_username_clashes(apps, schema_editor):
    """
    Looks for usernames that only differ in capitals ("Bob" and "bob") BEFORE adding the index.
    Why: the database would refuse to build the index anyway, but with a confusing error that doesn't say WHICH accounts.
    This lists them, so one can be renamed or deleted (in admin), then the migration is run again.
    Nothing is changed here. Postgres runs the whole migration in one transaction, so stopping here means nothing was applied.
    """
    User = apps.get_model('auth', 'User')

    # Group the usernames by their lowercase spelling and keep the groups with more than one account
    clashes = (User.objects.annotate(lower_name=Lower('username'))
               .values('lower_name')
               .annotate(accounts=Count('id'))
               .filter(accounts__gt=1))

    problems = []
    for clash in clashes:
        same_name = User.objects.annotate(lower_name=Lower('username')).filter(lower_name=clash['lower_name'])
        names = []
        for user in same_name:
            names.append(f"id {user.id} '{user.username}'")
        problems.append(", ".join(names))

    if problems:
        message = ("Migration 0038 stopped: these accounts have usernames that only differ in capitals. Nothing was changed. "
                   "Rename or delete all but one in each line (e.g. in admin), then run migrate again.\n  - "
                   + "\n  - ".join(problems))
        raise RuntimeError(message)


class Migration(migrations.Migration):

    dependencies = [
        ('inventory', '0037_link_ticket_no_connect'),
        migrations.swappable_dependency(settings.AUTH_USER_MODEL),
    ]

    operations = [
        # Going backwards there's nothing to undo for the check (it changes nothing), hence noop.
        migrations.RunPython(check_username_clashes, migrations.RunPython.noop),

        migrations.RunSQL(
            sql="CREATE UNIQUE INDEX inventory_username_lower_unique ON auth_user (lower(username));",
            reverse_sql="DROP INDEX IF EXISTS inventory_username_lower_unique;",
        ),
    ]
