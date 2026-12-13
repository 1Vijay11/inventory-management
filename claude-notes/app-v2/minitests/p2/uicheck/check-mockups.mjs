// Phase 2 Task 3, Step 2: checks the design-direction mockup page (claude-notes/app-v2/design/direction-mockups.html).
//   1. contrast: every text colour pair in the theme, light and dark, is at least 4.5:1;
//      the focus ring and the subcategory chevron at least 3:1 (text-box outlines are soft by design: see the skill)
//   2. opened in Edge at 390 px and 1280 px: no sideways page scroll, no emoji, no spinners (the same checks as uicheck)
//   3. at 390 px: taps through everything (sort headers, row opens the product, + and - don't, subcategory folds, menus, sheet, fields)
// Run from this folder:  node check-mockups.mjs      (uses the Edge already on Windows; nothing is downloaded)

import { chromium } from "playwright-core";
import { readFileSync } from "node:fs";
import { fileURLToPath, pathToFileURL } from "node:url";
import { findSidewaysScroll, findEmoji, findSpinners } from "./checks.mjs";

const pagePath = fileURLToPath(new URL("../../../design/direction-mockups.html", import.meta.url));
const html = readFileSync(pagePath, "utf8");

// The theme table sits between /*THEMES*/ and /*END*/ in the page, written as JSON so this script can read it.
const tableText = html.split("/*THEMES*/const THEMES = ")[1].split("/*END*/")[0];
const THEMES = JSON.parse(tableText);

// WCAG contrast: relative luminance of each colour, then (lighter + 0.05) / (darker + 0.05)
function luminance(hex) {
  const parts = [1, 3, 5].map((at) => parseInt(hex.slice(at, at + 2), 16) / 255);
  const linear = parts.map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
}
function contrast(a, b) {
  const la = luminance(a);
  const lb = luminance(b);
  const lighter = Math.max(la, lb);
  const darker = Math.min(la, lb);
  return (lighter + 0.05) / (darker + 0.05);
}

// [text colour, background colour, minimum]
const pairs = [
  ["ink", "bg", 4.5], ["ink", "surface", 4.5], ["ink", "bar", 4.5], ["ink", "hover", 4.5],
  ["ink", "card-1", 4.5], ["ink", "card-2", 4.5], ["ink", "card-3", 4.5],
  ["ink", "sub", 4.5], ["ink", "sub-child", 4.5],
  ["ink-2", "bg", 4.5], ["ink-2", "surface", 4.5], ["ink-2", "bar", 4.5], ["ink-2", "hover", 4.5],
  ["ink-2", "card-1", 4.5], ["ink-2", "card-2", 4.5], ["ink-2", "card-3", 4.5],
  ["ink-2", "sub", 4.5], ["ink-2", "sub-child", 4.5], ["ink-2", "cat", 4.5],
  ["accent-ink", "accent", 4.5], ["accent-ink", "accent-hover", 4.5],
  ["accent-text", "bg", 4.5], ["accent-text", "surface", 4.5], ["accent-text", "bar", 4.5], ["accent-text", "hover", 4.5], ["accent-text", "card-1", 4.5],
  ["toast-ink", "toast", 4.5], ["toast-act", "toast", 4.5],
  ["success", "success-soft", 4.5], ["warning", "warning-soft", 4.5], ["danger", "danger-soft", 4.5],
  ["warning", "surface", 4.5], ["danger", "surface", 4.5],   // the stock number turns amber / red on its row
  ["warning", "sub-child", 4.5], ["danger", "sub-child", 4.5], ["warning", "hover", 4.5], ["danger", "hover", 4.5],
  ["accent-text", "surface", 3],   // the focus ring around a text box
  ["accent-text", "sub", 3]        // the chevron on a subcategory row
];

let passed = 0;
let total = 0;
function report(name, problems) {
  total++;
  if (problems.length === 0) {
    passed++;
    console.log(`PASS ${name}`);
    return;
  }
  console.log(`FAIL ${name} (${problems.length})`);
  for (const problem of problems.slice(0, 15)) console.log(`     - ${problem}`);
}

const lowContrast = [];
let lowest = 99;
let lowestName = "";
for (const theme of Object.keys(THEMES)) {
  for (const mode of ["light", "dark"]) {
    const colours = THEMES[theme][mode];
    for (const [text, back, minimum] of pairs) {
      const ratio = contrast(colours[text], colours[back]);
      if (minimum === 4.5 && ratio < lowest) { lowest = ratio; lowestName = `${theme} ${mode}: ${text} on ${back}`; }
      if (ratio < minimum) lowContrast.push(`${theme} ${mode}: ${text} on ${back} is ${ratio.toFixed(2)}:1 (needs ${minimum})`);
    }
  }
}
report(`contrast, ${pairs.length} pairs × ${Object.keys(THEMES).length} theme(s) × 2 modes (lowest text pair ${lowest.toFixed(2)}:1, ${lowestName})`, lowContrast);

