# inventory/serializers.py
# Serializers convert model instances → Python dicts → JSON.

from rest_framework import serializers
from .models import (
    Product, Category, SubCategory, PatternFile,
    Market, Sale, SaleItem, StockSnapshot, MarketExpense,
    Cart, CartItem,
)


# ═══════════════════════════════════════════
#  Phase 1 — Inventory serializers
# ═══════════════════════════════════════════

class CategorySerializer(serializers.ModelSerializer):
    """Turns a Category into {"id": 3, "name": "Animals"}"""
    class Meta:
        model = Category
        fields = ['id', 'name']


class SubCategorySerializer(serializers.ModelSerializer):
    """Turns a SubCategory into {"id": 1, "name": "Whales", "total_stock": 15, ...}"""
    # These read from @property methods on the model — DRF sees properties as read-only fields
    total_stock = serializers.IntegerField(read_only=True)
    total_value = serializers.DecimalField(max_digits=10, decimal_places=2, read_only=True)
    price_display = serializers.CharField(read_only=True)

    class Meta:
        model = SubCategory
        fields = ['id', 'name', 'total_stock', 'total_value', 'price_display']


class PatternFileSerializer(serializers.ModelSerializer):
    """Turns a PatternFile into {"id": 5, "name": "Main", "url": "...", "is_link": true}"""
    # is_link is a @property on the model
    is_link = serializers.BooleanField(read_only=True)

    class Meta:
        model = PatternFile
        fields = ['id', 'name', 'file', 'url', 'is_link', 'uploaded_at']


class ProductListSerializer(serializers.ModelSerializer):
    """
    Used for the inventory LIST view — lightweight, no patterns or descriptions.
    Matches what home_page sends to main.html.
    """
    # @property on the model — price × stock_quantity
    total_value = serializers.DecimalField(max_digits=10, decimal_places=2, read_only=True)

    # Nest the full category objects, not just IDs
    categories = CategorySerializer(many=True, read_only=True)

    # Follow the FK and grab just the name string
    sub_category_name = serializers.CharField(
        source='subCategory.name', read_only=True, default=None
    )
    sub_category_id = serializers.IntegerField(
        source='subCategory.id', read_only=True, default=None
    )

    class Meta:
        model = Product
        fields = [
            'id', 'sku', 'name', 'price', 'stock_quantity',
            'discontinued', 'total_value',
            'categories', 'sub_category_name', 'sub_category_id',
        ]


class ProductDetailSerializer(serializers.ModelSerializer):
    """
    Used for the DETAIL/EDIT view — includes everything the edit page needs.
    Matches what product_edit sends to edit_product.html.
    """
    total_value = serializers.DecimalField(max_digits=10, decimal_places=2, read_only=True)
    categories = CategorySerializer(many=True, read_only=True)
    sub_category_name = serializers.CharField(
        source='subCategory.name', read_only=True, default=None
    )
    sub_category_id = serializers.IntegerField(
        source='subCategory.id', read_only=True, default=None
    )
    # Nest the product's pattern files
    patterns = PatternFileSerializer(many=True, read_only=True)

    # image comes back as a URL string the mobile app can load
    image = serializers.ImageField(read_only=True)

    class Meta:
        model = Product
        fields = [
            'id', 'sku', 'name', 'price', 'stock_quantity',
            'discontinued', 'total_value',
            'categories', 'sub_category_name',
            'image', 'description', 'patternDescription',
            'patterns', 'sub_category_id'
        ]


# ═══════════════════════════════════════════
#  Phase 2 — Market Mode serializers
# ═══════════════════════════════════════════

class SaleItemSerializer(serializers.ModelSerializer):
    """One line item in a sale — uses snapshot fields, not live product data."""
    class Meta:
        model = SaleItem
        fields = [
            'id', 'product_name_snapshot', 'product_sku_snapshot',
            'unit_price_snapshot', 'quantity', 'line_total',
        ]


class SaleSerializer(serializers.ModelSerializer):
    """A single sale with its line items nested inside."""
    items = SaleItemSerializer(many=True, read_only=True)

    class Meta:
        model = Sale
        fields = [
            'id', 'created_at', 'payment_method', 'customer_type',
            'subtotal', 'discount_amount', 'tip_amount', 'total',
            'items',
        ]


class MarketListSerializer(serializers.ModelSerializer):
    """Used for the market dashboard list — lightweight."""
    class Meta:
        model = Market
        fields = ['id', 'name', 'started_at', 'ended_at', 'is_active']


class MarketExpenseSerializer(serializers.ModelSerializer):
    class Meta:
        model = MarketExpense
        fields = ['id', 'description', 'amount', 'created_at']


class CartItemSerializer(serializers.ModelSerializer):
    """A cart item — includes live product info for display."""
    product_name = serializers.CharField(source='product.name', read_only=True)
    product_sku = serializers.IntegerField(source='product.sku', read_only=True)
    product_price = serializers.DecimalField(
        source='product.price', max_digits=6, decimal_places=2, read_only=True
    )
    line_total = serializers.DecimalField(
        max_digits=8, decimal_places=2, read_only=True
    )

    class Meta:
        model = CartItem
        fields = [
            'id', 'product_name', 'product_sku', 'product_price',
            'quantity', 'line_total',
        ]