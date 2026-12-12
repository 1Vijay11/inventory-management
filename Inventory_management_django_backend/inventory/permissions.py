"""
A10g (moved here 2026-11-28): the "has this user accepted the CURRENT Terms + Privacy Policy?" check.

Its own small file so settings.REST_FRAMEWORK can make it the DEFAULT for every API view (see DEFAULT_PERMISSION_CLASSES):
a new view that forgets its @permission_classes line is then too strict, never too open.
The views that must work WITHOUT accepting (sign in, /me/, terms/accept/, logout, devices, password, Google, export, delete)
say so explicitly with their own @permission_classes, and are listed in inventory/checks.py.
"""
from django.conf import settings
from rest_framework.permissions import BasePermission

from inventory.models import UserSecurity


class HasAcceptedTerms(BasePermission):
    """
    Until the user has agreed to the CURRENT Terms (settings.TERMS_VERSION), a view with this permission answers
    403 {"status": "terms_required"}. The app sees that and opens its Accept Terms page. Works for old app versions and
    Postman too, not just the app's own screen.
    """
    # DRF sends this as the reply body when has_permission() says False (a dict is allowed, so the app gets our usual shape)
    message = {
        "status": "terms_required",
        "error": "Please accept the updated Terms of Service and Privacy Policy to continue.",
    }

    def has_permission(self, request, view):
        # IsAuthenticated runs first (it's listed first), so request.user is a real signed-in user here.
        # No UserSecurity row at all = never agreed to anything = not allowed.
        security = UserSecurity.objects.filter(user=request.user).first()
        if security is None:
            return False
        return security.terms_version == settings.TERMS_VERSION
