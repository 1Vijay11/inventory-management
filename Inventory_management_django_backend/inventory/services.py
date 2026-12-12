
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
# ═══════════════════════════════════════════════════════════════
#  1. FILTERING — search, category, stock, discontinued
# ═══════════════════════════════════════════════════════════════

def get_filtered_products(user, params):
    """
    Takes the full product queryset and applies every filter the user selected.
    Returns the filtered queryset plus the toggle states (show_zero, show_discontinued)
    and the active category filter list — the view needs those to reflect UI state.

    'user'   = request.user (for per-user scoping)
    'params' = request.GET  (QueryDict with search, sort, filters, etc.)
    """
    products = Product.objects.filter(user=user)

    #|||||||||||||| search logic ||||||||||||||
    searches = params.get('search', '').strip().split()

    if searches:
        for search in searches:
            # __icontains is looking for a case insensitive partial match
            products = products.filter(Q(name__icontains=search) | Q(sku__contains=search) | Q(subCategory__name__icontains=search))
        # Q is needed for any clauses that require multiple arguments -> use of OR

    #||||||||||||||   category sort logic   ||||||||||||||
    cateogory_sort = params.getlist('sort_by_category', "")

    if cateogory_sort:
        for category in cateogory_sort:
            products = products.filter(categories__name=category)

    # ||||||||||||||| Show zero stock / discontinued toggles |||||||||||||||||||
    # If form was submitted, respect the checkbox state. Otherwise default to True.
    if 'form_submitted' in params:
        show_zero = params.get('show_zero_stock', '') == 'show_empty_stock'
    else:
        show_zero = True
    show_discontinued = params.get('show_discontinued', '') == 'show_discontinued'

    # ---- State filters (out of stock / discontinued) from dropdown ----
    state_filters = params.getlist('filter_state', [])

    if 'out_of_stock' in state_filters:
        # User wants ONLY out of stock — override toggle, force-show them
        products = products.filter(stock_quantity=0)
        show_zero = True  # so the toggle UI reflects what we're showing
    elif not show_zero:
        products = products.filter(stock_quantity__gt=0)

    if 'discontinued' in state_filters:
        # User wants ONLY discontinued — override toggle
        products = products.filter(discontinued=True)
        show_discontinued = True
    elif not show_discontinued:
        products = products.filter(discontinued=False)

    return {
        "products": products,
        "show_zero": show_zero,
        "show_discontinued": show_discontinued,
        "current_category_sort_list": cateogory_sort,
    }


# ═══════════════════════════════════════════════════════════════
#  2. SUBCATEGORY GROUPING — splits products into standalone + grouped
# ═══════════════════════════════════════════════════════════════

def build_combined_products(products, user):
    """
    Takes a filtered product queryset and separates it into two groups:
    - Standalone products (no subcategory) — each becomes a dict with type "product"
    - Subcategory groups (with aggregated totals from the FILTERED products only,
      not from the subcategory's model properties which query the DB independently)

    Returns a dict with:
    - combined_products: the single combined list of product/subcategory dicts
    - filtered_sub_category_list: queryset of products that have subcategories (filtered properly)
    """
    sub_categorys = SubCategory.objects.filter(user=user)

    # ||||||||||||||             SUBCATEGORY LOGIC               ||||||||||||||
    # Separates products into 2 lists: 1 with and 1 without subcategories
    products_with_sub_category = products.filter(subCategory__isnull=False)
    products_without_sub = products.filter(subCategory__isnull=True)

    combined_products = []
    for product in products_without_sub:
        combined_products.append({
            "type": "product",
            "name": product.name,
            "sku": product.sku,
            "price": product.price,
            "stock_quantity": product.stock_quantity,
            "total_value": product.total_value,
            "categories": product.categories,
            "discontinued": product.discontinued,
            "object": product
        })

    filtered_sub_categorys = sub_categorys.filter(products__in=products_with_sub_category).distinct()

    for sub in filtered_sub_categorys:
        sub_products = products_with_sub_category.filter(subCategory=sub)
        if not sub_products.exists():
            continue

        # Compute totals from the FILTERED products only, not from sub's properties
        sub_totals = sub_products.aggregate(
            total_stock=Sum('stock_quantity'),
            total_value=Sum(F('price') * F('stock_quantity')),
            min_price=Min('price'),
            min_sku=Min('sku'),
        )

        combined_products.append({
            "type": "subcategory",
            "name": sub.name,
            "sku": sub_totals['min_sku'] or 0,
            "price": sub_totals['min_price'] or 0,
            "stock_quantity": sub_totals['total_stock'] or 0,
            "total_value": sub_totals['total_value'] or 0,
            "categories": "",
            "object": sub
        })

    return {
        "combined_products": combined_products,
        # This has a list of all the products that have subcategories that are also filtered properly
        "filtered_sub_category_list": products_with_sub_category,
    }


# ═══════════════════════════════════════════════════════════════
#  3. SORTING — sorts the combined list by the user's chosen column
# ═══════════════════════════════════════════════════════════════

def sort_combined_products(combined_products, params):
    """
    Sorts the combined product list by whichever column the user clicked.
    Handles ascending/descending via the '-' prefix (e.g. '-price').
    Returns the sorted list.
    """
    #||||||||||||||   sorting logic  ||||||||||||||
    # Gets the sort from the request and if nothing is selected automatically sorts by price
    sort_key = params.get('sort', 'price')
    if not sort_key:
        sort_key = 'price'
    reverse = False
    if sort_key.startswith("-"):
        reverse = True
        sort_key = sort_key[1:]

    combined_products = sorted(
        combined_products,
        key=lambda x: x[sort_key] if x[sort_key] is not None else 0,
        reverse=reverse
    )

    return combined_products


