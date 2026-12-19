// P3-4 Step 0: checks the Add / Edit Product mockup page (claude-notes/app-v2/design/product-form-mockups.html).
//   1. no script errors, no emoji, no spinners
//   2. nothing inside a phone frame is wider than the frame (no sideways scroll on a 390 px phone)
//   3. taps through: Add with empty boxes shows 3 errors, a dropdown opens and ticks, the Categories tab shows 1 row per line on
//      the phone and 2 on Windows, the ✓ appears only after a rename, delete opens a sheet, Edit + new price opens the DATA-5
//      sheet listing the 3 other products, Edit with the same price doesn't
//   4. screenshots (light + dark) into shots/
// Run from this folder:  node check-product-mockups.mjs      (uses the Edge already on Windows; nothing is downloaded)

import { chromium } from "playwright-core";
import { fileURLToPath, pathToFileURL } from "node:url";
import { findEmoji, findSpinners } from "./checks.mjs";

const pagePath = fileURLToPath(new URL("../../../design/product-form-mockups.html", import.meta.url));
let passed = 0;
let failed = 0;

function check(ok, what) {
  if (ok) { passed++; console.log("  PASS " + what); }
  else { failed++; console.log("  FAIL " + what); }
}

const browser = await chromium.launch({ channel: "msedge" });
const page = await browser.newPage({ viewport: { width: 1500, height: 1000 } });
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
await page.goto(pathToFileURL(pagePath).href);

// 1. basics
check(errors.length === 0, "no script errors" + (errors.length ? ": " + errors.join(" | ") : ""));
check((await page.evaluate(findEmoji)).length === 0, "no emoji");
check((await page.evaluate(findSpinners)).length === 0, "no spinners");

// 2. nothing wider than a phone frame (each phone's scroll box)
const tooWide = await page.evaluate(() => {
  const found = [];
  document.querySelectorAll(".device.phone .scroll").forEach((box) => {
    if (box.scrollWidth > box.clientWidth + 1) found.push(box.parentNode.dataset.screen);
  });
  return found;
});
check(tooWide.length === 0, "phone frames: no sideways scroll" + (tooWide.length ? " (" + tooWide.join(", ") + ")" : ""));

const addPhone = page.locator('.device.phone[data-screen="add"]');
const addWin = page.locator('.device.win[data-screen="add"]');
const namesPhone = page.locator('.device.phone[data-screen="names"]');
const namesWin = page.locator('.device.win[data-screen="names"]');
const editPhone = page.locator('.device.phone[data-screen="edit"]');
const editWin = page.locator('.device.win[data-screen="edit"]');

// 3a. Add with empty boxes = 3 errors
await addPhone.locator('[data-act="add"]').click();
check((await addPhone.locator(".errtext").count()) === 3, "Add (phone) with empty boxes shows 3 errors");

// 3b. round 2 (user, 2026-12-16): categories are the old tick pills; a tap ticks one
const gifts = addWin.locator(".chip", { hasText: "Gifts" });
await gifts.click();
check(await gifts.evaluate((c) => c.classList.contains("on")), "Categories: tapping the Gifts pill ticks it");
await addWin.locator(".select .box").first().click();
check((await addWin.locator(".select.open").count()) === 1, "Subcategory dropdown opens");
await addWin.locator(".page-title").click();
check((await addWin.locator(".select.open").count()) === 0, "a click outside closes the dropdown");

// 3b2. the order: Add = details, more fields, photo & description, patterns; Edit = photo & description first
async function headings(device) { return device.evaluate((d) => Array.from(d.querySelectorAll(".sec-h")).map((h) => h.textContent.trim())); }
const addOrder = (await headings(addWin)).join(" / ");
check(addOrder === "Product details / More fields / Photo & description / Pattern files (optional)", "Add order: " + addOrder);
const editOrder = (await headings(editWin)).join(" / ");
check(editOrder === "Photo & description / Add pattern / Product details / More fields", "Edit order: " + editOrder);
check((await addWin.locator(".grid2").first().evaluate((g) => getComputedStyle(g).gridTemplateColumns.split(" ").length)) === 2,
  "Windows: at most 2 boxes in a row");
check(await addWin.evaluate((d) => { const n = d.querySelector('[data-name="name"]'); const sku = n.nextElementSibling;
  return sku && sku.querySelector("label").textContent === "SKU" && n.getBoundingClientRect().top === sku.getBoundingClientRect().top; }),
  "SKU sits next to Product name");

check(await addWin.evaluate((d) => { const price = d.querySelector('[data-name="price"]'); const qty = d.querySelector('[data-name="stock"]');
  return price.getBoundingClientRect().top === qty.getBoundingClientRect().top; }), "Windows: Price and Quantity share a row");
check(await addWin.evaluate((d) => { const boxes = Array.from(d.querySelectorAll(".pcard .grid2 > .field, .pcard .grid2 > .pair > .field"));
  const perRow = {}; for (const b of boxes) { const t = Math.round(b.getBoundingClientRect().top); perRow[t] = (perRow[t] || 0) + 1; }
  return Object.values(perRow).every((n) => n <= 2); }), "Windows: never more than 2 boxes on one line");

