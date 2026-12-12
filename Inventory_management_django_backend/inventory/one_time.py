"""
F2 (audit W1): "claim first, then check" for every code, ticket and one-time secret.

The problem these fix (audit A-2, test T-2FA-6b):
  The old views READ a row, decided in Python ("is attempts below 5? is used_at empty?"), then SAVED it.
  When 60 guesses arrive at the same moment, they all read "attempts = 0" before any of them saves,
  so far more than 5 guesses got checked. The database only ended up recording 5.

The fix:
  Let the DATABASE do the deciding, in ONE update with the rule written into the WHERE part:
      UPDATE ... SET attempts = attempts + 1  WHERE id = 7 AND attempts < 5 AND used_at IS NULL AND expires_at > now
  The database runs updates on the same row one after another (it locks the row while it changes it),
  so only 5 of those updates can ever succeed. Each one tells us how many rows it changed: 1 = we got it, 0 = we didn't.

Both helpers only CLAIM. The view still does the checking (compare the code, etc.) after a successful claim.
"""
from django.db.models import F
from django.utils import timezone


def use_attempt(model, row_id, max_attempts):
    """
    Uses up one try on a code or ticket, BEFORE the code/password is compared.

    True  = this request has a try: it may compare ONCE.
    False = the row is used, expired or out of tries: nothing may be compared, the view replies "start again".

    Only works on models with an `attempts` column (EmailCode, LinkTicket).
    """
    rows_changed = (model.objects
                    .filter(
                        id=row_id,
                        attempts__lt=max_attempts,         # still has tries left
                        used_at__isnull=True,              # not used yet
                        expires_at__gt=timezone.now(),     # not expired
                    )
                    # F("attempts") + 1 means "add 1 to the number that's in the database right now",
                    # not "write the number Python read earlier". That's what makes it safe in parallel.
                    .update(attempts=F("attempts") + 1))
    return rows_changed == 1


def use_once(model, row_id):
    """
    Marks a one-time secret as used. Call it when the secret was right, before doing what the secret allows.

    True  = this request owns the secret: carry on.
    False = another request used it first (two at the same moment): the view replies "start again".

    Works on every model with a `used_at` column.
    """
    rows_changed = (model.objects
                    .filter(id=row_id, used_at__isnull=True)   # only if nobody has used it yet
                    .update(used_at=timezone.now()))
    return rows_changed == 1
