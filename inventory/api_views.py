from collections import defaultdict

from django.shortcuts import render, redirect  # render templates, redirect users, fetch objects safely
from django.http import HttpResponse, JsonResponse  # standard and JSON responses
from django.contrib.auth import login  # log users in after signup/login
from django.contrib.auth.decorators import login_required  # restrict views to authenticated users
from django.contrib import messages  # display success/error messages to users
from django.utils import timezone # auto add curent date on market start
from urllib.parse import urlencode # For saving the url across pages 
# Database queries & ORM tools
from django.db.models.functions import Coalesce
from django.db.models import Q, Max, Sum, F, Min, Count, Value, DecimalField
from .models import Product, Category, SubCategory, PatternFile, Market, Sale, SaleItem, Cart, CartItem, StockSnapshot, MarketExpense
from django.forms import modelformset_factory
from django.shortcuts import render, redirect, get_object_or_404
# Forms
from .forms import ProductForm, CategoryForm, SubCategoryForm, CustomUserCreationForm, PatternFileForm, ProductEditForm, MarketForm, SaleForm, MarketExpenseForm
# CSV handling
import csv  
from csv import DictWriter, DictReader  # read/write CSVs as dictionaries
# Utilities
import io  # handle in-memory file operations (e.g., CSV export)
import json  # parse/generate JSON data
from django.urls import reverse

from rest_framework.decorators import api_view, permission_classes
from rest_framework.permissions import IsAuthenticated, AllowAny
from rest_framework.response import Response
from rest_framework.authtoken.models import Token

from django.contrib.auth import authenticate
from django.shortcuts import get_object_or_404
from django.db.models import Q, Sum, F, Min, Max, Count, Value, DecimalField
from django.db.models.functions import Coalesce
from rest_framework.decorators import api_view, permission_classes, authentication_classes

from .serializers import (
    ProductListSerializer, ProductDetailSerializer,
    CategorySerializer, SubCategorySerializer,
    SaleSerializer, SaleItemSerializer,
    MarketListSerializer, MarketExpenseSerializer,
    CartItemSerializer,
)


# ═══════════════════════════════════════════════════════════════
#  Auth — Login endpoint (token-based)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])  # no token needed — this IS the login
def api_login(request):
    """
    POST /api/login/
    Body: {"username": "...", "password": "..."}
    Returns: {"token": "abc123...", "user_id": 1, "username": "jayden"}

    The mobile app stores this token and sends it with every future request
    as the header: Authorization: Token abc123...
    """
    # Step 1: read credentials from the request body
    username = request.data.get('username')
    password = request.data.get('password')
    print(f"LOGIN ATTEMPT — username={username!r} password={password!r}")   # TEMP DEBUG

    # Step 2: verify using Django's built-in authentication
    user = authenticate(username=username, password=password)

    # Step 3: reject if credentials are wrong
    if user is None:
        return Response({'error': 'Invalid credentials'}, status=401)

    # Step 4: create or fetch this user's token
    token, created = Token.objects.get_or_create(user=user)

    # Step 5: return the token — mobile app stores this
    return Response({
        'token': token.key,
        'user_id': user.id,
        'username': user.username,
    })


# ═══════════════════════════════════════════════════════════════
#  Inventory — Product endpoints
# ═══════════════════════════════════════════════════════════════


from .services import build_combined_products, get_inventory_stats
@api_view(['GET'])
@permission_classes([IsAuthenticated])
def product_list(request):
    """
    Returns the combined product list - grouped by subcategory
    """
    products = Product.objects.filter(user=request.user)
    grouping_result = build_combined_products(products, request.user)
    stats = get_inventory_stats(grouping_result["combined_products"], request.user)
    filtered_sub_category_list = grouping_result["filtered_sub_category_list"]

    products_json = []
    for item in grouping_result["combined_products"]:
        entry = {
            "type": item["type"],
            "name": item["name"],
            "sku": item["sku"],
            "price": float(item["price"]),
            "stock_quantity": item["stock_quantity"],
            "total_value": float(item["total_value"]),
            "discontinued": item.get("discontinued", False),
        }
        if item["type"] == "product":
            entry["categories"] = list(item["categories"].values_list("name", flat=True))
            entry["children"] = []
        else:
            entry["categories"] = []
            children = []
            for product in item["object"].products.all():
                if product in filtered_sub_category_list:
                    children.append({
                        "sku": product.sku,
                        "name": product.name,
                        "price": float(product.price),
                        "stock_quantity": product.stock_quantity,
                        "total_value": float(product.total_value),
                        "discontinued": product.discontinued,
                        "categories": list(product.categories.values_list("name", flat=True)),
                    })
            entry["children"] = children
        products_json.append(entry)

    return Response({
        "products": products_json,
        "total_stock_value": float(stats["total_stock_value"]),
        "total_stock_amount": stats["total_stock_amount"],
        "total_unique_items": stats["total_unique_items"],
    })
