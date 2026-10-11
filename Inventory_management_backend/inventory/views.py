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
# GET parameter names that count as inventory filters.
# Persisted to session on form submit, restored when returning to a bare URL.
INVENTORY_FILTER_KEYS = (
    'search',
    'sort_by_category',
    'show_zero_stock',
    'show_discontinued',
    'filter_state',
    'sort',
    'form_submitted',
)

@login_required # this will be for changeing the base url redirect depending if theres a market - if no market then redirect to normal inventory page if market then go to current market fro easy sale tracking while current market active
def root_redirect(request):
    active = Market.objects.filter(user=request.user, is_active=True).first()
    if active:
        return redirect('market_detail', market_id=active.id)
    return redirect('home_page')

from .services import get_filtered_products, build_combined_products, sort_combined_products, get_inventory_stats
@login_required
def home_page(request):
    # ── Filter persistence via Django session ──
 
    # If the filter form was submitted, save the current filters to session
    if 'form_submitted' in request.GET:
        saved_filters = {}
        for key in INVENTORY_FILTER_KEYS:
            values = request.GET.getlist(key)
            if values:
                saved_filters[key] = values
        request.session['inventory_filters'] = saved_filters
 
    # Otherwise, if URL has no filters and we have saved ones, redirect to apply them
    else:
        url_has_filters = any(key in request.GET for key in INVENTORY_FILTER_KEYS)
        saved_filters = request.session.get('inventory_filters')
        if saved_filters and not url_has_filters:
            return redirect(f"{request.path}?{urlencode(saved_filters, doseq=True)}")
 
    #|||||||||||||| Defining tables ||||||||||||||
    categorys = Category.objects.filter(user=request.user)
    sub_categorys = SubCategory.objects.filter(user=request.user)
 
    #|||||||||||||| Step 1: Filter products by search, category, stock, discontinued ||||||||||||||
    filter_result = get_filtered_products(request.user, request.GET)
    products = filter_result["products"]
    show_zero = filter_result["show_zero"]
    show_discontinued = filter_result["show_discontinued"]
    cateogory_sort = filter_result["current_category_sort_list"]
 
    #|||||||||||||| Step 2: Split into standalone products and subcategory groups ||||||||||||||
    grouping_result = build_combined_products(products, request.user)
    combined_products = grouping_result["combined_products"]
    # This has a list of all the products that have subcategories that are also filtered properly
    products_with_sub_category = grouping_result["filtered_sub_category_list"]
 
    #|||||||||||||| Step 3: Sort the combined list by the user's chosen column ||||||||||||||
    combined_products = sort_combined_products(combined_products, request.GET)
 
    #|||||||||||||| Step 4: Compute KPI card values ||||||||||||||
    stats = get_inventory_stats(combined_products, request.user)
    total_stock_value = stats["total_stock_value"]
    total_stock_amount = stats["total_stock_amount"]
    total_unique_items = stats["total_unique_items"]
 
    # |||||||||||||| Defining base query ||||||||||||||
    # Here to stop values from resetting after new form submits
    base_query = request.GET.copy()
    base_query.pop("sort", None)  # gets rid of current sort, so when you add it back to <a> it doesn't duplicate itself
    base_query_string = base_query.urlencode()
 
    #\\\\\\\\\\\\\\\\\\\\\\\\\\\\    return render  /////////////////////////////////////////////////
 
    return render(request, 'inventory/main.html',
    {"products": products,
    'categorys': categorys,
    "sub_categorys": sub_categorys,
    "filtered_sub_category_list": products_with_sub_category,  # this has a list of all the products that have subcategories that are also filtered properly
    'show_zero': show_zero,
    "show_discontinued": show_discontinued,
    "base_query": base_query_string,
    "current_category_sort_list": cateogory_sort,
    "total_stock_value": total_stock_value,
    "total_stock_amount": total_stock_amount,
    "combined_products": combined_products,
    "total_unique_items": total_unique_items,
    })
    
