// Phase 2 (DS-tools) dev tool: looks at a page of the RUNNING Debug app on Windows and checks the design rules a machine can check
// (claude-notes/app-v2/03-design-and-skills.md §3, "never again"). Never shipped with the app.
//
// How: the Debug app opens port 9222 on this PC (MauiProgram.cs), and Playwright connects to it like a browser's dev tools.
// Run (the Debug app must be running):   node uicheck.mjs home            (phone width, 390 px)
//                                        node uicheck.mjs home --width 1280
// Prints one PASS / FAIL line per check, then "N/M passed", and saves a screenshot in shots/.

import { chromium } from "playwright-core";
import { mkdirSync } from "node:fs";

// ── read the command line ──
// The page may be given with or without its first "/" ("home" or "/home"). Git Bash turns "/home" into a Windows folder path,
// so there "home" is the easy way (or run it with MSYS_NO_PATHCONV=1).
let path = process.argv[2] || "/home";
if (!path.startsWith("/")) path = "/" + path;
let width = 390;
const widthAt = process.argv.indexOf("--width");
if (widthAt > 0) width = Number(process.argv[widthAt + 1]);
const height = width <= 500 ? 844 : 900;   // a phone screen, or a laptop window

// ── connect to the app and open the page ──
const browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
const page = browser.contexts()[0].pages()[0];
await page.setViewportSize({ width, height });
const address = new URL(page.url());
await page.goto(`${address.origin}${path}`);
await page.waitForTimeout(1500);   // the page loads from the cache, then may redraw once after a background refresh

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
  for (const problem of problems.slice(0, 15)) console.log(`     - ${problem}`);   // the first 15 is enough to see the pattern
  if (problems.length > 15) console.log(`     … and ${problems.length - 15} more`);
}

// ── check 1: everything you can tap is at least 44 × 44 px (rule 3) ──
// A tick box or radio button counts as its <label> when it has one (the whole row is the target).
const smallTargets = await page.evaluate(() => {
  const problems = [];
  const things = document.querySelectorAll("button, a[href], [role=button], input, select, textarea");
  for (const thing of things) {
    if (thing.type === "hidden") continue;
    let target = thing;
    if ((thing.type === "checkbox" || thing.type === "radio") && thing.closest("label")) target = thing.closest("label");
    const box = target.getBoundingClientRect();
    if (box.width === 0 || box.height === 0) continue;                  // not shown right now
    if (getComputedStyle(target).visibility === "hidden") continue;
    if (box.width < 44 || box.height < 44) {
      const text = (target.innerText || target.value || target.getAttribute("aria-label") || target.tagName).trim().slice(0, 30);
      problems.push(`${target.tagName.toLowerCase()} "${text}" is ${Math.round(box.width)} × ${Math.round(box.height)}`);
    }
  }
  return problems;
});
report("tap targets are at least 44 × 44", smallTargets);

// ── check 2: the page never scrolls sideways (rule 7: only a table may, inside its own box) ──
const sideways = await page.evaluate(() => {
  const extra = document.documentElement.scrollWidth - window.innerWidth;
  return extra > 0 ? [`the page is ${extra} px wider than the screen`] : [];
});
report(`no sideways page scroll at ${width} px`, sideways);

// ── check 3: no emoji used as icons or decoration (rule 11) ──
const emoji = await page.evaluate(() => {
  const problems = [];
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    // ©, ® and ™ count as "pictographic" in Unicode, but they're ordinary text signs, not emoji
    const text = walker.currentNode.textContent.replace(/[©®™]/g, "");
    if (/\p{Extended_Pictographic}/u.test(text)) problems.push(`"${text.trim().slice(0, 40)}"`);
  }
  return problems;
});
report("no emoji in the text", emoji);

// ── check 4: no spinners, skeletons instead (rule 10) ──
const spinners = await page.evaluate(() => {
  const problems = [];
  for (const element of document.querySelectorAll("*")) {
    const animation = getComputedStyle(element).animationName || "";
    const classes = typeof element.className === "string" ? element.className : "";
    if (animation.includes("spin") || /spinner/i.test(classes)) problems.push(`${element.tagName.toLowerCase()}.${classes.split(" ")[0]}`);
  }
  return problems;
});
report("no spinners", spinners);

// ── a screenshot for the human ──
mkdirSync("shots", { recursive: true });
const name = path.replace(/[^a-z0-9]+/gi, "-").replace(/^-|-$/g, "") || "root";
await page.screenshot({ path: `shots/${name}-${width}.png`, fullPage: true });

console.log(`${passed}/${total} passed (screenshot: shots/${name}-${width}.png)`);
await browser.close();   // only disconnects; the app keeps running
process.exitCode = passed === total ? 0 : 1;
