"""
URL configuration for inventory_management_web_app project.

The `urlpatterns` list routes URLs to views. For more information please see:
    https://docs.djangoproject.com/en/5.2/topics/http/urls/
Examples:
Function views
    1. Add an import:  from my_app import views
    2. Add a URL to urlpatterns:  path('', views.home, name='home')
Class-based views
    1. Add an import:  from other_app.views import Home
    2. Add a URL to urlpatterns:  path('', Home.as_view(), name='home')
Including another URLconf
    1. Import the include() function: from django.urls import include, path
    2. Add a URL to urlpatterns:  path('blog/', include('blog.urls'))
"""
from django.contrib import admin
from django.urls import path, include
from django.conf import settings
from django.conf.urls.static import static

from inventory import urls as inventory_urls
from inventory import api_url
from inventory import legal_views

# F5d: under /api/ these three answer JSON {"error", "code"} (a too-big request, an unknown URL, a crash); everywhere else Django's
# normal pages stay. They are only used when DEBUG is off. (inventory/error_views.py)
handler400 = "inventory.error_views.api_aware_bad_request"
handler404 = "inventory.error_views.api_aware_page_not_found"
handler500 = "inventory.error_views.api_aware_server_error"

urlpatterns = [
    path(settings.ADMIN_URL, admin.site.urls),   # G-d: "admin/" on your PC, a secret address on the server (settings.py)

    # Public legal pages (no login), English + French. The app links to these. (inventory/legal_views.py)
    path("privacy/", legal_views.legal_page, {"page": "privacy"}, name="legal_privacy"),
    path("terms/", legal_views.legal_page, {"page": "terms"}, name="legal_terms"),
    path("delete-account/", legal_views.legal_page, {"page": "delete-account"}, name="legal_delete_account"),
    path("fr/privacy/", legal_views.legal_page, {"page": "privacy", "language": "fr"}, name="legal_privacy_fr"),
    path("fr/terms/", legal_views.legal_page, {"page": "terms", "language": "fr"}, name="legal_terms_fr"),
    path("fr/delete-account/", legal_views.legal_page, {"page": "delete-account", "language": "fr"}, name="legal_delete_account_fr"),

    path("", include(inventory_urls)),
    path("api/", include(api_url)),
    ]

# F1: /media/ hands out uploaded files to ANYONE who knows the address, with no sign-in and no owner check.
# The app never uses it: photos and pattern files come through /api/files/... (K1), which checks the owner.
# So it's off unless SERVE_MEDIA_LOCALLY=True is set in .env (settings.py), e.g. to look at a file while debugging.
if settings.SERVE_MEDIA_LOCALLY:
    urlpatterns += static(settings.MEDIA_URL, document_root=settings.MEDIA_ROOT)
