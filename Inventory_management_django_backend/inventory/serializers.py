# inventory/serializers.py
# Serializers convert model instances → Python dicts → JSON.
# Only used by the product/category API. Market mode builds its JSON by hand in api_views.py.

from rest_framework import serializers
from .models import Product, Category, SubCategory, PatternFile
from .files import product_image_address, product_thumbnail_address, pattern_file_address   # K1/K2: private /api/files/... addresses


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
    # F5c: max_digits 20 (was 10, which cracked at 99,999,999.99), same as the product's total_value below. No endpoint shows
    # this field for a subcategory that has products today (create_subcategory always answers 0; change_stock sends its own
    # float), so this one was never the crash: it's only kept consistent so a future list can't hit the same limit.
    # A subcategory's total is a SUM of its products, so it can be far bigger than one product's.
    total_value = serializers.DecimalField(max_digits=20, decimal_places=2, read_only=True)
    price_display = serializers.CharField(read_only=True)

    class Meta:
        model = SubCategory
        fields = ['id', 'name', 'total_stock', 'total_value', 'price_display']


class PatternFileSerializer(serializers.ModelSerializer):
    """Turns a PatternFile into {"id": 5, "name": "Main", "url": "...", "is_link": true}"""
    # is_link is a @property on the model
    is_link = serializers.BooleanField(read_only=True)
    # K1: the private download address (/api/files/pattern/7/....pdf), never the /media/ path. None for links.
    file = serializers.SerializerMethodField()

    def get_file(self, pattern):
        return pattern_file_address(pattern)

    class Meta:
        model = PatternFile
        fields = ['id', 'name', 'file', 'url', 'is_link', 'uploaded_at']


class ProductDetailSerializer(serializers.ModelSerializer):
    """
    Used for the DETAIL/EDIT view — includes everything the edit page needs.
    Matches what product_edit sends to edit_product.html.
    """
    # F5c: max_digits 20, same reason as in SubCategorySerializer above (price x stock can reach ~10 billion)
    total_value = serializers.DecimalField(max_digits=20, decimal_places=2, read_only=True)
    categories = CategorySerializer(many=True, read_only=True)
    sub_category_name = serializers.CharField(
        source='subCategory.name', read_only=True, default=None
    )
    sub_category_id = serializers.IntegerField(
        source='subCategory.id', read_only=True, default=None
    )
    # Nest the product's pattern files
    patterns = PatternFileSerializer(many=True, read_only=True)

    # K1: the private download address (/api/files/product-image/12/....webp), never the /media/ path. None = no photo.
    # The app's photo cache downloads it with the login token, like before.
    image = serializers.SerializerMethodField()

    def get_image(self, product):
        return product_image_address(product)

    # K2: the 400 px copy for lists (None when there's no photo, or an old photo not processed yet → use "image")
    thumbnail = serializers.SerializerMethodField()

    def get_thumbnail(self, product):
        return product_thumbnail_address(product)

    class Meta:
        model = Product
        fields = [
            'id', 'sku', 'name', 'price', 'stock_quantity',
            'discontinued', 'total_value',
            'categories', 'sub_category_name',
            'image', 'thumbnail', 'description', 'patternDescription',
            'patterns', 'sub_category_id',
            # DATA-2: the built-in suggested fields (empty = null / "") and the custom field values ({"17": "Chunky"})
            'low_stock_level', 'cost', 'colour', 'size', 'created_at', 'custom_values',
        ]
