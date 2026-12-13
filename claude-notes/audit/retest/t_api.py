"""Phase 3: authorization matrix, Terms gate, mass assignment, input fuzzing, races, idempotency, uploads, throttles."""
import io, json, threading, uuid
import requests
import orm  # noqa
import lib
from lib import call, record
from PIL import Image
from django.urls import get_resolver
from inventory import api_url
from inventory.checks import TERMS_EXEMPT_URL_NAMES
from inventory.models import (Product, Category, SubCategory, PatternFile, Market, Sale, SaleItem, MarketExpense,
                              UserSecurity)
from django.contrib.auth.models import User


def burst(functions):
    results = [None] * len(functions)
    sessions = [requests.Session() for _ in functions]
    for s in sessions:
        s.get(lib.BASE + "legal/terms/", timeout=30)
    gate = threading.Barrier(len(functions))

    def runner(i):
        gate.wait()
        try:
            results[i] = functions[i](sessions[i])
        except Exception as e:
            results[i] = e
    threads = [threading.Thread(target=runner, args=(i,)) for i in range(len(functions))]
    [t.start() for t in threads]
    [t.join() for t in threads]
    return results


def s_call(session, method, path, token, json_body=None, headers=None):
    h = {"Authorization": f"Token {token}", "X-Forwarded-For": lib.fake_ip()}
    if headers:
        h.update(headers)
    return session.request(method, lib.BASE + path, json=json_body, headers=h, timeout=60)


def png_bytes(w=40, h=40):
    buf = io.BytesIO()
    Image.new("RGB", (w, h), (200, 30, 30)).save(buf, "PNG")
    return buf.getvalue()


def status_of(r):
    return r.status_code if not isinstance(r, Exception) else f"EXC {type(r).__name__}"


A = lib.make_user("ownerA")
B = lib.make_user("intruderB")
ta, tb = A["token"], B["token"]

# ── A's data ─────────────────────────────────────────────────────────────────────────────
cat = call("POST", "categories/create/", token=ta, json_body={"name": "Animals"}).json()
sub = call("POST", "subcategories/create/", token=ta, json_body={"name": "Whales"}).json()
prod = call("POST", "products/create/", token=ta, json_body={"name": "Blue Whale", "sku": "1", "price": 10, "stock_quantity": 50,
                                                             "categories": [cat["id"]], "sub_category": sub["id"]}).json()
pid = prod["id"]
call("POST", f"products/{pid}/image/", token=ta, files={"image": ("w.png", png_bytes(), "image/png")})
pat_file = call("POST", f"products/{pid}/patterns/add/", token=ta, data={"name": "PDF", "type": "file"},
                files={"pattern_file": ("p.pdf", b"%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF", "application/pdf")}).json()
pat_link = call("POST", f"products/{pid}/patterns/add/", token=ta, json_body={"name": "Link", "type": "link", "url": "https://example.com/p"}).json()
patid = pat_file["pattern"]["id"]
market = call("POST", "markets/create/", token=ta, json_body={"name": "A market"}).json()["market"]
mid = market["id"]
expense = call("POST", "market-expenses/create/", token=ta, json_body={"market_id": mid, "description": "Booth", "amount": 25}).json()
sale = call("POST", "sales/create/", token=ta, json_body={"market_id": mid, "payment_method": "cash", "customer_type": "adult",
                                                          "items": [{"product_id": pid, "quantity": 2}]}).json()
sale_id, item_id = sale["sale"]["id"], sale["items"][0]["id"]
call("POST", "sales/create/", token=ta, json_body={"market_id": mid, "payment_method": "cash", "customer_type": "adult",
                                                   "items": [{"product_id": pid, "quantity": 1}]})   # 2nd sale so item delete is allowed
sale2 = Sale.objects.filter(market_id=mid).order_by("-id").first()
SaleItem.objects.create(sale_id=sale_id, product_id=pid, product_name_snapshot="x", product_sku_snapshot="1", unit_price_snapshot=10,
                        quantity=1, line_total=10)   # 2nd line on sale 1 so the line delete isn't refused for being the last
b_market = call("POST", "markets/create/", token=tb, json_body={"name": "B market"}).json()["market"]