@api_view(['GET'])
@permission_classes([IsAuthenticated])
def product_detail(request, sku):
    """
    GET /api/products/<sku>/
    Returns full product detail — same shape as create/update product responses.
    Used by the Edit Product page to load its initial data.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def category_list(request):
    """
    GET /api/categories/
    Returns: [{"id": 1, "name": "Yarn"}, ...]
    """
    categories = Category.objects.filter(user=request.user)
    return Response([{"id": c.id, "name": c.name} for c in categories])


@api_view(['GET'])
@permission_classes([IsAuthenticated])
def subcategory_list(request):
    """
    GET /api/subcategories/
    Returns: [{"id": 1, "name": "Hats"}, ...]
    """
    subcategories = SubCategory.objects.filter(user=request.user)
    return Response([{"id": s.id, "name": s.name} for s in subcategories])

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def change_stock(request, sku):
    """
    POST /api/products/<sku>/change-stock/
    Body: {"action": "add"} or {"action": "minus"}

    Updates stock by 1. If a market is active and adding stock,
    also increments that product's snapshot so start-of-market counts stay accurate.

    Returns the updated values so C# can confirm its local state matches.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)
    action = request.data.get("action")
    active_market = Market.objects.filter(user=request.user, is_active=True).first()

    if action == "add":
        product.stock_quantity += 1
        if active_market:
            snapshot, _ = StockSnapshot.objects.get_or_create(
                market=active_market,
                product=product,
                defaults={
                    'product_name_snapshot': product.name,
                    'product_sku_snapshot': product.sku,
                    'stock_at_start': 0,
                }
            )
            snapshot.stock_at_start += 1
            snapshot.save()
    elif action == "minus":
        if product.stock_quantity <= 0:
            return Response({"error": "Cannot go below 0"}, status=400)
        product.stock_quantity -= 1

    product.save()

    # Return updated values so C# can confirm its local state
    subcategory_stock = None
    subcategory_total_value = None
    subcategory_sku = None
    if product.subCategory:
        subcategory_stock = product.subCategory.total_stock
        subcategory_total_value = float(product.subCategory.total_value)
        subcategory_sku = product.subCategory.sku

    return Response({
        "stock": product.stock_quantity,
        "total_value": float(product.total_value),
        "subcategory_stock": subcategory_stock,
        "subcategory_total_value": subcategory_total_value,
        "subcategory_sku": subcategory_sku,
    })
