# inventory/serializers.py
# Serializers convert model instances → Python dicts → JSON.
# Only used by the product/category API. Market mode builds its JSON by hand in api_views.py.

from rest_framework import serializers
from .models import Product, Category, SubCategory, PatternFile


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
