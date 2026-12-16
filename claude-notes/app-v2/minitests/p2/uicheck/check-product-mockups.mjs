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

// 3b. the Categories dropdown opens and a tick sticks
await addWin.locator(".select.multi .box").click();
await addWin.locator('.select.multi .opt[data-v="Gifts"]').click();
check((await addWin.locator(".pills .pill").count()) === 1, "Categories dropdown: picking Gifts adds a pill");
await addWin.locator(".page-title").click();
check((await addWin.locator(".select.open").count()) === 0, "a click outside closes the dropdown");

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

// 4. screenshots, light then dark
await page.screenshot({ path: "shots/p3-4-mockup-light.png", fullPage: true });
await page.locator("#themeBtn").click();
await page.waitForTimeout(250);
await page.screenshot({ path: "shots/p3-4-mockup-dark.png", fullPage: true });

check(errors.length === 0, "still no script errors after the clicks");
await browser.close();
console.log(`\n${passed} passed, ${failed} failed`);
process.exit(failed === 0 ? 0 : 1);