snapshot_before = json.dumps(call("GET", f"products/{pid}/", token=ta).json(), sort_keys=True)
img_url = prod_image = call("GET", f"products/{pid}/", token=ta).json()["image"]

# ── T-AZ-2: B uses A's ids everywhere ────────────────────────────────────────────────────
attempts = [
    ("GET", f"products/{pid}/", None), ("POST", f"products/{pid}/change-stock/", {"action": "minus"}),
    ("PUT", f"categories/{cat['id']}/edit/", {"name": "Hacked"}), ("PUT", f"subcategories/{sub['id']}/edit/", {"name": "Hacked"}),
    ("PUT", f"products/{pid}/update/", {"name": "Hacked", "price": 0}), ("DELETE", f"products/{pid}/image/remove/", None),
    ("POST", f"products/{pid}/patterns/add/", {"name": "x", "type": "link", "url": "https://x"}),
    ("DELETE", f"products/{pid}/patterns/{patid}/", None), ("GET", img_url.replace("/api/", ""), None),
    ("GET", f"files/pattern/{patid}/abc.pdf", None), ("GET", f"files/product-thumb/{pid}/abc.webp", None),
    ("PUT", f"markets/{mid}/update/", {"name": "Hacked"}), ("POST", f"markets/{mid}/end/", None),
    ("POST", "market-expenses/create/", {"market_id": mid, "description": "x", "amount": 1}),
    ("DELETE", f"market-expenses/{expense['id']}/delete/", None),
    ("POST", "sales/create/", {"market_id": mid, "payment_method": "cash", "customer_type": "adult", "items": [{"product_id": pid, "quantity": 1}]}),
    ("POST", "sales/create/", {"market_id": b_market["id"], "payment_method": "cash", "customer_type": "adult", "items": [{"product_id": pid, "quantity": 1}]}),
    ("PUT", f"sales/{sale_id}/update/", {"tip_amount": 99}), ("DELETE", f"sale-items/{item_id}/delete/", None),
    ("DELETE", f"sales/{sale_id}/delete/", None), ("DELETE", f"categories/{cat['id']}/", None),
    ("DELETE", f"subcategories/{sub['id']}/", None), ("DELETE", f"products/{pid}/delete/", None),
]
results = {}
for method, path, body in attempts:
    r = call(method, path, token=tb, json_body=body)
    results[f"{method} {path}"] = r.status_code
not_404 = {k: v for k, v in results.items() if v != 404}
# body-id case: B's own market with A's product → should be refused with 400 "doesn't exist" (that's acceptable)
body_case = results.get(f"POST sales/create/")
b_made_category = call("POST", "products/create/", token=tb, json_body={"name": "B thing", "sku": "1", "price": 1, "stock_quantity": 1,
                                                                        "categories": [cat["id"]], "sub_category": sub["id"]}).json()
after = json.dumps(call("GET", f"products/{pid}/", token=ta).json(), sort_keys=True)
a_intact = Product.objects.filter(id=pid).exists() and Category.objects.filter(id=cat["id"]).exists() and \
           Sale.objects.filter(id=sale_id).exists() and MarketExpense.objects.filter(id=expense["id"]).exists() and \
           Market.objects.get(id=mid).is_active
lists_leak = []
for path in ["products/", "categories/", "subcategories/", "markets/", "stock-snapshots/", "market-expenses/", "sales/", "sale-items/"]:
    text = call("GET", path, token=tb).text
    if f'"id":{pid},' in text.replace(" ", "") and path == "products/":
        lists_leak.append(path)
    if path == "markets/" and f'"id":{mid},' in text.replace(" ", ""):
        lists_leak.append(path)
record("T-AZ-2", "PASS" if a_intact and not lists_leak and not b_made_category.get("categories") and b_made_category.get("sub_category_id") is None
       and all(v in (404, 400) for v in not_404.values()) else "FAIL",
       f"{len(attempts)} cross-user calls; non-404 replies: {not_404 or 'none'}; A's rows intact: {a_intact}; A's product unchanged: {snapshot_before == after}; "
       f"B attaching A's category/subcategory to own product -> categories={b_made_category.get('categories')}, sub={b_made_category.get('sub_category_id')}; list leaks: {lists_leak or 'none'}")

