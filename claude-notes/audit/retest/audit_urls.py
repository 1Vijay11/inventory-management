"""
Audit-only URL config (F5d): the REAL urls of the project, plus two routes that crash on purpose, so the test can prove what a 500
looks like. audit_settings.py points ROOT_URLCONF here. The real app (urls.py) has no crash route, and this file is tooling, not app code.
"""
import importlib

from django.urls import path
from rest_framework.decorators import api_view, authentication_classes, permission_classes
from rest_framework.permissions import AllowAny

_real = importlib.import_module("inventory-management-webapp.urls")

# The handlers (handler400 / handler404 / handler500) must be visible in the ROOT_URLCONF module itself
for _name in ("handler400", "handler403", "handler404", "handler500"):
    if hasattr(_real, _name):
        globals()[_name] = getattr(_real, _name)


@api_view(["GET"])
@authentication_classes([])
@permission_classes([AllowAny])
def boom_drf(request):
    # a crash inside a normal API view: DRF can't handle it, Django's 500 handler answers
    raise ValueError("deliberate crash for the F5d test (DRF view)")


def boom_plain(request):
    # a crash inside a plain Django view
    raise ValueError("deliberate crash for the F5d test (plain view)")


urlpatterns = [
    path("api/_boom/", boom_drf),
    path("api/_boom_plain/", boom_plain),
    path("_boom_outside/", boom_plain),   # outside /api/: must still answer Django's normal HTML 500 page
] + list(_real.urlpatterns)
