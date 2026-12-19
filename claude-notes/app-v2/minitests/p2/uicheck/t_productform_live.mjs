// P3-4 (Add / Edit Product): the product form's pieces in the RUNNING app (Debug, Windows, port 9222).
//   Part "design" (Step 2): /design's "Product form" section (made-up data, nothing saved):
//     section order on Add / Edit, switched-off boxes gone, two per row on Windows / one on phones (Price + Quantity stay
//     side by side), capital coral labels, category pills tick / untick, "Use KEY-05", Enter = save, errors only once
//     "Show errors" is on and they follow your typing, File / Link / Notes, a bad link refused, a good one added,
//     a pattern file picked + added, the photo box (pick, "Change photo" on keyboard focus, X removes), Edit's read-only
//     boxes and the old pick-list value. Screenshots of the section in shots/.
//   Step 3 (the real /add-product, against the LOCAL dev server, test data only, account "Jayden"):
//     "add"          makes throwaway "P34 ..." fields (own pick list / yes-no / date / whole number; Cost + Colour switched
//                    on), then: new title + tabs (no CSV), no errors before Save and the sentences after, SKU taken, "Use",
//                    Enter = Save, photo pick / remove / pick, 2 patterns queued (a 3rd removed), every kind typed, Save ->
//                    Home toast, and on the server: every value, the photo and both patterns. Puts the fields back.
//     "add-offline"  dev server STOPPED: adds "P34 Offline" with a photo + a link; Home says it was added.
//     "add-back"     server running again: that product, its photo and link reached the server. Deletes the P34 data.
//     "tabs"         categories / subcategories switched off on the server: their tabs and boxes go; both off = no strip.
//   Step 4 (the Categories / Subcategories tabs on /add-product, same dev server and account):
//     "names"         makes "P34 Cat" (1 product) and "P34 Sub" (2 products) on the server, then: 2 rows per line at 1280
//                     and 1 at 390, the product counts, Add (button + Enter, the box empties, toast), the too-short
//                     sentence, the ✓ only once a name changed, rename with Enter (on the server too), the problem under
//                     its row, the delete sheet's words + button (Cancel keeps it; a category's products stay; a
//                     subcategory's products are deleted with it). Deletes the P34 data.
//     "names-offline" dev server STOPPED: adds category "P34 Offcat" and ticks it on the Product tab (stays on the page).
//     "names-back"    server running again: "P34 Offcat" reached the server and is still ticked after the id swap.
//   Step 5 (the real /edit-product/{id}, same dev server and account):
//     "edit"          makes "P34 Edit" on the server (Cost on, Colour OFF but with a value, an own pick list, a link and a
//                     file pattern), then: title = its name, Edit order, every value loaded, the switched-off Colour not
//                     shown, no errors before Save and the sentence after, a pattern's remove sheet (Cancel / Remove), a
//                     link added, the photo picked (on the server) and its remove sheet, Save -> Home toast, and on the
//                     server: the new price + description, the stock a "sale elsewhere" changed is NOT put back, Colour +
//                     the pick list kept. 390: Save at the bottom, no sideways scroll. Delete sheet (Cancel / Delete ->
//                     Home toast, gone from the server). An unknown id says so. Leaves "P34 Offedit" for the next part.
//     "edit-offline"  dev server STOPPED: edits "P34 Offedit" (new price) and picks a photo; Home says it was saved.
//     "edit-back"     server running again: the new price and the photo reached the server. Deletes the P34 data.
//     "price-all"     (Step 6, DATA-5) makes subcategory "P34 Keys" with P34 Mini $6, Star $6, Heart $6.50, Moon $5 (+ P34 Loose,
//                     no subcategory, and P34 Solo alone in "P34 Solo"). No sheet when the price stays or the product is alone;
//                     the sheet lists only the ones that change; closing it saves nothing; "Only this one" changes one;
//                     "Change all" changes every price on the server and nothing else (stock from another phone kept).
//                     Leaves the P34 Keys products for the next part.
//     "price-all-offline" dev server STOPPED: Mini to $9 with "Change all"; Home says 4 products saved.
//     "price-all-back"    server running again: all four are $9.00 on the server. Deletes the P34 data.
//   Later part (Step 6): "price-all".
// Run from this folder (the Debug app must be running, signed in):   node t_productform_live.mjs design
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";
import { fileURLToPath } from "node:url";
import { execFileSync } from "node:child_process";
import fs from "node:fs";

const APP_ORIGIN = "https://0.0.0.1";
const part = process.argv[2] ?? "design";

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

const PARTS = ["design", "add", "add-offline", "add-back", "tabs", "names", "names-offline", "names-back",
  "edit", "edit-offline", "edit-back", "price-all", "price-all-offline", "price-all-back"];
if (!PARTS.includes(part)) await stop(`unknown part "${part}" (say one of: ${PARTS.join(", ")}).`);

let browser;
try {
  browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
} catch {
  await stop("nothing answered on port 9222. Is the Debug app running?");
}
const contexts = browser.contexts();
if (contexts.length === 0 || contexts[0].pages().length === 0) await stop("connected, but there's no page open yet.", browser);
const page = contexts[0].pages()[0];
if (new URL(page.url()).origin !== APP_ORIGIN) await stop(`port 9222 is not the app (it shows ${page.url()}).`, browser);

// a Blazor crash stops every control on the page: report it by name
const blazorErrors = [];
page.on("console", (message) => {
  const text = message.text();
  if (message.type() === "error" && (text.includes("Microsoft.AspNetCore.Components") || text.includes("Unhandled exception"))) {
    blazorErrors.push(text.split("\n")[0].slice(0, 200));
  }
});

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}

const SECTION = "#ds-product-form";
const t = (name) => `${SECTION} [data-test="${name}"]`;
const box = (key) => `${SECTION} [data-box="${key}"]`;

// The demo switches: the data-test is on the invisible <input>, so click the row (its <label>)
async function flip(name) {
  await page.click(`label:has(> [data-test="${name}"])`);
  await page.waitForTimeout(300);
}
async function isOn(name) {
  return page.isChecked(`[data-test="${name}"]`);
}
async function setSwitch(name, wanted) {
  if ((await isOn(name)) !== wanted) await flip(name);
}

// The section titles, in order, as written (CSS shows them in capitals)
async function titles() {
  return page.$$eval(`${SECTION} .pf-section__title`, (list) => list.map((el) => el.textContent.trim()).join(" | "));
}
async function top(selector) {
  const rect = await page.$eval(selector, (el) => el.getBoundingClientRect().top);
  return Math.round(rect);
}
async function problemUnder(key) {
  const el = await page.$(`${box(key)} .ui-field__error, ${box(key)} .ui-select__error`);
  if (el === null) return "";
  return (await el.textContent()).trim();
}
async function typeInto(selector, text) {
  await page.fill(selector, text);
  await page.waitForTimeout(150);
}

// A tiny real PNG (4 x 4 coral pixels, made with Pillow so the server can read it too: Step 3 sends it), so the photo box
// can be filled without a file on disk
const PNG_4x4 = Buffer.from(
  "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAE0lEQVR4nGN8MamGAQaY4Cy8HABjfAH+O3SJwgAAAABJRU5ErkJggg==",
  "base64");

async function startFresh(width) {
  await page.setViewportSize({ width, height: 900 });
  await page.goto(`${APP_ORIGIN}/design`);
  await page.waitForTimeout(1500);
  if (new URL(page.url()).pathname !== "/design") await stop(`the app showed ${new URL(page.url()).pathname}, not /design.`, browser);
  await page.click('[data-test="mode-light"]');
  await page.waitForTimeout(400);
}

// Step 3 parts: a few constants here (they must exist before the parts run), the rest at the end of this file
const USERNAME = "Jayden";   // the dev account the Debug app is signed in as
const DJANGO_DIR = fileURLToPath(new URL("../../../../../Inventory_management_django_backend/", import.meta.url));
const FIELDS_FILE = new URL("./p34-fields.json", import.meta.url);
const PRICES_FILE = new URL("./p34-prices.json", import.meta.url);
const KEYS = ["P34 Mini", "P34 Star", "P34 Heart", "P34 Moon"];
const PY_USER = `from django.contrib.auth.models import User\nu = User.objects.get(username=${JSON.stringify(USERNAME)})\n`;
const P = (name) => `[data-test="${name}"]`;
const pbox = (key) => `[data-test="product-form"] [data-box="${key}"]`;
// Step 3 parts test the real page: their code is at the end of this file
if (part === "add") await checkAdd();
if (part === "add-offline") await checkAddOffline();
if (part === "add-back") await checkAddBack();
if (part === "tabs") await checkTabs();
if (part === "names") await checkNames();
if (part === "names-offline") await checkNamesOffline();
if (part === "names-back") await checkNamesBack();
if (part === "edit") await checkEdit();
if (part === "edit-offline") await checkEditOffline();
if (part === "edit-back") await checkEditBack();
if (part === "price-all") await checkPriceAll();
if (part === "price-all-offline") await checkPriceAllOffline();
if (part === "price-all-back") await checkPriceAllBack();

// ════════════ 1280 px (Windows) ════════════
await startFresh(1280);
check("/design has a Product form section", (await page.$(SECTION)) !== null);

// ── Add: order, boxes, two per row ──
check(`Add order: Product details | More fields | Photo & description | Pattern files (optional)  (got ${await titles()})`,
  (await titles()) === "Product details | More fields | Photo & description | Pattern files (optional)");