@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def edit_category(request, category_id):
    """
    PUT /api/categories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 3, "name": "New Name"}

    Validation mirrors CategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check (excluding self)
    - Name gets title-cased for prettiness
    """
    category = get_object_or_404(Category, id=category_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=category_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    category.name = new_name.title()
    category.save()
    return Response({"id": category.id, "name": category.name})


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def edit_subcategory(request, subcategory_id):
    """
    PUT /api/subcategories/<id>/edit/
    Body: {"name": "New Name"}
    Returns: {"id": 1, "name": "New Name"}
    """
    sub = get_object_or_404(SubCategory, id=subcategory_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=subcategory_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    sub.name = new_name.title()
    sub.save()
    return Response({"id": sub.id, "name": sub.name})
# ═══════════════════════════════════════════════════════════════
#  Create Product
# ═══════════════════════════════════════════════════════════════
from .services import create_pattern_files, process_csv_upload

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def create_product(request):
    data = request.data

    # ── Validation (same rules as ProductForm.clean methods) ──
    name = (data.get('name') or '').strip()
    if len(name) < 3:
        return Response({"error": "Product name must be at least 3 characters."}, status=400)
    if len(name) > 255:
        return Response({"error": "Product name must be under 255 characters."}, status=400)

    sku = data.get('sku')
    if sku is None or sku < 0:
        return Response({"error": "SKU is required and must be 0 or greater."}, status=400)
    if Product.objects.filter(sku=sku, user=request.user).exists():
        max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
        return Response({"error": f"SKU {sku} is already taken. Next available: {max_sku + 1}"}, status=400)

    price = data.get('price')
    if price is None or price < 0:
        return Response({"error": "Price is required and must be 0 or greater."}, status=400)
    if price > 9999.99:
        return Response({"error": "Price cannot exceed $9,999.99."}, status=400)

    stock = data.get('stock_quantity')
    if stock is None or stock < 0:
        return Response({"error": "Stock quantity is required and must be 0 or greater."}, status=400)

    # ── Create the product ──
    product = Product.objects.create(
        user=request.user,
        sku=sku,
        name=name,
        price=price,
        stock_quantity=stock,
        discontinued=data.get('discontinued', False),
        description=data.get('description', ''),
        patternDescription=data.get('patternDescription', ''),
    )

    # ── Set categories (many-to-many) ──
    category_ids = data.get('categories', [])
    if category_ids:
        # Only allow categories that belong to this user
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    sub_category_id = data.get('sub_category')
    if sub_category_id:
        product.subCategory = SubCategory.objects.filter(id=sub_category_id, user=request.user).first()
        product.save()

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data, status=201)


# ═══════════════════════════════════════════════════════════════
#  Add Pattern Files to a Product (separate endpoint for file uploads)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def add_pattern_files(request, sku):
    """
    POST /api/products/<sku>/patterns/
    Content-Type: multipart/form-data

    Form fields (same structure as the HTML form):
        pattern_name[]   = list of name strings
        pattern_type[]   = list of 'link' or 'file'
        pattern_url[]    = list of URL strings (for link rows)
        pattern_file[]   = list of file uploads (for file rows)

    Uses the shared create_pattern_files() from services.py.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)

    # ── Pull the same lists the HTML form submits ──
    pattern_names = request.POST.getlist('pattern_name')
    pattern_types = request.POST.getlist('pattern_type')
    pattern_urls = request.POST.getlist('pattern_url')
    pattern_files = request.FILES.getlist('pattern_file')

    # ── Shared logic from services.py ──
    create_pattern_files(product, pattern_names, pattern_types, pattern_urls, pattern_files)

    # Return the updated product with its patterns
    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Suggested SKU — returns the next available SKU number
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def suggested_sku(request):
    """
    GET /api/products/suggested-sku/
    Returns: {"suggested_sku": 106}

    Same logic as the create view: max existing SKU + 1.
    """
    max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
    return Response({"suggested_sku": int(max_sku) + 1})


# ═══════════════════════════════════════════════════════════════
#  Create / Delete Category
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def create_category(request):
    """
    POST /api/categories/create/
    Body: {"name": "Animals"}
    Returns the created category as JSON.

    Validation mirrors CategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check
    - Name gets title-cased for prettiness
    """
    name = (request.data.get('name') or '').strip()

    if len(name) < 3:
        return Response({"error": "Category name must be at least 3 characters."}, status=400)

    # Case insensitive duplicate check
    if Category.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a category.'}, status=400)

    category = Category.objects.create(name=name.title(), user=request.user)
    serializer = CategorySerializer(category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_category(request, category_id):
    """
    DELETE /api/categories/<id>/
    Deletes a category. Returns 204 No Content on success.
    """
    deleted_count, _ = Category.objects.filter(id=category_id, user=request.user).delete()
    if deleted_count == 0:
        return Response({"error": "Category not found."}, status=404)
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Create / Delete Subcategory
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def create_subcategory(request):
    """
    POST /api/subcategories/create/
    Body: {"name": "Whales"}
    Returns the created subcategory as JSON.

    Validation mirrors SubCategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check
    - Name gets title-cased for prettiness
    """
    name = (request.data.get('name') or '').strip()

    if len(name) < 3:
        return Response({"error": "Subcategory name must be at least 3 characters."}, status=400)

    if SubCategory.objects.filter(name__iexact=name, user=request.user).exists():
        return Response({"error": f'"{name}" already exists as a subcategory.'}, status=400)

    sub_category = SubCategory.objects.create(name=name.title(), user=request.user)
    serializer = SubCategorySerializer(sub_category)
    return Response(serializer.data, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_subcategory(request, subcategory_id):
    """
    DELETE /api/subcategories/<id>/
    Deletes a subcategory. Returns 204 No Content on success.
    """
    deleted_count, _ = SubCategory.objects.filter(id=subcategory_id, user=request.user).delete()
    if deleted_count == 0:
        return Response({"error": "Subcategory not found."}, status=404)
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  CSV Upload
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def upload_csv(request):
    """
    POST /api/products/upload-csv/
    Content-Type: multipart/form-data
    Form field: csv_file = the .csv file

    Uses the shared process_csv_upload() from services.py.
    Returns a summary of what was created/skipped/errored.
    """
    csv_file = request.FILES.get("csv_file")
    if not csv_file:
        return Response({"error": "No CSV file provided."}, status=400)

    # ── Shared logic from services.py ──
    result = process_csv_upload(csv_file, request.user)

    status_code = 200 if not result["errors"] else 207  # 207 = Multi-Status (partial success)
    return Response({
        "rows_added": result["rows_added"],
        "rows_skipped": result["rows_skipped"],
        "skipped_skus": result["skipped_skus"],
        "errors": result["errors"],
    }, status=status_code)

# api_views.py — add these

@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def edit_category(request, category_id):
    """
    PUT /api/categories/<id>/
    Body: {"name": "New Name"}
    Returns: {"id": 3, "name": "New Name"}

    Validation mirrors CategoryForm.clean_name:
    - Name must be at least 3 characters
    - Case insensitive duplicate check (excluding self)
    - Name gets title-cased for prettiness
    """
    category = get_object_or_404(Category, id=category_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=category_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    category.name = new_name.title()
    category.save()
    return Response({"id": category.id, "name": category.name})


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def edit_subcategory(request, subcategory_id):
    """
    PUT /api/subcategories/<id>/
    Body: {"name": "New Name"}
    Returns: {"id": 1, "name": "New Name"}
    """
    sub = get_object_or_404(SubCategory, id=subcategory_id, user=request.user)
    new_name = (request.data.get("name") or "").strip()

    if len(new_name) < 3:
        return Response({"error": "Name must be at least 3 characters."}, status=400)
    if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=subcategory_id).exists():
        return Response({"error": f'"{new_name}" already exists.'}, status=400)

    sub.name = new_name.title()
    sub.save()
    return Response({"id": sub.id, "name": sub.name})

# ─────────────────────────────────────────────────────────────────
# API PRODUCT EDIT + CSV EXPORT VIEWS
# ─────────────────────────────────────────────────────────────────
# Add these to api_views.py.
# Additional imports needed:
#
#   import csv
#   from django.http import HttpResponse
#   from .models import PatternFile
# ─────────────────────────────────────────────────────────────────


# ═══════════════════════════════════════════════════════════════
#  CSV Export
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def export_products_csv(request):
    """
    GET /api/products/export-csv/
    Returns a CSV file download of all products for this user.

    Same logic as the HTML view — the response IS a file, not JSON.
    C# will receive this as a file download and save it to the device.
    """
    # Create response with CSV header
    response = HttpResponse(content_type='text/csv')
    response['Content-Disposition'] = 'attachment; filename="products.csv"'

    writer = csv.writer(response)

    writer.writerow([
        "name", "sku", "price", "stock", "category", "subCategory", "discontinued"
    ])

    products = Product.objects.filter(user=request.user)

    for product in products:
        categories = ", ".join(
            c.name for c in product.categories.all()
        )

        sub_category = product.subCategory.name if product.subCategory else ""

        writer.writerow([
            product.name,
            product.sku,
            product.price,
            product.stock_quantity,
            categories,
            sub_category,
            product.discontinued
        ])

    return response


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Update (main form save)
# ═══════════════════════════════════════════════════════════════

@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def update_product(request, sku):
    """
    PUT /api/products/<sku>/
    Body (JSON): {
        "name": "Pink Whale",
        "price": 7.50,
        "stock_quantity": 10,
        "categories": [1, 3],
        "sub_category": 2,
        "discontinued": false
    }

    Updates an existing product's core fields.
    Returns the updated product as JSON.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)
    data = request.data

    # ── Validation (same rules as ProductEditForm.clean methods) ──
    name = (data.get('name') or '').strip()
    if name:
        if len(name) < 3:
            return Response({"error": "Product name must be at least 3 characters."}, status=400)
        if len(name) > 255:
            return Response({"error": "Product name must be under 255 characters."}, status=400)
        product.name = name

    if 'price' in data:
        price = data['price']
        if price is None or price < 0:
            return Response({"error": "Price must be 0 or greater."}, status=400)
        if price > 9999.99:
            return Response({"error": "Price cannot exceed $9,999.99."}, status=400)
        product.price = price

    if 'stock_quantity' in data:
        stock = data['stock_quantity']
        if stock is None or stock < 0:
            return Response({"error": "Stock quantity must be 0 or greater."}, status=400)
        product.stock_quantity = stock

    # SKU change — check for duplicates (excluding self)
    if 'sku' in data and data['sku'] != sku:
        new_sku = data['sku']
        if new_sku is None or new_sku < 0:
            return Response({"error": "SKU must be 0 or greater."}, status=400)
        if Product.objects.filter(sku=new_sku, user=request.user).exclude(pk=product.pk).exists():
            max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
            return Response({"error": f"SKU {new_sku} is already taken. Next available: {max_sku + 1}"}, status=400)
        product.sku = new_sku

    if 'discontinued' in data:
        product.discontinued = data['discontinued']

    if 'description' in data:
        product.description = data['description']

    if 'patternDescription' in data:
        product.patternDescription = data['patternDescription']

    product.save()

    # ── Set categories (many-to-many) ──
    if 'categories' in data:
        category_ids = data['categories']
        categories = Category.objects.filter(id__in=category_ids, user=request.user)
        product.categories.set(categories)

    # ── Set subcategory (foreign key) ──
    if 'sub_category' in data:
        sub_id = data['sub_category']
        if sub_id:
            product.subCategory = SubCategory.objects.filter(id=sub_id, user=request.user).first()
        else:
            product.subCategory = None
        product.save()

    serializer = ProductDetailSerializer(product)
    return Response(serializer.data)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Delete