// open the page in Edge (headless) and run the page checks at both widths, in light and dark
const browser = await chromium.launch({ channel: "msedge" });
for (const width of [390, 1280]) {
  for (const mode of ["light", "dark"]) {
    const page = await browser.newPage({ viewport: { width, height: 900 } });
    const scriptErrors = [];
    page.on("pageerror", (error) => scriptErrors.push(`script error: ${error.message}`));
    await page.goto(pathToFileURL(pagePath).href);
    await page.waitForTimeout(800);
    if (mode === "dark") await page.click('#mode button[data-v="dark"]');
    await page.waitForTimeout(400);
    report(`${width} px ${mode}: no sideways page scroll`, await page.evaluate(findSidewaysScroll));
    report(`${width} px ${mode}: no emoji`, await page.evaluate(findEmoji));
    if (width === 390 && mode === "light") {
      // the skeleton's shimmer is the one allowed loop (it's a loading placeholder, not a spinner); check nothing spins
      report(`${width} px: no spinners`, await page.evaluate(findSpinners));
      const errors = [];
      const isOpen = (id) => page.evaluate((x) => document.getElementById(x).hasAttribute("data-open"), id);
      const detailOpen = () => page.evaluate(() => document.getElementById("p-view").hasAttribute("data-detail"));
      // tap through the motion demos to make sure none of them throws
      await page.click("#replay"); await page.click("#cplus"); await page.click("#cminus"); await page.click("#sell");
      await page.click("#fade");
      // the Categories menu opens from its button, ticking a box keeps it open, a second tap on the button closes it
      await page.click('[data-toggle="m-cats"]'); await page.waitForTimeout(250);
      const menuOpened = await isOpen("m-cats");
      await page.click("#m-cats label >> nth=1"); await page.waitForTimeout(150);
      const stayedOpen = await isOpen("m-cats");
      const unticked = await page.evaluate(() => !document.querySelectorAll("#m-cats .rc")[1].checked);
      await page.click('[data-toggle="m-cats"]'); await page.waitForTimeout(250);
      if (!menuOpened || !stayedOpen || !unticked || await isOpen("m-cats")) errors.push(`categories menu: opened ${menuOpened}, stayed open on tick ${stayedOpen}, unticked ${unticked}, closed again ${!(await isOpen("m-cats"))}`);
      // header buttons: one click on the sorted header flips it, a click on another header sorts by that
      const firstRow = () => page.evaluate(() => document.querySelector("#p-rows > .trow .nm").textContent.trim());
      const before = await firstRow();
      await page.click('#p-head [data-sort="name"]');
      const nameSort = await page.getAttribute('#p-head [data-sort="name"]', "aria-sort");
      const after = await firstRow();
      if (nameSort !== "descending" || after === before) errors.push(`name header: aria-sort ${nameSort}, first row ${before} -> ${after}`);
      await page.click('#p-head [data-sort="stock"]');
      const stockSort = await page.getAttribute('#p-head [data-sort="stock"]', "aria-sort");
      const nameAfter = await page.getAttribute('#p-head [data-sort="name"]', "aria-sort");
      if (stockSort !== "ascending" || nameAfter !== null) errors.push(`stock header: aria-sort ${stockSort}, name still ${nameAfter}`);
      // plus and minus change the stock and never open the product, even tapped near the edge of their hit area
      const stockOf = () => page.evaluate(() => document.querySelector('#p-rows [data-step="3"] output').textContent);
      const stockBefore = await stockOf();
      await page.click('#p-rows [data-step="3"] button >> nth=1', { position: { x: 44, y: 6 } });
      const stockAfter = await stockOf();
      if (await detailOpen()) { errors.push("tapping + opened the product page"); await page.keyboard.press("Escape"); await page.waitForTimeout(400); }
      if (Number(stockAfter) !== Number(stockBefore) + 1) errors.push(`+ near the edge: stock ${stockBefore} -> ${stockAfter}`);
      // anywhere else on the row goes straight to Edit product; the back button closes it
      await page.click('#p-rows [data-open-product="3"] .pr');
      await page.waitForTimeout(400);
      const opened = await detailOpen();
      const title = await page.evaluate(() => document.querySelector("#p-detail h2").textContent + ": " + document.querySelector("#p-detail input").value);
      await page.click("#p-detail [data-close-detail]"); await page.waitForTimeout(400);
      if (!opened || title !== "Edit product: Tulip bouquet" || await detailOpen()) errors.push(`row tap goes straight to Edit: opened ${opened} (${title}), closed again ${!(await detailOpen())}`);
      // the subcategory row folds shut and open
      await page.click("#p-rows .sub"); await page.waitForTimeout(350);
      const shut = await page.evaluate(() => !document.querySelector("#p-rows .kids").hasAttribute("data-open"));
      await page.click("#p-rows .sub"); await page.waitForTimeout(350);
      const reopened = await page.evaluate(() => document.querySelector("#p-rows .kids").hasAttribute("data-open"));
      if (!shut || !reopened) errors.push(`subcategory: folded ${shut}, opened again ${reopened}`);
      // review fix: searching while a subcategory is folded still shows its matching products (they show flat)
      await page.click("#p-rows .sub"); await page.waitForTimeout(350);
      await page.fill("#p-search", "bunny"); await page.waitForTimeout(350);
      const bunniesShown = await page.evaluate(() => {
        let shown = 0;
        for (const row of document.querySelectorAll("#p-rows .prod")) {
          // a row inside a folded group keeps its own height; it's the group's box that clips it to nothing
          const box = row.closest(".kids") || row;
          if (!row.hidden && box.getBoundingClientRect().height > 20) shown++;
        }
        return shown;
      });
      await page.fill("#p-search", ""); await page.waitForTimeout(100);
      await page.click("#p-rows .sub"); await page.waitForTimeout(350);
      if (bunniesShown !== 3) errors.push(`search 'bunny' with Bunnies folded shows ${bunniesShown} rows, expected 3`);
      // review fix: a product opens from the keyboard (its name is a real button: Tab to it, Enter)
      await page.focus('#p-rows [data-open-product="3"] .nm button').catch(() => {});
      const nameFocused = await page.evaluate(() => document.activeElement?.closest("[data-open-product]")?.dataset.openProduct === "3");
      await page.keyboard.press("Enter"); await page.waitForTimeout(400);
      const keyboardOpened = await detailOpen();
      if (keyboardOpened) { await page.keyboard.press("Escape"); await page.waitForTimeout(400); }
      if (!nameFocused || !keyboardOpened) errors.push(`keyboard: product name can take focus ${nameFocused}, Enter opens Edit ${keyboardOpened}`);
      // the price box: a good price clears the error, a bad one brings it back, Save while wrong shakes it
      await page.fill("#f2", "5");
      const cleared = await page.evaluate(() => !document.getElementById("f2f").classList.contains("err"));
      await page.fill("#f2", "-1"); await page.click("#f-save");
      const shook = await page.evaluate(() => { const f = document.getElementById("f2f"); return f.classList.contains("err") && f.classList.contains("shake"); });
      if (!cleared || !shook) errors.push(`price box: error cleared ${cleared}, error + shake on Save ${shook}`);
      // the phone: filters sheet changes the count badge; Escape closes it; the side menu opens and closes
      await page.click("[data-open-sheet]"); await page.waitForTimeout(400);
      await page.click('#p-sheet label:has([data-f="low"])'); await page.waitForTimeout(100);
      const badge = await page.evaluate(() => { const b = document.getElementById("p-count"); return b.hidden ? "hidden" : b.textContent; });
      if (badge !== "1") errors.push(`filters badge shows ${badge}, expected 1`);
      await page.keyboard.press("Escape"); await page.waitForTimeout(400);
      if (await isOpen("p-sheet")) errors.push("Escape didn't close the filters sheet");
      await page.click("[data-open-side]"); await page.waitForTimeout(400);
      const sideOpened = await isOpen("p-side");
      const accountButton = await page.evaluate(() => document.querySelectorAll("#p-side .acct button.who").length === 1 && !/Account &/.test(document.querySelector("#p-side nav:last-of-type").textContent));
      await page.click('#p-side [data-close-all]'); await page.waitForTimeout(400);
      if (!sideOpened || await isOpen("p-side")) errors.push("side menu didn't open and close");
      if (!accountButton) errors.push("Account & security should be your name's button, not a separate menu item");
      // search as you type: no match shows the empty state
      const emptyAtStart = await page.evaluate(() => getComputedStyle(document.getElementById("p-none")).display !== "none");
      if (emptyAtStart) errors.push("the no-matches message shows before any search");
      await page.fill("#p-search", "zzz");
      const emptyShown = await page.evaluate(() => !document.getElementById("p-none").hidden);
      await page.click("#p-clear");
      if (!emptyShown) errors.push("search with no match didn't show the empty state");
      await page.check("#reduce");
      const reduced = await page.evaluate(() => document.documentElement.hasAttribute("data-reduce") && document.getElementById("reduce2").checked);
      if (!reduced) errors.push("reduce motion switch didn't set both switches");
      // the desk table: a row click opens its side page too
      await page.click('#d-rows [data-open-product="1"] .nm');
      const deskOpened = await page.evaluate(() => document.getElementById("d-view").hasAttribute("data-detail"));
      await page.keyboard.press("Escape");
      if (!deskOpened) errors.push("Windows row click didn't open the product");
      await page.uncheck("#reduce");
      await page.evaluate(() => window.scrollTo(0, 0));
      report("everything you can tap works, without script errors", [...scriptErrors, ...errors]);
      await page.screenshot({ path: fileURLToPath(new URL("./shots/mockups-390.png", import.meta.url)), fullPage: true });
    }
    if (width === 1280 && mode === "light") {
      await page.screenshot({ path: fileURLToPath(new URL("./shots/mockups-1280.png", import.meta.url)), fullPage: true });
    }
    await page.close();
  }
}
await browser.close();
console.log(`${passed}/${total} passed (screenshots: shots/mockups-390.png, shots/mockups-1280.png)`);
process.exitCode = passed === total ? 0 : 1;