check("1280: Name and SKU side by side", (await top(box("name"))) === (await top(box("sku"))));
check("1280: Price and Quantity side by side", (await top(box("price"))) === (await top(box("stock"))));
check("1280: Cost and Low stock level side by side (More fields two by two)", (await top(box("cost"))) === (await top(box("low_stock_level"))));
const labelCase = await page.$eval(`${box("name")} .ui-field__label`, (el) => getComputedStyle(el).textTransform);
check(`labels in capitals (text-transform ${labelCase})`, labelCase === "uppercase");
check("Add: no Created at box", (await page.$(box("created_at"))) === null);
check("every kind has its box: date box is a calendar box", (await page.$(`${box("20")} input[type="date"]`)) !== null);
check("yes / no is a styled list, not a browser <select>", (await page.$(`${SECTION} select`)) === null);

// ── switched off = gone ──
await setSwitch("pf-demo-sku", false);
check("SKU off: no SKU box", (await page.$(box("sku"))) === null);
const nameWidth = await page.$eval(box("name"), (el) => el.getBoundingClientRect().width);
const gridWidth = await page.$eval(`${SECTION} [data-section="details"] .pf-grid`, (el) => el.getBoundingClientRect().width);
check(`SKU off: Name takes the whole row (${Math.round(nameWidth)} of ${Math.round(gridWidth)} px)`, Math.abs(nameWidth - gridWidth) < 2);
await setSwitch("pf-demo-sku", true);
await setSwitch("pf-demo-cats", false);
check("Categories off: no Categories box", (await page.$(box("categories"))) === null);
await setSwitch("pf-demo-cats", true);
await setSwitch("pf-demo-subs", false);
check("Subcategories off: no Subcategory box", (await page.$(box("subcategory"))) === null);
await setSwitch("pf-demo-subs", true);

// ── category pills ──
const chip = `${SECTION} [data-test="cat-chip"]`;
await page.click(chip);
await page.waitForTimeout(200);
check("a category pill ticks", (await page.getAttribute(chip, "aria-pressed")) === "true");
await page.click(chip);
await page.waitForTimeout(200);
check("and unticks", (await page.getAttribute(chip, "aria-pressed")) === "false");

// ── Use KEY-05, Enter ──
check("SKU empty: \"Use KEY-05\" shows", (await page.$(t("pf-use-sku"))) !== null);
await page.click(t("pf-use-sku"));
await page.waitForTimeout(200);
check("\"Use KEY-05\" fills the SKU box", (await page.inputValue(t("pf-sku"))) === "KEY-05");
check("and goes away", (await page.$(t("pf-use-sku"))) === null);
const entersBefore = Number(await page.textContent('[data-test="pf-enter-count"]'));
await page.focus(t("pf-name"));
await page.keyboard.press("Enter");
await page.waitForTimeout(200);
check("Enter in a box = Save", Number(await page.textContent('[data-test="pf-enter-count"]')) === entersBefore + 1);

// ── errors: only after "Save", and they follow your typing ──
await typeInto(t("pf-sku"), "");
check("no errors before Save", (await page.$$(`${SECTION} .ui-field__error`)).length === 0);
await setSwitch("pf-demo-errors", true);
check(`empty price: "Price is required." (got "${await problemUnder("price")}")`, (await problemUnder("price")) === "Price is required.");
check(`empty name: a problem under Name (got "${await problemUnder("name")}")`, (await problemUnder("name")).startsWith("Product name"));
await typeInto(t("pf-name"), "Bunny");
check("typing a name clears its problem", (await problemUnder("name")) === "");
await typeInto(t("pf-sku"), "KEY-01");
check(`a taken SKU names the next free one (got "${await problemUnder("sku")}")`,
  (await problemUnder("sku")) === "SKU KEY-01 is already taken. Next available: KEY-05.");
await typeInto(t("pf-stock"), "2.5");
check(`quantity 2.5 refused (got "${await problemUnder("stock")}")`, (await problemUnder("stock")).startsWith("Stock must be a whole number"));
await typeInto(`${box("cost")} input`, "abc");
check(`a bad Cost: problem under the Cost box (got "${await problemUnder("cost")}")`, (await problemUnder("cost")) !== "");
await setSwitch("pf-demo-errors", false);
check("Show errors off: the sentences go", (await page.$$(`${SECTION} .ui-field__error`)).length === 0);

// ── patterns: File / Link / Notes ──
await page.click(`${t("pattern-mode")} [data-value="link"]`);
await page.waitForTimeout(200);
check("Link: the link name + URL boxes", (await page.$(t("pattern-link-url"))) !== null);
await typeInto(t("pattern-link-name"), "Old chart");
await typeInto(t("pattern-link-url"), "ftp://example.com/chart");
await page.click(t("pattern-add"));
await page.waitForTimeout(300);
const linkProblem = (await page.$(t("pattern-error"))) === null ? "" : (await page.textContent(t("pattern-error"))).trim();
check(`a non-web link is refused (got "${linkProblem}")`, linkProblem === "Link must start with http:// or https://.");
await typeInto(t("pattern-link-url"), "https://www.ravelry.com/patterns");
await page.click(t("pattern-add"));
await page.waitForTimeout(300);
check("a web link is added", (await page.textContent('[data-test="pf-pattern-echo"]')) === "added Old chart");
check("its row shows, as a link", (await page.$(`${SECTION} [data-test="pattern-row"] a[href^="https://www.ravelry.com"]`)) !== null);
check("the boxes empty for the next one", (await page.inputValue(t("pattern-link-name"))) === "");

await page.click(`${t("pattern-mode")} [data-value="file"]`);
await page.waitForTimeout(200);
await page.setInputFiles(t("pattern-file-input"), { name: "size chart.txt", mimeType: "text/plain", buffer: Buffer.from("Small 10 cm\nLarge 20 cm\n") });
await page.waitForTimeout(600);
const chosen = (await page.textContent(`${SECTION} .pe-choose__text`)).trim();
check(`the picked file's name shows on "Choose file" (got "${chosen}")`, chosen === "size chart.txt");
await typeInto(t("pattern-file-name"), "Size chart");
await page.click(t("pattern-add"));
await page.waitForTimeout(300);
check("a file is added", (await page.textContent('[data-test="pf-pattern-echo"]')) === "added Size chart");

await page.click(`${t("pattern-mode")} [data-value="notes"]`);
await page.waitForTimeout(200);
check("Notes: the pattern notes box", (await page.$(t("pattern-notes"))) !== null);
const segIcons = (await page.$$(`${t("pattern-mode")} .ui-icon`)).length;
check(`File / Link / Notes have their icons (${segIcons})`, segIcons === 3);

// ── the photo box ──
check("no photo: \"Click to add image\"", (await page.textContent(`${SECTION} .pp-empty`)).includes("Click to add image"));
await page.setInputFiles(t("photo-input"), { name: "bunny.png", mimeType: "image/png", buffer: PNG_4x4 });
await page.waitForTimeout(1500);
check("a picked photo shows in the box", (await page.$(`${SECTION} .pp-image`)) !== null);
const inputLabel = await page.getAttribute(t("photo-input"), "aria-label");
check(`the box now says "Change photo" to screen readers (got "${inputLabel}")`, inputLabel === "Change photo");
await page.focus(t("photo-input"));
await page.waitForTimeout(400);
const overOpacity = await page.$eval(`${SECTION} .pp-over`, (el) => getComputedStyle(el).opacity);
check(`keyboard on the photo: "Change photo" shows (opacity ${overOpacity})`, overOpacity === "1");
const removeOpacity = await page.$eval(`${SECTION} .pp-remove`, (el) => getComputedStyle(el).opacity);
check(`and the X shows (opacity ${removeOpacity})`, removeOpacity === "1");
await page.screenshot({ path: "shots/productform-photo-1280.png", clip: await page.$eval(`${SECTION} [data-section="photo"]`, (el) => {
  const r = el.getBoundingClientRect();
  return { x: r.x, y: r.y, width: r.width, height: r.height };
}) });
await page.click(t("photo-remove"));
await page.waitForTimeout(300);
check("X removes the photo", (await page.$(`${SECTION} .pp-image`)) === null);

await (await page.$(SECTION)).screenshot({ path: "shots/productform-add-1280.png" });

// ── Edit ──
await setSwitch("pf-demo-edit", true);
check(`Edit order: Photo & description | Add pattern | Product details | More fields  (got ${await titles()})`,
  (await titles()) === "Photo & description | Add pattern | Product details | More fields");
check("Edit: the values are in the boxes", (await page.inputValue(t("pf-name"))) === "Mini keychain");
check("Edit: Created at is read-only text", (await page.textContent(box("created_at"))).includes("2026-11-12"));
check("Edit: a kind only a newer app knows is read-only", (await page.textContent(box("24"))).includes("update the app"));
check("Edit: an old pick-list value says so", (await page.textContent(box("17"))).includes("not in the list any more"));
check("Edit: saved patterns listed (4 rows)", (await page.$$(`${SECTION} [data-test="pattern-row"]`)).length === 4);
check("Edit: a waiting file says it uploads later", (await page.textContent(SECTION)).includes("uploads when you're back online"));
check("Edit: a non-web link can't be clicked", (await page.$(`${SECTION} a[href^="ftp:"]`)) === null);
await page.click(`${SECTION} [data-test="pattern-row"] button.pr-link`);
await page.waitForTimeout(200);
check("Edit: a saved file's name opens it", (await page.textContent('[data-test="pf-pattern-echo"]')) === "Main pattern.pdf");
await setSwitch("pf-demo-errors", true);
check("Edit: the unchanged values have no problems (old pick, unknown kind)", (await page.$$(`${SECTION} .ui-field__error, ${SECTION} .ui-select__error`)).length === 0);
await setSwitch("pf-demo-errors", false);
await (await page.$(SECTION)).screenshot({ path: "shots/productform-edit-1280.png" });