@login_required
def change_stock(request, sku):
    if request.method == "POST":
        data = json.loads(request.body)
        action = data.get("action")
        product = Product.objects.get(sku=sku, user=request.user)    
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
                return JsonResponse({"error": "Cannot go below 0"}, status=400)
            product.stock_quantity -= 1

        product.save()

        subcategory_stock = None
        subcategory_total_value = None
        subcategory_sku = None
        if product.subCategory:
            subcategory_stock = product.subCategory.total_stock
            subcategory_total_value = float(product.subCategory.total_value)
            subcategory_sku = product.subCategory.sku

        return JsonResponse({
            "stock": product.stock_quantity,
            "total_value": float(product.total_value),
            "subcategory_stock": subcategory_stock,
            "subcategory_total_value": subcategory_total_value,
            "subcategory_sku": subcategory_sku,
        })

from .services import create_pattern_files, process_csv_upload
@login_required
def create(request):
    products = Product.objects.filter(user=request.user)
    category = Category.objects.filter(user=request.user).order_by('name')
    sub_Category = SubCategory.objects.filter(user=request.user)

    product_form = ProductForm(user=request.user)
    category_form = CategoryForm(user=request.user)
    sub_category_form = SubCategoryForm(user=request.user)

    active_tab = 'manual'  # track tab after refresh

    #\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\         add product logic           \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\
    if request.method == "POST":

        if "add-product" in request.POST:
            product_form = ProductForm(request.POST, request.FILES, user=request.user)
            if product_form.is_valid():
                product = product_form.save(commit=False)
                product.user = request.user
                product.save()
                product_form.save_m2m()

                # ── Pattern files & links: shared logic from services.py ──
                create_pattern_files(
                    product,
                    pattern_names=request.POST.getlist('pattern_name'),
                    pattern_types=request.POST.getlist('pattern_type'),
                    pattern_urls=request.POST.getlist('pattern_url'),
                    pattern_files=request.FILES.getlist('pattern_file'),
                )

                messages.success(request, "Successfully Added New Product")
                return redirect('home_page')
            else:
                # Form invalid — fall through to render with errors
                messages.error(request, "Please fix the errors below")

        # \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\               category logic           \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\
        elif "add-category" in request.POST:
            active_tab = 'categories'
            category_form = CategoryForm(request.POST, user=request.user)  # receiving data from the form
            if category_form.is_valid():  # Django making sure everything is good with the new info given

                category = category_form.save(commit=False)  # don't save yet
                category.user = request.user        # assign logged-in user
                category.save()
                category_form.save_m2m()  # IMPORTANT for categories
                messages.success(request, "Successfully Added New Category")
                return redirect('product_add')  # redirects to whatever url is named inventory_list

        # ── Delete Category ───────────────────────────
        elif "delete-category" in request.POST:
            cat_id = request.POST.get("delete-category")
            Category.objects.filter(id=cat_id, user=request.user).delete()
            messages.success(request, "Category deleted")
            active_tab = 'categories'

            # NO REDIRECT so you can continue deleting

        # \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\               Sub Category logic           \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\
        elif "add-sub-category" in request.POST:
            active_tab = 'subcategories'
            sub_category_form = SubCategoryForm(request.POST, user=request.user)  # receiving data from the form
            if sub_category_form.is_valid():  # Django making sure everything is good with the new info given
                sub_category = sub_category_form.save(commit=False)  # don't save yet
                sub_category.user = request.user        # assign logged-in user
                sub_category.save()
                sub_category_form.save_m2m()
                messages.success(request, "Successfully Added New Sub Category")
                return redirect('product_add')  # redirects to whatever url is named inventory_list

        # ── Delete Subcategory ────────────────────────
        elif "delete-subcategory" in request.POST:
            sub_id = request.POST.get("delete-subcategory")
            SubCategory.objects.filter(id=sub_id, user=request.user).delete()
            messages.success(request, "Subcategory deleted")
            active_tab = 'subcategories'
            # NO REDIRECT so you can continue deleting

    #\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\            uploading csv logic         \\\\\\\\\\\\\\\\\\\\\\\\\\\\\\\
        elif "upload_csv" in request.POST:
            csv_file = request.FILES.get("csv_file")

            # ── Shared logic from services.py ──
            result = process_csv_upload(csv_file, request.user)

            # Convert the result into Django messages for the template
            for error_msg in result["errors"]:
                messages.error(request, error_msg)

            if result["rows_added"] > 0:
                messages.success(request, f"Successfully Updated or Created {result['rows_added']} Rows")

            if result["rows_skipped"] > 0:
                messages.warning(request, f" SKIPPED {result['rows_skipped']} rows")

            return redirect("home_page")

    # Calculate the suggested sku:
    max_sku = Product.objects.filter(user=request.user).aggregate(m=Max('sku'))['m'] or 0
    sugested_sku = int(max_sku) + 1

    # return render
    return render(request, 'inventory/add_product.html', {
        'form': product_form,
        'category_form': category_form,
        'sub_category_form': sub_category_form,
        'categorys': category,
        'sub_categorys': sub_Category,
        'products': products,
        'sugested_sku': sugested_sku,
        'active_tab': active_tab,
    })

 
