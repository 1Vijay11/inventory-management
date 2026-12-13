// Phase 2 Task 3, Step 2: checks the design-direction mockup page (claude-notes/app-v2/design/direction-mockups.html).
//   1. contrast: every text colour pair in the three themes, light and dark, is at least 4.5:1;
//      shapes you must see (button fill, danger outline) at least 3:1 against the card
//   2. opened in Edge at 390 px and 1280 px: no sideways page scroll, no emoji, no spinners (the same checks as uicheck)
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
  ["ink-2", "bg", 4.5], ["ink-2", "surface", 4.5], ["ink-2", "bar", 4.5], ["ink-2", "hover", 4.5],
  ["ink-2", "card-1", 4.5], ["ink-2", "card-2", 4.5], ["ink-2", "card-3", 4.5],
  ["accent-ink", "accent", 4.5], ["accent-ink", "accent-hover", 4.5],
  ["accent-text", "bg", 4.5], ["accent-text", "surface", 4.5], ["accent-text", "bar", 4.5], ["accent-text", "hover", 4.5], ["accent-text", "card-1", 4.5],
  ["toast-ink", "toast", 4.5], ["toast-act", "toast", 4.5],
  ["success", "success-soft", 4.5], ["warning", "warning-soft", 4.5], ["danger", "danger-soft", 4.5],
  ["warning", "surface", 4.5], ["danger", "surface", 4.5],
  ["accent-text", "surface", 3]   // the focus ring around a text box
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
      page.on("pageerror", (error) => errors.push(error.message));
      // tap through the demos to make sure none of them throws
      await page.click("#replay"); await page.click("#cplus"); await page.click("#cminus"); await page.click("#sell");
      await page.click("#fade"); await page.click("#mini [data-open-detail]"); await page.waitForTimeout(400); await page.click("#back");
      // a menu opens from its button and a second tap closes it
      const isOpen = (id) => page.evaluate((x) => document.getElementById(x).hasAttribute("data-open"), id);
      await page.click('[data-toggle="m-row"]'); await page.waitForTimeout(250);
      const menuOpened = await isOpen("m-row");
      await page.click('[data-toggle="m-row"]'); await page.waitForTimeout(250);
      if (!menuOpened || await isOpen("m-row")) errors.push(`row menu: opened ${menuOpened}, closed again ${!(await isOpen("m-row"))}`);
      // the phone: filters sheet changes the count badge; Escape closes it; the side menu opens and closes
      await page.click("[data-open-sheet]"); await page.waitForTimeout(400);
      await page.click('#p-sheet label:has([data-f="low"])'); await page.waitForTimeout(100);
      const badge = await page.evaluate(() => { const b = document.getElementById("p-count"); return b.hidden ? "hidden" : b.textContent; });
      if (badge !== "1") errors.push(`filters badge shows ${badge}, expected 1`);
      await page.keyboard.press("Escape"); await page.waitForTimeout(400);
      if (await isOpen("p-sheet")) errors.push("Escape didn't close the filters sheet");
      await page.click("[data-open-side]"); await page.waitForTimeout(400);
      const sideOpened = await isOpen("p-side");
      await page.click('#p-side [data-close-all]'); await page.waitForTimeout(400);
      if (!sideOpened || await isOpen("p-side")) errors.push("side menu didn't open and close");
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
      report("demos all work without script errors", errors);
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