# ═══════════════════════════════════════════════════════════════
#  4. DERIVED VALUES — summary stats for the KPI cards
# ═══════════════════════════════════════════════════════════════

def get_inventory_stats(combined_products, user):
    """
    Computes the three KPI card values from the combined product list:
    - total_stock_value:  sum of (price × stock) across all visible items
    - total_stock_amount: sum of stock quantities across all visible items
    - total_unique_items: count of standalone products + subcategories that have products
    """
    #|||||||||||||| Getting derived values ||||||||||||||
    total_stock_value = 0
    for product in combined_products:
        total_stock_value += product["total_value"]

    total_stock_amount = 0
    for product in combined_products:
        total_stock_amount += product["stock_quantity"]

    active_products = Product.objects.filter(user=user, discontinued=False)
    products_without_sub_category = active_products.filter(subCategory__isnull=True)
    sub_categorys_with_products = SubCategory.objects.filter(
        user=user,
        products__isnull=False).distinct()

    total_unique_items = products_without_sub_category.count() + sub_categorys_with_products.count()

    return {
        "total_stock_value": total_stock_value,
        "total_stock_amount": total_stock_amount,
        "total_unique_items": total_unique_items,
    }


# ═══════════════════════════════════════════════════════════════
#  5. PATTERN FILES — creates pattern file/link records for a product
# ═══════════════════════════════════════════════════════════════

def create_pattern_files(product, pattern_names, pattern_types, pattern_urls, pattern_files):
    """
    Creates PatternFile records for a product from the submitted form data.
    Handles both file uploads and URL links.

    Uses separate cursors for urls and files because they come from
    different input lists but share the same index order via pattern_types.

    'product'        = the Product instance to attach patterns to
    'pattern_names'  = list of name strings from the form
    'pattern_types'  = list of 'link' or 'file' strings — determines which input to read
    'pattern_urls'   = list of URL strings (only link rows submit these)
    'pattern_files'  = list of UploadedFile objects (only file rows submit these)
    """
    # Walk both lists in parallel using separate cursors
    url_idx = 0
    file_idx = 0
    for i, ptype in enumerate(pattern_types):
        name = pattern_names[i].strip() if i < len(pattern_names) else ''
        if not name:
            # Still advance the cursor for whichever input this row used
            if ptype == 'link':
                url_idx += 1
            else:
                file_idx += 1
            continue

        if ptype == 'link':
            url = pattern_urls[url_idx].strip() if url_idx < len(pattern_urls) else ''
            url_idx += 1
            if url:
                PatternFile.objects.create(product=product, name=name, url=url)
        else:
            file = pattern_files[file_idx] if file_idx < len(pattern_files) else None
            file_idx += 1
            if file:
                # K2: file_bytes = the stored size, for the 1 GB storage quota
                PatternFile.objects.create(product=product, name=name, file=file, file_bytes=file.size)


# ═══════════════════════════════════════════════════════════════
#  6. CSV UPLOAD — parses CSV and creates/updates products in bulk
# ═══════════════════════════════════════════════════════════════

def process_csv_upload(csv_file, user):
    """
    Reads a CSV file and creates or updates products for the given user.
    Returns a result dict with counts and error messages so the view
    can display them however it wants (Django messages or JSON errors).

    Expected CSV headers: sku, name, price, stock, category
    Optional header: subCategory, discontinued

    'csv_file' = the uploaded file object
    'user'     = request.user
    """
    # Read file
    decoded_file = csv_file.read().decode("utf-8")
    reader = csv.DictReader(io.StringIO(decoded_file))

    rows_skipped = []
    number_of_rows_skipped = 0
    number_of_rows_added = 0
    errors = []  # list of error message strings

    for row_number, row in enumerate(reader, start=2):  # start=2 accounts for header row
        try:
            # Discontinued logic
            raw_discontinued = row["discontinued"].strip().lower()
            if raw_discontinued in ["yes", "true", "discontinued"]:
                discontinued = True
            else:  # if it's not a valid true field it will default to no
                discontinued = False

            if float(row["price"]) >= 0 and int(row["stock"]) >= 0:
                # note that created is not used just here for reading purposes, as a tuple is returned
                new_product, created = Product.objects.update_or_create(
                    # updateOrCreate requires a lookup field and an update field
                    sku=row["sku"].strip(),   # LOOKUP FIELD - what Django searches to see if it exists
                    user=user,
                    defaults={               # FIELDS TO UPDATE - what to update
                        "name": row["name"].strip(),
                        "price": float(row["price"]),
                        "stock_quantity": int(row["stock"]),
                        "discontinued": discontinued
                    }
                )
                number_of_rows_added += 1
                new_product.categories.clear()  # simply removes all the categories of the product so that all new ones can be added
                category_names = row["category"].split(",")

                for category_name in category_names:
                    # will return a tuple: category, if created TRUE else FALSE
                    category_name = category_name.strip()
                    if category_name:
                        category_name = category_name.title()
                        # note that created is not used just here for reading purposes, as a tuple is returned
                        category, got_created = Category.objects.get_or_create(name=category_name, user=user)
                        new_product.categories.add(category)
                        new_product.save()

                # Sub category logic, create or add subcategory
                sub_category_name = row.get("subCategory", "").title().strip()
                if sub_category_name:
                    sub_category, created = SubCategory.objects.get_or_create(name=sub_category_name, user=user)
                    new_product.subCategory = sub_category
                    new_product.save()
            else:
                if int(row["price"]) < 0:
                    number_of_rows_skipped += 1
                    rows_skipped.append(row["sku"])
                    errors.append(
                        f"Row {row_number}: has an invalid price. Price MUST be greater or equal to 0"
                    )
                elif int(row["stock"]) < 0:
                    number_of_rows_skipped += 1
                    rows_skipped.append(row["sku"])
                    errors.append(
                        f"Row {row_number}: has an invalid Stock. Stock MUST be greater or equal to 0"
                    )
        except KeyError as e:
            errors.append(
                f"Row {row_number}: Missing column '{e.args[0]}'. "
                f"Required headers: sku, name, price, stock, category"
            )
            continue
        except Exception as e:
            errors.append(
                f"Row {row_number}: Unexpected error — {str(e)}"
            )
            continue

    return {
        "rows_added": number_of_rows_added,
        "rows_skipped": number_of_rows_skipped,
        "skipped_skus": rows_skipped,
        "errors": errors,
    }