@login_required
def edit_category(request, cat_id):
    if request.method != "POST":
        return JsonResponse({"error": "Method not allowed"}, status=405)
    category = get_object_or_404(Category, id=cat_id, user=request.user)
    new_name = request.POST.get("name", "").strip()
    if len(new_name) < 3:
        return JsonResponse({"error": "Name must be at least 3 characters."}, status=400)
    if Category.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=cat_id).exists():
        return JsonResponse({"error": f'"{new_name}" already exists.'}, status=400)
    category.name = new_name.title()
    category.save()
    return JsonResponse({"success": True, "name": category.name})

@login_required
def edit_subcategory(request, sub_id):
    if request.method != "POST":
        return JsonResponse({"error": "Method not allowed"}, status=405)
    sub = get_object_or_404(SubCategory, id=sub_id, user=request.user)
    new_name = request.POST.get("name", "").strip()
    if len(new_name) < 3:
        return JsonResponse({"error": "Name must be at least 3 characters."}, status=400)
    if SubCategory.objects.filter(name__iexact=new_name, user=request.user).exclude(pk=sub_id).exists():
        return JsonResponse({"error": f'"{new_name}" already exists.'}, status=400)
    sub.name = new_name.title()
    sub.save()
    return JsonResponse({"success": True, "name": sub.name})
@login_required
def export_products_csv(request):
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
@login_required
def product_edit(request, sku):
    product = get_object_or_404(Product, sku=sku, user=request.user)
    form = ProductEditForm(instance=product, user=request.user)
        # note that i used asysnc for any forms that arent the main one, as i needed things like event listeners to auto update through different methods
    if request.method == "POST":
        action = request.POST.get("action")

        # ─── Main form: Save ───
        if action == "save":
            form = ProductEditForm(request.POST, request.FILES, instance=product, user=request.user)
            if form.is_valid():
                form.save()
                messages.success(request, "Product updated successfully")
                return redirect("home_page")
            # invalid → falls through to render with errors

        # ─── Main form: Delete  ───
        elif action == "delete":
            product.delete()
            return redirect("home_page")

        # ─── Async: upload/replace image ───
        elif action == "upload-image":
            image_file = request.FILES.get("image")
            if not image_file:
                return JsonResponse({"error": "No image provided"}, status=400)
            if product.image:
                product.image.delete(save=False)
            product.image = image_file
            product.save()
            return JsonResponse({"success": True, "image_url": product.image.url})

        # ─── Async: remove image ───
        elif action == "remove-image":
            if product.image:
                product.image.delete(save=False)
                product.image = None
                product.save()
            return JsonResponse({"success": True})

        # ─── Async: save description on blur ───
        elif action == "save-description":
            product.description = request.POST.get("description", "")
            product.save()
            return JsonResponse({"success": True})
        # ─── Async: save pattern description on blur ───
        elif action == "save-patternDescription":
            product.patternDescription = request.POST.get("patternDescription", "")
            product.save()
            return JsonResponse({"success": True})
        # ─── Async: add pattern file or link ───
        elif action == "add-pattern":
            name = request.POST.get("pattern_name", "").strip()
            pattern_type = request.POST.get("pattern_type", "file")
            
            if not name:
                return JsonResponse({"error": "Name is required"}, status=400)
            
            if pattern_type == "link":
                url = request.POST.get("pattern_url", "").strip()
                if not url:
                    return JsonResponse({"error": "URL is required"}, status=400)
                pattern = PatternFile.objects.create(product=product, name=name, url=url)
                return JsonResponse({
                    "success": True,
                    "pattern": {
                        "id": pattern.id,
                        "name": pattern.name,
                        "url": pattern.url,
                        "is_link": True,
                    },
                })
            else:
                pattern_file = request.FILES.get("pattern_file")
                if not pattern_file:
                    return JsonResponse({"error": "File is required"}, status=400)
                pattern = PatternFile.objects.create(product=product, name=name, file=pattern_file)
                return JsonResponse({
                    "success": True,
                    "pattern": {
                        "id": pattern.id,
                        "name": pattern.name,
                        "url": pattern.file.url,
                        "is_link": False,
                    },
                })

        # ─── Async: delete pattern file ───
        elif action == "delete-pattern":
            pattern_id = request.POST.get("pattern_id")
            PatternFile.objects.filter(id=pattern_id, product=product).delete()
            return JsonResponse({"success": True})

    return render(request, "inventory/edit_product.html", {"form": form, "product": product})
    if request.method != "POST":
        return JsonResponse({"error": "Method not allowed"}, status=405)
    
    # ensure the pattern belongs to a product owned by this user
    pattern = get_object_or_404(
        PatternFile, 
        id=pattern_id, 
        product__sku=sku, 
        product__user=request.user
    )
    
    pattern.file.delete(save=False)  # delete the file from disk
    pattern.delete()
    
    return JsonResponse({"success": True})