# ═══════════════════════════════════════════════════════════════

@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_product(request, sku):
    """
    DELETE /api/products/<sku>/
    Deletes a product. Returns 204 No Content on success.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)
    product.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Image upload / remove
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def upload_product_image(request, sku):
    """
    POST /api/products/<sku>/image/
    Content-Type: multipart/form-data
    Form field: image = the image file

    Replaces any existing image. Returns the new image URL.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)

    image_file = request.FILES.get("image")
    if not image_file:
        return Response({"error": "No image provided"}, status=400)

    # Delete old image if one exists
    if product.image:
        product.image.delete(save=False)

    product.image = image_file
    product.save()
    return Response({"success": True, "image_url": product.image.url})


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def remove_product_image(request, sku):
    """
    DELETE /api/products/<sku>/image/
    Removes the product's image. Returns 200 on success.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)

    if product.image:
        product.image.delete(save=False)
        product.image = None
        product.save()

    return Response({"success": True})


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Pattern file add / delete
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def add_pattern(request, sku):
    """
    POST /api/products/<sku>/patterns/add/
    For links — JSON body: {"name": "Main", "type": "link", "url": "https://..."}
    For files — multipart/form-data: name, type="file", pattern_file

    Returns the created pattern as JSON.
    """
    product = get_object_or_404(Product, sku=sku, user=request.user)

    # request.data handles both JSON and multipart
    name = (request.data.get("name") or "").strip()
    pattern_type = request.data.get("type", "file")

    if not name:
        return Response({"error": "Name is required"}, status=400)

    if pattern_type == "link":
        url = (request.data.get("url") or "").strip()
        if not url:
            return Response({"error": "URL is required"}, status=400)
        pattern = PatternFile.objects.create(product=product, name=name, url=url)
        return Response({
            "success": True,
            "pattern": {
                "id": pattern.id,
                "name": pattern.name,
                "url": pattern.url,
                "is_link": True,
            },
        }, status=201)
    else:
        pattern_file = request.FILES.get("pattern_file")
        if not pattern_file:
            return Response({"error": "File is required"}, status=400)
        pattern = PatternFile.objects.create(product=product, name=name, file=pattern_file)
        return Response({
            "success": True,
            "pattern": {
                "id": pattern.id,
                "name": pattern.name,
                "url": pattern.file.url,
                "is_link": False,
            },
        }, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_pattern(request, sku, pattern_id):
    """
    DELETE /api/products/<sku>/patterns/<pattern_id>/
    Deletes a pattern file/link. Returns 204 on success.

    Ensures the pattern belongs to a product owned by this user.
    """
    pattern = get_object_or_404(
        PatternFile,
        id=pattern_id,
        product__sku=sku,
        product__user=request.user
    )

    # Delete the actual file from disk if it exists
    if pattern.file:
        pattern.file.delete(save=False)
    pattern.delete()

    return Response(status=204)


from .services import take_stock_snapshot,create_sale_from_cart,compute_market_stats,apply_records_search_and_sort,compute_dashboard_stats

# ═══════════════════════════════════════════════════════════════
#  Market — Start / End
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def start_market(request):
    """
    POST /api/markets/start/
    Body: {"name": "Saturday Market", "notes": "Downtown pavilion"}

    Enforces one-active-at-a-time. Takes a stock snapshot of all
    non-discontinued products at market start (see take_stock_snapshot
    in market_services.py).

    Returns the created market as JSON.
    """
    if Market.objects.filter(user=request.user, is_active=True).exists():
        return Response(
            {"error": "You already have an active market. End it before starting a new one."},
            status=400
        )

    name = (request.data.get('name') or '').strip()
    if not name:
        return Response({"error": "Market name is required."}, status=400)

    market = Market.objects.create(
        user=request.user,
        name=name,
        notes=request.data.get('notes', ''),
        is_active=True,
    )

    # ── Shared logic from market_services.py ──
    take_stock_snapshot(market, request.user)

    return Response({
        "id": market.id,
        "name": market.name,
        "notes": market.notes,
        "started_at": market.started_at,
        "is_active": market.is_active,
    }, status=201)


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def end_market(request, market_id):
    """
    POST /api/markets/<id>/end/
    Ends an active market. Sets ended_at to now and is_active to False.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user, is_active=True)
    market.ended_at = timezone.now()
    market.is_active = False
    market.save()

    return Response({
        "id": market.id,
        "name": market.name,
        "ended_at": market.ended_at,
        "is_active": market.is_active,
    })


