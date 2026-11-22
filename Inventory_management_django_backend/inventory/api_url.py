# inventory/api_urls.py
# ─────────────────────────────────────────────────────────────────
# API URL routing — same concept as your existing urls.py,
# just mounted under /api/ so it doesn't conflict with your HTML views.
# ─────────────────────────────────────────────────────────────────

from django.urls import path
from . import api_views

urlpatterns = [
    # ── Auth ──
    path('login/', api_views.api_login, name='api_login'),
    path('logout/', api_views.api_logout, name='api_logout'),
    path('logout-all/', api_views.api_logout_all, name='api_logout_all'),
    path('me/', api_views.current_user, name='api_current_user'),
    path('sessions/', api_views.device_session_list, name='api_device_session_list'),
    path('sessions/<int:session_id>/', api_views.device_session_delete, name='api_device_session_delete'),
    path('activate/<str:secret>/', api_views.activate_account, name='api_activate_account'),
        path('activate/resend/', api_views.resend_activation, name='api_resend_activation'),
    path('login/verify/', api_views.login_verify, name='api_login_verify'),
    path('login/resend/', api_views.login_resend, name='api_login_resend'),
    # ── Inventory ──
    path('products/', api_views.product_list, name='api_product_list'),
    path('products/<int:product_id>/change-stock/', api_views.change_stock, name='api_change_stock'),
    path('categories/', api_views.category_list, name='api_category_list'),
    path('subcategories/', api_views.subcategory_list, name='api_subcategory_list'),
    path('products/<int:product_id>/', api_views.product_detail, name='api_product_detail'),
    # ── Create / Manage Products ──
    path('products/create/', api_views.create_product, name='api_create_product'),
    path('products/suggested-sku/', api_views.suggested_sku, name='api_suggested_sku'),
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
]