from collections import defaultdict
from django.db.models import Q, Sum, F, Count, Value, DecimalField
from django.db.models.functions import Coalesce
from django.utils import timezone

from .models import (
    Product, Category, SubCategory,
    Market, Sale, SaleItem, StockSnapshot, MarketExpense,
)


# ═══════════════════════════════════════════════════════════════
#  1. STOCK SNAPSHOT — used when a market starts
# ═══════════════════════════════════════════════════════════════

def take_stock_snapshot(market, user):
    """
    Takes a stock snapshot of all products (non-discontinued) at market start.
    One StockSnapshot row per product, all created in a single bulk_create.

    Called by market_start / start_market API endpoint.
    """
    # Take a stock snapshot of all products at market start
    products = Product.objects.filter(user=user, discontinued=False)
    snapshots = [
        StockSnapshot(
            market=market,
            product=product,
            product_name_snapshot=product.name,
            product_sku_snapshot=product.sku,
            stock_at_start=product.stock_quantity,
        )
        for product in products
    ]
    StockSnapshot.objects.bulk_create(snapshots)


# ═══════════════════════════════════════════════════════════════
#  2. SALE COMPLETION — turn a cart into a Sale + adjust stock
# ═══════════════════════════════════════════════════════════════

def create_sale_from_cart(cart, active_market, payment_method, customer_type, discount_amount, tip_amount):
    """
    Turns the current cart into a completed Sale.
    - Creates the Sale row
    - Copies every CartItem into a SaleItem with snapshot values
    - Decreases stock on each product by the quantity sold
    - Deletes the cart

    Returns the created Sale so the view can redirect / respond.
    """
    cart_items = cart.cart_items.select_related('product').all()

    subtotal = float(cart.subtotal)
    total = round(subtotal - float(discount_amount) + float(tip_amount), 2)

    sale = Sale.objects.create(
        market=active_market,
        payment_method=payment_method,
        customer_type=customer_type,
        subtotal=subtotal,
        discount_amount=discount_amount,
        tip_amount=tip_amount,
        total=total,
    )

    for item in cart_items:
        SaleItem.objects.create(
            sale=sale,
            product=item.product,
            product_name_snapshot=item.product.name,
            product_sku_snapshot=item.product.sku,
            unit_price_snapshot=item.product.price,
            quantity=item.quantity,
            line_total=float(item.line_total),
        )
        item.product.stock_quantity = max(0, item.product.stock_quantity - item.quantity)
        item.product.save()

    cart.delete()

    return sale


# ═══════════════════════════════════════════════════════════════
#  3. MARKET DETAIL STATS — all analytics for ONE market
# ═══════════════════════════════════════════════════════════════