# ═══════════════════════════════════════════════════════════════
#  Market — Notes / Expenses (from market_detail POST actions)
# ═══════════════════════════════════════════════════════════════

@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def update_market_notes(request, market_id):
    """
    PUT /api/markets/<id>/notes/
    Body: {"notes": "New notes text"}
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    market.notes = request.data.get('notes', '')
    market.save()
    return Response({"id": market.id, "notes": market.notes})


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def add_expense(request, market_id):
    """
    POST /api/markets/<id>/expenses/
    Body: {"description": "Booth fee", "amount": 25.00}
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)

    description = (request.data.get('description') or '').strip()
    amount = request.data.get('amount')

    if not description:
        return Response({"error": "Description is required."}, status=400)
    if amount is None or amount < 0:
        return Response({"error": "Amount must be 0 or greater."}, status=400)

    expense = MarketExpense.objects.create(
        market=market,
        description=description,
        amount=amount,
    )
    return Response({
        "id": expense.id,
        "description": expense.description,
        "amount": float(expense.amount),
        "created_at": expense.created_at,
    }, status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def delete_expense(request, market_id, expense_id):
    """
    DELETE /api/markets/<id>/expenses/<expense_id>/
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    deleted_count, _ = MarketExpense.objects.filter(id=expense_id, market=market).delete()
    if deleted_count == 0:
        return Response({"error": "Expense not found."}, status=404)
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Cart — for the sale_new page
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def get_cart(request):
    """
    GET /api/cart/
    Returns the current cart contents for the active market.
    Auto-creates a cart if one doesn't exist yet.
    """
    active_market = get_object_or_404(Market, user=request.user, is_active=True)

    cart, created = Cart.objects.get_or_create(
        market=active_market,
        user=request.user,
    )

    cart_items = cart.cart_items.select_related('product').all()

    items_json = []
    for item in cart_items:
        items_json.append({
            "id": item.id,
            "product_sku": item.product.sku,
            "product_name": item.product.name,
            "unit_price": float(item.product.price),
            "quantity": item.quantity,
            "line_total": float(item.line_total),
        })

    return Response({
        "cart_id": cart.id,
        "market_id": active_market.id,
        "market_name": active_market.name,
        "items": items_json,
        "subtotal": float(cart.subtotal),
    })


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def cart_add_item(request, sku):
    """
    POST /api/cart/add/<sku>/
    Increments if already in cart, otherwise creates a new CartItem.
    """
    active_market = get_object_or_404(Market, user=request.user, is_active=True)
    product = get_object_or_404(Product, sku=sku, user=request.user, discontinued=False)

    cart, created = Cart.objects.get_or_create(
        market=active_market,
        user=request.user,
    )

    # Increment if already in cart, otherwise create
    cart_item, item_created = CartItem.objects.get_or_create(cart=cart, product=product)
    if not item_created:
        cart_item.quantity += 1
        cart_item.save()

    return Response({
        "id": cart_item.id,
        "product_sku": product.sku,
        "product_name": product.name,
        "quantity": cart_item.quantity,
        "line_total": float(cart_item.line_total),
    })


@api_view(['POST'])
@permission_classes([IsAuthenticated])
def cart_remove_item(request, cart_item_id):
    """
    POST /api/cart/remove/<cart_item_id>/
    Decreases quantity by 1, or deletes the row if quantity would hit 0.
    """
    cart_item = get_object_or_404(CartItem, id=cart_item_id, cart__user=request.user)

    if cart_item.quantity > 1:
        cart_item.quantity -= 1
        cart_item.save()
        return Response({
            "id": cart_item.id,
            "quantity": cart_item.quantity,
            "line_total": float(cart_item.line_total),
            "deleted": False,
        })
    else:
        cart_item.delete()
        return Response({"deleted": True})


@api_view(['GET'])
@permission_classes([IsAuthenticated])
def sale_new_search(request):
    """
    GET /api/cart/search/?search=whale
    Returns product search results for the "add to cart" search box.
    """
    active_market = get_object_or_404(Market, user=request.user, is_active=True)

    search = request.GET.get('search', '')
    searches = search.strip().split()
    search_results = []
    if len(searches) > 0:
        products = Product.objects.filter(
            user=request.user,
            discontinued=False,
        )
        for search_word in searches:
            products = products.filter(Q(name__icontains=search_word) | Q(sku__icontains=search_word) | Q(subCategory__name__icontains=search_word))

        for product in products:
            search_results.append({
                "sku": product.sku,
                "name": product.name,
                "price": float(product.price),
                "stock_quantity": product.stock_quantity,
            })

    return Response({
        "search": search,
        "results": search_results,
    })


# ═══════════════════════════════════════════════════════════════
#  Sale — Complete (turns cart into a Sale + SaleItems)
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
def sale_complete(request):
    """
    POST /api/sales/complete/
    Body: {
        "payment_method": "cash" or "card",
        "customer_type": "child" | "teen" | "young_adult" | "adult",
        "discount_amount": 0.00,
        "tip_amount": 0.00
    }

    Uses create_sale_from_cart() in market_services.py to build the sale,
    copy items over, decrement stock, and delete the cart.
    """
    active_market = get_object_or_404(Market, user=request.user, is_active=True)
    cart = get_object_or_404(Cart, market=active_market, user=request.user)
    cart_items = cart.cart_items.select_related('product').all()

    if not cart_items.exists():
        return Response({"error": "Your cart is empty."}, status=400)

    payment_method = request.data.get('payment_method')
    if payment_method not in ('cash', 'card'):
        return Response({"error": "Invalid payment method."}, status=400)

    customer_type = request.data.get('customer_type')
    if customer_type not in ('child', 'teen', 'young_adult', 'adult'):
        return Response({"error": "Invalid customer type."}, status=400)

    discount_amount = request.data.get('discount_amount') or 0
    tip_amount = request.data.get('tip_amount') or 0

    # ── Shared logic from market_services.py ──
    sale = create_sale_from_cart(
        cart, active_market, payment_method, customer_type, discount_amount, tip_amount
    )

    return Response({
        "id": sale.id,
        "market_id": active_market.id,
        "subtotal": float(sale.subtotal),
        "discount_amount": float(sale.discount_amount),
        "tip_amount": float(sale.tip_amount),
        "total": float(sale.total),
        "payment_method": sale.payment_method,
        "customer_type": sale.customer_type,
    }, status=201)


# ═══════════════════════════════════════════════════════════════
#  Sale — Edit / Delete / Remove Item
# ═══════════════════════════════════════════════════════════════

@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def sale_delete(request, sale_id):
    """
    DELETE /api/sales/<id>/
    Deletes a sale AND restores stock for every item that was in it.
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    items = sale.items.all()

    # Restore stock for all items
    for item in items:
        if item.product:
            item.product.stock_quantity += item.quantity
            item.product.save()
    sale.delete()

    return Response(status=204)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
def sale_remove_item(request, sale_id, item_id):
    """
    DELETE /api/sales/<id>/items/<item_id>/
    Removes one item from a sale, restores its stock, and recalculates totals.
    Blocks removing the last item (delete the whole sale instead).
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    items = sale.items.all()

    if items.count() <= 1:
        return Response(
            {"error": "Cannot remove the last item. Delete the whole sale instead."},
            status=400
        )

    item = get_object_or_404(SaleItem, id=item_id, sale=sale)
    # Restore stock for this item
    if item.product:
        item.product.stock_quantity += item.quantity
        item.product.save()
    item.delete()

    # Recalc subtotal and total after item removal
    sale.subtotal = sum(i.line_total for i in sale.items.all())
    sale.total = round(float(sale.subtotal) - float(sale.discount_amount) + float(sale.tip_amount), 2)
    sale.save()

    return Response({
        "id": sale.id,
        "subtotal": float(sale.subtotal),
        "total": float(sale.total),
    })


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
def sale_update(request, sale_id):
    """
    PUT /api/sales/<id>/
    Body: {
        "payment_method": "cash" or "card",
        "customer_type": "child" | "teen" | "young_adult" | "adult",
        "discount_amount": 0.00,
        "tip_amount": 0.00,
        "quantities": { "<item_id>": <new_qty>, ... }
    }

    Updates quantities (with stock adjustment for the diff), payment method,
    customer type, discount, and tip. Recalculates subtotal and total.
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    items = sale.items.all()

    payment_method = request.data.get('payment_method')
    if payment_method not in ('cash', 'card'):
        return Response({"error": "Invalid payment method."}, status=400)

    try:
        discount_amount = abs(round(float(request.data.get('discount_amount', 0) or 0), 2))
        tip_amount = abs(round(float(request.data.get('tip_amount', 0) or 0), 2))
    except (ValueError, TypeError):
        return Response({"error": "Invalid discount or tip amount."}, status=400)

    quantities = request.data.get('quantities', {})

    # Update quantities and adjust stock for the difference
    for item in items:
        # Look up the new quantity by item id (JSON keys are strings)
        new_qty_raw = quantities.get(str(item.id), item.quantity)
        try:
            new_qty = int(new_qty_raw)
            if new_qty < 1:
                new_qty = 1
            old_qty = item.quantity
            diff = new_qty - old_qty

            # diff > 0 means more sold, reduce stock
            # diff < 0 means less sold, restore stock
            if diff != 0 and item.product:
                item.product.stock_quantity = max(0, item.product.stock_quantity - diff)
                item.product.save()

            item.quantity = new_qty
            item.line_total = round(float(item.unit_price_snapshot) * new_qty, 2)
            item.save()
        except (ValueError, TypeError):
            pass

    customer_type = request.data.get('customer_type')
    if customer_type not in ('child', 'teen', 'young_adult', 'adult'):
        return Response({"error": "Invalid customer type."}, status=400)
    sale.customer_type = customer_type

    # Recalc totals
    subtotal = round(sum(float(i.line_total) for i in sale.items.all()), 2)
    total = round(subtotal - discount_amount + tip_amount, 2)

    sale.payment_method = payment_method
    sale.discount_amount = discount_amount
    sale.tip_amount = tip_amount
    sale.subtotal = subtotal
    sale.total = total
    sale.save()

    return Response({
        "id": sale.id,
        "subtotal": float(sale.subtotal),
        "total": float(sale.total),
        "payment_method": sale.payment_method,
        "customer_type": sale.customer_type,
        "discount_amount": float(sale.discount_amount),
        "tip_amount": float(sale.tip_amount),
    })


# ═══════════════════════════════════════════════════════════════
#  Market Detail — all analytics for ONE market
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def market_detail(request, market_id):
    """
    GET /api/markets/<id>/
    Returns every KPI, breakdown, and chart-data list for a single market.

    Uses compute_market_stats() and apply_records_search_and_sort() from
    market_services.py — the exact same functions the HTML view calls.

    The mobile app will typically call this ONCE per market view and then
    handle sorting/filtering the records panel locally in C#. But the search
    endpoint is also available if you want server-side filtering.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)

    # ── Shared logic from market_services.py ──
    stats = compute_market_stats(market, request.user)

    # Records panel search + sort (kept separate so C# can also do it locally)
    records = apply_records_search_and_sort(
        stats['sales'],
        stats['items_sold'],
        stats['combined_items_sold'],
        request.GET,
    )

    # ── Shape sales for JSON (they're a queryset in the stats dict) ──
    sales_json = []
    for sale in records['filtered_sales']:
        sales_json.append({
            "id": sale.id,
            "created_at": sale.created_at,
            "payment_method": sale.payment_method,
            "customer_type": sale.customer_type,
            "subtotal": float(sale.subtotal),
            "discount_amount": float(sale.discount_amount),
            "tip_amount": float(sale.tip_amount),
            "total": float(sale.total),
        })

    # ── Shape expenses for JSON ──
    expenses_json = [
        {
            "id": expense.id,
            "description": expense.description,
            "amount": float(expense.amount),
            "created_at": expense.created_at,
        }
        for expense in stats['expenses']
    ]

    # ── Shape items_sold / customer_breakdown / category_stats (they're QuerySets of dicts) ──
    items_sold_json = [
        {
            "product_name": item['product_name_snapshot'],
            "product_sku": item['product_sku_snapshot'],
            "unit_price": float(item['unit_price_snapshot']),
            "total_qty": item['total_qty'],
            "total_revenue": float(item['total_revenue']),
        }
        for item in stats['items_sold']
    ]

    customer_breakdown_json = [
        {
            "customer_type": item['customer_type'],
            "count": item['count'],
            "total_spent": float(item['total_spent'] or 0),
        }
        for item in stats['customer_breakdown']
    ]

    category_stats_json = [
        {
            "id": cat.id,
            "name": cat.name,
            "total_qty": cat.total_qty,
            "total_revenue": float(cat.total_revenue or 0),
        }
        for cat in stats['category_stats']
    ]

    top_products_by_total_made_json = [
        {
            "product_name": item['product_name_snapshot'],
            "total_revenue": float(item['total_revenue']),
        }
        for item in stats['top_products_by_total_made']
    ]

    return Response({
        # market
        "id": market.id,
        "name": market.name,
        "notes": market.notes,
        "started_at": market.started_at,
        "ended_at": market.ended_at,
        "is_active": market.is_active,

        # overall totals
        "total_revenue": float(stats['total_revenue']),
        "total_tips": float(stats['total_tips']),
        "total_discounts": float(stats['total_discounts']),
        "total_transactions": stats['total_transactions'],
        "cash_total": float(stats['cash_total']),
        "card_total": float(stats['card_total']),
        "avg_sale": stats['avg_sale'],
        "total_expenses": float(stats['total_expenses']),
        "total_profit": stats['total_profit'],
        "total_items_sold": stats['total_items_sold'],

        # tables + lists
        "sales": sales_json,
        "expenses": expenses_json,
        "items_sold": items_sold_json,
        "customer_breakdown": customer_breakdown_json,
        "category_stats": category_stats_json,
        "hourly_stats": stats['hourly_stats'],
        "colour_stats": stats['colour_stats'],
        "top_products_by_total_made": top_products_by_total_made_json,
        "top_products_by_percentage_sold": stats['top_products_by_percentage_sold'],
        "top_products_grouped_by_qty": stats['top_products_grouped_by_qty'],
        "top_products_grouped_by_revenue": stats['top_products_grouped_by_revenue'],
        "combined_items_sold": records['filtered_combined_items_sold'],

        # chart data
        "revenue_hours": stats['revenue_hours'],
        "revenue_values": stats['revenue_values'],
        "top_product_names": stats['top_product_names'],
        "top_product_qtys": stats['top_product_qtys'],

        # search/sort state
        "search_query": records['search_query'],
        "search_target": records['search_target'],
        "sale_sort": records['sale_sort'],
    })


# ═══════════════════════════════════════════════════════════════
#  Market Dashboard — aggregate across all past markets
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def market_dashboard(request):
    """
    GET /api/markets/dashboard/
    Returns aggregate analytics across every past (ended) market.

    Uses compute_dashboard_stats() from market_services.py — same function
    the HTML view calls.
    """
    active_market = Market.objects.filter(user=request.user, is_active=True).first()

    # ── Shared logic from market_services.py ──
    stats = compute_dashboard_stats(request.user)

    # ── Shape past markets ──
    past_markets_json = [
        {
            "id": m.id,
            "name": m.name,
            "started_at": m.started_at,
            "ended_at": m.ended_at,
            "total_revenue": float(m.total_revenue or 0),
            "transaction_count": m.transaction_count,
        }
        for m in stats['past_markets']
    ]

    # ── Shape category / customer / etc. ──
    customer_breakdown_json = [
        {
            "customer_type": item['customer_type'],
            "count": item['count'],
            "total_spent": float(item['total_spent'] or 0),
        }
        for item in stats['customer_breakdown']
    ]

    category_stats_json = [
        {
            "id": cat.id,
            "name": cat.name,
            "total_qty": cat.total_qty,
            "total_revenue": float(cat.total_revenue or 0),
        }
        for cat in stats['category_stats']
    ]

    return Response({
        "active_market": {
            "id": active_market.id,
            "name": active_market.name,
        } if active_market else None,

        "past_markets": past_markets_json,
        "market_count": stats['market_count'],

        "avg_market_revenue": stats['avg_market_revenue'],
        "avg_market_profit": stats['avg_market_profit'],
        "avg_market_transactions": stats['avg_market_transactions'],
        "avg_sale_value": stats['avg_sale_value'],
        "total_revenue_all": float(stats['total_revenue_all']),
        "total_profit_all": stats['total_profit_all'],

        "best_sellers_by_percentage_sold": stats['best_sellers_by_percentage_sold'],
        "best_sellers_grouped_by_qty": stats['best_sellers_grouped_by_qty'],
        "best_sellers_grouped_by_revenue": stats['best_sellers_grouped_by_revenue'],
        "customer_breakdown": customer_breakdown_json,
        "category_stats": category_stats_json,
        "colour_stats": stats['colour_stats'],

        "avg_hour_labels": stats['all_hours'],
        "avg_hour_revenue": stats['avg_hourly_revenue'],
        "avg_hour_items": stats['avg_hourly_items'],
    })

from django.contrib.auth.models import User
@api_view(['POST'])
@authentication_classes([])
@permission_classes([AllowAny])
def api_signup(request):
    """
    POST /api/signup/
    Body: {"username": "...", "email": "...", "password": "...", "password_confirm": "..."}
    Returns: {"token": "...", "user_id": 1, "username": "..."}

    Creates a new user and returns a token — same shape as api_login so the
    mobile app can treat signup and login the same way after the response.
    """
    username = (request.data.get('username') or '').strip()
    email = (request.data.get('email') or '').strip()
    password = request.data.get('password')
    password_confirm = request.data.get('password_confirm')

    # ── Validation (mirrors CustomUserCreationForm rules) ──
    if not username:
        return Response({"error": "Username is required."}, status=400)
    if not email:
        return Response({"error": "Email is required."}, status=400)
    if not password:
        return Response({"error": "Password is required."}, status=400)
    if password != password_confirm:
        return Response({"error": "Passwords don't match."}, status=400)
    if len(password) < 8:
        return Response({"error": "Password must be at least 8 characters."}, status=400)
    if password.isdigit():
        return Response({"error": "Password can't be entirely numeric."}, status=400)
    if User.objects.filter(username__iexact=username).exists():
        return Response({"error": "That username is already taken."}, status=400)

    # ── Create the user ──
    user = User.objects.create_user(username=username, email=email, password=password)

    # ── Create their token ──
    token, created = Token.objects.get_or_create(user=user)

    return Response({
        "token": token.key,
        "user_id": user.id,
        "username": user.username,
    }, status=201)

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def current_user(request):
    """
    GET /api/me/
    Returns the authenticated user's basic account info.
    """
    user = request.user
    return Response({
        "user_id": user.id,
        "username": user.username,
        "email": user.email,
    })