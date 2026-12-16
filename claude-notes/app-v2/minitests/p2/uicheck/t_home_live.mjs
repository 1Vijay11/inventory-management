// Phase 3.3 (Home page) in the RUNNING app (Debug, Windows, port 9222), signed in as the dev account "Jayden", against the
// LOCAL dev server (test data only). One part per run:
//   node t_home_live.mjs page      Step 4: makes 5 throwaway "P33 ..." products (+ a "P33 Cat" category and a "P33 Group"
//                                  subcategory) straight in the dev database, then checks the new Home: cards, search (flat
//                                  matches), every filter in the Windows bar and in the phone's sheet + its count, the stat
//                                  card shortcut, sort by a header (still there after a reload), a row tap opens Edit but a +
//                                  tap doesn't, stock - / +, a group folding open, page size + Show more, "No matches".
//                                  Deletes the P33 data and puts the sort back at the end.
//   node t_home_live.mjs offline   Step 4: the dev server must be STOPPED. Stock + on a P33 product still works (saved on the
//                                  device) and is still there after a reload. Run "page-setup" first, "page-cleanup" after
//                                  the server is back (it also checks the change reached the server).
//   node t_home_live.mjs page-setup / page-cleanup   just make / delete the P33 data (for the offline run)
// The app window must not be minimised (a minimised window draws no frames, and every click waits for one).
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";
import { fileURLToPath } from "node:url";
import { execFileSync } from "node:child_process";

const APP_ORIGIN = "https://0.0.0.1";
const USERNAME = "Jayden";   // the dev account the Debug app is signed in as
const part = process.argv[2] || "";
const DJANGO_DIR = fileURLToPath(new URL("../../../../../Inventory_management_django_backend/", import.meta.url));

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

const parts = { page: checkPage, offline: checkOffline, "page-setup": setupOnly, "page-cleanup": cleanupOnly };
if (!parts[part]) await stop(`say which part to run: ${Object.keys(parts).join(", ")}`);

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}

// ── the dev database (test data only) ──
function django(code) {
  return execFileSync(`${DJANGO_DIR}venv/Scripts/python.exe`, ["manage.py", "shell", "-c", code], { cwd: DJANGO_DIR })
    .toString().trim().split("\n").pop();
}

// Makes the P33 products and prints their ids as JSON: {"Alpha": 12, ...}
// Alpha: low (own level 5, stock 5) · Beta: out · Gamma: discontinued · Delta + Echo in "P33 Group" (Echo low: own level 2)
// Delta's own level 1 keeps it out of "low" whatever the account's default is. Alpha + Delta are in "P33 Cat".
function makeTestData() {
  const code = `
import json
from django.contrib.auth.models import User
from django.utils import timezone
from inventory.models import Product, Category, SubCategory
u = User.objects.get(username=${JSON.stringify(USERNAME)})
Product.objects.filter(user=u, name__startswith="P33 ").delete()
Category.objects.filter(user=u, name="P33 Cat").delete()
SubCategory.objects.filter(user=u, name="P33 Group").delete()
cat = Category.objects.create(user=u, name="P33 Cat")
grp = SubCategory.objects.create(user=u, name="P33 Group")
def make(name, price, stock, level=None, disc=False, sub=None):
    return Product.objects.create(user=u, name=name, price=price, stock_quantity=stock, low_stock_level=level,
                                  discontinued=disc, subCategory=sub, created_at=timezone.now())
ids = {}
a = make("P33 Alpha", 10, 5, level=5); a.categories.add(cat); ids["Alpha"] = a.id
ids["Beta"] = make("P33 Beta", 20, 0).id
ids["Gamma"] = make("P33 Gamma", 30, 2, disc=True).id
d = make("P33 Delta", 4, 3, level=1, sub=grp); d.categories.add(cat); ids["Delta"] = d.id
ids["Echo"] = make("P33 Echo", 6, 1, level=2, sub=grp).id
print(json.dumps(ids))`;
  return JSON.parse(django(code));
}

function deleteTestData() {
  const code = `
from django.contrib.auth.models import User
from inventory.models import Product, Category, SubCategory
u = User.objects.get(username=${JSON.stringify(USERNAME)})
Product.objects.filter(user=u, name__startswith="P33 ").delete()
Category.objects.filter(user=u, name="P33 Cat").delete()
SubCategory.objects.filter(user=u, name="P33 Group").delete()
print("ok")`;
  return django(code);
}