def compute_market_stats(market, user):
    """
    Computes every KPI, breakdown, and chart-data list for a single market's detail page.
    Returns a giant dict with every value the HTML view / API view needs.

    Split into named sections so it reads as a pipeline:
      1. Overall totals (revenue, tips, profit, avg sale, etc.)
      2. Items sold — total count + per-product breakdown
      3. Customer type breakdown
      4. Category stats
      5. Per-hour breakdown (used for both the table and the revenue chart)
      6. Colour stats
      7. Chart data — revenue by hour, top products
      8. Top products grouped by subcategory (qty and revenue views)
      9. Top products by percentage sold
     10. Combined items-sold list grouped by subcategory
    """
    # Step 2: get all sales for this market, newest first, pre-loading their items
    sales = market.sales.prefetch_related('items').order_by('-created_at')
    # Step 3: get all expenses logged for this market
    expenses = market.expenses.all()

    # ── Overall totals ──
    # Step 1: total revenue across all sales in this market
    total_revenue = sales.aggregate(t=Sum('total'))['t'] or 0
    # Step 2: total tips collected
    total_tips = sales.aggregate(t=Sum('tip_amount'))['t'] or 0
    # Step 3: total discounts given
    total_discounts = sales.aggregate(t=Sum('discount_amount'))['t'] or 0
    # Step 4: how many separate sales happened
    total_transactions = sales.count()
    # Step 5: revenue that came in as cash
    cash_total = sales.filter(payment_method='cash').aggregate(t=Sum('total'))['t'] or 0
    # Step 6: revenue that came in as card
    card_total = sales.filter(payment_method='card').aggregate(t=Sum('total'))['t'] or 0
    # Step 7: average amount per sale (guard against divide-by-zero if there were no sales)
    avg_sale = round(float(total_revenue) / total_transactions, 2) if total_transactions else 0
    # Step 8: total money spent on expenses for this market
    total_expenses = expenses.aggregate(t=Sum('amount'))['t'] or 0
    # Step 9: revenue minus expenses
    total_profit = round(float(total_revenue) - float(total_expenses), 2)

    # ── Items sold (total count) ──
    # Step 1: get every sale item that belongs to a sale in this market
    market_sale_items = SaleItem.objects.filter(sale__market=market)
    # Step 2: add up the quantity column across all of them
    total_items_sold = market_sale_items.aggregate(t=Sum('quantity'))['t'] or 0

    # ── Items sold (breakdown by product) ──
    # Step 1: start from the same market sale items
    # Step 2: group them by product (name/sku/price identify a distinct product)
    # Step 3: within each group, total the quantity and the revenue
    # Step 4: order so the best-selling product is first
    items_sold = (
        market_sale_items
        .values('product_name_snapshot', 'product_sku_snapshot', 'unit_price_snapshot')  # we take any item that has the same sku name and price meaning that has to be a unique item
        .annotate(
            total_qty=Sum('quantity'),
            total_revenue=Sum('line_total'),
        )
        .order_by('-total_qty')
    )
    # example output
    # <QuerySet [ // returns list of dictionary
    #     {
    #         first it sorts by these 3 values
    #         'product_name_snapshot': 'Kirby Luffy',
    #         'product_sku_snapshot': 41,
    #         'unit_price_snapshot': Decimal('35.00'),
    #         then annotate runs and derives these values and appends them to list
    #         'total_qty': 12,
    #         'total_revenue': Decimal('420.00')
    #     },
    #     ...
    # ]>

    # ── Customer type breakdown ──
    # Step 1: group this market's sales by customer_type
    # Step 2: count how many sales came from each type
    # Step 3: total how much each type spent
    # Step 4: order so the most common customer type is first
    customer_breakdown = (
        sales
        .values('customer_type')
        .annotate(
            count=Count('id'),
            total_spent=Sum('total'),
        )
        .order_by('-count')
    )

    # ── Category stats ──
    # Step 1: start from every category this user owns
    # Step 2: for each category, only look at sale items from THIS market
    # Step 3: total the quantity and revenue for that category, in this market
    # Step 4: drop categories that had no sales at this market
    # Step 5: order so the best-selling category is first

    # Each category we look and each product that relate to that category then we look at which all sales items that reference those products then each sale that those sale items are in and finally the market that has those - ultimately filtering out all
    category_stats = (
        Category.objects
        .filter(user=user)
        .annotate(
            total_qty=Sum('products__sale_items__quantity', filter=Q(products__sale_items__sale__market=market)),
            total_revenue=Sum(F('products__sale_items__line_total'), filter=Q(products__sale_items__sale__market=market)),
        )
        .filter(total_qty__isnull=False)
        .order_by('-total_qty')
    )

    # ── Per-hour breakdown (used for both the table and the revenue chart) ──
    # Step 1: set up an empty bucket for each hour, so we don't need to check "does this hour exist yet"
    hourly_stats = defaultdict(lambda: {'revenue': 0, 'items_sold': 0, 'sales': 0})
    # Step 2: walk through every sale in this market once
    for sale in sales:
        # Step 2a: figure out which hour bucket this sale belongs to (in local time, not UTC)
        hour = timezone.localtime(sale.created_at).strftime('%I %p').lstrip('0') or '12 AM'
        # Step 2b: add this sale's revenue and count into that hour's bucket
        hourly_stats[hour]['revenue'] += float(sale.total)
        hourly_stats[hour]['sales'] += 1
        # Step 2c: add up how many items were part of this sale, into the same bucket
        for item in sale.items.all():
            hourly_stats[hour]['items_sold'] += item.quantity
    # Step 3: convert back to a plain dict now that we're done adding to it
    hourly_stats = dict(hourly_stats)

    # ── Colour stats ──
    colours = ['pink', 'purple', 'green', 'blue', 'yellow']
    colour_stats = []
    for colour in colours:
        # Step 1: find sale items in this market whose product name mentions this colour
        colour_items = SaleItem.objects.filter(
            sale__market=market,
            product_name_snapshot__icontains=colour,
        )
        # Step 2: total the quantity AND revenue in one query instead of two
        colour_totals = colour_items.aggregate(qty=Sum('quantity'), revenue=Sum('line_total'))
        # Step 3: save this colour's totals to the list
        colour_stats.append({
            'colour': colour.title(),
            'qty': colour_totals['qty'] or 0,
            'revenue': colour_totals['revenue'] or 0,
        })
    # Step 4: order so the most-sold colour is first
    colour_stats = sorted(colour_stats, key=lambda x: x['qty'], reverse=True)

    # ── Chart 1 — Revenue by hour ──
    # Step 1: reuse hourly_stats instead of looping over sales a second time
    revenue_hours = list(hourly_stats.keys())
    revenue_values = [bucket['revenue'] for bucket in hourly_stats.values()]

    # ── Chart 3 — Top products by quantity ──

    # ------------- TOP PRODUCTS BY QUANTITY / REVENUE -----------
    # ---- Subcategory separation logic ------
    per_product_stats = list(
        market_sale_items
        .values(
            'product_sku_snapshot',
            'product_name_snapshot',
            'unit_price_snapshot',
            'product__subCategory__id',
            'product__subCategory__name',
        )
        .annotate(
            total_qty=Sum('quantity'),
            total_revenue=Sum('line_total'),
        )
    )

    # Step 2: split into standalone products vs subcategory buckets — same shape as home_page.
    standalone_products = []
    subcategory_groups = {}  # keyed by subcategory id

    for row in per_product_stats:
        sub_id = row['product__subCategory__id']

        if sub_id is None:
            standalone_products.append({
                'type': 'product',
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })
        else:
            # Step 2a: first time seeing this subcategory, set up its bucket
            if sub_id not in subcategory_groups:
                subcategory_groups[sub_id] = {
                    'type': 'subcategory',
                    'name': row['product__subCategory__name'],
                    'sku': sub_id,          # used as the expand/collapse key in the template
                    'total_qty': 0,
                    'total_revenue': 0.0,
                    'children': [],
                }
            # Step 2b: fold this product's totals into the subcategory bucket
            bucket = subcategory_groups[sub_id]
            bucket['total_qty'] += row['total_qty']
            bucket['total_revenue'] += float(row['total_revenue'])
            bucket['children'].append({
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })

    # Step 3: the combined list is what home_page calls combined_products — same idea.
    combined_top_products = standalone_products + list(subcategory_groups.values())

    # Step 4: produce two sorted views. We copy each subcategory dict so the two views can
    #         sort their children by different metrics without stepping on each other
    #         (both views share the same underlying dicts otherwise, and the second sort
    #         of children would silently overwrite the first).
    def _sorted_view(combined, sort_key):
        result = []
        for item in combined:
            if item['type'] == 'subcategory':
                item = {**item, 'children': sorted(item['children'], key=lambda c: c[sort_key], reverse=True)}
            result.append(item)
        return sorted(result, key=lambda x: x[sort_key], reverse=True)[:10]

    top_products_grouped_by_qty = _sorted_view(combined_top_products, 'total_qty')
    top_products_grouped_by_revenue = _sorted_view(combined_top_products, 'total_revenue')

    # -------- Top product by percentage sold ----------------
    # total quantity by percentage sold - total sold of that product / snapshot of stock before {unless == 0} * 100
    # ── Top products by percentage sold ──

    # Step 1: get how many of each product sold at this market
    qty_sold_per_product = (
        market_sale_items
        .values('product_name_snapshot', 'product_sku_snapshot')
        .annotate(total_qty=Sum('quantity'))
    )
    # Step 2: get the starting stock for every product snapshot taken at this market
    stock_snapshots = StockSnapshot.objects.filter(market=market)
    # Step 3: turn the snapshots into a lookup dict, keyed by SKU, so step 4 can find them fast
    stock_at_start_by_sku = {
        snapshot.product_sku_snapshot: snapshot.stock_at_start
        for snapshot in stock_snapshots
    }

    # Step 4: for each product sold, calculate what percentage of its starting stock got sold
    top_products_by_percentage_sold = []
    for product in qty_sold_per_product:
        sku = product['product_sku_snapshot']
        starting_stock = stock_at_start_by_sku.get(sku)
        # Step 4a: skip this product if we have no snapshot for it, or it started at 0 (avoid divide-by-zero)
        if not starting_stock:
            continue

        percentage_sold = round((product['total_qty'] / starting_stock) * 100, 1)
        top_products_by_percentage_sold.append({
            'product_name': product['product_name_snapshot'],
            'qty_sold': product['total_qty'],
            'starting_stock': starting_stock,
            'percentage_sold': percentage_sold,
        })
    # Step 5: sort so the highest percentage sold is first, and keep only the top 10
    top_products_by_percentage_sold = sorted(
        top_products_by_percentage_sold,
        key=lambda p: p['percentage_sold'],
        reverse=True
    )[:10]

    top_products = (
        market_sale_items
        .values('product_name_snapshot')
        .annotate(total_qty=Sum('quantity'))
        .order_by('-total_qty')[:10]
    )

    top_products_by_total_made = (
        market_sale_items
        .values('product_name_snapshot')
        .annotate(total_revenue=Sum('line_total'))
        .order_by('-total_revenue')[:10]
    )

    # ---------- Combined Inventory Sold list — grouped by subcategory, home_page style --------------
    standalone_items = []
    subcategory_item_groups = {}

    for row in per_product_stats:
        sub_id = row['product__subCategory__id']

        if sub_id is None:
            standalone_items.append({
                'type': 'product',
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'unit_price': row['unit_price_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })
        else:
            if sub_id not in subcategory_item_groups:
                subcategory_item_groups[sub_id] = {
                    'type': 'subcategory',
                    'name': row['product__subCategory__name'],
                    'sku': sub_id,                               # used as unique collapse key
                    'min_price': row['unit_price_snapshot'],     # cheapest child
                    'total_qty': 0,
                    'total_revenue': 0.0,
                    'children': [],
                }
            bucket = subcategory_item_groups[sub_id]
            bucket['total_qty'] += row['total_qty']
            bucket['total_revenue'] += float(row['total_revenue'])
            if row['unit_price_snapshot'] < bucket['min_price']:
                bucket['min_price'] = row['unit_price_snapshot']
            bucket['children'].append({
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'unit_price': row['unit_price_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })

    # Sort children inside each group by qty (biggest colour first)
    for group in subcategory_item_groups.values():
        group['children'] = sorted(group['children'], key=lambda c: c['total_qty'], reverse=True)

    # Full combined list, sorted by qty like items_sold was
    combined_items_sold = sorted(
        standalone_items + list(subcategory_item_groups.values()),
        key=lambda x: x['total_qty'],
        reverse=True,
    )
    # Step 5: pull the names and quantities out into two separate lists for Chart.js
    top_product_names = [p['product_name_snapshot'] for p in top_products]
    top_product_qtys = [p['total_qty'] for p in top_products]

    # ── Return everything both views need ──
    return {
        'sales': sales,
        'expenses': expenses,
        'total_revenue': total_revenue,
        'total_tips': total_tips,
        'total_discounts': total_discounts,
        'total_transactions': total_transactions,
        'cash_total': cash_total,
        'card_total': card_total,
        'avg_sale': avg_sale,
        'total_expenses': total_expenses,
        'total_profit': total_profit,
        'total_items_sold': total_items_sold,
        'items_sold': items_sold,
        'customer_breakdown': customer_breakdown,
        'category_stats': category_stats,
        'hourly_stats': hourly_stats,
        'colour_stats': colour_stats,
        'revenue_hours': revenue_hours,
        'revenue_values': revenue_values,
        'top_product_names': top_product_names,
        'top_product_qtys': top_product_qtys,
        'top_products_by_total_made': top_products_by_total_made,
        'top_products_by_percentage_sold': top_products_by_percentage_sold,
        'top_products_grouped_by_qty': top_products_grouped_by_qty,
        'top_products_grouped_by_revenue': top_products_grouped_by_revenue,
        'combined_items_sold': combined_items_sold,
    }


# ═══════════════════════════════════════════════════════════════
#  4. MARKET DETAIL — records panel search + sort
# ═══════════════════════════════════════════════════════════════

def apply_records_search_and_sort(sales, items_sold, combined_items_sold, params):
    """
    Handles the Records panel filtering + sale table sorting from market_detail.
    Separate from compute_market_stats because it depends on URL params — the
    stats above don't. Also handy because C# might do this filtering locally
    once it has the full stats loaded.

    Returns:
      sale_sort, sorted_sales, filtered_sales, filtered_items_sold, filtered_combined_items_sold, search_query, search_target
    """
    # ------------ Records panel: search + sort ------------------

    # Step 1: which table is being searched, and what was typed — both come from the URL
    search_target = params.get('target', 'history')   # 'history' or 'inventory'
    search_query = params.get('q', '').strip()

    # Step 2: which column Sale History should be sorted by (defaults to newest sale first)
    sale_sort = params.get('sale_sort', '-created_at')
    valid_sale_sort_fields = {'created_at', 'payment_method', 'subtotal', 'discount_amount', 'tip_amount', 'total'}
    if sale_sort.lstrip('-') not in valid_sale_sort_fields:
        sale_sort = '-created_at'

    # Step 3: apply the sort — this is just an ORDER BY, so it's fine to do at the database level
    sorted_sales = sales.order_by(sale_sort)

    # Step 4: start with everything unfiltered — only the table matching search_target gets narrowed
    filtered_sales = sorted_sales
    filtered_items_sold = items_sold
    filtered_combined_items_sold = combined_items_sold

    if search_query and search_target == 'history':
        # Step 4a: parse "10" as hour-only, or "10:05" as hour + minute
        query = search_query.lower()
        hour_query, _, minute_query = query.partition(':')
        hour_query = hour_query.strip()
        minute_query = minute_query.strip() if minute_query else None

        # Step 4b: check each sale — time has to run in Python since it compares against the
        # LOCAL 12-hour clock display, not the raw UTC value stored in the database
        matching_sales = []
        for sale in sorted_sales:
            local_dt = timezone.localtime(sale.created_at)
            sale_hour = int(local_dt.strftime('%I'))    # 1–12
            sale_minute = int(local_dt.strftime('%M'))  # 0–59

            is_time_match = (
                hour_query.isdigit()
                and int(hour_query) == sale_hour
                and (minute_query is None or (minute_query.isdigit() and int(minute_query) == sale_minute))
            )
            is_payment_match = query in sale.get_payment_method_display().lower()
            is_id_match = query.lstrip('#') == str(sale.id)

            if is_time_match or is_payment_match or is_id_match:
                matching_sales.append(sale)
        filtered_sales = matching_sales

    elif search_query and search_target == 'inventory':
        searches = search_query.lower().split()

        def _matches_all_words(name, sku, sub_name=''):
            # Every search word must appear in at least one of the three fields (AND across words, OR across fields)
            name_lower = (name or '').lower()
            sku_lower = str(sku or '').lower()
            sub_lower = (sub_name or '').lower()
            for word in searches:
                if word not in name_lower and word not in sku_lower and word not in sub_lower:
                    return False
            return True

        filtered_combined = []
        for item in combined_items_sold:
            if item['type'] == 'product':
                if _matches_all_words(item['name'], item['sku']):
                    filtered_combined.append(item)
            else:
                # Subcategory: if the group name matches, keep all children.
                # Otherwise check each child — a child inherits its parent's subcategory name for matching.
                if _matches_all_words('', '', item['name']):
                    filtered_combined.append(item)
                else:
                    matching_children = [
                        child for child in item['children']
                        if _matches_all_words(child['name'], child['sku'], item['name'])
                    ]
                    if matching_children:
                        filtered_combined.append({**item, 'children': matching_children})

        filtered_combined_items_sold = filtered_combined

    return {
        'search_target': search_target,
        'search_query': search_query,
        'sale_sort': sale_sort,
        'sorted_sales': sorted_sales,
        'filtered_sales': filtered_sales,
        'filtered_items_sold': filtered_items_sold,
        'filtered_combined_items_sold': filtered_combined_items_sold,
    }


# ═══════════════════════════════════════════════════════════════
#  5. DASHBOARD STATS — aggregate ACROSS all past markets
# ═══════════════════════════════════════════════════════════════

def compute_dashboard_stats(user):
    """
    Aggregate analytics across every past (ended) market for this user.
    Used by market_dashboard's HTML view and the corresponding API endpoint.

    Sections:
      1. Past markets list with per-market totals
      2. Global aggregates (revenue, tips, expenses, profit, averages)
      3. Best sellers grouped by subcategory (qty and revenue views)
      4. Best sellers by percentage sold — averaged across markets
      5. Customer mix
      6. Category stats
      7. Colour stats
      8. Average hourly activity across all past markets
    """
    # ── Past markets with per-market totals ──
    # Step 1: get every market this user has already ended, most recently ended first
    past_markets = Market.objects.filter(user=user, is_active=False).order_by('-ended_at')
    # Step 2: attach each market's total revenue and sale count directly onto the queryset
    #         Coalesce swaps in 0 whenever a market has zero sales (Sum alone would give None there)
    past_markets = past_markets.annotate(
        total_revenue=Coalesce(
            Sum('sales__total'),
            Value(0),
            output_field=DecimalField(max_digits=10, decimal_places=2),
        ),
        transaction_count=Count('sales'),
    )
    # Step 3: run the query once, keep it as a list — market_count below reuses this instead of a second query
    all_past = list(past_markets)
    market_count = len(all_past)

    # ── Global aggregate (across every past market) ──
    # Step 1: every sale that belongs to one of this user's past (ended) markets
    all_sales = Sale.objects.filter(market__user=user, market__is_active=False)
    # Step 2: total revenue, tips, and how many sales happened, across all of those
    total_revenue_all = all_sales.aggregate(t=Sum('total'))['t'] or 0
    total_tips_all = all_sales.aggregate(t=Sum('tip_amount'))['t'] or 0
    total_transactions_all = all_sales.count()

    # Step 3: total expenses logged across all of this user's markets
    total_expenses_all = MarketExpense.objects.filter(
        market__user=user,
        market__is_active=False,
    ).aggregate(t=Sum('amount'))['t'] or 0
    # Step 4: overall profit = revenue minus expenses
    total_profit_all = round(float(total_revenue_all) - float(total_expenses_all), 2)
    # Step 5: per-market and per-sale averages, guarded against divide-by-zero
    avg_market_revenue = round(float(total_revenue_all) / market_count, 2) if market_count else 0
    avg_market_profit = round(float(total_profit_all) / market_count, 2) if market_count else 0
    avg_market_transactions = round(total_transactions_all / market_count, 2) if market_count else 0
    avg_sale_value = round(float(total_revenue_all) / total_transactions_all, 2) if total_transactions_all else 0

    # ── Best sellers grouped by subcategory — same pattern as market_detail ──
    # Difference from market_detail: source spans EVERY ended market, not just one.

    # Step 1: per-product totals across all past markets, tagged with subcategory info
    per_product_stats_all = list(
        SaleItem.objects
        .filter(sale__market__user=user, sale__market__is_active=False)
        .values(
            'product_sku_snapshot',
            'product_name_snapshot',
            'product__subCategory__id',
            'product__subCategory__name',
        )
        .annotate(
            total_qty=Sum('quantity'),
            total_revenue=Sum('line_total'),
        )
    )

    # Step 2: split into standalone products vs subcategory buckets
    standalone_bs = []
    subcategory_bs_groups = {}  # keyed by subcategory id

    for row in per_product_stats_all:
        sub_id = row['product__subCategory__id']

        if sub_id is None:
            standalone_bs.append({
                'type': 'product',
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })
        else:
            if sub_id not in subcategory_bs_groups:
                subcategory_bs_groups[sub_id] = {
                    'type': 'subcategory',
                    'name': row['product__subCategory__name'],
                    'sku': sub_id,
                    'total_qty': 0,
                    'total_revenue': 0.0,
                    'children': [],
                }
            bucket = subcategory_bs_groups[sub_id]
            bucket['total_qty'] += row['total_qty']
            bucket['total_revenue'] += float(row['total_revenue'])
            bucket['children'].append({
                'name': row['product_name_snapshot'],
                'sku': row['product_sku_snapshot'],
                'total_qty': row['total_qty'],
                'total_revenue': float(row['total_revenue']),
            })

    combined_best_sellers = standalone_bs + list(subcategory_bs_groups.values())

    # Step 3: two sorted views. Each subcategory dict is copied so the two views
    #         can sort their children by different metrics without stepping on each other
    #         (both views share the same underlying dicts otherwise, and the second sort
    #         of children would silently overwrite the first).
    def _sorted_bs_view(combined, sort_key):
        result = []
        for item in combined:
            if item['type'] == 'subcategory':
                item = {**item, 'children': sorted(item['children'], key=lambda c: c[sort_key], reverse=True)}
            result.append(item)
        return sorted(result, key=lambda x: x[sort_key], reverse=True)[:10]

    best_sellers_grouped_by_qty = _sorted_bs_view(combined_best_sellers, 'total_qty')
    best_sellers_grouped_by_revenue = _sorted_bs_view(combined_best_sellers, 'total_revenue')

    # ── Best sellers by percentage sold — averaged across every market it appeared in ──
    # Goal: work out what % of starting stock sold AT EACH market a product appeared in,
    #       then average those percentages — so one lucky/unlucky market doesn't skew things,
    #       and a slow-seller isn't punished just because it took many markets to finally sell out.

    # Step 1: every stock snapshot from this user's past markets — one row per (market, product)
    past_snapshots = StockSnapshot.objects.filter(
        market__user=user,
        market__is_active=False,
    ).values('market_id', 'product_sku_snapshot', 'product_name_snapshot', 'stock_at_start')

    # Step 2: quantity sold per (market, product) — same grouping shape as the snapshots above
    qty_sold_per_market_product = (
        SaleItem.objects
        .filter(sale__market__user=user, sale__market__is_active=False)
        .values('sale__market_id', 'product_sku_snapshot')
        .annotate(total_qty=Sum('quantity'))
    )
    # Step 3: turn that into a lookup dict keyed by (market_id, sku), so step 4 can find it fast
    qty_sold_lookup = {
        (row['sale__market_id'], row['product_sku_snapshot']): row['total_qty']
        for row in qty_sold_per_market_product
    }

    # Step 4: walk through every snapshot and bucket its numbers by product (sku)
    product_market_data = defaultdict(lambda: {'name': '', 'percentages': [], 'stock_totals': [], 'qty_totals': []})
    for snapshot in past_snapshots:
        sku = snapshot['product_sku_snapshot']
        stock_at_start = snapshot['stock_at_start']

        # Step 4a: skip markets where this product started with 0 stock (can't divide by 0)
        if not stock_at_start:
            continue

        qty_sold_this_market = qty_sold_lookup.get((snapshot['market_id'], sku), 0)
        this_market_percentage = (qty_sold_this_market / stock_at_start) * 100

        bucket = product_market_data[sku]
        bucket['name'] = snapshot['product_name_snapshot']
        bucket['percentages'].append(this_market_percentage)
        bucket['stock_totals'].append(stock_at_start)
        bucket['qty_totals'].append(qty_sold_this_market)

    # Step 5: average each product's numbers across however many markets it appeared in
    best_sellers_by_percentage_sold = []
    for sku, data in product_market_data.items():
        markets_counted = len(data['percentages'])
        best_sellers_by_percentage_sold.append({
            'product_name':   data['name'],
            'percentage_sold': round(sum(data['percentages']) / markets_counted, 1),
            'avg_stock_made':  round(sum(data['stock_totals']) / markets_counted, 1),
            'avg_qty_sold':    round(sum(data['qty_totals']) / markets_counted, 1),
            'markets_counted': markets_counted,
        })

    # Step 6: order so the highest average percentage is first, keep the top 10
    best_sellers_by_percentage_sold = sorted(
        best_sellers_by_percentage_sold,
        key=lambda p: p['percentage_sold'],
        reverse=True
    )[:10]

    # ── Customer mix across all past markets ──
    # Step 1: group all_sales by customer_type
    # Step 2: count sales and total spend per type
    # Step 3: order so the most common type is first
    customer_breakdown = (
        all_sales
        .values('customer_type')
        .annotate(count=Count('id'), total_spent=Sum('total'))
        .order_by('-count')
    )

    # ── Category stats across all past markets ──
    # Step 1: build the "belongs to one of this user's ended markets" condition once, reused below
    # Step 2: for every category, total the quantity + revenue from sale items tied to those markets
    # Step 3: drop categories that had no sales at all
    # Step 4: order so the best-selling category is first
    category_stats = (
        Category.objects
        .filter(user=user)
        .annotate(
            total_qty=Sum('products__sale_items__quantity', filter=Q(products__sale_items__sale__market__user=user, products__sale_items__sale__market__is_active=False,)),
            total_revenue=Sum('products__sale_items__line_total', filter=Q(products__sale_items__sale__market__user=user, products__sale_items__sale__market__is_active=False,)),
        )
        .filter(total_qty__isnull=False)
        .order_by('-total_qty')
    )

    # ── Colour stats across all past markets ──
    colours = ['pink', 'purple', 'green', 'blue', 'yellow']
    colour_stats = []
    for colour in colours:
        # Step 1: sale items from past markets whose product name mentions this colour
        colour_items = SaleItem.objects.filter(
            sale__market__user=user,
            sale__market__is_active=False,
            product_name_snapshot__icontains=colour,
        )
        # Step 2: total quantity AND revenue in one query instead of two
        colour_totals = colour_items.aggregate(qty=Sum('quantity'), revenue=Sum('line_total'))
        colour_stats.append({
            'colour': colour.title(),
            'qty': colour_totals['qty'] or 0,
            'revenue': colour_totals['revenue'] or 0,
        })
    # Step 3: order so the most-sold colour is first
    colour_stats = sorted(colour_stats, key=lambda x: x['qty'], reverse=True)

    # ── Average hourly activity across all past markets ──
    # Goal: for each hour slot (9 AM, 10 AM, ...), show the AVERAGE revenue/items per market
    #       during that hour — not the total, since not every market had activity every hour.

    # Step 1: pull every sale from past markets, with its items preloaded
    all_sales_prefetched = Sale.objects.filter(
        market__user=user,
        market__is_active=False,
    ).prefetch_related('items')

    # Step 2: empty per-hour, per-market buckets (outer key = hour, inner key = market id)
    hour_market_revenue = defaultdict(lambda: defaultdict(float))
    hour_market_items = defaultdict(lambda: defaultdict(int))
    # Step 3: track which markets actually had a sale in each hour, so we know what to divide by later
    market_ids_seen_per_hour = defaultdict(set)

    # Step 4: walk through every sale once, filing it into the right hour + market bucket
    for sale in all_sales_prefetched:
        hour = timezone.localtime(sale.created_at).strftime('%I %p').lstrip('0') or '12 AM'
        market_id = sale.market_id

        hour_market_revenue[hour][market_id] += float(sale.total)
        market_ids_seen_per_hour[hour].add(market_id)

        for item in sale.items.all():
            hour_market_items[hour][market_id] += item.quantity

    # Step 5: sort hours into real clock order (alphabetical would put "10 AM" before "9 AM")
    def _hour_sort_key(hour_label):
        number, meridiem = hour_label.split()
        number = int(number)
        if meridiem == 'AM':
            return 0 if number == 12 else number
        return 12 if number == 12 else number + 12

    all_hours = sorted(hour_market_revenue.keys(), key=_hour_sort_key)

    # Step 6: for each hour, average its totals across however many markets had activity that hour
    avg_hourly_revenue = []
    avg_hourly_items = []
    for hour in all_hours:
        markets_active_this_hour = len(market_ids_seen_per_hour[hour])
        total_revenue_this_hour = sum(hour_market_revenue[hour].values())
        total_items_this_hour = sum(hour_market_items[hour].values())

        avg_hourly_revenue.append(round(total_revenue_this_hour / markets_active_this_hour, 2))
        avg_hourly_items.append(round(total_items_this_hour / markets_active_this_hour, 1))

    # ── Return everything both views need ──
    return {
        'past_markets': past_markets,
        'market_count': market_count,
        'avg_market_revenue': avg_market_revenue,
        'avg_market_profit': avg_market_profit,
        'avg_market_transactions': avg_market_transactions,
        'avg_sale_value': avg_sale_value,
        'total_revenue_all': total_revenue_all,
        'total_profit_all': total_profit_all,
        'best_sellers_by_percentage_sold': best_sellers_by_percentage_sold,
        'best_sellers_grouped_by_qty': best_sellers_grouped_by_qty,
        'best_sellers_grouped_by_revenue': best_sellers_grouped_by_revenue,
        'customer_breakdown': customer_breakdown,
        'category_stats': category_stats,
        'colour_stats': colour_stats,
        'all_hours': all_hours,
        'avg_hourly_revenue': avg_hourly_revenue,
        'avg_hourly_items': avg_hourly_items,
    }