# =========================
# Phase 2 - Market Mode Views
# =========================
from .services import take_stock_snapshot,create_sale_from_cart,compute_market_stats,apply_records_search_and_sort,compute_dashboard_stats

@login_required
def market_start(request):
    if Market.objects.filter(user=request.user, is_active=True).exists():
        messages.error(request, "You already have an active market. End it before starting a new one.")
        return redirect('market_dashboard')

    form = MarketForm()
    if request.method == 'POST':
        form = MarketForm(request.POST)
        if form.is_valid():
            market = form.save(commit=False)
            market.user = request.user
            market.is_active = True
            market.save()

            # ── Shared logic from market_services.py ──
            take_stock_snapshot(market, request.user)

            messages.success(request, f"'{market.name}' has started!")
            return redirect('market_detail', market_id=market.id)

    return render(request, 'inventory/market_start.html', {'form': form})


@login_required
def market_end(request, market_id):
    market = get_object_or_404(Market, id=market_id, user=request.user, is_active=True)
    if request.method == 'POST':
        market.ended_at = timezone.now()
        market.is_active = False
        market.save()
        messages.success(request, f"'{market.name}' has ended.")
        return redirect('market_dashboard')
    # GET with no modal: just bounce back to detail
    return redirect('market_detail', market_id=market_id)


@login_required
def sale_new(request):
    active_market = get_object_or_404(Market, user=request.user, is_active=True)

    cart, created = Cart.objects.get_or_create(
        market=active_market,
        user=request.user,
    )

    search = request.GET.get('search', '')
    searches = search.strip().split()
    search_results = []
    if len(searches) > 0:
        search_results = Product.objects.filter(
            user=request.user,
            discontinued=False,
        )
        for search_word in searches:
            search_results = search_results.filter(Q(name__icontains=search_word) | Q(sku__icontains=search_word) | Q(subCategory__name__icontains=search_word))

    cart_items = cart.cart_items.select_related('product').all()
    sale_form = SaleForm()

    return render(request, 'inventory/sale_new.html', {
        'active_market': active_market,
        'cart': cart,
        'cart_items': cart_items,
        'search_results': search_results,
        'search': search,
        'sale_form': sale_form,
    })


@login_required
def sale_add_item(request, sku):
    if request.method != 'POST':
        return redirect('sale_new')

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

    return redirect(f"{reverse('sale_new')}?search={request.POST.get('search', '')}")


@login_required
def sale_remove_item(request, cart_item_id):
    if request.method != 'POST':
        return redirect('sale_new')

    cart_item = get_object_or_404(CartItem, id=cart_item_id, cart__user=request.user)

    if cart_item.quantity > 1:
        cart_item.quantity -= 1
        cart_item.save()
    else:
        cart_item.delete()

    return redirect('sale_new')


