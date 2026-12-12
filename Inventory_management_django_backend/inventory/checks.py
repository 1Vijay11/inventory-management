"""
Safety net for the Terms check (2026-11-28). Runs by itself every time Django starts (runserver) and on "manage.py check".

Every API view must require the CURRENT Terms (HasAcceptedTerms, the default in settings), EXCEPT the account views below:
someone who hasn't accepted must still be able to sign in, see /me/, accept, sign out, manage devices and password,
download their data and delete their account.

If a view skips the Terms check and isn't on this list, Django prints a warning (inventory.W001) naming it. That catches
e.g. a new inventory view written with @permission_classes([IsAuthenticated]) copied from an account view.
Adding a view to this list should be a deliberate decision: "people who haven't accepted the Terms may use this".
"""
from django.core.checks import Warning, register

TERMS_EXEMPT_URL_NAMES = [
    # signing up / in (nobody has accepted anything yet at this point)
    "api_signup", "api_login", "api_login_verify", "api_login_resend",
    "api_google_exchange", "api_google_link_confirm", "api_password_forgot", "api_password_reset",
    # the account itself (must work while the new Terms are waiting to be accepted)
    "api_current_user", "api_terms_accept", "api_logout", "api_logout_all",
    "api_device_session_list", "api_device_session_delete",
    "api_google_disconnect",
    "api_password_change", "api_password_set_start", "api_password_set",
    "api_account_export", "api_account_delete_start", "api_account_delete",
    # reading the Terms + Privacy Policy themselves (before signing up, and before accepting a new version)
    "api_legal_document",
]


@register()
def check_terms_on_every_view(app_configs, **kwargs):
    from inventory import api_url                       # imported here: URLs are only safe to load once Django is ready
    from inventory.permissions import HasAcceptedTerms

    warnings = []
    for pattern in api_url.urlpatterns:
        view_class = getattr(pattern.callback, "cls", None)
        if view_class is None:
            continue   # a plain Django page (Google sign-in steps, the old activation link page): not part of the API, no Terms to check

        # Does this view require the Terms?
        requires_terms = False
        for permission in view_class().get_permissions():
            if isinstance(permission, HasAcceptedTerms):
                requires_terms = True

        if not requires_terms and pattern.name not in TERMS_EXEMPT_URL_NAMES:
            warnings.append(Warning(
                f"API view '{pattern.name}' (/api/{pattern.pattern}) doesn't require the current Terms to be accepted.",
                hint="Add HasAcceptedTerms to its @permission_classes, or (only if people who haven't accepted the Terms "
                     "must be able to use it) add its URL name to TERMS_EXEMPT_URL_NAMES in inventory/checks.py.",
                id="inventory.W001",
            ))
    return warnings
