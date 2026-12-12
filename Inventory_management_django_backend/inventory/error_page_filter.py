"""
F1: hide passwords and codes on Django's error page, even when DEBUG is on.

How Django hides secrets after a crash:
  - In api_views.py, functions that hold a secret are marked with @sensitive_variables("password", ...).
  - When something crashes, Django's "filter" swaps the values of those marked names for ******** before
    showing the error page or writing the error to a log.

The catch: Django's own filter only does that when DEBUG is OFF. Its reasoning is "with DEBUG on you're on
your own PC anyway". But this dev server can be reached from the internet through the ngrok tunnel, so a
crash with DEBUG on showed the plain password someone had just typed (audit finding A-9, test T-OPS-3).

This class is Django's filter with ONE change: it is always switched on. settings.py points
DEFAULT_EXCEPTION_REPORTER_FILTER here. Everything that isn't marked still shows normally, so the debug page
is still useful for debugging.
"""
from django.views.debug import SafeExceptionReporterFilter


class AlwaysHideSecretsFilter(SafeExceptionReporterFilter):

    def is_active(self, request):
        # Django's version returns "settings.DEBUG is False". We always say yes, so the marked names are
        # hidden whether DEBUG is on or off.
        return True
