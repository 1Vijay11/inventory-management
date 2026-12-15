"""
Phase 3.1 Step 2: what the SERVER says about each sample password (min length 12 + PasswordCharacterRules), so
passwordrulecheck's table can be compared with it. Only the two rules the app shows as ticks; the server's other checks
(too long, too like your username) aren't ticks.
Run from the backend folder:  venv/Scripts/python.exe ../claude-notes/app-v2/minitests/p3-1/passwordrulecheck/server_answers.py
"""
import os
import sys

sys.path.insert(0, os.getcwd())
os.environ.setdefault("DJANGO_SETTINGS_MODULE", "inventory-management-webapp.settings")
import django  # noqa: E402

django.setup()
from django.core.exceptions import ValidationError  # noqa: E402
from django.contrib.auth.password_validation import MinimumLengthValidator  # noqa: E402
from inventory.password_rules import PasswordCharacterRules  # noqa: E402

SAMPLES = [
    "", "a", "Abcdefgh1!", "Abcdefghij1!", "abcdefghij1!", "ABCDEFGHIJ1!", "Abcdefghijk!", "Abcdefghijk1",
    "Abcdefghij1 ", "Ébcdéfghij1!", "ÉBCDÉFGHIJ1!", "Abcdefghij٣!", "Abcdefghijk²", "Abcdefghij1²",
    "Short1!A", "Correct-Horse-Battery-9", "aaaaaaaaaaaa", "AAAAAAAAAAA1", "!!!!!!!!!!!!", "Pässwörd1234#",
    "Abcdef1!\U0001F600\U0001F600", "Abcdefgh1!\U0001F600", "Abcdefghi1!\U0001F600",
]

for sample in SAMPLES:
    ok = True
    for rule in (MinimumLengthValidator(12), PasswordCharacterRules()):
        try:
            rule.validate(sample)
        except ValidationError:
            ok = False
    print(f"{ascii(sample)}: {'yes' if ok else 'no'}")