@login_required
def sale_complete(request):
    if request.method != 'POST':
        return redirect('sale_new')

    active_market = get_object_or_404(Market, user=request.user, is_active=True)
    cart = get_object_or_404(Cart, market=active_market, user=request.user)
    cart_items = cart.cart_items.select_related('product').all()

    if not cart_items.exists():
        messages.error(request, "Your cart is empty.")
        return redirect('sale_new')

    form = SaleForm(request.POST)
    if not form.is_valid():
        messages.error(request, "Please fix the errors below.")
        return redirect('sale_new')

    # ── Shared logic from market_services.py ──
    sale = create_sale_from_cart(
        cart,
        active_market,
        payment_method=form.cleaned_data['payment_method'],
        customer_type=form.cleaned_data['customer_type'],
        discount_amount=form.cleaned_data['discount_amount'] or 0,
        tip_amount=form.cleaned_data['tip_amount'] or 0,
    )

    messages.success(request, f"Sale #{sale.id} completed — ${sale.total}")
    return redirect('market_detail', market_id=active_market.id)


@login_required
def market_detail(request, market_id):
    market = get_object_or_404(Market, id=market_id, user=request.user)

    # Step 4: set up a blank expense form for the page (gets replaced below if invalid)
    expense_form = MarketExpenseForm()

    if request.method == 'POST':
        action = request.POST.get('action')

        # ── Save notes ──
        if action == 'save_notes':
            market.notes = request.POST.get('notes', '')
            market.save()
            messages.success(request, "Notes saved.")
            return redirect('market_detail', market_id=market_id)

        # ── Add expense ──
        elif action == 'add_expense':
            expense_form = MarketExpenseForm(request.POST)
            if expense_form.is_valid():
                expense = expense_form.save(commit=False)
                expense.market = market
                expense.save()
                messages.success(request, "Expense added.")
                return redirect('market_detail', market_id=market_id)

        # ── Delete expense ──
        elif action == 'delete_expense':
            expense_id = request.POST.get('expense_id')
            MarketExpense.objects.filter(id=expense_id, market=market).delete()
            messages.success(request, "Expense removed.")
            return redirect('market_detail', market_id=market_id)

    # ── Shared logic from market_services.py ──
    stats = compute_market_stats(market, request.user)

    # ── Records panel search + sort ──
    records = apply_records_search_and_sort(
        stats['sales'],
        stats['items_sold'],
        stats['combined_items_sold'],
        request.GET,
    )

    # ── base_query (web-only, for building sort links in the template) ──
    base_query = request.GET.copy()
    base_query.pop('sale_sort', None)
    base_query_string = base_query.urlencode()

    return render(request, 'inventory/market_detail.html', {
        'market': market,
        'sales': stats['sales'],
        'expenses': stats['expenses'],
        'expense_form': expense_form,
        'total_revenue': stats['total_revenue'],
        'total_tips': stats['total_tips'],
        'total_discounts': stats['total_discounts'],
        'total_transactions': stats['total_transactions'],
        'cash_total': stats['cash_total'],
        'card_total': stats['card_total'],
        'avg_sale': stats['avg_sale'],
        'total_expenses': stats['total_expenses'],
        'total_profit': stats['total_profit'],
        'revenue_hours': json.dumps(stats['revenue_hours']),
        'revenue_values': json.dumps(stats['revenue_values']),
        'cash_total_float': float(stats['cash_total']),
        'card_total_float': float(stats['card_total']),
        'top_product_names': json.dumps(stats['top_product_names']),
        'top_product_qtys': json.dumps(stats['top_product_qtys']),
        'total_items_sold': stats['total_items_sold'],
        'items_sold': stats['items_sold'],
        'customer_breakdown': stats['customer_breakdown'],
        'category_stats': stats['category_stats'],
        'hourly_stats': stats['hourly_stats'],
        'colour_stats': stats['colour_stats'],
        'top_products_by_total_made': stats['top_products_by_total_made'],
        'top_products_by_percentage_sold': stats['top_products_by_percentage_sold'],
        'search_query': records['search_query'],
        'search_target': records['search_target'],
        'sale_sort': records['sale_sort'],
        'base_query': base_query_string,
        'filtered_sales': records['filtered_sales'],
        'filtered_items_sold': records['filtered_items_sold'],
        'top_products_grouped_by_qty': stats['top_products_grouped_by_qty'],
        'top_products_grouped_by_revenue': stats['top_products_grouped_by_revenue'],
        'filtered_combined_items_sold': records['filtered_combined_items_sold'],
    })