// ════════════ 390 px (phone) ════════════
await startFresh(390);
check("390: Name and SKU one under the other", (await top(box("name"))) < (await top(box("sku"))));
check("390: Price and Quantity still side by side", (await top(box("price"))) === (await top(box("stock"))));
check("390: Cost and Low stock level one under the other", (await top(box("cost"))) < (await top(box("low_stock_level"))));
const pageWidth = await page.evaluate(() => document.documentElement.scrollWidth);
check(`390: no sideways scroll (${pageWidth} px)`, pageWidth <= 390);
await (await page.$(SECTION)).screenshot({ path: "shots/productform-add-390.png" });

// dark
await page.click('[data-test="mode-dark"]');
await page.waitForTimeout(500);
await setSwitch("pf-demo-edit", true);
await (await page.$(SECTION)).screenshot({ path: "shots/productform-edit-dark-390.png" });
const dateScheme = await page.$eval(`${box("20")} input[type="date"]`, (el) => getComputedStyle(el).colorScheme);
check(`dark: the date box tells the system it's dark, so its calendar icon shows (color-scheme ${dateScheme})`, dateScheme === "dark");
await page.click('[data-test="mode-light"]');
await page.waitForTimeout(300);

check(`no Blazor errors${blazorErrors.length ? ": " + blazorErrors.join(" / ") : ""}`, blazorErrors.length === 0);
console.log(`\n${passed}/${total} passed`);
await browser.close();
process.exit(passed === total ? 0 : 1);

// ════════════ Step 3 parts (the real /add-product) ════════════
// They use the LOCAL dev server's database (test data only) through Django's shell, like t_home_live.mjs.


function django(code) {
  return execFileSync(`${DJANGO_DIR}venv/Scripts/python.exe`, ["manage.py", "shell", "-c", code], { cwd: DJANGO_DIR })
    .toString().trim().split("\n").pop();
}

// Throwaway fields: an own pick list, yes / no, date and whole number at the end, and Cost + Colour switched on.
// Remembers how Cost / Colour were, so cleanUp() puts them back.
function makeTestFields() {
  const code = PY_USER + `import json
from django.db.models import Max
from inventory.models import FieldDefinition, Product
Product.objects.filter(user=u, name__startswith="P34 ").delete()
FieldDefinition.objects.filter(user=u, label__startswith="P34 ").delete()
before = {f.key: f.enabled for f in FieldDefinition.objects.filter(user=u, key__in=["cost", "colour"])}
FieldDefinition.objects.filter(user=u, key__in=["cost", "colour"]).update(enabled=True)
top = FieldDefinition.objects.filter(user=u).aggregate(m=Max("position"))["m"] or 0
def make(label, kind, n, choices=None):
    return FieldDefinition.objects.create(user=u, label=label, kind=kind, choices=choices or [], position=top + n).id
ids = {"choice": make("P34 Yarn", "choice", 1, ["DK", "Chunky"]), "yes_no": make("P34 Washable", "yes_no", 2),
       "date": make("P34 Finished", "date", 3), "whole": make("P34 Rows", "whole_number", 4)}
money = FieldDefinition.objects.filter(user=u, key="", kind="money", enabled=True).exclude(label__startswith="P34 ").first()
print(json.dumps({"ids": ids, "before": before, "money": money.id if money else None}))`;
  const made = JSON.parse(django(code));
  fs.writeFileSync(FIELDS_FILE, JSON.stringify(made));
  return made;
}

function cleanUp() {
  let before = {};
  if (fs.existsSync(FIELDS_FILE)) before = JSON.parse(fs.readFileSync(FIELDS_FILE, "utf-8")).before;
  const code = PY_USER + `import json
from inventory.models import FieldDefinition, Product
Product.objects.filter(user=u, name__startswith="P34 ").delete()
FieldDefinition.objects.filter(user=u, label__startswith="P34 ").delete()
for key, on in json.loads(${JSON.stringify(JSON.stringify(before))}).items():
    FieldDefinition.objects.filter(user=u, key=key).update(enabled=on)
print("ok")`;
  django(code);
  if (fs.existsSync(FIELDS_FILE)) fs.unlinkSync(FIELDS_FILE);
}

// A SKU another product already has (the page knows it from its cached product list)
function takenSku() {
  return django(PY_USER + `from inventory.models import Product
p = Product.objects.filter(user=u).exclude(sku="").exclude(name__startswith="P34 ").first()
print(p.sku if p else "")`);
}

// What the server has for one product (null = not there yet)
function serverProduct(name) {
  const text = django(PY_USER + `import json
from inventory.models import Product
p = Product.objects.filter(user=u, name=${JSON.stringify(name)}).first()
if p is None:
    print("null")
else:
    print(json.dumps({"price": str(p.price), "stock": p.stock_quantity, "sku": p.sku, "disc": p.discontinued,
        "cost": None if p.cost is None else str(p.cost), "colour": p.colour, "desc": p.description or "",
        "custom": p.custom_values, "cats": sorted(c.name for c in p.categories.all()),
        "sub": p.subCategory.name if p.subCategory else None, "image": bool(p.image),
        "patterns": sorted(f.name for f in p.patterns.all())}))`);
  return JSON.parse(text);
}

// The outbox sends in the background: wait (up to ~90 s) until the server has what test() wants
async function waitForServer(name, test) {
  for (let attempt = 0; attempt < 45; attempt++) {
    const product = serverProduct(name);
    if (product !== null && test(product)) return product;
    await page.waitForTimeout(2000);
  }
  return serverProduct(name);
}

function setUseLists(categories, subcategories) {
  django(PY_USER + `from inventory.models import AccountSettings
s = AccountSettings.for_user(u)
s.use_categories = ${categories ? "True" : "False"}
s.use_subcategories = ${subcategories ? "True" : "False"}
s.save()
print("ok")`);
}


async function openAddProduct() {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`${APP_ORIGIN}/add-product`);
  await page.waitForTimeout(1500);
}

// Opens /add-product again until test() is true (the app reads its cache first and refreshes in the background)
async function openUntil(test) {
  for (let attempt = 0; attempt < 15; attempt++) {
    await openAddProduct();
    if (await test()) return true;
    await page.waitForTimeout(2000);
  }
  return false;
}

async function problemAt(key) {
  const el = await page.$(`${pbox(key)} .ui-field__error, ${pbox(key)} .ui-select__error`);
  if (el === null) return "";
  return (await el.textContent()).trim();
}

async function pickOption(boxKey, label) {
  await page.click(`${pbox(boxKey)} .ui-dropdown__trigger`);
  await page.waitForTimeout(400);
  await page.click(`${pbox(boxKey)} [role="option"]:has(.ui-select__text:text-is("${label}"))`);
  await page.waitForTimeout(300);
}

async function addLink(name, url) {
  await page.click(`${P("pattern-mode")} [data-value="link"]`);
  await page.waitForTimeout(200);
  await page.fill(P("pattern-link-name"), name);
  await page.fill(P("pattern-link-url"), url);
  await page.click(P("pattern-add"));
  await page.waitForTimeout(400);
}

async function homeToast() {
  try {
    await page.waitForURL("**/home", { timeout: 10000 });
    await page.waitForSelector(".ui-toast__text", { timeout: 10000 });
    return (await page.textContent(".ui-toast__text")).trim();
  } catch {
    return `(no Home toast; the app shows ${new URL(page.url()).pathname})`;
  }
}

function finish() {
  check(`no Blazor errors${blazorErrors.length ? ": " + blazorErrors.join(" / ") : ""}`, blazorErrors.length === 0);
  console.log(`\n${passed}/${total} passed`);
  return browser.close().then(() => process.exit(passed === total ? 0 : 1));
}

