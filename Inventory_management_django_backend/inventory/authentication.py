"""
G26: our login check. It's knox's normal token check, plus ONE extra question when knox says no:
"did this token belong to an account that was deleted?"
"""
from knox.auth import TokenAuthentication
from knox.settings import CONSTANTS
from rest_framework import exceptions

from inventory.models import DeletedAccountToken


class TokenAuthWithDeletedCheck(TokenAuthentication):
    """
    Used in settings.REST_FRAMEWORK instead of knox's TokenAuthentication.

    Why: knox gives the same 401 "Invalid token." for an expired token, a signed-out device and a deleted account.
    For a deleted account the app should also wipe that account's offline copy from the device (otherwise it stays
    there forever), but for the other two it should keep it (the same person signs back in). So for a deleted
    account's token we reply 401 {"status": "account_deleted", ...} instead, and the app can tell the difference.
    """

    def authenticate_credentials(self, token):
        try:
            # Step 1: knox's normal check. A good token signs the request in exactly as before.
            return super().authenticate_credentials(token)
        except exceptions.AuthenticationFailed:
            # Step 2: knox said no. Only now (so normal requests cost nothing extra) look up the token's key.
            token_key = token.decode("utf-8")[:CONSTANTS.TOKEN_KEY_LENGTH]
            if DeletedAccountToken.objects.filter(token_key=token_key).exists():
                raise exceptions.AuthenticationFailed({
                    "status": "account_deleted",
                    "error": "This account was deleted.",
                })
            raise   # any other reason: the same "Invalid token." reply as before