@login_required
def sale_edit(request, sale_id):
    sale = get_object_or_404(Sale, id=sale_id, market__user=request.user)
    items = sale.items.all()

    if request.method == 'POST':
        action = request.POST.get('action')

            # ===== Handle Delete =====
        if action == 'delete':
            # Restore stock for all items
            for item in items:
                if item.product:
                    item.product.stock_quantity += item.quantity
                    item.product.save()
            sale.delete()
            messages.success(request, f"Sale #{sale_id} deleted.")
            return redirect('market_detail', market_id=sale.market.id)

            # ===== Handle Remove Specific Item ====
        elif action == 'remove_item':
            if items.count() <= 1:
                messages.error(request, "Cannot remove the last item. Delete the whole sale instead.")
                return redirect('sale_edit', sale_id=sale_id)
            item_id = request.POST.get('item_id')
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
            messages.success(request, "Item removed.")
            return redirect('sale_edit', sale_id=sale_id)

        # ===== Handle Form Save =====
        elif action == 'save':
            payment_method = request.POST.get('payment_method')
            if payment_method not in ('cash', 'card'):
                messages.error(request, "Invalid payment method.")
                return redirect('sale_edit', sale_id=sale_id)

            try:
                discount_amount = abs(round(float(request.POST.get('discount_amount', 0) or 0), 2))
                tip_amount = abs(round(float(request.POST.get('tip_amount', 0) or 0), 2))
            except ValueError:
                messages.error(request, "Invalid discount or tip amount.")
                return redirect('sale_edit', sale_id=sale_id)

            # Update quantities and adjust stock for the difference
            for item in items:
                qty_key = f'quantity_{item.id}'
                try:
                    new_qty = int(request.POST.get(qty_key, item.quantity))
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
                except ValueError:
                    pass
                customer_type = request.POST.get('customer_type')
                if customer_type not in ('child', 'teen', 'young_adult', 'adult'):
                    messages.error(request, "Invalid customer type.")
                    return redirect('sale_edit', sale_id=sale_id)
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

            messages.success(request, f"Sale #{sale_id} updated.")
            return redirect('market_detail', market_id=sale.market.id)

    return render(request, 'inventory/sale_edit.html', {
        'sale': sale,
        'items': items,
    })


@login_required
def market_dashboard(request):
    active_market = Market.objects.filter(user=request.user, is_active=True).first()

    # ── Shared logic from market_services.py ──
    stats = compute_dashboard_stats(request.user)

    return render(request, 'inventory/market_dashboard.html', {
        # nav
        'active_market': active_market,
        'past_markets':  stats['past_markets'],
        'market_count':  stats['market_count'],
        # global KPIs
        'avg_market_revenue':      stats['avg_market_revenue'],
        'avg_market_profit':       stats['avg_market_profit'],
        'avg_market_transactions': stats['avg_market_transactions'],
        'avg_sale_value':          stats['avg_sale_value'],
        'total_revenue_all':       stats['total_revenue_all'],
        'total_profit_all':        stats['total_profit_all'],
        # tables / charts
        'best_sellers_by_percentage_sold':  stats['best_sellers_by_percentage_sold'],
        'best_sellers_grouped_by_qty': stats['best_sellers_grouped_by_qty'],
        'best_sellers_grouped_by_revenue': stats['best_sellers_grouped_by_revenue'],
        'customer_breakdown':  stats['customer_breakdown'],
        'category_stats':      stats['category_stats'],
        'colour_stats':        stats['colour_stats'],
        # hourly chart data islands (JSON-safe)
        'avg_hour_labels':   json.dumps(stats['all_hours']),
        'avg_hour_revenue':  json.dumps(stats['avg_hourly_revenue']),
        'avg_hour_items':    json.dumps(stats['avg_hourly_items']),
    })
# =============================
#  Login Page View 
# ===========================

# Login not required
def signup(request):
    if request.method == "POST":
        form = CustomUserCreationForm(request.POST)
        if form.is_valid():
            user = form.save()
            user.email = form.cleaned_data["email"]
            user.save()
            login(request, user)  # auto login after signup
            messages.success(request, "Account created successfully!")
            return redirect("home_page")
    else:
        form = CustomUserCreationForm()

    return render(request, "inventory/signup.html", {"form": form})