// ── part "add" ──
async function checkAdd() {
  const made = makeTestFields();
  const ids = made.ids;
  const sku = takenSku();
  try {
    const ready = await openUntil(async () => (await page.$(pbox(String(ids.whole)))) !== null && (await page.$(pbox("cost"))) !== null);
    check("/add-product shows the new form with the P34 fields + Cost (after the app's refresh)", ready);
    if (!ready) return await finish();

    const title = (await page.textContent("h1")).trim();
    check(`title "Add product" (got "${title}")`, title === "Add product");
    const tabs = await page.$$eval(".ui-tabs__tab", (list) => list.map((el) => el.textContent.trim()).join(" | "));
    check(`tabs: Product | Categories | Subcategories (got ${tabs})`, tabs === "Product | Categories | Subcategories");
    check("no CSV Import anywhere", !(await page.textContent("main")).includes("CSV"));
    check("no old alert boxes", (await page.$(".alert")) === null);
    const sections = await page.$$eval(".pf-section__title", (list) => list.map((el) => el.textContent.trim()).join(" | "));
    check(`Add order (got ${sections})`, sections === "Product details | More fields | Photo & description | Pattern files (optional)");

    // errors: none before Save; Enter in a box = Save, then the sentences show
    check("no errors before Save", (await page.$$(".ui-field__error, .ui-select__error")).length === 0);
    await page.focus(P("pf-name"));
    await page.keyboard.press("Enter");
    await page.waitForTimeout(500);
    check(`Enter = Save: "Price is required." (got "${await problemAt("price")}")`, (await problemAt("price")) === "Price is required.");
    check("   and a problem under Name", (await problemAt("name")).startsWith("Product name"));
    check("   still on /add-product", new URL(page.url()).pathname === "/add-product");
    await page.fill(P("pf-name"), "P34 Bunny");
    await page.waitForTimeout(250);
    check("typing a name clears its problem", (await problemAt("name")) === "");

    // SKU taken, then "Use"
    if (sku !== "") {
      await page.fill(P("pf-sku"), sku);
      await page.waitForTimeout(250);
      check(`a taken SKU says so (got "${await problemAt("sku")}")`, (await problemAt("sku")).startsWith(`SKU ${sku} is already taken. Next available:`));
    }
    await page.fill(P("pf-sku"), "");
    await page.waitForTimeout(250);
    await page.click(P("pf-use-sku"));
    await page.waitForTimeout(250);
    const newSku = await page.inputValue(P("pf-sku"));
    check(`"Use" fills the suggested SKU (${newSku})`, newSku !== "" && (await problemAt("sku")) === "");

    await page.fill(P("pf-price"), "6.5");
    await page.fill(P("pf-stock"), "3");
    await page.waitForTimeout(250);
    check("price + quantity fine: no problems", (await problemAt("price")) === "" && (await problemAt("stock")) === "");

    // categories + subcategory (when the account has any)
    let catName = null;
    const chip = await page.$(P("cat-chip"));
    if (chip !== null) {
      catName = (await chip.textContent()).trim();
      await chip.click();
      await page.waitForTimeout(200);
      check(`a category pill ticks (${catName})`, (await chip.getAttribute("aria-pressed")) === "true");
    }
    let subName = null;
    await page.click(`${pbox("subcategory")} .ui-dropdown__trigger`);
    await page.waitForTimeout(400);
    const subOptions = await page.$$(`${pbox("subcategory")} [role="option"]`);
    if (subOptions.length > 1) {
      subName = (await subOptions[1].textContent()).trim();
      await subOptions[1].click();
    } else {
      await page.keyboard.press("Escape");
    }
    await page.waitForTimeout(300);

    // more fields, every kind
    await page.fill(`${pbox("cost")} input`, "1.20");
    await page.fill(`${pbox("colour")} input`, "Pink");
    await pickOption(String(ids.choice), "Chunky");
    await pickOption(String(ids.yes_no), "Yes");
    await page.fill(`${pbox(String(ids.date))} input[type="date"]`, "2026-12-31");
    await page.fill(`${pbox(String(ids.whole))} input`, "12");
    if (made.money !== null) await page.fill(`${pbox(String(made.money))} input`, "2.5");
    await page.fill(P("pf-description"), "Soft bunny");
    await page.waitForTimeout(250);
    check("every box filled: no problems", (await page.$$(".ui-field__error, .ui-select__error")).length === 0);

    // photo: pick, remove, pick again
    await page.setInputFiles(P("photo-input"), { name: "bunny.png", mimeType: "image/png", buffer: PNG_4x4 });
    await page.waitForTimeout(1500);
    check("a picked photo shows", (await page.$(".pp-image")) !== null);
    await page.click(P("photo-remove"));
    await page.waitForTimeout(300);
    check("X removes it", (await page.$(".pp-image")) === null);
    await page.setInputFiles(P("photo-input"), { name: "bunny.png", mimeType: "image/png", buffer: PNG_4x4 });
    await page.waitForTimeout(1500);
    check("picked again", (await page.$(".pp-image")) !== null);

    // patterns: a link, a file, a third link taken out again
    await addLink("P34 Link", "https://example.com/pattern");
    await page.click(`${P("pattern-mode")} [data-value="file"]`);
    await page.waitForTimeout(200);
    await page.setInputFiles(P("pattern-file-input"), { name: "chart.txt", mimeType: "text/plain", buffer: Buffer.from("Small 10 cm\n") });
    await page.waitForTimeout(600);
    await page.fill(P("pattern-file-name"), "P34 File");
    await page.click(P("pattern-add"));
    await page.waitForTimeout(400);
    await addLink("P34 Drop", "https://example.com/drop");
    check("3 patterns queued", (await page.$$(P("pattern-row"))).length === 3);
    await page.click(`${P("pattern-row")}:has-text("P34 Drop") ${P("pattern-remove")}`);
    await page.waitForTimeout(300);
    check("X takes one out of the queue (2 left)", (await page.$$(P("pattern-row"))).length === 2);

    // the Save button: the one coral button, under the card on Windows
    const saveBox = await page.$eval(P("add-save"), (el) => el.getBoundingClientRect().top);
    const cardBottom = await page.$eval(P("product-form"), (el) => el.getBoundingClientRect().bottom);
    check("1280: Save sits under the card", saveBox >= cardBottom);
    await page.click(P("add-save"));
    const toast = await homeToast();
    check(`Home says "Added "P34 Bunny" (SKU ${newSku})." (got "${toast}")`, toast === `Added "P34 Bunny" (SKU ${newSku}).`);

    // on the server (the outbox sends the product, then the photo and patterns)
    const saved = await waitForServer("P34 Bunny", (p) => p.image && p.patterns.length === 2);
    check("the product reached the server", saved !== null);
    if (saved !== null) {
      check(`price 6.50, stock 3, SKU ${newSku} (got ${saved.price}, ${saved.stock}, ${saved.sku})`, saved.price === "6.50" && saved.stock === 3 && saved.sku === newSku);
      check(`cost 1.20, colour Pink, description (got ${saved.cost}, ${saved.colour}, "${saved.desc}")`, saved.cost === "1.20" && saved.colour === "Pink" && saved.desc === "Soft bunny");
      const custom = saved.custom;
      check(`own fields: Chunky, true, 2026-12-31, 12 (got ${JSON.stringify(custom)})`,
        custom[ids.choice] === "Chunky" && custom[ids.yes_no] === "true" && custom[ids.date] === "2026-12-31" && custom[ids.whole] === "12");
      if (made.money !== null) check(`the money field: 2.50 (got ${custom[made.money]})`, custom[made.money] === "2.50");
      if (catName !== null) check(`category ${catName} (got ${saved.cats.join(", ")})`, saved.cats.includes(catName));
      if (subName !== null) check(`subcategory ${subName} (got ${saved.sub})`, saved.sub === subName);
      check("the photo reached the server", saved.image);
      check(`both patterns, not the removed one (got ${saved.patterns.join(", ")})`, saved.patterns.join(",") === "P34 File,P34 Link");
    }

    // phone width: Save sticks to the bottom of the screen
    await page.setViewportSize({ width: 390, height: 800 });
    await page.goto(`${APP_ORIGIN}/add-product`);
    await page.waitForTimeout(1500);
    const saveBottom = await page.$eval(P("add-save"), (el) => el.getBoundingClientRect().bottom);
    check(`390: Save is on screen at the bottom before scrolling (bottom ${Math.round(saveBottom)} of 800)`, saveBottom <= 800 && saveBottom > 700);
    const wide = await page.evaluate(() => document.documentElement.scrollWidth);
    check(`390: no sideways scroll (${wide} px)`, wide <= 390);
    await page.setViewportSize({ width: 1280, height: 900 });
  } finally {
    cleanUp();
  }
  await finish();
}

// ── part "add-offline": the dev server must be STOPPED ──
async function checkAddOffline() {
  await openAddProduct();
  if ((await page.$(P("product-form"))) === null) await stop("no product form on /add-product.", browser);
  await page.fill(P("pf-name"), "P34 Offline");
  if ((await page.$(P("pf-sku"))) !== null) await page.fill(P("pf-sku"), "");
  await page.fill(P("pf-price"), "3");
  await page.fill(P("pf-stock"), "1");
  await page.setInputFiles(P("photo-input"), { name: "off.png", mimeType: "image/png", buffer: PNG_4x4 });
  await page.waitForTimeout(1500);
  await addLink("P34 Off link", "https://example.com/offline");
  await page.click(P("add-save"));
  const toast = await homeToast();
  check(`offline: Home says "Added "P34 Offline"." (got "${toast}")`, toast === `Added "P34 Offline".`);
  await finish();
}

// ── part "add-back": the server is running again ──
async function checkAddBack() {
  await openAddProduct();   // any page: the app notices it's back online and sends its outbox
  const saved = await waitForServer("P34 Offline", (p) => p.image && p.patterns.length === 1);
  check("the offline product reached the server", saved !== null);
  if (saved !== null) {
    check(`price 3.00, stock 1 (got ${saved.price}, ${saved.stock})`, saved.price === "3.00" && saved.stock === 1);
    check("its photo reached the server", saved.image);
    check(`its link reached the server (got ${saved.patterns.join(", ")})`, saved.patterns.join(",") === "P34 Off link");
  }
  cleanUp();
  await finish();
}

// ── part "tabs" ──
async function checkTabs() {
  const tabNames = () => page.$$eval(".ui-tabs__tab", (list) => list.map((el) => el.textContent.trim()).join(" | "));
  try {
    setUseLists(true, true);
    await openUntil(async () => (await tabNames()) === "Product | Categories | Subcategories");
    check(`all on: Product | Categories | Subcategories (got ${await tabNames()})`, (await tabNames()) === "Product | Categories | Subcategories");
    const strip = await page.$eval(".ui-tabs", (el) => el.getBoundingClientRect().width);
    const card = await page.$eval(P("product-form"), (el) => el.getBoundingClientRect().width);
    check(`the strip is as wide as the card (${Math.round(strip)} / ${Math.round(card)} px)`, Math.abs(strip - card) < 2);
    await page.click(`.ui-tabs__tab:text-is("Categories")`);
    await page.waitForTimeout(400);
    check("Categories tab: the form goes, the category list shows", (await page.$(P("product-form"))) === null && (await page.$(P("names-cat"))) !== null);
    await page.click(`.ui-tabs__tab:text-is("Product")`);
    await page.waitForTimeout(400);

    setUseLists(false, true);
    const noCats = await openUntil(async () => (await tabNames()) === "Product | Subcategories");
    check(`categories off: Product | Subcategories (got ${await tabNames()})`, noCats);
    check("   and no Categories box", (await page.$(pbox("categories"))) === null);

    setUseLists(false, false);
    const none = await openUntil(async () => (await page.$(".ui-tabs")) === null);
    check("both off: no tab strip", none);
    check("   no Subcategory box, the form still shows", (await page.$(pbox("subcategory"))) === null && (await page.$(P("product-form"))) !== null);
  } finally {
    setUseLists(true, true);
  }
  await openUntil(async () => (await page.$(".ui-tabs")) !== null);
  await finish();
}

