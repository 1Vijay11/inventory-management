import csv                                     # CSV export
from decimal import Decimal, InvalidOperation  # exact money maths (market mode)

from django.contrib.auth import authenticate
from django.contrib.auth.models import User
from django.db import transaction              # "all of these DB changes happen, or none of them"
from django.db.models import Max, Prefetch
from django.http import HttpResponse
from django.shortcuts import get_object_or_404
from django.utils import timezone

from rest_framework.authtoken.models import Token
from rest_framework.decorators import api_view, permission_classes, authentication_classes
from rest_framework.permissions import IsAuthenticated, AllowAny
from rest_framework.response import Response

from .idempotency import idempotent
from .models import Product, Category, SubCategory, PatternFile, Market, Sale, SaleItem, StockSnapshot, MarketExpense
from .serializers import ProductDetailSerializer, CategorySerializer, SubCategorySerializer
from .services import create_pattern_files, process_csv_upload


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


@api_view(['GET'])
@permission_classes([IsAuthenticated])
def product_list(request):
    """
    GET /api/products/
    Returns EVERY product with all its details as one flat list.
    The app builds its own subcategory groups and totals from this.
    """
    products = (
        Product.objects
        .filter(user=request.user)
        .select_related('subCategory')   # one JOIN instead of one query per product
        .prefetch_related(
            'categories',                # one extra query for ALL products' categories
            Prefetch('patterns', queryset=PatternFile.objects.order_by('id')),  # same, in a fixed order
        )
        .order_by('id')                  # fixed order, so the app can compare old vs new
    )
    serializer = ProductDetailSerializer(products, many=True)
    return Response({"products": serializer.data})

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def product_detail(request, product_id):
    """
    GET /api/products/<product_id>/
    Returns full product detail — same shape as create/update product responses.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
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
@idempotent
def change_stock(request, product_id):
    """
    POST /api/products/<product_id>/change-stock/
    Body: {"action": "add"} or {"action": "minus"}

    Updates stock by 1. If a market is active and adding stock,
    also increments that product's snapshot so start-of-market counts stay accurate.

    Returns the updated values so C# can confirm its local state matches.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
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
    subcategory_id = None
    if product.subCategory:
        subcategory_stock = product.subCategory.total_stock
        subcategory_total_value = float(product.subCategory.total_value)
        subcategory_id = product.subCategory.id    

    return Response({
        "stock": product.stock_quantity,
        "total_value": float(product.total_value),
        "subcategory_stock": subcategory_stock,
        "subcategory_total_value": subcategory_total_value,
        "subcategory_id": subcategory_id,   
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

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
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
@idempotent   # a retried pattern upload (reply lost) must not create it twice
def add_pattern_files(request, product_id):
    """
    POST /api/products/<product_id>/patterns/
    Content-Type: multipart/form-data

    Form fields (same structure as the HTML form):
        pattern_name[]   = list of name strings
        pattern_type[]   = list of 'link' or 'file'
        pattern_url[]    = list of URL strings (for link rows)
        pattern_file[]   = list of file uploads (for file rows)

    Uses the shared create_pattern_files() from services.py.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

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
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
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
@idempotent   # a retried create (reply lost) must not answer 'already exists' for something it already made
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
@idempotent
def update_product(request, product_id):
    """
    PUT /api/products/<product_id>/update/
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
    product = get_object_or_404(Product, id=product_id, user=request.user)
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
    # (compare to the product's own current SKU — the URL now carries the id, not the SKU)
    if 'sku' in data and data['sku'] != product.sku:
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
@idempotent
def delete_product(request, product_id):
    """
    DELETE /api/products/<product_id>/delete/
    Deletes a product. Returns 204 No Content on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)
    product.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Product Edit — Image upload / remove
# ═══════════════════════════════════════════════════════════════

@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent   # a retried upload (reply lost) must not store the photo twice
def upload_product_image(request, product_id):
    """
    POST /api/products/<product_id>/image/
    Content-Type: multipart/form-data
    Form field: image = the image file

    Replaces any existing image. Returns the new image URL.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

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
def remove_product_image(request, product_id):
    """
    DELETE /api/products/<product_id>/image/remove/
    Removes the product's image. Returns 200 on success.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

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
@idempotent   # a retried pattern upload (reply lost) must not create it twice
def add_pattern(request, product_id):
    """
    POST /api/products/<product_id>/patterns/add/
    For links — JSON body: {"name": "Main", "type": "link", "url": "https://..."}
    For files — multipart/form-data: name, type="file", pattern_file

    Returns the created pattern as JSON.
    """
    product = get_object_or_404(Product, id=product_id, user=request.user)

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
def delete_pattern(request, product_id, pattern_id):
    """
    DELETE /api/products/<product_id>/patterns/<pattern_id>/
    Deletes a pattern file/link. Returns 204 on success.

    Ensures the pattern belongs to a product owned by this user.
    """
    pattern = get_object_or_404(
        PatternFile,
        id=pattern_id,
        product__id=product_id,
        product__user=request.user
    )

    # Delete the actual file from disk if it exists
    if pattern.file:
        pattern.file.delete(save=False)
    pattern.delete()

    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  MARKET MODE
# ═══════════════════════════════════════════════════════════════
# Rules every market endpoint follows:
#  - Only MODEL data goes out. No totals, no grouping, no stats: the app works all of that out in C#.
#  - Each model has ONE "xxx_to_json" helper. GETs and writes both use it, so every reply has the
#    exact same shape as the GET, and the app can drop it straight into its cache.
#  - Every list is ordered by id, so the app can compare "old vs new" reliably.
#  - Every write has @idempotent, so a retried request (reply got lost) is never done twice.
#  - Writes check EVERYTHING first, then change the database inside transaction.atomic(),
#    so a sale and the stock it changes can never get out of step.
#
#  URL                                   Method  What it does
#  markets/                              GET     every market
#  markets/create/                       POST    start a market (+ takes the stock snapshot)
#  markets/<id>/update/                  PUT     change name and/or notes
#  markets/<id>/end/                     POST    end the running market
#  stock-snapshots/                      GET     every snapshot (only made by markets/create/)
#  market-expenses/                      GET     every expense
#  market-expenses/create/               POST    add an expense to a market
#  market-expenses/<id>/delete/          DELETE  remove an expense
#  sales/                                GET     every sale
#  sales/create/                         POST    the whole sale in one request (the cart lives on the phone)
#  sales/<id>/update/                    PUT     change payment / customer / discount / tip / quantities
#  sales/<id>/delete/                    DELETE  remove a sale and put its stock back
#  sale-items/                           GET     every sale line
#  sale-items/<id>/delete/               DELETE  remove one line from a sale and put its stock back

# The only values Django accepts for these two fields (same as Sale.PAYMENT_CHOICES / CUSTOMER_CHOICES).
PAYMENT_METHODS = ('cash', 'card')
CUSTOMER_TYPES = ('child', 'teen', 'young_adult', 'adult')


# ── JSON helpers: one per model ──

def market_to_json(market):
    return {
        "id": market.id,
        "name": market.name,
        "notes": market.notes,
        "started_at": market.started_at,
        "ended_at": market.ended_at,          # None while the market is still running
        "is_active": market.is_active,
    }


def sale_to_json(sale):
    return {
        "id": sale.id,
        "market_id": sale.market_id,          # the raw id column, so no extra query
        "created_at": sale.created_at,
        "payment_method": sale.payment_method,
        "customer_type": sale.customer_type,
        "subtotal": float(sale.subtotal),
        "discount_amount": float(sale.discount_amount),
        "tip_amount": float(sale.tip_amount),
        "total": float(sale.total),
    }


def sale_item_to_json(item):
    return {
        "id": item.id,
        "sale_id": item.sale_id,
        "product_id": item.product_id,        # None if the product was deleted later
        "product_name_snapshot": item.product_name_snapshot,
        "product_sku_snapshot": item.product_sku_snapshot,
        "unit_price_snapshot": float(item.unit_price_snapshot),
        "quantity": item.quantity,
        "line_total": float(item.line_total),
    }


def stock_snapshot_to_json(snapshot):
    return {
        "id": snapshot.id,
        "market_id": snapshot.market_id,
        "product_id": snapshot.product_id,    # None if the product was deleted later
        "product_name_snapshot": snapshot.product_name_snapshot,
        "product_sku_snapshot": snapshot.product_sku_snapshot,
        "stock_at_start": snapshot.stock_at_start,
    }


def expense_to_json(expense):
    return {
        "id": expense.id,
        "market_id": expense.market_id,
        "description": expense.description,
        "amount": float(expense.amount),
        "created_at": expense.created_at,
    }


def sale_with_items_to_json(sale):
    # Sale writes reply with the sale AND all its lines, because changing one changes the other.
    items = sale.items.order_by('id')
    return {
        "sale": sale_to_json(sale),
        "items": [sale_item_to_json(item) for item in items],
    }


# ── Small reading helpers (the app might send "12.5", 12.5 or 12) ──

def read_money(value):
    """
    Turns what the app sent into a Decimal with 2 decimal places (12.5 -> Decimal("12.50")).
    Returns None if it isn't a real number. Decimal instead of float so money adds up exactly.
    """
    try:
        number = Decimal(str(value))
    except (InvalidOperation, ValueError, TypeError):
        return None
    if not number.is_finite():     # Decimal accepts "NaN" and "Infinity", we don't
        return None
    return number.quantize(Decimal("0.01"))


def read_whole_number(value):
    """Turns what the app sent into an int. Returns None if it isn't one."""
    try:
        return int(value)
    except (ValueError, TypeError):
        return None


def recalculate_sale_totals(sale):
    """Works out subtotal and total again from the sale's lines, then saves the sale."""
    subtotal = Decimal("0.00")
    for item in sale.items.all():
        subtotal += item.line_total
    sale.subtotal = subtotal
    sale.total = subtotal - sale.discount_amount + sale.tip_amount
    sale.save()


# ═══════════════════════════════════════════════════════════════
#  Markets
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def market_list(request):
    """
    GET /api/markets/
    Every market this user has (running and ended).
    """
    markets = Market.objects.filter(user=request.user).order_by('id')
    return Response([market_to_json(m) for m in markets])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def market_create(request):
    """
    POST /api/markets/create/
    Body: {"name": "Saturday Market", "notes": "Downtown pavilion"}     (notes is optional)

    Starts a market. Only one market can be running at a time.
    Also saves how much stock every (not discontinued) product has right now,
    so the app can work out "% sold" later.

    Returns: {"market": {...}, "stock_snapshots": [{...}, ...]}
    """
    name = (request.data.get('name') or '').strip()
    notes = (request.data.get('notes') or '').strip()

    # ── Check everything first ──
    if not name:
        return Response({"error": "Market name is required."}, status=400)
    if len(name) > 255:
        return Response({"error": "Market name must be under 255 characters."}, status=400)
    if Market.objects.filter(user=request.user, is_active=True).exists():
        return Response({"error": "You already have a running market. End it before starting a new one."}, status=400)

    # ── Save ──
    with transaction.atomic():
        market = Market.objects.create(user=request.user, name=name, notes=notes, is_active=True)

        # One snapshot per product, built as a list and saved in one query (much faster than one at a time).
        snapshots = []
        for product in Product.objects.filter(user=request.user, discontinued=False):
            snapshots.append(StockSnapshot(
                market=market,
                product=product,
                product_name_snapshot=product.name,
                product_sku_snapshot=product.sku,
                stock_at_start=product.stock_quantity,
            ))
        StockSnapshot.objects.bulk_create(snapshots)

    # Read them back so every snapshot has its id
    saved_snapshots = StockSnapshot.objects.filter(market=market).order_by('id')
    return Response({
        "market": market_to_json(market),
        "stock_snapshots": [stock_snapshot_to_json(s) for s in saved_snapshots],
    }, status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
@idempotent
def market_update(request, market_id):
    """
    PUT /api/markets/<market_id>/update/
    Body: {"name": "New name", "notes": "New notes"}     (send one or both)

    Works on running and ended markets. Returns the market.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    data = request.data

    if 'name' in data:
        name = (data.get('name') or '').strip()
        if not name:
            return Response({"error": "Market name can't be empty."}, status=400)
        if len(name) > 255:
            return Response({"error": "Market name must be under 255 characters."}, status=400)
        market.name = name

    if 'notes' in data:
        market.notes = (data.get('notes') or '').strip()

    market.save()
    return Response(market_to_json(market))


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def market_end(request, market_id):
    """
    POST /api/markets/<market_id>/end/
    Body: none

    Ends a running market. Returns the market.
    """
    market = get_object_or_404(Market, id=market_id, user=request.user)
    if not market.is_active:
        return Response({"error": "This market has already ended."}, status=400)

    market.is_active = False
    market.ended_at = timezone.now()
    market.save()
    return Response(market_to_json(market))


# ═══════════════════════════════════════════════════════════════
#  Stock snapshots (read only — made by market_create)
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def stock_snapshot_list(request):
    """
    GET /api/stock-snapshots/
    The starting stock of each product, for every one of this user's markets.
    """
    snapshots = StockSnapshot.objects.filter(market__user=request.user).order_by('id')
    return Response([stock_snapshot_to_json(s) for s in snapshots])


# ═══════════════════════════════════════════════════════════════
#  Market expenses
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def market_expense_list(request):
    """
    GET /api/market-expenses/
    Every expense from every one of this user's markets.
    """
    expenses = MarketExpense.objects.filter(market__user=request.user).order_by('id')
    return Response([expense_to_json(e) for e in expenses])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def market_expense_create(request):
    """
    POST /api/market-expenses/create/
    Body: {"market_id": 7, "description": "Booth fee", "amount": 25.00}

    Works on running and ended markets. Returns the expense.
    """
    data = request.data
    market = get_object_or_404(Market, id=read_whole_number(data.get('market_id')), user=request.user)
    description = (data.get('description') or '').strip()
    amount = read_money(data.get('amount'))

    if not description:
        return Response({"error": "Description is required."}, status=400)
    if len(description) > 255:
        return Response({"error": "Description must be under 255 characters."}, status=400)
    if amount is None or amount < 0:
        return Response({"error": "Amount must be a number, 0 or more."}, status=400)

    expense = MarketExpense.objects.create(market=market, description=description, amount=amount)
    return Response(expense_to_json(expense), status=201)


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def market_expense_delete(request, expense_id):
    """
    DELETE /api/market-expenses/<expense_id>/delete/
    Returns 204 (no body).
    """
    expense = get_object_or_404(MarketExpense, id=expense_id, market__user=request.user)
    expense.delete()
    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Sales
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def sale_list(request):
    """
    GET /api/sales/
    Every sale from every one of this user's markets. The lines come from /api/sale-items/.
    """
    sales = Sale.objects.filter(market__user=request.user).order_by('id')
    return Response([sale_to_json(s) for s in sales])


@api_view(['POST'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_create(request):
    """
    POST /api/sales/create/
    Body: {
        "market_id": 7,
        "payment_method": "cash",            # "cash" or "card"
        "customer_type": "adult",            # "child", "teen", "young_adult" or "adult"
        "discount_amount": 0,                # optional, defaults to 0
        "tip_amount": 2.00,                  # optional, defaults to 0
        "items": [ {"product_id": 41, "quantity": 2}, {"product_id": 12, "quantity": 1} ]
    }

    The phone keeps the cart. When the user presses "Add sale", the whole sale arrives here at once.
    Prices come from the SERVER's products (never trusted from the phone) and are copied into the
    snapshot fields, so the sale never changes even if the product does later.
    Takes the sold quantity off each product's stock (never below 0).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    data = request.data

    # ── 1. The market: must be this user's, and still running ──
    market = get_object_or_404(Market, id=read_whole_number(data.get('market_id')), user=request.user)
    if not market.is_active:
        return Response({"error": "This market has ended. Sales can only be added to a running market."}, status=400)

    # ── 2. Payment, customer, discount, tip ──
    payment_method = data.get('payment_method')
    if payment_method not in PAYMENT_METHODS:
        return Response({"error": "Payment method must be 'cash' or 'card'."}, status=400)

    customer_type = data.get('customer_type')
    if customer_type not in CUSTOMER_TYPES:
        return Response({"error": "Invalid customer type."}, status=400)

    discount_amount = read_money(data.get('discount_amount', 0))
    if discount_amount is None or discount_amount < 0:
        return Response({"error": "Discount must be a number, 0 or more."}, status=400)

    tip_amount = read_money(data.get('tip_amount', 0))
    if tip_amount is None or tip_amount < 0:
        return Response({"error": "Tip must be a number, 0 or more."}, status=400)

    # ── 3. The lines. Same product sent twice? Add the quantities together. ──
    items = data.get('items')
    if not isinstance(items, list) or len(items) == 0:
        return Response({"error": "A sale needs at least one item."}, status=400)

    quantity_by_product_id = {}
    for item in items:
        if not isinstance(item, dict):
            return Response({"error": "Each item must look like {\"product_id\": 1, \"quantity\": 1}."}, status=400)
        product_id = read_whole_number(item.get('product_id'))
        quantity = read_whole_number(item.get('quantity'))
        if product_id is None:
            return Response({"error": "Each item needs a product_id."}, status=400)
        if quantity is None or quantity < 1:
            return Response({"error": "Each item's quantity must be 1 or more."}, status=400)
        quantity_by_product_id[product_id] = quantity_by_product_id.get(product_id, 0) + quantity

    # ── 4. The products: must all be this user's and not discontinued ──
    products = Product.objects.filter(id__in=quantity_by_product_id.keys(), user=request.user)
    product_by_id = {}
    for product in products:
        product_by_id[product.id] = product

    for product_id in quantity_by_product_id:
        product = product_by_id.get(product_id)
        if product is None:
            return Response({"error": f"Product {product_id} doesn't exist."}, status=400)
        if product.discontinued:
            return Response({"error": f"'{product.name}' is discontinued and can't be sold."}, status=400)

    # ── 5. Discount can't make the total negative ──
    subtotal = Decimal("0.00")
    for product_id, quantity in quantity_by_product_id.items():
        subtotal += product_by_id[product_id].price * quantity
    if discount_amount > subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)

    # ── 6. Everything checked: save the sale, its lines and the new stock together ──
    with transaction.atomic():
        sale = Sale.objects.create(
            market=market,
            payment_method=payment_method,
            customer_type=customer_type,
            subtotal=subtotal,
            discount_amount=discount_amount,
            tip_amount=tip_amount,
            total=subtotal - discount_amount + tip_amount,
        )

        for product_id, quantity in quantity_by_product_id.items():
            product = product_by_id[product_id]
            SaleItem.objects.create(
                sale=sale,
                product=product,
                product_name_snapshot=product.name,
                product_sku_snapshot=product.sku,
                unit_price_snapshot=product.price,
                quantity=quantity,
                line_total=product.price * quantity,
            )
            product.stock_quantity = max(0, product.stock_quantity - quantity)
            product.save()

    return Response(sale_with_items_to_json(sale), status=201)


@api_view(['PUT'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_update(request, sale_id):
    """
    PUT /api/sales/<sale_id>/update/
    Body (send only what changed):
    {
        "payment_method": "card",
        "customer_type": "teen",
        "discount_amount": 5.00,
        "tip_amount": 0,
        "quantities": { "301": 3, "302": 1 }     # sale item id -> new quantity (keys are text in JSON)
    }

    A quantity change also fixes the product's stock by the difference
    (sold more -> less stock, sold fewer -> stock goes back). Totals are worked out again.

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    data = request.data

    # ── Check everything first, keep the new values in local variables ──
    payment_method = sale.payment_method
    if 'payment_method' in data:
        payment_method = data.get('payment_method')
        if payment_method not in PAYMENT_METHODS:
            return Response({"error": "Payment method must be 'cash' or 'card'."}, status=400)

    customer_type = sale.customer_type
    if 'customer_type' in data:
        customer_type = data.get('customer_type')
        if customer_type not in CUSTOMER_TYPES:
            return Response({"error": "Invalid customer type."}, status=400)

    discount_amount = sale.discount_amount
    if 'discount_amount' in data:
        discount_amount = read_money(data.get('discount_amount'))
        if discount_amount is None or discount_amount < 0:
            return Response({"error": "Discount must be a number, 0 or more."}, status=400)

    tip_amount = sale.tip_amount
    if 'tip_amount' in data:
        tip_amount = read_money(data.get('tip_amount'))
        if tip_amount is None or tip_amount < 0:
            return Response({"error": "Tip must be a number, 0 or more."}, status=400)

    # New quantity for each of this sale's lines (anything not sent keeps its old quantity)
    items = list(sale.items.select_related('product').order_by('id'))
    new_quantity_by_item_id = {}
    for item in items:
        new_quantity_by_item_id[item.id] = item.quantity

    quantities = data.get('quantities', {})
    if not isinstance(quantities, dict):
        return Response({"error": "quantities must look like {\"<item id>\": <quantity>}."}, status=400)
    for item_id_text, quantity_value in quantities.items():
        item_id = read_whole_number(item_id_text)
        if item_id not in new_quantity_by_item_id:
            return Response({"error": f"Item {item_id_text} isn't part of this sale."}, status=400)
        quantity = read_whole_number(quantity_value)
        if quantity is None or quantity < 1:
            return Response({"error": "Each quantity must be 1 or more. To remove a line, delete the item."}, status=400)
        new_quantity_by_item_id[item_id] = quantity

    new_subtotal = Decimal("0.00")
    for item in items:
        new_subtotal += item.unit_price_snapshot * new_quantity_by_item_id[item.id]
    if discount_amount > new_subtotal:
        return Response({"error": "Discount can't be more than the subtotal."}, status=400)

    # ── Everything checked: save ──
    with transaction.atomic():
        for item in items:
            new_quantity = new_quantity_by_item_id[item.id]
            difference = new_quantity - item.quantity     # +2 = sold 2 more, -1 = sold 1 fewer
            if difference == 0:
                continue

            if item.product is not None:                  # the product might have been deleted
                item.product.stock_quantity = max(0, item.product.stock_quantity - difference)
                item.product.save()

            item.quantity = new_quantity
            item.line_total = item.unit_price_snapshot * new_quantity
            item.save()

        sale.payment_method = payment_method
        sale.customer_type = customer_type
        sale.discount_amount = discount_amount
        sale.tip_amount = tip_amount
        recalculate_sale_totals(sale)                     # also saves the sale

    return Response(sale_with_items_to_json(sale))


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_delete(request, sale_id):
    """
    DELETE /api/sales/<sale_id>/delete/
    Deletes the sale and its lines, and puts each line's quantity back into stock.
    Returns 204 (no body).
    """
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)

    with transaction.atomic():
        for item in sale.items.select_related('product'):
            if item.product is not None:
                item.product.stock_quantity += item.quantity
                item.product.save()
        sale.delete()     # its SaleItems are deleted with it (on_delete=CASCADE)

    return Response(status=204)


# ═══════════════════════════════════════════════════════════════
#  Sale items
# ═══════════════════════════════════════════════════════════════

@api_view(['GET'])
@permission_classes([IsAuthenticated])
def sale_item_list(request):
    """
    GET /api/sale-items/
    Every sale line from every one of this user's sales.
    """
    items = SaleItem.objects.filter(sale__market__user=request.user).order_by('id')
    return Response([sale_item_to_json(i) for i in items])


@api_view(['DELETE'])
@permission_classes([IsAuthenticated])
@idempotent
def sale_item_delete(request, item_id):
    """
    DELETE /api/sale-items/<item_id>/delete/
    Removes one line from a sale, puts its quantity back into stock, and works out the sale's totals again.
    The last line can't be removed (delete the whole sale instead).

    Returns: {"sale": {...}, "items": [{...}, ...]}
    """
    item = get_object_or_404(SaleItem, id=item_id, sale__market__user=request.user)
    sale = item.sale

    if sale.items.count() <= 1:
        return Response({"error": "Can't remove the last item. Delete the whole sale instead."}, status=400)

    new_subtotal = sale.subtotal - item.line_total
    if sale.discount_amount > new_subtotal:
        return Response({"error": "Removing this item would make the discount bigger than the subtotal. Lower the discount first."}, status=400)

    with transaction.atomic():
        if item.product is not None:
            item.product.stock_quantity += item.quantity
            item.product.save()
        item.delete()
        recalculate_sale_totals(sale)

    return Response(sale_with_items_to_json(sale))


# ═══════════════════════════════════════════════════════════════
#  Auth — Signup / current user
# ═══════════════════════════════════════════════════════════════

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