# ── T-AZ-1: every API URL without a token ────────────────────────────────────────────────
public_ok = set(TERMS_EXEMPT_URL_NAMES) | {"api_activate_account", "api_google_start", "api_google_callback"}
unexpected = {}
server_errors = {}
for pattern in api_url.urlpatterns:
    route = str(pattern.pattern)
    path = route.replace("<int:", "<").replace("<str:", "<")
    import re as _re
    path = _re.sub(r"<[a-z_]+>", "1", path)
    for method in ("GET", "POST"):
        r = call(method, path, json_body={})
        if r.status_code >= 500:
            server_errors[f"{method} {path}"] = r.status_code
        if pattern.name not in public_ok and r.status_code not in (401,):
            unexpected[f"{method} {path}"] = r.status_code
record("T-AZ-1", "PASS" if not unexpected and not server_errors else "FAIL",
       f"{len(api_url.urlpatterns)} URLs x GET/POST with no token; protected ones not answering 401: {unexpected or 'none'}; 5xx: {server_errors or 'none'}")

# ── T-AZ-3: Terms not accepted → every non-exempt view says terms_required ───────────────
C = lib.make_user("noterms")
UserSecurity.objects.filter(user__username=C["username"]).update(terms_version="old")
missing = {}
for pattern in api_url.urlpatterns:
    view_class = getattr(pattern.callback, "cls", None)
    if view_class is None or pattern.name in TERMS_EXEMPT_URL_NAMES:
        continue
    path = __import__("re").sub(r"<[a-z_]+:[a-z_]+>", "999999", str(pattern.pattern))
    method = sorted(m for m in view_class.http_method_names if m not in ("options", "head"))[0].upper() if hasattr(view_class, "http_method_names") else "GET"
    for m in ("GET", "POST", "PUT", "DELETE"):
        r = call(m, path, token=C["token"], json_body={})
        if r.status_code == 405:
            continue
        if "terms_required" not in r.text:
            missing[f"{m} {path}"] = r.status_code
        break
record("T-AZ-3", "PASS" if not missing else "FAIL", f"user on old Terms; views that did NOT answer terms_required: {missing or 'none'}")

# ── T-AZ-4: mass assignment ──────────────────────────────────────────────────────────────
victim_id = User.objects.get(username=A["username"]).id
r = call("POST", "products/create/", token=tb, json_body={"name": "Mass", "sku": "77", "price": 5, "stock_quantity": 1, "user": victim_id,
                                                          "user_id": victim_id, "id": pid, "total_value": 0})
made = Product.objects.filter(sku="77", user__username=B["username"]).exists() and not Product.objects.filter(sku="77", user_id=victim_id).exists()
s = call("POST", "sales/create/", token=tb, json_body={"market_id": b_market["id"], "payment_method": "card", "customer_type": "teen",
                                                       "total": 0.01, "subtotal": 0.01,
                                                       "items": [{"product_id": r.json()["id"], "quantity": 2, "unit_price": 0.01, "line_total": 0.01}]}).json()
record("T-AZ-4", "PASS" if made and s["sale"]["total"] == 10.0 else "FAIL",
       f"extra user/id fields ignored: {made}; client-sent prices ignored -> server total {s['sale']['total']} (expected 10.0)")

