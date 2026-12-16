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
//   Later parts (Steps 4-6): "names", "edit", "price-all".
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

const PARTS = ["design", "add", "add-offline", "add-back", "tabs"];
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

// A tiny real PNG (4 x 4 coral pixels), so the photo box can be filled without a file on disk
const PNG_4x4 = Buffer.from(
  "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAEklEQVR4nGP48amHAQkzEMcHAJ0nGoGzdZDKAAAAAElFTkSuQmCC",
  "base64");

async function startFresh(width) {
  await page.setViewportSize({ width, height: 900 });
  await page.goto(`${APP_ORIGIN}/design`);
  await page.waitForTimeout(1500);
  if (new URL(page.url()).pathname !== "/design") await stop(`the app showed ${new URL(page.url()).pathname}, not /design.`, browser);
  await page.click('[data-test="mode-light"]');
  await page.waitForTimeout(400);
}

// Step 3 parts test the real page: their code is at the end of this file
if (part === "add") await checkAdd();
if (part === "add-offline") await checkAddOffline();
if (part === "add-back") await checkAddBack();
if (part === "tabs") await checkTabs();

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
// Not written yet (the chat ran out of usage 2026-12-16): each stops with "CANNOT CHECK" until it is.
async function checkAdd() { await stop('part "add" is not written yet (Step 3, see the plan).', browser); }
async function checkAddOffline() { await stop('part "add-offline" is not written yet (Step 3).', browser); }
async function checkAddBack() { await stop('part "add-back" is not written yet (Step 3).', browser); }
async function checkTabs() { await stop('part "tabs" is not written yet (Step 3).', browser); }