// ════════════ Step 4 parts (the Categories / Subcategories tabs) ════════════

// Puts the server back: no P34 categories, subcategories or products
function cleanNames() {
  django(PY_USER + `from inventory.models import Category, SubCategory, Product
Product.objects.filter(user=u, name__startswith="P34 ").delete()
Category.objects.filter(user=u, name__startswith="P34 ").delete()
SubCategory.objects.filter(user=u, name__startswith="P34 ").delete()
print("ok")`);
}

// "P34 Cat" with 1 product, "P34 Sub" with 2 products
function makeNames() {
  cleanNames();
  django(PY_USER + `from inventory.models import Category, SubCategory, Product
c = Category.objects.create(user=u, name="P34 Cat")
s = SubCategory.objects.create(user=u, name="P34 Sub")
p = Product.objects.create(user=u, name="P34 CatP", price=2, stock_quantity=1)
p.categories.add(c)
Product.objects.create(user=u, name="P34 SubA", price=2, stock_quantity=1, subCategory=s)
Product.objects.create(user=u, name="P34 SubB", price=2, stock_quantity=1, subCategory=s)
print("ok")`);
}

// What the server has: { cats: [...], subs: [...], products: [...] } (P34 ones only)
function serverNames() {
  return JSON.parse(django(PY_USER + `import json
from inventory.models import Category, SubCategory, Product
print(json.dumps({"cats": sorted(c.name for c in Category.objects.filter(user=u, name__startswith="P34 ")),
    "subs": sorted(s.name for s in SubCategory.objects.filter(user=u, name__startswith="P34 ")),
    "products": sorted(p.name for p in Product.objects.filter(user=u, name__startswith="P34 "))}))`));
}

async function waitForNames(test) {
  for (let attempt = 0; attempt < 45; attempt++) {
    const names = serverNames();
    if (test(names)) return names;
    await page.waitForTimeout(2000);
  }
  return serverNames();
}

// (function, not const: the parts run from the top of the file, before a const down here exists)
function row(name) {
  return `[data-test="names-row"][data-name="${name}"]`;
}
function rowNames() {
  return page.$$eval('[data-test="names-row"]', (list) => list.map((el) => el.dataset.name));
}

async function openTab(label) {
  await page.click(`.ui-tabs__tab:text-is("${label}")`);
  await page.waitForTimeout(500);
}

async function lastToast() {
  try {
    await page.waitForSelector(".ui-toast__text", { timeout: 5000 });
    const all = await page.$$eval(".ui-toast__text", (list) => list.map((el) => el.textContent.trim()));
    return all[all.length - 1];
  } catch {
    return "(no toast)";
  }
}

async function textOr(selector) {
  const el = await page.$(selector);
  return el === null ? "" : (await el.textContent()).trim();
}

// ── part "names" ──
async function checkNames() {
  setUseLists(true, true);
  makeNames();
  try {
    // the app shows its cache first: open again until the server's P34 rows are in
    const ready = await openUntil(async () => {
      if ((await page.$(".ui-tabs")) === null) return false;
      await openTab("Categories");
      return (await page.$(row("P34 Cat"))) !== null;
    });
    if (!ready) await stop("the Categories tab never showed P34 Cat (old page, or the app didn't refresh).", browser);

    // ── Categories tab, 1280 px: 2 per line ──
    const names = await rowNames();
    const sorted = [...names].sort((a, b) => a.localeCompare(b, undefined, { sensitivity: "base" }));
    check(`rows A to Z (got ${names.join(", ")})`, names.join("|") === sorted.join("|"));
    if (names.length >= 2) {
      const boxes = await page.$$eval('[data-test="names-row"]', (list) => list.slice(0, 2).map((el) => el.getBoundingClientRect()));
      check("1280 px: 2 rows per line", Math.abs(boxes[0].top - boxes[1].top) < 2 && boxes[1].left > boxes[0].right - 2);
    }
    check(`P34 Cat says "1 product" (got "${await textOr(`${row("P34 Cat")} .ui-field__hint`)}")`,
      (await textOr(`${row("P34 Cat")} .ui-field__hint`)) === "1 product");
    check("no ✓ before you type", (await page.$(`${row("P34 Cat")} [data-test="names-save"]`)) === null);

    // ── Add ──
    await page.fill(P("names-new"), " ");
    await page.click(P("names-add"));
    await page.waitForTimeout(400);
    const shortProblem = await textOr(`[data-test="names-cat"] .nle-add .ui-field__error`);
    check(`empty name: a problem under the box (got "${shortProblem}")`, shortProblem.startsWith("Category name"));

    await page.fill(P("names-new"), "P34 New");
    await page.click(P("names-add"));
    await page.waitForSelector(row("P34 New"), { timeout: 5000 }).catch(() => {});
    check("Add: the row shows", (await page.$(row("P34 New"))) !== null);
    check(`Add: toast "Added "P34 New"." (got "${await lastToast()}")`, (await lastToast()) === `Added "P34 New".`);
    check("Add: the box empties", (await page.inputValue(P("names-new"))) === "");
    check("Add: the problem went", (await page.$(`[data-test="names-cat"] .nle-add .ui-field__error`)) === null);

    await page.fill(P("names-new"), "P34 Enter");
    await page.press(P("names-new"), "Enter");
    await page.waitForSelector(row("P34 Enter"), { timeout: 5000 }).catch(() => {});
    check("Enter in the new box adds too", (await page.$(row("P34 Enter"))) !== null);

    // ── Rename ──
    await page.fill(`${row("P34 New")} input`, "P34 Renamed");
    await page.waitForTimeout(300);
    check("✓ shows once the name changed", (await page.$(`${row("P34 New")} [data-test="names-save"]`)) !== null);
    await page.press(`${row("P34 New")} input`, "Enter");
    await page.waitForSelector(row("P34 Renamed"), { timeout: 5000 }).catch(() => {});
    check("Enter renames: the row has the new name", (await page.$(row("P34 Renamed"))) !== null && (await page.$(row("P34 New"))) === null);
    check("   and the ✓ went", (await page.$(`${row("P34 Renamed")} [data-test="names-save"]`)) === null);
    const renamed = await waitForNames((n) => n.cats.includes("P34 Renamed"));
    check(`the server has P34 Renamed (got ${renamed.cats.join(", ")})`, renamed.cats.includes("P34 Renamed") && !renamed.cats.includes("P34 New"));

    await page.fill(`${row("P34 Renamed")} input`, "");
    await page.click(`${row("P34 Renamed")} [data-test="names-save"]`);
    await page.waitForTimeout(400);
    const rowProblem = await textOr(`${row("P34 Renamed")} .ui-field__error`);
    check(`empty rename: the problem under that row (got "${rowProblem}")`, rowProblem.startsWith("Category name"));
    await page.fill(`${row("P34 Renamed")} input`, "P34 Renamed");   // back as it was: the ✓ goes again
    await page.waitForTimeout(300);
    check("typing the old name back hides the ✓", (await page.$(`${row("P34 Renamed")} [data-test="names-save"]`)) === null);

    // ── Delete a category: asks first, products stay ──
    await page.click(`${row("P34 Cat")} [data-test="names-delete"]`);
    await page.waitForSelector(P("names-delete-text"), { timeout: 3000 }).catch(() => {});
    check(`sheet title "Delete P34 Cat?" (got "${await textOr(".ui-modal__title")}")`, (await textOr(".ui-modal__title")) === "Delete P34 Cat?");
    check(`sheet words (got "${await textOr(P("names-delete-text"))}")`,
      (await textOr(P("names-delete-text"))) === "1 product uses it. It keeps everything else.");
    check(`button "Delete" (got "${await textOr(P("names-delete-yes"))}")`, (await textOr(P("names-delete-yes"))) === "Delete");
    await page.click(P("names-delete-cancel"));
    await page.waitForTimeout(600);
    check("Cancel: the row stays", (await page.$(row("P34 Cat"))) !== null && (await page.$(".ui-modal")) === null);
    await page.click(`${row("P34 Cat")} [data-test="names-delete"]`);
    await page.waitForSelector(P("names-delete-yes"), { timeout: 3000 }).catch(() => {});
    await page.click(P("names-delete-yes"));
    await page.waitForTimeout(800);
    check("Delete: the row goes", (await page.$(row("P34 Cat"))) === null);
    const afterCat = await waitForNames((n) => !n.cats.includes("P34 Cat"));
    check("the server deleted P34 Cat", !afterCat.cats.includes("P34 Cat"));
    check("   and its product P34 CatP is still there", afterCat.products.includes("P34 CatP"));

    // ── Subcategories tab: deleting takes its products too, and says so ──
    await openTab("Subcategories");
    check(`P34 Sub says "2 products" (got "${await textOr(`${row("P34 Sub")} .ui-field__hint`)}")`,
      (await textOr(`${row("P34 Sub")} .ui-field__hint`)) === "2 products");
    await page.click(`${row("P34 Sub")} [data-test="names-delete"]`);
    await page.waitForSelector(P("names-delete-text"), { timeout: 3000 }).catch(() => {});
    check(`sub sheet words (got "${await textOr(P("names-delete-text"))}")`,
      (await textOr(P("names-delete-text"))) === "This also deletes its 2 products. This can't be undone.");
    check(`sub button names the cost (got "${await textOr(P("names-delete-yes"))}")`,
      (await textOr(P("names-delete-yes"))) === "Delete P34 Sub and 2 products");
    await page.click(P("names-delete-yes"));
    await page.waitForTimeout(800);
    check("sub Delete: the row goes", (await page.$(row("P34 Sub"))) === null);
    const afterSub = await waitForNames((n) => !n.subs.includes("P34 Sub"));
    check("the server deleted P34 Sub", !afterSub.subs.includes("P34 Sub"));
    check(`   and its 2 products (left: ${afterSub.products.join(", ")})`,
      !afterSub.products.includes("P34 SubA") && !afterSub.products.includes("P34 SubB"));

    // ── 390 px: 1 per line ──
    await openTab("Categories");
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForTimeout(600);
    const phone = await page.$$eval('[data-test="names-row"]', (list) => list.slice(0, 2).map((el) => el.getBoundingClientRect()));
    const listWidth = await page.$eval(".nle-list", (el) => el.getBoundingClientRect().width);
    check("390 px: 1 row per line, as wide as the list",
      phone.length === 2 && phone[1].top > phone[0].bottom - 2 && Math.abs(phone[0].width - listWidth) < 2);
    const pageWidth = await page.evaluate(() => document.documentElement.scrollWidth);
    check(`390 px: nothing sticks out (page ${pageWidth} px)`, pageWidth <= 390);
  } finally {
    await page.setViewportSize({ width: 1280, height: 900 });
    cleanNames();
  }
  await finish();
}