# ── T-IN-1/2/3: type confusion + limits on write endpoints (looking for 500s) ────────────
fuzz = [
    ("POST", "products/create/", {"name": "Fuzz", "sku": "abc", "price": 1, "stock_quantity": 1}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "5", "price": "abc", "stock_quantity": 1}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "6", "price": 1, "stock_quantity": "lots"}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": 2 ** 40, "price": 1, "stock_quantity": 1}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "7", "price": 1, "stock_quantity": 2 ** 40}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "8", "price": 1, "stock_quantity": 1, "categories": "abc"}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "9", "price": 1, "stock_quantity": 1, "sub_category": "abc"}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "10", "price": 1, "stock_quantity": 1, "description": {"a": 1}}),
    ("POST", "products/create/", {"name": "Fuzz", "sku": "11", "price": 1, "stock_quantity": 1, "discontinued": "banana"}),
    ("POST", "products/create/", {"name": ["list"], "sku": "12", "price": 1, "stock_quantity": 1}),
    ("POST", "products/create/", []),
    ("PUT", f"products/PID/update/", {"price": "free"}),
    ("PUT", f"products/PID/update/", {"sku": "x"}),
    ("PUT", f"products/PID/update/", {"categories": 5}),
    ("POST", "categories/create/", {"name": "C" * 300}),
    ("POST", "subcategories/create/", {"name": "S" * 300}),
    ("PUT", "categories/CID/edit/", {"name": 12345}),
    ("POST", "products/PID/patterns/add/", {"name": "N" * 300, "type": "link", "url": "https://x"}),
    ("POST", "products/PID/patterns/add/", {"name": "Long url", "type": "link", "url": "https://x/" + "a" * 600}),
    ("POST", "market-expenses/create/", {"market_id": "BMID", "description": "Big", "amount": 1e12}),
    ("POST", "sales/create/", {"market_id": "BMID", "payment_method": "cash", "customer_type": "adult", "tip_amount": 1e9,
                               "items": [{"product_id": "BPID", "quantity": 1}]}),
    ("POST", "sales/create/", {"market_id": "BMID", "payment_method": "cash", "customer_type": "adult",
                               "items": [{"product_id": "BPID", "quantity": 10 ** 9}]}),
    ("POST", "sales/create/", {"market_id": "BMID", "payment_method": "cash", "customer_type": "adult", "items": "notalist"}),
    ("PUT", "markets/BMID/update/", {"name": {"x": 1}}),
    ("POST", "products/BPID/change-stock/", {"action": "explode"}),
]
b_prod_id = r.json()["id"]
b_cat = call("POST", "categories/create/", token=tb, json_body={"name": "Bcat"}).json()
errors_500 = []
odd_accepts = []
for method, path, body in fuzz:
    path = path.replace("BMID", str(b_market["id"])).replace("BPID", str(b_prod_id)).replace("PID", str(b_prod_id)).replace("CID", str(b_cat["id"]))
    if isinstance(body, dict):
        body = json.loads(json.dumps(body).replace('"BMID"', str(b_market["id"])).replace('"BPID"', str(b_prod_id)))
    resp = call(method, path, token=tb, json_body=body)
    label = f"{method} {path} {json.dumps(body)[:70]}"
    if resp.status_code >= 500:
        errors_500.append(label)
    elif resp.status_code < 300:
        odd_accepts.append(f"{label} -> {resp.status_code}")
record("T-IN-1", "PASS" if not errors_500 else "FAIL", f"{len(fuzz)} malformed bodies -> {len(errors_500)} crashed with 500: {errors_500}")
record("T-IN-1b", "INFO", f"accepted without complaint (check if intended): {odd_accepts}")

big = "x" * (3 * 1024 * 1024)
# F5d: PUT is the real method of this URL (the old script POSTed and got 405, so it could never pass). A 3 MB body is refused by
# Django before the view runs: the answer must be a JSON 400 {"error", "code"}, not an HTML page.
rb = call("PUT", f"markets/{b_market['id']}/update/", token=tb, json_body={"notes": big})
js = call("PUT", f"markets/{b_market['id']}/update/", token=tb, json_body={"notes": "y" * (2 * 1024 * 1024)})
bad_json = requests.post(lib.BASE + "categories/create/", data="{not json", headers={"Authorization": f"Token {tb}", "Content-Type": "application/json", "X-Forwarded-For": lib.fake_ip()})


def _is_json_error(resp):
    try:
        body = resp.json()
        return isinstance(body, dict) and "error" in body and "code" in body
    except Exception:
        return False


record("T-IN-3", "PASS" if rb.status_code in (400, 413) and _is_json_error(rb) and js.status_code == 400 and bad_json.status_code == 400 and _is_json_error(bad_json) else "FAIL",
       f"3 MB JSON body -> {rb.status_code} (JSON error: {_is_json_error(rb)}); 2 MB notes -> {js.status_code} (must be refused: notes max 5,000); invalid JSON -> {bad_json.status_code} (JSON error: {_is_json_error(bad_json)})")

js_link = call("POST", f"products/{b_prod_id}/patterns/add/", token=tb, json_body={"name": "JS", "type": "link", "url": "javascript:alert(document.cookie)"})
record("T-IN-6", "FAIL" if js_link.status_code == 201 else "PASS", f"pattern link 'javascript:...' -> {js_link.status_code} (rendered as <a href> in EditProduct.razor)")

