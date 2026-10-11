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
    path('me/', api_views.current_user, name='api_current_user'),
    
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

    # ── get Categories/subcategories ──

     path('categories/', api_views.category_list, name='api_category_list'),
    path('subcategories/', api_views.subcategory_list, name='api_subcategory_list'),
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

    # ── Market Dashboard ──
    path('markets/dashboard/', api_views.market_dashboard, name='api_market_dashboard'),

    # ── Market Start / End ──
    path('markets/start/', api_views.start_market, name='api_start_market'),
    path('markets/<int:market_id>/end/', api_views.end_market, name='api_end_market'),

    # ── Market Detail (all analytics) ──
    path('markets/<int:market_id>/', api_views.market_detail, name='api_market_detail'),

    # ── Market Notes / Expenses ──
    path('markets/<int:market_id>/notes/', api_views.update_market_notes, name='api_update_notes'),
    path('markets/<int:market_id>/expenses/', api_views.add_expense, name='api_add_expense'),
    path('markets/<int:market_id>/expenses/<int:expense_id>/', api_views.delete_expense, name='api_delete_expense'),

    # ── Cart / Sale New ──
    path('cart/', api_views.get_cart, name='api_get_cart'),
    path('cart/search/', api_views.sale_new_search, name='api_cart_search'),
    path('cart/add/<int:product_id>/', api_views.cart_add_item, name='api_cart_add'),
    path('cart/remove/<int:cart_item_id>/', api_views.cart_remove_item, name='api_cart_remove'),

    # ── Sale — Complete / Edit / Delete ──
    path('sales/complete/', api_views.sale_complete, name='api_sale_complete'),
    path('sales/<int:sale_id>/', api_views.sale_delete, name='api_sale_delete'),
    path('sales/<int:sale_id>/update/', api_views.sale_update, name='api_sale_update'),
    path('sales/<int:sale_id>/items/<int:item_id>/', api_views.sale_remove_item, name='api_sale_remove_item'),

    path('signup/', api_views.api_signup, name='api_signup'),
]