function serverStock(id) {
  return Number(django(`from inventory.models import Product\nprint(Product.objects.get(id=${id}).stock_quantity)`));
}

// ── the app ──
let browser;
let page;
async function connect() {
  try {
    browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
  } catch {
    await stop("nothing answered on port 9222. Is the Debug app running?");
  }
  const contexts = browser.contexts();
  if (contexts.length === 0 || contexts[0].pages().length === 0) await stop("connected, but there's no page open yet.", browser);
  page = contexts[0].pages()[0];
  if (new URL(page.url()).origin !== APP_ORIGIN) await stop(`port 9222 is not the app (it shows ${page.url()}).`, browser);
}

const sel = (testName) => `[data-test="${testName}"]`;

async function openHome() {
  await page.goto(`${APP_ORIGIN}/home`);
  await page.waitForSelector(".home-title", { timeout: 15000 });
  await page.waitForTimeout(1200);
}

async function search(text) {
  await page.fill(sel("home-search"), text);
  await page.waitForTimeout(400);
}

// The table's lines as text: "Alpha", ">Delta" (a product under its open group), "[P33 Group]" (a group row)
async function rows() {
  return await page.$$eval(".home-table tbody tr", (trs) => trs.map((tr) => {
    const name = tr.querySelector("td").innerText.replace(/\s+/g, " ").trim().replace(/^P33 /, "");
    const kind = tr.getAttribute("data-kind");
    if (kind === "group") return `[${name.replace(/ \d+ items?$/, "")}]`;
    if (kind === "child") return `>${name}`;
    return name;
  }));
}
const rowText = async () => (await rows()).join(", ");

// What a stat card shows (innerText: only the value the CSS shows at this width)
const cardValue = (key) => page.innerText(`${sel("card-" + key)} .ui-stat-card__value`).then((t) => t.trim());

async function tap(testName) {
  await page.click(sel(testName));
  await page.waitForTimeout(350);
}

// Brings the P33 products onto the device: the page reads the cache first and refreshes in the background
async function waitForTestProducts() {
  for (let attempt = 0; attempt < 10; attempt++) {
    await openHome();
    await search("P33");
    if ((await rows()).length >= 4) return true;
    await page.waitForTimeout(2000);
  }
  return false;
}

// Every filter off, search empty (they're memory only, so this just tidies up between checks)
async function clearEverything() {
  await page.setViewportSize({ width: 1280, height: 900 });
  await search("");
  for (const chip of ["bar-only-low", "bar-only-out", "bar-only-disc"]) {
    if ((await page.getAttribute(sel(chip), "aria-pressed")) === "true") await tap(chip);
  }
  await page.fill(sel("bar-price-min"), "");
  await page.fill(sel("bar-price-max"), "");
  await page.waitForTimeout(300);
}

// Settings' page size box (this device's layout): it saves when you leave the box
async function setPageSize(size) {
  await page.goto(`${APP_ORIGIN}/settings`);
  await page.waitForSelector(sel("layout-page-size"), { timeout: 15000 });
  await page.waitForTimeout(800);
  await page.fill(sel("layout-page-size"), size);
  await page.press(sel("layout-page-size"), "Tab");
  await page.waitForTimeout(1200);
}

async function sortHeader(title) {
  await page.click(`.ui-table__sort:has-text("${title}")`);
  await page.waitForTimeout(500);
}
const ariaSort = (title) => page.$eval(`th:has(.ui-table__sort:has-text("${title}"))`, (th) => th.getAttribute("aria-sort"));