# ── T-RACE-5: two phones selling at the same time → stock lost updates? ──────────────────
p = call("POST", "products/create/", token=tb, json_body={"name": "Race item", "sku": "500", "price": 2, "stock_quantity": 20}).json()
out = burst([lambda s: s_call(s, "POST", "sales/create/", tb, {"market_id": b_market["id"], "payment_method": "cash", "customer_type": "adult",
                                                              "items": [{"product_id": p["id"], "quantity": 1}]}) for _ in range(10)])
ok = sum(1 for x in out if not isinstance(x, Exception) and x.status_code == 201)
stock = Product.objects.get(id=p["id"]).stock_quantity
record("T-RACE-5", "FAIL" if stock != 20 - ok else "PASS", f"10 parallel 1-item sales: {ok} recorded, stock 20 -> {stock} (should be {20 - ok})")

# ── T-RACE-5b: a sale silently undoes a product edit made at the same moment ─────────────
reverted = 0
for i in range(8):
    q = call("POST", "products/create/", token=tb, json_body={"name": f"Edit race {i}", "sku": str(600 + i), "price": 2, "stock_quantity": 50}).json()
    burst([lambda s: s_call(s, "PUT", f"products/{q['id']}/update/", tb, {"price": 9, "name": "Edited name"}),
           lambda s: s_call(s, "POST", "sales/create/", tb, {"market_id": b_market["id"], "payment_method": "cash", "customer_type": "adult",
                                                           "items": [{"product_id": q["id"], "quantity": 1}]})])
    final = Product.objects.get(id=q["id"])
    if final.name != "Edited name" or float(final.price) != 9.0:
        reverted += 1
record("T-RACE-5b", "FAIL" if reverted else "PASS", f"edit + sale at the same moment, 8 tries: the edit was silently undone {reverted} time(s)")

# ── T-RACE-9: change-stock taps from two devices ─────────────────────────────────────────
p2 = call("POST", "products/create/", token=tb, json_body={"name": "Tap item", "sku": "700", "price": 2, "stock_quantity": 0}).json()
burst([lambda s: s_call(s, "POST", f"products/{p2['id']}/change-stock/", tb, {"action": "add"}) for _ in range(20)])
record("T-RACE-9", "FAIL" if Product.objects.get(id=p2["id"]).stock_quantity != 20 else "PASS",
       f"20 parallel '+1' taps -> stock {Product.objects.get(id=p2['id']).stock_quantity} (should be 20)")

# ── T-RACE-8: two devices start a market at the same moment ──────────────────────────────
call("POST", f"markets/{b_market['id']}/end/", token=tb)
burst([lambda s, n=n: s_call(s, "POST", "markets/create/", tb, {"name": f"Dup {n}"}) for n in range(5)])
active = Market.objects.filter(user__username=B["username"], is_active=True).count()
record("T-RACE-8", "FAIL" if active > 1 else "PASS", f"5 parallel 'start market' -> {active} running markets (rule: only one)")

# ── T-RACE-6 / 7: idempotency ────────────────────────────────────────────────────────────
key = str(uuid.uuid4())
out = burst([lambda s: s_call(s, "POST", "categories/create/", tb, {"name": "Idem Cat"}, {"Idempotency-Key": key}) for _ in range(6)])
made = Category.objects.filter(user__username=B["username"], name="Idem Cat").count()
codes = sorted(status_of(x) for x in out)
record("T-RACE-6", "PASS" if made == 1 and all(c in (200, 201) for c in codes) else "FAIL", f"6 parallel creates, same key -> {made} category, replies {codes}")
reuse = call("POST", "subcategories/create/", token=tb, json_body={"name": "Different thing"}, headers={"Idempotency-Key": key})
record("T-RACE-7", "FAIL" if "Idem Cat" in reuse.text else "PASS",
       f"same key on a DIFFERENT endpoint -> {reuse.status_code} {reuse.text[:70]} (got the category reply, subcategory never made: "
       f"{not SubCategory.objects.filter(user__username=B['username'], name='Different Thing').exists()})")
dup_sku_key = call("POST", "products/create/", token=tb, json_body={"name": "Dup sku", "sku": "700", "price": 1, "stock_quantity": 1},
                   headers={"Idempotency-Key": str(uuid.uuid4())})
