from django.contrib import admin
from .models import Product, Category, SubCategory, DeviceSession, UserSecurity,SocialIdentity
# Register your models here.
@admin.register(Category)
class CategoryAdmin(admin.ModelAdmin):
    search_fields = ('name',)

@admin.register(Product)
class ProductAdmin(admin.ModelAdmin):
    list_display = ('sku', 'name', 'price', 'stock_quantity')
    search_fields = ('sku', 'name')
    list_editable = ('price', 'stock_quantity')
    filter_horizontal = ('categories',)

@admin.register(SubCategory)
class SubCategoryAdmin(admin.ModelAdmin):
    search_fields = ('name',)

# =================================
#     Market Mode Backend
# =================================
from .models import Market, Sale, SaleItem, Cart, CartItem,StockSnapshot, MarketExpense

@admin.register(Market)
class MarketAdmin(admin.ModelAdmin):
    list_display = ('name', 'user', 'is_active', 'started_at', 'ended_at')

@admin.register(Sale)
class SaleAdmin(admin.ModelAdmin):
    list_display = ('id', 'market', 'payment_method', 'subtotal', 'discount_amount', 'tip_amount', 'total', 'created_at')

@admin.register(SaleItem)
class SaleItemAdmin(admin.ModelAdmin):
    list_display = ('product_name_snapshot', 'product_sku_snapshot', 'unit_price_snapshot', 'quantity', 'line_total')

@admin.register(Cart)
class CartAdmin(admin.ModelAdmin):
    list_display = ('id', 'market', 'user', 'created_at')
@admin.register(CartItem)
class CartAdmin(admin.ModelAdmin):
    list_display = ('cart', 'product', 'quantity')

@admin.register(StockSnapshot)
class StockSnapshotAdmin(admin.ModelAdmin):
    list_display = ('product_name_snapshot', 'product_sku_snapshot', 'stock_at_start', 'market')

@admin.register(MarketExpense)
class MarketExpenseAdmin(admin.ModelAdmin):
    list_display = ('description', 'amount', 'market', 'created_at')

@admin.register(DeviceSession)
class DeviceSessionAdmin(admin.ModelAdmin):
    list_display = ('user', 'device_name', 'platform', 'created_at')

@admin.register(UserSecurity)
class UserSecurityAdmin(admin.ModelAdmin):
    list_display = ('user', 'email_key', 'activated', 'activated_at', 'confirmed_18_plus', 'terms_version', 'terms_accepted_at', 'terms_accepted_ip')
    search_fields = ('user__username', 'email_key')

@admin.register(SocialIdentity)
class SocialIdentityAdmin(admin.ModelAdmin):
    list_display = ('user', 'provider', 'email_at_link', 'created_at')


# A10c: the audit log, READ-ONLY (a log you can edit isn't a log). Stand-in until the admin dashboard (A13).
from .models import AuthEvent

@admin.register(AuthEvent)
class AuthEventAdmin(admin.ModelAdmin):
    list_display = ('created_at', 'event', 'username', 'ip_address', 'needs_attention')
    list_filter = ('event', 'needs_attention')
    search_fields = ('username', 'ip_address')
    ordering = ('-created_at',)

    def has_add_permission(self, request):
        return False

    def has_change_permission(self, request, obj=None):
        return False

    def has_delete_permission(self, request, obj=None):
        return False


# F11: the Terms acceptance history, READ-ONLY like AuthEvent: rows are proof of what someone agreed to, so nobody adds
# or edits them by hand.
from .models import TermsAcceptance

@admin.register(TermsAcceptance)
class TermsAcceptanceAdmin(admin.ModelAdmin):
    list_display = ('accepted_at', 'user', 'version', 'how', 'ip_address', 'confirmed_18_plus')
    list_filter = ('version', 'how')
    search_fields = ('user__username',)
    ordering = ('-accepted_at',)

    def has_add_permission(self, request):
        return False

    def has_change_permission(self, request, obj=None):
        return False

    # Why delete is NOT switched off like AuthEvent (decision Z5): these rows are deleted together with their user
    # (CASCADE). When you delete a USER in admin, Django checks the delete permission of every row that goes with it, and
    # refuses to delete the user if one says "no". So "no delete" here would stop admin deleting users at all.
    # (AuthEvent can say no because its rows are kept when a user is deleted, not deleted.)
    # Nobody should delete a single history row by hand. To make that harder, the "Delete selected" bulk action is removed.
    def get_actions(self, request):
        actions = super().get_actions(request)
        if 'delete_selected' in actions:
            del actions['delete_selected']
        return actions


# DATA-4: settings, business profile, layout profiles. READ-ONLY: the app changes them through the API, which checks every
# value; editing here would skip those checks. (Delete stays on, so admin can still delete a user: see TermsAcceptance above.)
from .models import AccountSettings, BusinessProfile, LayoutProfile


class ReadOnlyAdmin(admin.ModelAdmin):
    def has_add_permission(self, request):
        return False

    def has_change_permission(self, request, obj=None):
        return False


@admin.register(AccountSettings)
class AccountSettingsAdmin(ReadOnlyAdmin):
    list_display = ('user', 'use_categories', 'use_subcategories', 'low_stock_default', 'updated_at')
    search_fields = ('user__username',)


@admin.register(BusinessProfile)
class BusinessProfileAdmin(ReadOnlyAdmin):
    list_display = ('user', 'display_name', 'business_name', 'business_type', 'logo_bytes', 'updated_at')
    search_fields = ('user__username', 'display_name', 'business_name')


@admin.register(LayoutProfile)
class LayoutProfileAdmin(ReadOnlyAdmin):
    list_display = ('user', 'name', 'updated_at')
    search_fields = ('user__username', 'name')


# DATA-2: the product field list, read-only like the DATA-4 tables (changes go through the app)
from .models import FieldDefinition


@admin.register(FieldDefinition)
class FieldDefinitionAdmin(ReadOnlyAdmin):
    list_display = ('user', 'label', 'key', 'kind', 'enabled', 'position', 'is_builtin', 'updated_at')
    list_filter = ('is_builtin', 'kind')
    search_fields = ('user__username', 'label')