// ── part "names-offline": the dev server must be STOPPED. Leaves the page open for "names-back". ──
async function checkNamesOffline() {
  await openAddProduct();
  if ((await page.$(".ui-tabs")) === null) await stop("no tab strip on /add-product.", browser);
  await openTab("Categories");
  if ((await page.$(P("names-new"))) === null) await stop("no new-category box (old page?).", browser);
  await page.fill(P("names-new"), "P34 Offcat");
  await page.click(P("names-add"));
  await page.waitForSelector(row("P34 Offcat"), { timeout: 5000 }).catch(() => {});
  check("offline: the row shows", (await page.$(row("P34 Offcat"))) !== null);
  await openTab("Product");
  const pill = '[data-test="cat-chip"][title="P34 Offcat"]';
  if ((await page.$(pill)) !== null) await page.click(pill);
  await page.waitForTimeout(300);
  check("offline: ticked on the Product tab", (await page.getAttribute(pill, "aria-pressed").catch(() => null)) === "true");
  await finish();
}

// ── part "names-back": the server is running again; the page is still open from "names-offline" ──
async function checkNamesBack() {
  const pill = '[data-test="cat-chip"][title="P34 Offcat"]';
  if ((await page.$(pill)) === null) await stop("the P34 Offcat pill isn't on the page (run names-offline first, don't navigate).", browser);
  const names = await waitForNames((n) => n.cats.includes("P34 Offcat"));
  check("P34 Offcat reached the server", names.cats.includes("P34 Offcat"));
  await page.waitForTimeout(4000);   // the id swap reaches the page through CategoriesRefreshed
  check("still ticked after the id swap", (await page.getAttribute(pill, "aria-pressed").catch(() => null)) === "true");
  await openTab("Categories");
  check("the Categories tab still has it (once)", (await rowNames()).filter((n) => n === "P34 Offcat").length === 1);
  cleanNames();
  await finish();
}

// ════════════ Step 5 parts (the real /edit-product/{id}) ════════════

// Throwaway product "P34 Edit": Cost + Created at on, Colour switched OFF but the product has a colour (it must be kept), an own pick
// list "P34 Yarn" = DK, a link and a file pattern. Also "P34 Offedit" for the offline parts. Remembers how Cost / Colour were.
function makeEditProduct() {
  const code = PY_USER + `import json
from django.db.models import Max
from django.core.files.base import ContentFile
from inventory.models import FieldDefinition, Product, PatternFile
Product.objects.filter(user=u, name__startswith="P34 ").delete()
FieldDefinition.objects.filter(user=u, label__startswith="P34 ").delete()
before = {f.key: f.enabled for f in FieldDefinition.objects.filter(user=u, key__in=["cost", "colour", "created_at"])}
FieldDefinition.objects.filter(user=u, key__in=["cost", "created_at"]).update(enabled=True)
FieldDefinition.objects.filter(user=u, key="colour").update(enabled=False)
top = FieldDefinition.objects.filter(user=u).aggregate(m=Max("position"))["m"] or 0
yarn = FieldDefinition.objects.create(user=u, label="P34 Yarn", kind="choice", choices=["DK", "Chunky"], position=top + 1).id
p = Product.objects.create(user=u, name="P34 Edit", sku="P34-ED", price="5.00", stock_quantity=4, description="Old desc",
    cost="2.00", colour="Red", custom_values={str(yarn): "DK"})
PatternFile.objects.create(product=p, name="P34 Link", url="https://example.com/p34")
f = PatternFile(product=p, name="P34 File")
f.file.save("chart.txt", ContentFile(b"Small 10 cm\\n"), save=True)
off = Product.objects.create(user=u, name="P34 Offedit", price="3.00", stock_quantity=1)
print(json.dumps({"ids": {"yarn": yarn}, "before": before, "id": p.id, "off": off.id}))`;
  const made = JSON.parse(django(code));
  fs.writeFileSync(FIELDS_FILE, JSON.stringify(made));
  return made;
}

// A sale on "another phone": the server's stock changes behind the page's back
function setServerStock(name, stock) {
  django(PY_USER + `from inventory.models import Product
Product.objects.filter(user=u, name=${JSON.stringify(name)}).update(stock_quantity=${stock})
print("ok")`);
}

function productId(name) {
  return Number(django(PY_USER + `from inventory.models import Product
p = Product.objects.filter(user=u, name=${JSON.stringify(name)}).first()
print(p.id if p else 0)`));
}

// Opens /edit-product/{id} until the page shows that product (the app learns about it with its background refresh)
// extra(): something else that must show (e.g. a field the app hears about with the same refresh)
async function openEdit(id, name, width = 1280, extra = async () => true) {
  await page.setViewportSize({ width, height: width === 1280 ? 900 : 800 });
  for (let attempt = 0; attempt < 15; attempt++) {
    await page.goto(`${APP_ORIGIN}/edit-product/${id}`);
    await page.waitForTimeout(1500);
    const title = await page.$("h1");
    if (title !== null && (await title.textContent()).trim() === name && (await page.$(P("product-form"))) !== null && (await extra())) return true;
    await page.goto(`${APP_ORIGIN}/home`);
    await page.waitForTimeout(2000);
  }
  return false;
}

// The remove sheet (photo / pattern): its words, then Cancel or Remove
async function removeSheet(answer) {
  await page.waitForSelector(P("edit-remove-text"), { timeout: 3000 }).catch(() => {});
  const text = (await textOr(P("edit-remove-text"))).trim();
  await page.click(P(answer === "yes" ? "edit-remove-yes" : "edit-remove-cancel"));
  await page.waitForTimeout(800);
  return text;
}

