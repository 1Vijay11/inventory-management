# F11 (audit W11): the Terms acceptance HISTORY table, plus one row for every acceptance that already exists.
#
# Before this, UserSecurity kept only the latest acceptance, so accepting a new version overwrote the proof of the old one.
# The new table gets one row per acceptance and rows are never changed. UserSecurity's 4 terms columns are NOT touched:
# they stay the quick "has this person accepted the current version?" check.
#
# Order: 1) make the table, 2) copy the existing acceptances into it (stops with a list if one can't be copied honestly).
# Postgres runs the whole migration in one transaction, so if step 2 stops, step 1 is undone too and nothing is applied.

from django.conf import settings
from django.db import migrations, models
import django.db.models.deletion


def copy_existing_acceptances(apps, schema_editor):
    """
    One "before_history" row per account that has already agreed (terms_version isn't empty), copying the version, time,
    IP and 18+ box from UserSecurity. We don't know whether each one was a signup or a re-accept, hence "before_history".
    A row with a version but NO time can't be copied honestly (we'd have to make a time up), so the migration stops and
    lists those accounts instead (decision Z4).
    """
    UserSecurity = apps.get_model('inventory', 'UserSecurity')
    TermsAcceptance = apps.get_model('inventory', 'TermsAcceptance')

    accepted = UserSecurity.objects.exclude(terms_version="").order_by('user_id')

    # Step 1: look for rows we can't copy, BEFORE copying anything
    problems = []
    for security in accepted:
        if security.terms_accepted_at is None:
            problems.append(f"user id {security.user_id}: terms version '{security.terms_version}' but no accepted time")
    if problems:
        message = ("Migration 0041 stopped: these accounts have a Terms version but no time it was accepted, so their "
                   "acceptance can't be copied into the history. Nothing was changed. Fix them in admin (fill in the time, "
                   "or empty the version so they accept again), then run migrate again.\n  - "
                   + "\n  - ".join(problems))
        raise RuntimeError(message)

    # Step 2: copy each one
    for security in accepted:
        TermsAcceptance.objects.create(
            user_id=security.user_id,
            version=security.terms_version,
            accepted_at=security.terms_accepted_at,
            ip_address=security.terms_accepted_ip,
            confirmed_18_plus=security.confirmed_18_plus,
            how="before_history",
        )


class Migration(migrations.Migration):

    dependencies = [
        ('inventory', '0040_remove_activation_link'),
        migrations.swappable_dependency(settings.AUTH_USER_MODEL),
    ]

    operations = [
        migrations.CreateModel(
            name='TermsAcceptance',
            fields=[
                ('id', models.BigAutoField(auto_created=True, primary_key=True, serialize=False, verbose_name='ID')),
                ('version', models.CharField(max_length=20)),
                ('accepted_at', models.DateTimeField()),
                ('ip_address', models.GenericIPAddressField(blank=True, null=True)),
                ('confirmed_18_plus', models.BooleanField(default=False)),
                ('how', models.CharField(max_length=20)),
                ('user', models.ForeignKey(on_delete=django.db.models.deletion.CASCADE, related_name='terms_acceptances',
                                           to=settings.AUTH_USER_MODEL)),
            ],
        ),
        # Going backwards: nothing to undo here, the table (and its rows) is dropped by reversing CreateModel above.
        # UserSecurity was never changed, so nothing is lost.
        migrations.RunPython(copy_existing_acceptances, migrations.RunPython.noop),
    ]
