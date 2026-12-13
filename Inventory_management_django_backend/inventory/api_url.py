# inventory/api_urls.py
# ─────────────────────────────────────────────────────────────────
# API URL routing — same concept as your existing urls.py,
# just mounted under /api/ so it doesn't conflict with your HTML views.
# ─────────────────────────────────────────────────────────────────

from django.urls import path
from . import api_views
from . import legal_views   # the legal documents for the app (same text as the public pages)

urlpatterns = [
    # ── Auth ──
    path('login/', api_views.api_login, name='api_login'),
    path('logout/', api_views.api_logout, name='api_logout'),
    path('logout-all/', api_views.api_logout_all, name='api_logout_all'),
    path('me/', api_views.current_user, name='api_current_user'),
    path('sessions/', api_views.device_session_list, name='api_device_session_list'),
    path('sessions/<int:session_id>/', api_views.device_session_delete, name='api_device_session_delete'),
    path('activate/<str:secret>/', api_views.activate_account, name='api_activate_account'),
    path('login/verify/', api_views.login_verify, name='api_login_verify'),
    path('login/resend/', api_views.login_resend, name='api_login_resend'),
    path('google/start/', api_views.google_start, name='api_google_start'),
    path('google/callback/', api_views.google_callback, name='api_google_callback'),
    path('google/exchange/', api_views.google_exchange, name='api_google_exchange'),
    # (F6c: google/link-ticket/ is gone. Settings → Connect Google now sends its token + password to google/exchange/.)
    path('google/link/confirm/', api_views.google_link_confirm, name='api_google_link_confirm'),  # A8: "account already exists" → password
    path('google/disconnect/', api_views.google_disconnect, name='api_google_disconnect'),        # A8: Settings → Disconnect Google
    path('password/change/', api_views.password_change, name='api_password_change'),             # A9: change password
    path('password/set/start/', api_views.password_set_start, name='api_password_set_start'),    # A9: Google-only → email a code
    path('password/set/', api_views.password_set, name='api_password_set'),                      # A9: code + new password
    path('password/forgot/', api_views.password_forgot, name='api_password_forgot'),             # A9c: signed out → email a code
    path('password/reset/', api_views.password_reset, name='api_password_reset'),                # A9c: code + new password
    path('account/delete/start/', api_views.account_delete_start, name='api_account_delete_start'),  # A9d: Google-only → email a code
    path('account/delete/', api_views.account_delete, name='api_account_delete'),                     # A9d: delete everything
    path('account/export/', api_views.account_export, name='api_account_export'),                     # A9e: download my data (zip)
    path('terms/accept/', api_views.terms_accept, name='api_terms_accept'),                           # A9f: agree to new terms
    # ── Inventory ──
    path('products/', api_views.product_list, name='api_product_list'),
    path('products/<int:product_id>/change-stock/', api_views.change_stock, name='api_change_stock'),
    path('categories/', api_views.category_list, name='api_category_list'),
    path('subcategories/', api_views.subcategory_list, name='api_subcategory_list'),
    path('products/<int:product_id>/', api_views.product_detail, name='api_product_detail'),
    # ── Create / Manage Products ──
    path('products/create/', api_views.create_product, name='api_create_product'),
    # DATA-1: products/suggested-sku/ removed. The app works out the next SKU from its own cache (backend rule).
    path('products/upload-csv/', api_views.upload_csv, name='api_upload_csv'),
    path('products/<int:product_id>/patterns/', api_views.add_pattern_files, name='api_add_patterns'),

    # ── Create / Delete Categories ──
    path('categories/create/', api_views.create_category, name='api_create_category'),
    path('categories/<int:category_id>/', api_views.delete_category, name='api_delete_category'),
 
    # ── Create / Delete Subcategories ──
    path('subcategories/create/', api_views.create_subcategory, name='api_create_subcategory'),
    path('subcategories/<int:subcategory_id>/', api_views.delete_subcategory, name='api_delete_subcategory'),

    # ── Edit Category / Subcategories ──
    path('categories/<int:category_id>/edit/', api_views.edit_category, name='api_edit_category'),
    path('subcategories/<int:subcategory_id>/edit/', api_views.edit_subcategory, name='api_edit_subcategory'),

    # ── CSV Export ──
    path('products/export-csv/', api_views.export_products_csv, name='api_export_csv'),

    # ── Product Edit / Delete ──
    path('products/<int:product_id>/update/', api_views.update_product, name='api_update_product'),
    path('products/<int:product_id>/delete/', api_views.delete_product, name='api_delete_product'),

    # ── Product Image ──
    path('products/<int:product_id>/image/', api_views.upload_product_image, name='api_upload_image'),
    path('products/<int:product_id>/image/remove/', api_views.remove_product_image, name='api_remove_image'),

    # ── Product Pattern Files ──
    path('products/<int:product_id>/patterns/add/', api_views.add_pattern, name='api_add_pattern'),
    path('products/<int:product_id>/patterns/<int:pattern_id>/', api_views.delete_pattern, name='api_delete_pattern'),

    # ── Legal documents for the app to show inside itself (no login; same text as the /privacy/ web pages) ──
    path('legal/<str:page>/', legal_views.legal_document_api, name='api_legal_document'),

    # ── K1: private file downloads (owner only). The last part is "<fingerprint>.<ext>" for the app's photo cache. ──
    # No trailing slash on purpose: the address must END in the real extension (".webp", ".pdf").
    path('files/product-image/<int:product_id>/<str:file_label>', api_views.download_product_image, name='api_download_product_image'),
    path('files/product-thumb/<int:product_id>/<str:file_label>', api_views.download_product_thumbnail, name='api_download_product_thumb'),   # K2
    path('files/pattern/<int:pattern_id>/<str:file_label>', api_views.download_pattern_file, name='api_download_pattern'),

    # ── Market Mode ──
    # Every endpoint only sends model data; the app works out all stats itself.
    # Full list with example bodies: claude-notes/market-mode/02-backend-endpoints.md

    # Markets
    path('markets/', api_views.market_list, name='api_market_list'),
    path('markets/create/', api_views.market_create, name='api_market_create'),
    path('markets/<int:market_id>/update/', api_views.market_update, name='api_market_update'),
    path('markets/<int:market_id>/end/', api_views.market_end, name='api_market_end'),

    # Stock snapshots (read only, made by markets/create/)
    path('stock-snapshots/', api_views.stock_snapshot_list, name='api_stock_snapshot_list'),

    # Market expenses
    path('market-expenses/', api_views.market_expense_list, name='api_market_expense_list'),
    path('market-expenses/create/', api_views.market_expense_create, name='api_market_expense_create'),
    path('market-expenses/<int:expense_id>/delete/', api_views.market_expense_delete, name='api_market_expense_delete'),

    # Sales
    path('sales/', api_views.sale_list, name='api_sale_list'),
    path('sales/create/', api_views.sale_create, name='api_sale_create'),
    path('sales/<int:sale_id>/update/', api_views.sale_update, name='api_sale_update'),
    path('sales/<int:sale_id>/delete/', api_views.sale_delete, name='api_sale_delete'),

    # Sale items (made by sales/create/)
    path('sale-items/', api_views.sale_item_list, name='api_sale_item_list'),
    path('sale-items/<int:item_id>/delete/', api_views.sale_item_delete, name='api_sale_item_delete'),

    path('signup/', api_views.api_signup, name='api_signup'),

    # DATA-4: account settings, business profile, layout profiles
    path('account/settings/', api_views.account_settings_get, name='api_account_settings'),
    path('account/settings/update/', api_views.account_settings_update, name='api_account_settings_update'),
    path('account/profile/', api_views.business_profile_get, name='api_business_profile'),
    path('account/profile/update/', api_views.business_profile_update, name='api_business_profile_update'),
    path('account/profile/logo/', api_views.business_logo_upload, name='api_business_logo_upload'),
    path('account/profile/logo/remove/', api_views.business_logo_remove, name='api_business_logo_remove'),
    path('files/logo/<str:file_label>', api_views.download_business_logo, name='api_download_business_logo'),
    path('layout-profiles/', api_views.layout_profile_list, name='api_layout_profile_list'),
    path('layout-profiles/create/', api_views.layout_profile_create, name='api_layout_profile_create'),
    path('layout-profiles/<int:profile_id>/update/', api_views.layout_profile_update, name='api_layout_profile_update'),
    path('layout-profiles/<int:profile_id>/delete/', api_views.layout_profile_delete, name='api_layout_profile_delete'),

    # DATA-2: the product field list
    path('fields/', api_views.field_list, name='api_field_list'),
    path('fields/create/', api_views.field_create, name='api_field_create'),
    path('fields/<int:field_id>/update/', api_views.field_update, name='api_field_update'),
    path('fields/<int:field_id>/delete/', api_views.field_delete, name='api_field_delete'),
]