// ═══════════════════════════════════════════════════════════════
async function checkPage() {
  await connect();
  await page.setViewportSize({ width: 1280, height: 900 });
  await openHome();
  await clearEverything();
  const outBefore = Number(await cardValue("out_of_stock"));
  const lowBefore = Number(await cardValue("low_stock"));

  const ids = makeTestData();
  check("dev database: 5 P33 products made", Object.keys(ids).length === 5);
  check("the P33 products reach the app (background refresh)", await waitForTestProducts());

  // ── search: matches flat, discontinued hidden (Show discontinued is off on this layout) ──
  check(`search "P33" -> matches flat, no group row, Gamma (discontinued) hidden [${await rowText()}]`,
    (await rowText()) === "Alpha, Beta, Delta, Echo");
  // ── cards: totals follow the search, status counts count everything ──
  check(`Stock value card follows the search -> $68.00 [${await cardValue("total_value")}]`, (await cardValue("total_value")) === "$68.00");
  check(`Out of stock card counts everything: +1 (Beta) [${outBefore} -> ${await cardValue("out_of_stock")}]`,
    Number(await cardValue("out_of_stock")) === outBefore + 1);
  check(`Low stock card counts everything: +2 (Alpha, Echo) [${lowBefore} -> ${await cardValue("low_stock")}]`,
    Number(await cardValue("low_stock")) === lowBefore + 2);
  await search("P33 Group");
  check(`searching a group's name finds its products, flat [${await rowText()}]`, (await rowText()) === "Delta, Echo");

  // ── the Windows bar ──
  await search("P33");
  check("Windows: the bar shows, the Filters button doesn't", await page.isVisible(sel("home-bar")) && !(await page.isVisible(sel("home-filters"))));
  await tap("bar-only-low");
  check(`Only low stock -> Alpha, Echo [${await rowText()}]`, (await rowText()) === "Alpha, Echo");
  await tap("bar-only-out");
  check(`+ only out of stock -> low OR out [${await rowText()}]`, (await rowText()) === "Alpha, Beta, Echo");
  await tap("bar-only-low");
  await tap("bar-only-out");
  await tap("bar-only-disc");
  check(`Only discontinued shows Gamma even with Show discontinued off [${await rowText()}]`, (await rowText()) === "Gamma");
  await tap("bar-only-disc");
  await page.fill(sel("bar-price-min"), "5");
  await page.fill(sel("bar-price-max"), "15");
  await page.waitForTimeout(400);
  check(`price 5 to 15 -> Alpha, Echo [${await rowText()}]`, (await rowText()) === "Alpha, Echo");
  await page.fill(sel("bar-price-min"), "20");
  await page.fill(sel("bar-price-max"), "10");
  await page.waitForTimeout(400);
  check("min over max -> No matches + the line that says why",
    (await page.isVisible(sel("home-no-matches"))) && (await page.isVisible(sel("bar-price-problem"))));
  await page.fill(sel("bar-price-min"), "abc");
  await page.waitForTimeout(400);
  const priceError = await page.$eval(sel("bar-price-min"), (input) => input.closest(".ui-field").innerText);
  check(`a price box with letters says what to type [${priceError.replace(/\s+/g, " ")}]`, priceError.includes("Type a price"));
  await page.fill(sel("bar-price-min"), "");
  await page.fill(sel("bar-price-max"), "");
  await page.waitForTimeout(400);

  // categories drop-down: pick "P33 Cat", Apply
  await page.click(sel("bar-categories"));
  await page.waitForTimeout(400);
  await page.click(`.ui-multi__row:has-text("P33 Cat")`);
  await page.click(`.ui-multi__apply button`);
  await page.waitForTimeout(500);
  check(`category "P33 Cat" -> Alpha, Delta [${await rowText()}]`, (await rowText()) === "Alpha, Delta");

  // ── a group folds open (not searching: the category filter keeps the group as a group) ──
  await search("");
  const groupRow = `${sel("group-row")}:has-text("P33 Group")`;
  check(`not searching: the group shows as one row, shut [${await rowText()}]`, (await rowText()) === "Alpha, [Group]");
  await page.click(`${groupRow} td:nth-child(3)`);
  await page.waitForTimeout(500);
  check(`a tap on the group row folds it open [${await rowText()}]`, (await rowText()) === "Alpha, [Group], >Delta");
  check("its button says it's open (aria-expanded)", (await page.getAttribute(`${groupRow} .home-name`, "aria-expanded")) === "true");
  await page.click(`${groupRow} .home-name`);
  await page.waitForTimeout(400);
  check(`its name button folds it shut [${await rowText()}]`, (await rowText()) === "Alpha, [Group]");
  // take the category back off
  await page.click(sel("bar-categories"));
  await page.waitForTimeout(400);
  await page.click(`.ui-multi__actions button:has-text("Clear")`);
  await page.click(`.ui-multi__apply button`);
  await page.waitForTimeout(500);

  // ── the stat card shortcut (Q-H3) ──
  await search("P33");
  await tap("card-low_stock");
  check(`tapping the Low stock card = only low stock [${await rowText()}]`,
    (await rowText()) === "Alpha, Echo" && (await page.getAttribute(sel("card-low_stock"), "aria-pressed")) === "true");
  check("   and the bar's Low stock chip shows it", (await page.getAttribute(sel("bar-only-low"), "aria-pressed")) === "true");
  await tap("card-low_stock");
  check(`tapping it again turns it off [${await rowText()}]`, (await rowText()) === "Alpha, Beta, Delta, Echo");

  // ── stock - / + : a tap changes the number only, never opens the row ──
  const alphaRow = `tr[data-id="${ids.Alpha}"]`;
  await page.click(`${alphaRow} .ui-stepper__plus`);
  await page.waitForTimeout(600);
  check(`+ on Alpha -> 6, still on Home [${await page.innerText(`${alphaRow} .ui-stepper__value`)}]`,
    (await page.innerText(`${alphaRow} .ui-stepper__value`)) === "6" && new URL(page.url()).pathname === "/home");
  check(`   and the Stock value card follows -> $78.00 [${await cardValue("total_value")}]`, (await cardValue("total_value")) === "$78.00");
  await page.click(`${alphaRow} .ui-stepper__minus`);
  await page.waitForTimeout(600);
  check("- on Alpha -> 5 again", (await page.innerText(`${alphaRow} .ui-stepper__value`)) === "5");
  const betaMinusOff = await page.isDisabled(`tr[data-id="${ids.Beta}"] .ui-stepper__minus`);
  check("Beta has 0: its - is off (stock can't go below 0)", betaMinusOff);
  check("Alpha's number is amber (low), Beta's red (out)",
    (await page.getAttribute(`${alphaRow} .ui-stepper__value`, "class")).includes("is-low")
      && (await page.getAttribute(`tr[data-id="${ids.Beta}"] .ui-stepper__value`, "class")).includes("is-out"));

  // ── sort by a header, still there after a reload ──
  await sortHeader("Price");
  check(`Price header: cheapest first [${await rowText()}]`, (await rowText()) === "Delta, Echo, Alpha, Beta");
  await sortHeader("Price");
  check(`same header again flips it [${await rowText()}]`, (await rowText()) === "Beta, Alpha, Delta, Echo");
  await openHome();
  await search("P33");
  check(`after a reload: still price, dearest first [${await ariaSort("Price")}; ${await rowText()}]`,
    (await ariaSort("Price")) === "descending" && (await rowText()) === "Beta, Alpha, Delta, Echo");
  await sortHeader("Name");
  check("sorted by name again (put back)", (await ariaSort("Name")) === "ascending");

  // ── a row tap opens Edit product ──
  await page.click(`${alphaRow} td.is-end >> nth=0`);
  await page.waitForTimeout(1200);
  check(`a tap on Alpha's price cell opens its Edit page [${new URL(page.url()).pathname}]`,
    new URL(page.url()).pathname === `/edit-product/${ids.Alpha}`);
  await openHome();
  await search("P33");
  await page.click(`${alphaRow} ${sel("product-name")}`);
  await page.waitForTimeout(1200);
  check("its name (a real button) opens it too", new URL(page.url()).pathname === `/edit-product/${ids.Alpha}`);
  await openHome();

  // ── no matches ──
  await search("zzqq nothing like this");
  check("a search with no matches -> No matches", await page.isVisible(sel("home-no-matches")));
  await page.click(`${sel("home-no-matches")} button`);
  await page.waitForTimeout(500);
  check("its button clears the search", (await page.inputValue(sel("home-search"))) === "" && (await rows()).length > 0);

  // ── page size + Show more: set 10 in Settings (this device's layout), then put 100 back ──
  await setPageSize("10");
  await openHome();
  const topRows = await page.$$eval(".home-table tbody tr:not([data-kind=child])", (trs) => trs.length);
  check(`page size 10 (from Settings): 10 rows shown first [${topRows}]`, topRows === 10);
  check(`   and a "Show 10 more" button [${await page.innerText(sel("home-show-more")).catch(() => "none")}]`,
    (await page.innerText(sel("home-show-more")).catch(() => "")) === "Show 10 more");
  await tap("home-show-more");
  const afterMore = await page.$$eval(".home-table tbody tr:not([data-kind=child])", (trs) => trs.length);
  check(`Show more shows 10 more [${afterMore}]`, afterMore === 20);
  await search("P33");
  check("searching looks at every product, not just the shown page", (await rowText()) === "Alpha, Beta, Delta, Echo");
  await search("");
  await setPageSize("100");
  await openHome();

  // ── the phone: search + Filters button + sheet ──
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  await search("P33");
  check("phone: the Filters button shows, the bar doesn't", await page.isVisible(sel("home-filters")) && !(await page.isVisible(sel("home-bar"))));
  check(`phone: money cards in whole dollars [${await cardValue("total_value")}]`, (await cardValue("total_value")) === "$68");
  await search("");
  const cutCards = await page.$$eval(".home-cards .ui-stat-card__value", (values) =>
    values.filter((v) => v.scrollWidth > v.clientWidth + 1).map((v) => v.innerText));
  check(`phone, no search: no card value is cut off with "…" [${cutCards.join(" / ") || "none"}]`, cutCards.length === 0);
  await search("P33");
  await tap("home-filters");
  await page.waitForTimeout(300);
  check("the filter sheet opens", await page.isVisible(sel("filter-sheet")));
  const sheetSideways = await page.$eval(".ui-modal__body", (body) => body.scrollWidth - body.clientWidth);
  check(`the sheet never scrolls sideways (a long category name ends in "…") [${sheetSideways} px too wide]`, sheetSideways <= 0);
  await tap("sheet-only-low");
  check(`a chip in the sheet filters at once (no Apply) [${await rowText()}]`, (await rowText()) === "Alpha, Echo");
  await tap("sheet-done");
  await page.waitForTimeout(300);
  check(`Done closes it; the button counts 1 filter [${await page.innerText(sel("home-filter-count")).catch(() => "none")}]`,
    !(await page.isVisible(sel("filter-sheet"))) && (await page.innerText(sel("home-filter-count"))) === "1");
  await tap("home-filters");
  await tap("sheet-clear");
  check(`Clear all: everything back, no count [${await rowText()}]`,
    (await rowText()) === "Alpha, Beta, Delta, Echo" && !(await page.isVisible(sel("home-filter-count"))));
  await page.keyboard.press("Escape");
  await page.waitForTimeout(400);

  // tidy up: back to Windows size, no search
  await page.setViewportSize({ width: 1280, height: 900 });
  await search("");
  deleteTestData();
}

