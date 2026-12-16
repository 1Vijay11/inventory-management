// RETIRED after P3-3 Step 4 (2026-12-15): the old Home page it compared against is gone (no .table-card any more).
// Phase 3.3 Step 2: proves moving Home's filters + sort into HomeFilter / HomeSort changed nothing you can see.
// Run it on the OLD app (before the rebuild) with "save", then on the NEW app with "compare":
//   node t_home_same.mjs save      -> writes shots/home-same.json
//   node t_home_same.mjs compare   -> PASS / FAIL per view, exit 0 = all the same
// It only uses memory-only filters (search, the "Out of Stock" tick), so nothing saved on this device changes.
import { chromium } from "playwright-core";
import { readFileSync, writeFileSync, mkdirSync } from "node:fs";

const mode = process.argv[2];
if (mode !== "save" && mode !== "compare") {
  console.log("Use: node t_home_same.mjs save|compare");
  process.exit(2);
}
const APP_ORIGIN = "https://0.0.0.1";
const FILE = new URL("./shots/home-same.json", import.meta.url);

const browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
const page = browser.contexts()[0].pages()[0];
await page.setViewportSize({ width: 1280, height: 900 });
await page.goto(`${APP_ORIGIN}/home`);
await page.waitForSelector(".table-card", { timeout: 15000 });
await page.waitForTimeout(1500);   // a background refresh may redraw once

// What the page shows: the three card numbers and every row's first cell, in order
async function snapshot() {
  return await page.evaluate(() => {
    const cards = [...document.querySelectorAll(".stat-card__value")].map(e => e.textContent.trim());
    const rows = [...document.querySelectorAll("tbody tr")].map(r => r.querySelector("td").textContent.replace(/\s+/g, " ").trim());
    return { cards, rows };
  });
}

async function search(text) {
  await page.fill(".filter-bar__input", text);
  await page.waitForTimeout(400);
}

const views = {};
await search("");
views["no search"] = await snapshot();
await search("a");
views["search a"] = await snapshot();
await search("e s");
views["search 'e s' (two words)"] = await snapshot();
await search("");

// "Out of Stock" tick in the Categories dropdown (memory only)
await page.click(".filter-bar__btn");
const outTick = page.locator(".filter-bar__menu .form-check").first().locator("input").nth(1);
await outTick.check();
await page.waitForTimeout(400);
views["only out of stock"] = await snapshot();
await outTick.uncheck();   // put it back
await page.keyboard.press("Escape");
await page.waitForTimeout(300);

if (mode === "save") {
  mkdirSync(new URL("./shots/", import.meta.url), { recursive: true });
  writeFileSync(FILE, JSON.stringify(views, null, 2));
  for (const [name, view] of Object.entries(views)) console.log(`saved ${name}: ${view.rows.length} rows, cards ${view.cards.join(" | ")}`);
  await browser.close();
  process.exit(0);
}

const before = JSON.parse(readFileSync(FILE, "utf8"));
let failed = 0;
for (const [name, view] of Object.entries(views)) {
  const same = JSON.stringify(view) === JSON.stringify(before[name]);
  if (!same) failed++;
  console.log(`${same ? "PASS" : "FAIL"} ${name}: ${view.rows.length} rows (before ${before[name]?.rows.length}), cards ${view.cards.join(" | ")}`);
}
console.log(`${Object.keys(views).length - failed}/${Object.keys(views).length} the same`);
await browser.close();
process.exit(failed === 0 ? 0 : 1);
