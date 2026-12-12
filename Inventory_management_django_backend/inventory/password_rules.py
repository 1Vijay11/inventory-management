"""
A10e: our own password rules, used by Django next to its built-in ones (settings.AUTH_PASSWORD_VALIDATORS).
Django calls validate() for every new password: signup, change, set, reset, and the old web pages too.
"""
from django.core.exceptions import ValidationError

from . import limits   # F5a: PASSWORD_MAX, the same number as the app's FieldLimits.PasswordMax


class PasswordMaxLength:
    """
    F5a: a new password can be at most 128 characters (limits.PASSWORD_MAX).

    Why: the app's password boxes already stop at 128 (F5e), so the server must agree, or a password the server
    accepted could never be typed into the app. It also stops someone sending a password of a million characters
    for the server to hash. Only NEW passwords are checked: signing in with an older, longer password still works.
    """

    def validate(self, password, user=None):
        # Counted exactly as typed: passwords are never trimmed (a space is part of the password)
        if len(password) > limits.PASSWORD_MAX:
            raise ValidationError(
                f"Password must be {limits.PASSWORD_MAX} characters or fewer.",
                code="password_too_long",
            )

    def get_help_text(self):
        # Django shows this on its own forms (admin)
        return f"Your password can be at most {limits.PASSWORD_MAX} characters."


class PasswordCharacterRules:
    """A new password needs at least one capital letter, one lowercase letter, one number and one special character."""

    def validate(self, password, user=None):
        # Step 1: look at each character once and tick off what kind it is
        has_capital = False
        has_lowercase = False
        has_number = False
        has_special = False
        for character in password:
            if character.isupper():
                has_capital = True
            elif character.islower():
                has_lowercase = True
            elif character.isdigit():
                has_number = True
            else:
                has_special = True          # anything that isn't a letter or a number: ! # $ % space, etc.

        # Step 2: list what's missing, so the message says exactly what to add
        missing = []
        if not has_capital:
            missing.append("a capital letter")
        if not has_lowercase:
            missing.append("a lowercase letter")
        if not has_number:
            missing.append("a number")
        if not has_special:
            missing.append("a special character (like ! # or $)")

        if missing:
            # "a number" / "a number and a capital letter" / "a number, a capital letter and a special character"
            if len(missing) == 1:
                missing_text = missing[0]
            else:
                missing_text = ", ".join(missing[:-1]) + " and " + missing[-1]
            raise ValidationError(
                "Your password needs " + missing_text + ".",
                code="password_missing_characters",
            )

    def get_help_text(self):
        # Django shows this on its own forms (the old web pages and admin)
        return "Your password needs a capital letter, a lowercase letter, a number and a special character."