// ═══════════════════════════════════════════════════════════════
async function checkOffline() {
  await connect();
  await page.setViewportSize({ width: 1280, height: 900 });
  const ids = JSON.parse(django(`
import json
from django.contrib.auth.models import User
from inventory.models import Product
u = User.objects.get(username=${JSON.stringify(USERNAME)})
print(json.dumps({"Alpha": Product.objects.get(user=u, name="P33 Alpha").id}))`));
  await openHome();
  await search("P33 Alpha");
  const alphaRow = `tr[data-id="${ids.Alpha}"]`;
  const before = Number(await page.innerText(`${alphaRow} .ui-stepper__value`));
  await page.click(`${alphaRow} .ui-stepper__plus`);
  await page.waitForTimeout(800);
  check(`offline: + still works [${before} -> ${await page.innerText(`${alphaRow} .ui-stepper__value`)}]`,
    Number(await page.innerText(`${alphaRow} .ui-stepper__value`)) === before + 1);
  const toasts = await page.$$eval(".ui-toast__text", (t) => t.map((x) => x.textContent.trim()));
  check(`   no "not saved" toast [${toasts.join(" / ")}]`, !toasts.some((t) => t.includes("wasn't saved")));
  await openHome();
  await search("P33 Alpha");
  check("   still there after a reload (saved on the device)", Number(await page.innerText(`${alphaRow} .ui-stepper__value`)) === before + 1);
  await search("");
}