// ── part "edit" ──
async function checkEdit() {
  const made = makeEditProduct();
  const yarn = String(made.ids.yarn);
  try {
    const ready = await openEdit(made.id, "P34 Edit", 1280,
      async () => (await page.$(pbox(yarn))) !== null && (await page.$(pbox("created_at"))) !== null);
    check("/edit-product shows P34 Edit in the new form", ready);
    if (!ready) return await finish();

    check("no old alert boxes / old card", (await page.$(".alert, .form-card")) === null);
    const sections = await page.$$eval(".pf-section__title", (list) => list.map((el) => el.textContent.trim()).join(" | "));
    check(`Edit order (got ${sections})`, sections === "Photo & description | Add pattern | Product details | More fields");
    check("no tab strip on Edit", (await page.$(".ui-tabs")) === null);

    // every value loaded
    check(`name (got ${await page.inputValue(P("pf-name"))})`, (await page.inputValue(P("pf-name"))) === "P34 Edit");
    if ((await page.$(P("pf-sku"))) !== null) check(`SKU P34-ED (got ${await page.inputValue(P("pf-sku"))})`, (await page.inputValue(P("pf-sku"))) === "P34-ED");
    const price = await page.inputValue(P("pf-price"));
    check(`price 5 (got ${price})`, Number(price) === 5);
    check(`quantity 4 (got ${await page.inputValue(P("pf-stock"))})`, (await page.inputValue(P("pf-stock"))) === "4");
    check(`description (got ${await page.inputValue(P("pf-description"))})`, (await page.inputValue(P("pf-description"))) === "Old desc");
    const cost = await page.inputValue(`${pbox("cost")} input`).catch(() => "(no Cost box)");
    check(`Cost 2 (got ${cost})`, Number(cost) === 2);
    const yarnText = (await textOr(`${pbox(yarn)} .ui-dropdown__trigger`)).trim();
    check(`own pick list shows DK (got "${yarnText}")`, yarnText.includes("DK"));
    check("switched-off Colour has no box", (await page.$(pbox("colour"))) === null);
    check("Created at shows (Edit only)", (await page.$(pbox("created_at"))) !== null);
    check("2 saved patterns", (await page.$$(P("pattern-row"))).length === 2);
    check("the saved file can be opened (a button)", (await page.$(`${P("pattern-row")}:has-text("P34 File") button.pr-link`)) !== null);
    check("the link opens in the browser", (await page.$(`${P("pattern-row")}:has-text("P34 Link") a.pr-link`)) !== null);

    // errors: none before Save; an empty name + Save = the sentence, still here
    check("no errors before Save", (await page.$$(".ui-field__error, .ui-select__error")).length === 0);
    await page.fill(P("pf-name"), "");
    await page.click(P("edit-save"));
    await page.waitForTimeout(500);
    check(`empty name: its problem shows (got "${await problemAt("name")}")`, (await problemAt("name")).startsWith("Product name"));
    check("   still on the edit page", new URL(page.url()).pathname === `/edit-product/${made.id}`);
    await page.fill(P("pf-name"), "P34 Edit");
    await page.waitForTimeout(250);
    check("typing the name back clears it", (await problemAt("name")) === "");

    // a pattern's remove sheet: Cancel keeps it, Remove takes it off (on the server too)
    await page.click(`${P("pattern-row")}:has-text("P34 Link") ${P("pattern-remove")}`);
    const words = await removeSheet("cancel");
    check(`remove sheet asks (got "${words}")`, words.includes("P34 Link"));
    check("   Cancel keeps it", (await page.$$(P("pattern-row"))).length === 2);
    await page.click(`${P("pattern-row")}:has-text("P34 Link") ${P("pattern-remove")}`);
    await removeSheet("yes");
    check("   Remove takes it off the page", (await page.$$(P("pattern-row"))).length === 1);

    // a link added at once
    await addLink("P34 New", "https://example.com/new");
    check("a new link shows at once", (await page.$(`${P("pattern-row")}:has-text("P34 New")`)) !== null);

    // the photo: picked = sent at once; its X asks first
    await page.setInputFiles(P("photo-input"), { name: "edit.png", mimeType: "image/png", buffer: PNG_4x4 });
    await page.waitForTimeout(2000);
    check("a picked photo shows", (await page.$(".pp-image")) !== null);
    const withPhoto = await waitForServer("P34 Edit", (p) => p.image && p.patterns.join(",") === "P34 File,P34 New");
    check(`server: photo + patterns P34 File, P34 New (got ${withPhoto?.image}, ${withPhoto?.patterns.join(", ")})`,
      withPhoto !== null && withPhoto.image && withPhoto.patterns.join(",") === "P34 File,P34 New");
    await page.click(P("photo-remove"));
    const photoWords = await removeSheet("cancel");
    check(`photo remove sheet asks (got "${photoWords}")`, photoWords !== "");
    check("   Cancel keeps the photo", (await page.$(".pp-image")) !== null);
    await page.click(P("photo-remove"));
    await removeSheet("yes");
    check("   Remove takes it off", (await page.$(".pp-image")) === null);
    const noPhoto = await waitForServer("P34 Edit", (p) => !p.image);
    check("server: no photo any more", noPhoto !== null && !noPhoto.image);

    // a sale on another phone, then Save: the stock is NOT put back (F3a-2)
    setServerStock("P34 Edit", 9);
    await page.fill(P("pf-price"), "7.25");
    await page.fill(P("pf-description"), "New desc");
    await page.waitForTimeout(250);

    // 1280: Save under the card, Delete on the same line
    const saveTop = await page.$eval(P("edit-save"), (el) => el.getBoundingClientRect().top);
    const cardBottom = await page.$eval(P("product-form"), (el) => el.getBoundingClientRect().bottom);
    check("1280: Save sits under the card", saveTop >= cardBottom);
    const deleteTop = await page.$eval(P("edit-delete"), (el) => el.getBoundingClientRect().top);
    check("1280: Delete product on the same line", Math.abs(deleteTop - saveTop) < 4);

    await page.click(P("edit-save"));
    const toast = await homeToast();
    check(`Home says "Saved changes to "P34 Edit" (SKU P34-ED)." (got "${toast}")`, toast === `Saved changes to "P34 Edit" (SKU P34-ED).`);
    const saved = await waitForServer("P34 Edit", (p) => p.price === "7.25");
    check("the change reached the server", saved !== null && saved.price === "7.25");
    if (saved !== null) {
      check(`description New desc (got "${saved.desc}")`, saved.desc === "New desc");
      check(`stock still 9, not put back to 4 (got ${saved.stock})`, saved.stock === 9);
      check(`switched-off Colour kept: Red (got "${saved.colour}")`, saved.colour === "Red");
      check(`Cost kept: 2.00 (got ${saved.cost})`, saved.cost === "2.00");
      check(`own pick list kept: DK (got ${saved.custom[yarn]})`, saved.custom[yarn] === "DK");
    }

    // 390: Save sticks to the bottom, no sideways scroll
    const phone = await openEdit(made.id, "P34 Edit", 390);
    check("390: the page opens", phone);
    const saveBottom = await page.$eval(P("edit-save"), (el) => el.getBoundingClientRect().bottom);
    check(`390: Save is on screen at the bottom before scrolling (bottom ${Math.round(saveBottom)} of 800)`, saveBottom <= 800 && saveBottom > 680);
    const wide = await page.evaluate(() => document.documentElement.scrollWidth);
    check(`390: no sideways scroll (${wide} px)`, wide <= 390);
    const saveHigh = await page.$eval(P("edit-save"), (el) => el.getBoundingClientRect().height);
    const deleteHigh = await page.$eval(P("edit-delete"), (el) => el.getBoundingClientRect().height);
    check(`390: Save and Delete each on one line (${Math.round(saveHigh)} / ${Math.round(deleteHigh)} px high)`, saveHigh < 56 && deleteHigh < 56);
    const deleteBelow = await page.$eval(P("edit-delete"), (el) => el.getBoundingClientRect().top);
    check("390: Delete waits at the end of the page (not in the bar)", deleteBelow > 800);

    // delete: the sheet, Cancel keeps it, Delete -> Home toast, gone from the server
    await openEdit(made.id, "P34 Edit");
    await page.click(P("edit-delete"));
    await page.waitForSelector(P("edit-delete-text"), { timeout: 3000 }).catch(() => {});
    const deleteWords = (await textOr(P("edit-delete-text"))).trim();
    check(`delete sheet: "This can't be undone." (got "${deleteWords}")`, deleteWords === "This can't be undone.");
    const sheetTitle = (await textOr(".ui-modal__title")).trim();
    check(`   titled "Delete P34 Edit?" (got "${sheetTitle}")`, sheetTitle === "Delete P34 Edit?");
    await page.click(P("edit-delete-cancel"));
    await page.waitForTimeout(500);
    check("   Cancel: still here", new URL(page.url()).pathname === `/edit-product/${made.id}`);
    await page.click(P("edit-delete"));
    await page.waitForSelector(P("edit-delete-yes"), { timeout: 3000 }).catch(() => {});
    await page.click(P("edit-delete-yes"));
    const deleted = await homeToast();
    check(`Home says "Deleted "P34 Edit"." (got "${deleted}")`, deleted === `Deleted "P34 Edit".`);
    let gone = serverProduct("P34 Edit");
    for (let attempt = 0; attempt < 30 && gone !== null; attempt++) {
      await page.waitForTimeout(2000);
      gone = serverProduct("P34 Edit");
    }
    check("gone from the server", gone === null);

    // an id nobody has
    await page.goto(`${APP_ORIGIN}/edit-product/987654321`);
    await page.waitForTimeout(1500);
    const missing = (await textOr(P("edit-not-found"))).trim();
    check(`unknown id: "Couldn't load that product." (got "${missing}")`, missing.startsWith("Couldn't load that product."));

    // for the offline parts: make sure the app has "P34 Offedit" in its cache
    check("P34 Offedit is ready for edit-offline", await openEdit(made.off, "P34 Offedit"));
  } catch (error) {
    cleanUp();
    throw error;
  }
  await finish();
}

// ── part "edit-offline": the dev server must be STOPPED ──
async function checkEditOffline() {
  const made = JSON.parse(fs.readFileSync(FIELDS_FILE, "utf-8"));
  const ready = await openEdit(made.off, "P34 Offedit");
  if (!ready) await stop("P34 Offedit doesn't open (run part \"edit\" first).", browser);
  await page.fill(P("pf-price"), "8");
  await page.setInputFiles(P("photo-input"), { name: "off.png", mimeType: "image/png", buffer: PNG_4x4 });
  await page.waitForTimeout(2000);
  check("offline: the picked photo shows", (await page.$(".pp-image")) !== null);
  await page.click(P("edit-save"));
  const toast = await homeToast();
  check(`offline: Home says "Saved changes to "P34 Offedit"..." (got "${toast}")`, toast.startsWith(`Saved changes to "P34 Offedit"`));
  await finish();
}

// ── part "edit-back": the server is running again ──
async function checkEditBack() {
  await page.goto(`${APP_ORIGIN}/home`);   // any page: the app notices it's back online and sends its outbox
  const saved = await waitForServer("P34 Offedit", (p) => p.price === "8.00" && p.image);
  check(`the offline price reached the server (got ${saved?.price})`, saved !== null && saved.price === "8.00");
  check("the offline photo reached the server", saved !== null && saved.image);
  cleanUp();
  await finish();
}


// ════════════ Step 6 parts (DATA-5: "change the other prices too?") ════════════


