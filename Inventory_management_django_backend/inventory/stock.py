"""
F3a (audit W2, finding B-1): every stock change is done BY THE DATABASE, never "read in Python, write back".

The problem these fix (tests T-RACE-5, T-RACE-5b, T-RACE-9):
  The old views did   product.stock_quantity = product.stock_quantity - 1;  product.save()
  Two phones selling at the same moment both READ "stock = 20", both work out 19, both SAVE 19.
  Two sales happened, but stock only went down by 1 (a "lost update").
  And product.save() writes EVERY column, so a sale could also undo a name/price edit made at the same moment.

The fix (same idea as one_time.py):
  Write the maths into ONE update and let the database do it on the number it has RIGHT NOW:
      UPDATE product SET stock_quantity = stock_quantity - 3 WHERE id = 7
  The database runs updates on the same row one after another, so no change is ever lost.
  And the update only touches the stock column, so a parallel edit of the name/price is safe.

Call these inside the view's `transaction.atomic()`: then the stock change and the sale are saved together, or not at all.

Deadlock note for the views: a sale that changes several products should call these in product-id order
(smallest id first). Two sales locking the same two products in opposite orders could otherwise wait for each other forever.
"""
from django.db import transaction
from django.db.models import F
from django.db.models.functions import Greatest

from .models import Product, StockSnapshot


def remove_stock(product_id, quantity):
    """
    Takes `quantity` off a product's stock. Stock never goes below 0 (decision D1: a real sale is never refused).

    Returns (new_stock, was_clamped):
      new_stock   = the stock the database has now
      was_clamped = True if the stock was LOWER than the quantity (it stopped at 0), so the app can say
                    "stock for X was already 0 — check your count"
    """
    with transaction.atomic():
        # 1. Lock this one product row and read its stock. select_for_update() makes any other request that wants to
        #    change this product WAIT here until our transaction ends, so the number we read can't change under us.
        #    We only need it to know whether we're about to clamp.
        stock_before = (Product.objects
                        .select_for_update()
                        .values_list('stock_quantity', flat=True)
                        .get(id=product_id))

        # 2. The change itself, done by the database: stock = the bigger of (stock - quantity) and 0.
        #    F('stock_quantity') means "the number in the database right now", not the one Python read.
        Product.objects.filter(id=product_id).update(
            stock_quantity=Greatest(F('stock_quantity') - quantity, 0)
        )

        # 3. Read the new stock back, so the reply tells the app the real number.
        new_stock = Product.objects.values_list('stock_quantity', flat=True).get(id=product_id)

    was_clamped = stock_before < quantity
    return new_stock, was_clamped


def add_stock(product_id, quantity):
    """
    Puts `quantity` back onto a product's stock (a sale deleted, a line removed, fewer sold, a "+1" tap).
    Adding can't go wrong, so no lock or clamp is needed: one update does it.

    Returns the stock the database has now.
    """
    Product.objects.filter(id=product_id).update(stock_quantity=F('stock_quantity') + quantity)
    new_stock = Product.objects.values_list('stock_quantity', flat=True).get(id=product_id)
    return new_stock


def add_to_snapshot(market_id, product, quantity):
    """
    Stock added DURING a running market also goes onto that market's "stock at start" for this product,
    so "% sold" stays right. (Same rule change_stock already had, now safe with parallel taps.)
    """
    # 1. Make sure the snapshot row exists. A product created after the market started has none yet.
    #    get_or_create copes with two requests creating it at the same moment (the table allows one row per
    #    market + product, so the second one just finds the first one's row).
    snapshot, _ = StockSnapshot.objects.get_or_create(
        market_id=market_id,
        product=product,
        defaults={
            'product_name_snapshot': product.name,
            'product_sku_snapshot': product.sku,
            'stock_at_start': 0,
        }
    )

    # 2. Add to it in the database (not snapshot.stock_at_start += 1; save(), which loses parallel taps).
    StockSnapshot.objects.filter(id=snapshot.id).update(stock_at_start=F('stock_at_start') + quantity)