record("T-IN-7", "INFO", f"duplicate SKU via create -> {dup_sku_key.status_code}")
out = burst([lambda s, n=n: s_call(s, "POST", "products/create/", tb, {"name": f"Sku race {n}", "sku": "900", "price": 1, "stock_quantity": 1},
                                   {"Idempotency-Key": str(uuid.uuid4())}) for n in range(4)])
record("T-RACE-10", "FAIL" if any(status_of(x) == 500 for x in out) else "PASS", f"4 parallel creates with the same SKU -> {[status_of(x) for x in out]}")

# ── T-FILE: uploads ──────────────────────────────────────────────────────────────────────
def up_image(name, content, ctype="image/png"):
    return call("POST", f"products/{b_prod_id}/image/", token=tb, files={"image": (name, content, ctype)})
html_as_jpg = up_image("evil.jpg", b"<html><script>alert(1)</script></html>", "image/jpeg").status_code
svg = up_image("x.svg", b'<svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)"/>', "image/svg+xml").status_code
trav = up_image("../../../../evil.png", png_bytes())
stored = Product.objects.get(id=b_prod_id).image.name
huge_px = io.BytesIO(); Image.new("1", (12000, 12000)).save(huge_px, "PNG")
bomb = up_image("bomb.png", huge_px.getvalue()).status_code
too_big = up_image("big.png", png_bytes() + b"\0" * (16 * 1024 * 1024)).status_code
zip_docx = call("POST", f"products/{b_prod_id}/patterns/add/", token=tb, data={"name": "zip", "type": "file"},
                files={"pattern_file": ("x.docx", b"PK\x03\x04notreallyadocx", "application/octet-stream")}).status_code
exe_pdf = call("POST", f"products/{b_prod_id}/patterns/add/", token=tb, data={"name": "exe", "type": "file"},
               files={"pattern_file": ("x.pdf", b"MZ\x90\x00 this is an exe", "application/pdf")}).status_code
html_txt = call("POST", f"products/{b_prod_id}/patterns/add/", token=tb, data={"name": "html", "type": "file"},
                files={"pattern_file": ("x.txt", b"<script>alert(1)</script>", "text/plain")})
served = None
if html_txt.status_code == 201:
    addr = html_txt.json()["pattern"]["file"]
    dl = call("GET", addr.replace("/api/", ""), token=tb)
    served = (dl.headers.get("Content-Type"), dl.headers.get("X-Content-Type-Options"), dl.headers.get("Content-Disposition"))
media = requests.get("http://127.0.0.1:8001/media/" + stored, timeout=30).status_code
record("T-FILE-2", "PASS" if all(c == 400 for c in (html_as_jpg, svg, bomb, too_big, zip_docx, exe_pdf)) else "FAIL",
       f"HTML-as-jpg {html_as_jpg}, SVG {svg}, 144 MP bomb {bomb}, 16 MB {too_big}, fake docx {zip_docx}, exe-as-pdf {exe_pdf}")
record("T-FILE-3", "PASS" if trav.status_code == 200 and ".." not in stored else "FAIL", f"'../../evil.png' stored as '{stored}'")
record("T-FILE-5", "INFO", f"text pattern containing <script> -> {html_txt.status_code}; served with {served}")
record("T-FILE-4", "PASS" if media == 404 else "FAIL", f"/media/<stored name> with DEBUG off -> {media}")

# ── T-RL-2: burst of 40 parallel sign-ins from ONE IP against a 10/min limit ─────────────
ip = lib.fake_ip()
out = burst([lambda s: s.post(lib.BASE + "login/", json={"username": "nobody-" + uuid.uuid4().hex, "password": "x"},
                              headers={"X-Forwarded-For": ip}, timeout=60) for _ in range(40)])
through = sum(1 for x in out if not isinstance(x, Exception) and x.status_code != 429)
retry_after = next((x.headers.get("Retry-After") for x in out if not isinstance(x, Exception) and x.status_code == 429), None)
record("T-RL-2", "FAIL" if through > 10 else "PASS", f"40 parallel from one IP vs 10/min -> {through} got through; Retry-After header on 429: {retry_after}")
r429 = [call("POST", "login/resend/", json_body={"challenge_token": "x"}) for _ in range(1)]
print("done")