// 3b3. no photo buttons: the photo is the button; on Windows "Change photo" shows on hover
check((await page.locator(".device .btn", { hasText: /photo/i }).count()) === 0, "no Add / Change photo buttons anywhere");
const editPhoto = editWin.locator(".pframe");
check((await editPhoto.locator(".over").evaluate((o) => getComputedStyle(o).opacity)) === "0", "Edit (Windows): Change photo hidden before hover");
await editPhoto.hover();
await page.waitForTimeout(250);
check((await editPhoto.locator(".over").evaluate((o) => getComputedStyle(o).opacity)) === "1", "Edit (Windows): Change photo shows on hover");
check(await editPhone.locator(".pbadge").isVisible(), "Edit (phone): the camera badge shows (no hover on phones)");

// 3c. Categories tab: 1 per row on the phone, 2 on Windows
async function rowsPerLine(device) {
  return device.evaluate((dev) => {
    const tops = Array.from(dev.querySelectorAll(".nrow")).slice(0, 2).map((r) => r.getBoundingClientRect().top);
    return tops[0] === tops[1] ? 2 : 1;
  });
}
check((await rowsPerLine(namesPhone)) === 1, "Categories tab (phone): 1 per row");
check((await rowsPerLine(namesWin)) === 2, "Categories tab (Windows): 2 per row");

// 3d. the ✓ appears only after a rename
const firstRow = namesPhone.locator(".nrow").first();
check(await firstRow.locator(".save").isHidden(), "✓ hidden before a change");
await firstRow.locator(".box").fill("Plushies & toys");
check(await firstRow.locator(".save").isVisible(), "✓ shows after a rename");

// 3e. delete asks first
await namesPhone.locator("[data-del]").nth(1).click();
check(await namesPhone.evaluate((d) => d.classList.contains("sheet-open")), "Delete category opens a sheet");
await page.waitForTimeout(350);
await page.screenshot({ path: "shots/p3-4-mockup-delete-sheet.png", clip: await namesPhone.boundingBox() });
await namesPhone.locator(".sheet [data-close]").first().click();

// 3f. Edit, same price = no question; new price = the DATA-5 sheet with the 3 others
await editWin.locator('[data-act="save"]').click();
check(!(await editWin.evaluate((d) => d.classList.contains("sheet-open"))), "Edit Save with the same price asks nothing");
await editPhone.locator('[data-key="price"]').fill("7");
await editPhone.locator('[data-act="save"]').click();
check(await editPhone.evaluate((d) => d.classList.contains("sheet-open")), "Edit Save with a new price opens the DATA-5 sheet");
check((await editPhone.locator(".sheet .list > div").count()) === 3, "the sheet lists the 3 other products");
check((await editPhone.locator(".sheet").innerText()).includes("$7.00"), "the sheet shows the new price $7.00");
await page.waitForTimeout(350);
await page.screenshot({ path: "shots/p3-4-mockup-price-sheet.png", clip: await editPhone.boundingBox() });

// 3g. switched off in Settings = gone: SKU off → Name takes the row; categories off → no tab, no pills
await page.locator('[data-flag="sku"]').click();
check((await addWin.locator('.field label', { hasText: /^SKU$/ }).count()) === 0, "SKU off: no SKU box");
check(await addWin.evaluate((d) => { const n = d.querySelector('[data-name="name"]'); return getComputedStyle(n).gridColumnStart === "1" && getComputedStyle(n).gridColumnEnd === "-1"; }),
  "SKU off: Product name takes the whole row");
await page.locator('[data-flag="categories"]').click();
check((await addWin.locator('.tab', { hasText: /^Categories$/ }).count()) === 0, "Categories off: no Categories tab");
check((await addWin.locator(".chips").count()) === 0, "Categories off: no Categories pills");
check((await namesWin.locator('.tab.on', { hasText: "Subcategories" }).count()) === 1, "Categories off: the names frame shows Subcategories");
await page.locator('[data-flag="subcategories"]').click();
check((await addWin.locator(".tabs").count()) === 0, "both off: no tab strip at all");
check((await addWin.locator('.field', { hasText: "Subcategory" }).count()) === 0, "Subcategories off: no Subcategory box");
for (const flag of ["sku", "categories", "subcategories"]) await page.locator(`[data-flag="${flag}"]`).click();   // back on for the screenshots
await page.evaluate(() => document.querySelectorAll(".device .scroll").forEach((b) => (b.scrollTop = 0)));

// 4. screenshots, light then dark
await page.screenshot({ path: "shots/p3-4-mockup-light.png", fullPage: true });
await page.locator("#themeBtn").click();
await page.waitForTimeout(250);
await page.screenshot({ path: "shots/p3-4-mockup-dark.png", fullPage: true });

check(errors.length === 0, "still no script errors after the clicks");
await browser.close();
console.log(`\n${passed} passed, ${failed} failed`);
process.exit(failed === 0 ? 0 : 1);