async function setupOnly() {
  const ids = makeTestData();
  console.log(JSON.stringify(ids));
  await connect();
  check("the P33 products reach the app", await waitForTestProducts());
  await search("");
}

async function cleanupOnly() {
  // the offline + went to the server once it was back (the outbox sends it within ~40 s)
  const id = Number(django(`from django.contrib.auth.models import User\nfrom inventory.models import Product\nu = User.objects.get(username=${JSON.stringify(USERNAME)})\nprint(Product.objects.get(user=u, name="P33 Alpha").id)`));
  let stock = serverStock(id);
  for (let attempt = 0; attempt < 12 && stock !== 6; attempt++) {
    await new Promise((r) => setTimeout(r, 5000));
    stock = serverStock(id);
  }
  check(`the offline + reached the server once it was back (Alpha 5 -> ${stock})`, stock === 6);
  deleteTestData();
}

try {
  await parts[part]();
} catch (error) {
  console.log(`FAIL the check stopped: ${String(error).split("\n")[0]}`);
  total++;
  try { deleteTestData(); } catch { /* best effort */ }
  if (part === "page") {
    try { await setPageSize("100"); } catch { /* best effort: put the page size back */ }
  }
}
console.log(`\n${passed}/${total} passed`);
if (browser) await browser.close();
process.exit(passed === total ? 0 : 1);