// Subcategory "P34 Keys" with 4 products, one more without a subcategory, and "P34 Solo" alone in its own subcategory
function makePriceProducts() {
  const code = PY_USER + `import json
from inventory.models import Product, SubCategory
Product.objects.filter(user=u, name__startswith="P34 ").delete()
SubCategory.objects.filter(user=u, name__startswith="P34 ").delete()
keys = SubCategory.objects.create(user=u, name="P34 Keys")
solo = SubCategory.objects.create(user=u, name="P34 Solo")
mini = Product.objects.create(user=u, name="P34 Mini", price="6.00", stock_quantity=4, subCategory=keys)
Product.objects.create(user=u, name="P34 Star", price="6.00", stock_quantity=8, description="Star desc", subCategory=keys)
Product.objects.create(user=u, name="P34 Heart", price="6.50", stock_quantity=2, subCategory=keys)
Product.objects.create(user=u, name="P34 Moon", price="5.00", stock_quantity=1, subCategory=keys)
Product.objects.create(user=u, name="P34 Loose", price="6.00", stock_quantity=3)
s = Product.objects.create(user=u, name="P34 Solo", price="3.00", stock_quantity=3, subCategory=solo)
print(json.dumps({"mini": mini.id, "solo": s.id}))`;
  const made = JSON.parse(django(code));
  fs.writeFileSync(PRICES_FILE, JSON.stringify(made));
  return made;
}

function cleanPrices() {
  django(PY_USER + `from inventory.models import Product, SubCategory
Product.objects.filter(user=u, name__startswith="P34 ").delete()
SubCategory.objects.filter(user=u, name__startswith="P34 ").delete()
print("ok")`);
  if (fs.existsSync(PRICES_FILE)) fs.unlinkSync(PRICES_FILE);
}

// The prices the server has for the P34 Keys products, as "6.00, 6.00, 6.50, 5.00" (Mini, Star, Heart, Moon)
function keyPrices() {
  const prices = [];
  for (const name of KEYS) {
    const product = serverProduct(name);
    prices.push(product === null ? "gone" : product.price);
  }
  return prices.join(", ");
}

async function waitForPrices(wanted) {
  for (let attempt = 0; attempt < 45; attempt++) {
    if (keyPrices() === wanted) return wanted;
    await page.waitForTimeout(2000);
  }
  return keyPrices();
}

// Press Save and wait a moment: true if the price sheet opened
async function saveAndSeeSheet() {
  await page.click(P("edit-save"));
  try {
    await page.waitForSelector(P("price-sheet-text"), { timeout: 3000 });
    return true;
  } catch {
    return false;
  }
}

async function sheetRows() {
  return page.$$eval(P("price-sheet-row"), (rows) => rows.map((row) => row.textContent.replace(/\s+/g, " ").trim()));
}

// ── part "price-all" ──
async function checkPriceAll() {
  const made = makePriceProducts();
  try {
    // 1. Price not changed: no sheet, saved like before
    const ready = await openEdit(made.mini, "P34 Mini");
    check("/edit-product shows P34 Mini", ready);
    if (!ready) return await finish();
    await page.fill(P("pf-description"), "Mini desc");
    check("price not changed: no sheet", !(await saveAndSeeSheet()));
    const plain = await homeToast();
    check(`   saved as before (got "${plain}")`, plain === `Saved changes to "P34 Mini".`);

    // 2. Alone in its subcategory: no sheet
    await openEdit(made.solo, "P34 Solo");
    await page.fill(P("pf-price"), "4");
    check("alone in its subcategory: no sheet", !(await saveAndSeeSheet()));
    const solo = await homeToast();
    check(`   saved as before (got "${solo}")`, solo.startsWith(`Saved changes to "P34 Solo"`));

    // 3. New price $6.50: the sheet lists only Star and Moon (Heart is already $6.50)
    await openEdit(made.mini, "P34 Mini");
    await page.fill(P("pf-price"), "6.50");
    const asked = await saveAndSeeSheet();
    check("new price + others in P34 Keys: the sheet opens", asked);
    if (!asked) return await finish();
    const title = (await textOr(".ui-modal__title")).trim();
    check(`   title "Change the other prices too?" (got "${title}")`, title === "Change the other prices too?");
    const text = (await textOr(P("price-sheet-text"))).trim();
    check(`   text (got "${text}")`, text === "P34 Keys has 2 other products. Set them all to $6.50?");
    const rows = await sheetRows();
    check(`   rows: Star and Moon, old price then new (got ${rows.join(" | ")})`,
      rows.length === 2 && rows[0].includes("P34 Star") && rows[0].includes("$6.00") && rows[0].includes("$6.50")
      && rows[1].includes("P34 Moon") && rows[1].includes("$5.00"));
    const allLabel = (await textOr(P("price-sheet-all"))).trim();
    check(`   coral button "Change all 3" (got "${allLabel}")`, allLabel === "Change all 3");
    check("   it's the primary button", (await page.$(`${P("price-sheet-all")}.ui-button--primary, ${P("price-sheet-all")} .ui-button--primary`)) !== null
      || (await page.$eval(P("price-sheet-all"), (el) => el.className)).includes("primary"));

    // 4. Escape = cancel: still here, nothing saved
    await page.keyboard.press("Escape");
    await page.waitForTimeout(800);
    check("Escape closes the sheet", (await page.$(P("price-sheet-text"))) === null);
    check("   still on the edit page, price still typed", new URL(page.url()).pathname === `/edit-product/${made.mini}`
      && Number(await page.inputValue(P("pf-price"))) === 6.5);
    await page.waitForTimeout(3000);
    check(`   nothing saved (got ${keyPrices()})`, keyPrices() === "6.00, 6.00, 6.50, 5.00");

    // 5. "Only this one": Mini alone
    await saveAndSeeSheet();
    await page.click(P("price-sheet-only"));
    const only = await homeToast();
    check(`"Only this one": the normal toast (got "${only}")`, only === `Saved changes to "P34 Mini".`);
    const afterOnly = await waitForPrices("6.50, 6.00, 6.50, 5.00");
    check(`   only Mini changed (got ${afterOnly})`, afterOnly === "6.50, 6.00, 6.50, 5.00");

    // 6. "Change all" to $7: all four, nothing else on the others (a sale on another phone isn't undone)
    const loaded = await openEdit(made.mini, "P34 Mini", 1280, async () => Number(await page.inputValue(P("pf-price"))) === 6.5);
    check("P34 Mini opens again with $6.50", loaded);
    await page.fill(P("pf-price"), "7");
    await saveAndSeeSheet();
    const allLabel2 = (await textOr(P("price-sheet-all"))).trim();
    check(`   now 3 others: "Change all 4" (got "${allLabel2}")`, allLabel2 === "Change all 4");
    setServerStock("P34 Star", 20);
    await page.click(P("price-sheet-all"));
    const all = await homeToast();
    check(`"Change all": Home says "Saved 4 products at $7.00." (got "${all}")`, all === "Saved 4 products at $7.00.");
    const afterAll = await waitForPrices("7.00, 7.00, 7.00, 7.00");
    check(`   every P34 Keys price is $7.00 on the server (got ${afterAll})`, afterAll === "7.00, 7.00, 7.00, 7.00");
    const star = serverProduct("P34 Star");
    check(`   Star's stock 20 kept (got ${star?.stock})`, star !== null && star.stock === 20);
    check(`   Star's description kept (got "${star?.desc}")`, star !== null && star.desc === "Star desc");
    check(`   Star still in P34 Keys (got ${star?.sub})`, star !== null && star.sub === "P34 Keys");
    const loose = serverProduct("P34 Loose");
    check(`   P34 Loose (no subcategory) untouched (got ${loose?.price})`, loose !== null && loose.price === "6.00");

    // 7. Phones: the sheet fits, no sideways scroll; Escape again
    const phone = await openEdit(made.mini, "P34 Mini", 390, async () => Number(await page.inputValue(P("pf-price"))) === 7);
    check("390: P34 Mini opens with $7.00", phone);
    await page.fill(P("pf-price"), "8");
    check("390: the sheet opens", await saveAndSeeSheet());
    const wide = await page.evaluate(() => document.documentElement.scrollWidth);
    check(`390: no sideways scroll (${wide} px)`, wide <= 390);
    const buttonsHigh = await page.$eval(P("price-sheet-all"), (el) => el.getBoundingClientRect().height);
    check(`390: "Change all 4" on one line (${Math.round(buttonsHigh)} px high)`, buttonsHigh < 56);
    await page.keyboard.press("Escape");
    await page.waitForTimeout(800);

    // ready for the offline part: Mini open in the cache with $7
    check("P34 Mini is ready for price-all-offline", await openEdit(made.mini, "P34 Mini"));
  } catch (error) {
    cleanPrices();
    throw error;
  }
  await finish();
}

// ── part "price-all-offline": the dev server must be STOPPED ──
async function checkPriceAllOffline() {
  const made = JSON.parse(fs.readFileSync(PRICES_FILE, "utf-8"));
  const ready = await openEdit(made.mini, "P34 Mini");
  if (!ready) await stop("P34 Mini doesn't open (run part \"price-all\" first).", browser);
  await page.fill(P("pf-price"), "9");
  const asked = await saveAndSeeSheet();
  check("offline: the sheet opens (the others come from the phone's cache)", asked);
  if (asked) await page.click(P("price-sheet-all"));
  const toast = await homeToast();
  check(`offline: Home says "Saved 4 products at $9.00." (got "${toast}")`, toast === "Saved 4 products at $9.00.");
  await finish();
}

// ── part "price-all-back": the server is running again ──
async function checkPriceAllBack() {
  await page.goto(`${APP_ORIGIN}/home`);   // any page: the app notices it's back online and sends its outbox
  const prices = await waitForPrices("9.00, 9.00, 9.00, 9.00");
  check(`all four offline prices reached the server (got ${prices})`, prices === "9.00, 9.00, 9.00, 9.00");
  cleanPrices();
  await finish();
}
