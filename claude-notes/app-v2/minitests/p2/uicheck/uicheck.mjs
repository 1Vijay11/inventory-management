// Phase 2 (DS-tools) dev tool: looks at a page of the RUNNING Debug app on Windows and checks the design rules a machine can check
// (claude-notes/app-v2/03-design-and-skills.md §3, "never again"). Never shipped with the app.
//
// How: the Debug app opens port 9222 on this PC (MauiProgram.cs), and Playwright connects to it like a browser's dev tools.
// Run (the Debug app must be running):   node uicheck.mjs home            (phone width, 390 px)
//                                        node uicheck.mjs home --width 1280
//                                        node uicheck.mjs design --within .ds-page   (tap sizes inside that part only)
//                                        node uicheck.mjs design --dark --reduce-motion   (/design and /settings only)
//                                        node uicheck.mjs settings --dark --reduce-motion
//                                        node uicheck.mjs home --dark --reduce-motion   (any new-look page, via /settings)
//                                        node uicheck.mjs add-product --click ".ui-tabs__tab:text-is('Categories')"
//                                          (P3-4 Step 4: press something first, e.g. a tab; the screenshot gets "-clicked")
//                                        node uicheck.mjs edit-product/12 --fill '[data-test="pf-price"]' 8 --click '[data-test="edit-save"]'
//                                          (P3-4 Step 6: type into a box first, then press; e.g. a new price + Save = the price sheet)
// Prints one PASS / FAIL line per check, then "N/M passed", and saves a screenshot in this folder's shots/.
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check (app not running, wrong program, page redirected).

import { chromium } from "playwright-core";
import { mkdirSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { findSmallTargets, findSidewaysScroll, findEmoji, findSpinners, findWrongPageBackground } from "./checks.mjs";

// ── read the command line ──
// The page may be given with or without its first "/" ("home" or "/home"). Git Bash turns "/home" into a Windows folder path,
// so there "home" is the easy way (or run it with MSYS_NO_PATHCONV=1).
let path = process.argv[2] || "/home";
if (!path.startsWith("/")) path = "/" + path;
let width = 390;
const widthAt = process.argv.indexOf("--width");
if (widthAt > 0) width = Number(process.argv[widthAt + 1]);
// --within ".ds-page": check tap sizes only inside that part of the page. Phase 2 uses it on /design, where today's top bar
// (rebuilt in Task 13) would otherwise fail every run. The other three checks still look at the whole page.
let within = null;
const withinAt = process.argv.indexOf("--within");
if (withinAt > 0) within = process.argv[withinAt + 1];
const height = width <= 500 ? 844 : 900;   // a phone screen, or a laptop window
// --dark / --reduce-motion: check the page in dark mode and/or with reduce motion on. They press the page's own controls
// (the real app code, not a browser pretend), so they only work on the two pages that have them:
//  - /design: its preview switches. Afterwards its "Back to my theme" button puts back the saved theme (the switches only
//    preview, they never save), even if a check crashes.
//  - /settings (P3-2 Step 6): the real Look controls (Appearance + Reduce motion). These SAVE (this device's layout), so
//    the script writes down what they were first and puts both back afterwards, even if a check crashes.
//  - any other page (P3-3 Step 6, e.g. /home): the script opens /settings first, sets the Look there exactly as above, then
//    opens the page to check it, and at the end goes back to /settings to put the Look back.
// --click "<selector>": press it once the page is open (and the Look is set), then check what it shows (a tab, a sheet)
let clickFirst = null;
const clickAt = process.argv.indexOf("--click");
if (clickAt > 0) clickFirst = process.argv[clickAt + 1];
// --fill "<selector>" "<text>": type that into a box first (before --click)
let fillBox = null;
let fillText = "";
const fillAt = process.argv.indexOf("--fill");
if (fillAt > 0) {
  fillBox = process.argv[fillAt + 1];
  fillText = process.argv[fillAt + 2] ?? "";
}
const dark = process.argv.includes("--dark");
const reduceMotion = process.argv.includes("--reduce-motion");

// The app's pages always live at this address inside the Windows web view (Blazor's fixed local address).
const APP_ORIGIN = "https://0.0.0.1";

// Stops with a clear reason and exit code 2, so "the tool couldn't check" never looks like "the checks failed" (code 1).
async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

// ── connect to the app and open the page ──
let browser;
try {
  browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
} catch {
  await stop("nothing answered on port 9222. Is the Debug app running?");
}
const contexts = browser.contexts();
if (contexts.length === 0 || contexts[0].pages().length === 0) await stop("connected, but there's no page open yet.", browser);
const page = contexts[0].pages()[0];
// Something else could hold port 9222 (a browser started with remote debugging). Then we'd be looking at the wrong program.
if (new URL(page.url()).origin !== APP_ORIGIN) await stop(`port 9222 is not the app (it shows ${page.url()}).`, browser);
await page.setViewportSize({ width, height });
await page.goto(`${APP_ORIGIN}${path}`);
await page.waitForTimeout(1500);   // the page loads from the cache, then may redraw once after a background refresh
// If the app sent us somewhere else (signed out → /login, or /login → /home when signed in), the results would be for the
// wrong page under the right name. Refuse instead.
const landedOn = new URL(page.url()).pathname;
if (landedOn !== path) await stop(`asked for ${path} but the app redirected to ${landedOn}.`, browser);

// Presses a switch on the page, or stops if this page doesn't have it
async function press(test) {
  const button = await page.$(`[data-test="${test}"]`);
  if (button === null) await stop(`--dark / --reduce-motion need the switch [data-test="${test}"], which only /design and /settings have.`, browser);
  await button.click();
  await page.waitForTimeout(400);
}

// ── /settings: its real Look controls ──
// Appearance is a group of 3 buttons (data-value "system" / "light" / "dark"); the chosen one has aria-checked="true".
// Every page but /design uses the real Look controls on /settings (see the top of this file).
const useSettingsLook = path !== "/design" && (dark || reduceMotion);
async function settingsMode() {
  return await page.$eval('[data-test="look-mode"] [aria-checked="true"]', (button) => button.getAttribute("data-value"));
}
async function pickSettingsMode(value) {
  await page.click(`[data-test="look-mode"] [data-value="${value}"]`);
  await page.waitForTimeout(400);   // the theme cross-fades in (or not, with reduce motion)
}
// Reduce motion is a Switch: its checkbox is hidden, so tap the row's words, like a person would.
async function settingsReduceMotionIsOn() {
  return (await page.getAttribute('[data-test="look-reduce-motion"]', "aria-checked")) === "true";
}
async function flipSettingsReduceMotion() {
  await page.click('label:has([data-test="look-reduce-motion"]) .ui-switch__text');
  await page.waitForTimeout(400);
}
// What they were before this script touched them, so the finally below can put them back.
let modeBefore = null;
let reduceMotionBefore = null;

// Opens a page of the app and waits for it to settle, or stops if the app sent us somewhere else.
async function openPage(where) {
  await page.goto(`${APP_ORIGIN}${where}`);
  await page.waitForTimeout(1500);
  const landed = new URL(page.url()).pathname;
  if (landed !== where) await stop(`asked for ${where} but the app redirected to ${landed}.`, browser);
}

let mode = "light";
if (useSettingsLook) {
  if (path !== "/settings") await openPage("/settings");
  modeBefore = await settingsMode();
  reduceMotionBefore = await settingsReduceMotionIsOn();
  if (dark) {
    await pickSettingsMode("dark");
    mode = "dark";
  } else {
    await pickSettingsMode("light");
  }
  if (reduceMotion) {
    if (!reduceMotionBefore) await flipSettingsReduceMotion();
    mode += ", reduce motion";
  } else if (reduceMotionBefore) {
    await flipSettingsReduceMotion();   // a "light" or "dark" run means with motion, so turn it off for the check
  }
  // the Look is set (and saved on this device), so now open the page we came to check
  if (path !== "/settings") await openPage(path);
} else {
  if (dark) {
    await press("mode-dark");
    mode = "dark";
  } else if (reduceMotion) {
    await press("mode-light");
  }
  if (reduceMotion) {
    if ((await page.getAttribute('[data-test="reduce-motion"]', "aria-pressed")) !== "true") await press("reduce-motion");
    mode += ", reduce motion";
  }
}

if (fillBox !== null) {
  if ((await page.$(fillBox)) === null) await stop(`nothing on ${path} matches --fill ${fillBox}.`, browser);
  await page.fill(fillBox, fillText);
  await page.waitForTimeout(300);
}

if (clickFirst !== null) {
  if ((await page.$(clickFirst)) === null) await stop(`nothing on ${path} matches --click ${clickFirst}.`, browser);
  await page.click(clickFirst);
  await page.waitForTimeout(600);
}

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

// ── the four checks (their code is in checks.mjs) ──
// the screenshot's name, e.g. design-dark-390.png
let name = path.replace(/[^a-z0-9]+/gi, "-").replace(/^-|-$/g, "") || "root";
if (dark) name += "-dark";
if (reduceMotion) name += "-still";
if (clickFirst !== null) name += "-clicked";

try {
  report(within ? `tap targets inside ${within} are at least 44 × 44` : "tap targets are at least 44 × 44", await page.evaluate(findSmallTargets, within));
  report(`no sideways page scroll at ${width} px`, await page.evaluate(findSidewaysScroll));
  report("no emoji in the text", await page.evaluate(findEmoji));
  report("no spinners", await page.evaluate(findSpinners));
  // Only in dark mode: today's old pages (Bootstrap, white) aren't in the new look yet, so their light runs would fail it.
  // So only run --dark on pages already in the new look (/design, /settings, /home ...). That's where B-45 showed.
  if (dark) report("the screen behind the page is the theme's page colour", await page.evaluate(findWrongPageBackground));

  // ── a screenshot for the human ──
  // Always this script's own shots/ folder (git-ignored), wherever it's run from, so a screenshot of your data can't end up
  // in a folder git would commit.
  const shotsDir = fileURLToPath(new URL("./shots/", import.meta.url));
  mkdirSync(shotsDir, { recursive: true });
  await page.screenshot({ path: `${shotsDir}${name}-${width}.png`, fullPage: true });
} finally {
  // the saved theme back, whatever it was (light, dark, or following the computer)
  if (useSettingsLook && modeBefore !== null) {
    if (path !== "/settings") await openPage("/settings");
    if ((await settingsMode()) !== modeBefore) await pickSettingsMode(modeBefore);
    if ((await settingsReduceMotionIsOn()) !== reduceMotionBefore) await flipSettingsReduceMotion();
  } else if (dark || reduceMotion) {
    await press("back-to-profile");
  }
}

console.log(`${passed}/${total} passed in ${mode} (screenshot: shots/${name}-${width}.png)`);
await browser.close();   // only disconnects; the app keeps running
process.exitCode = passed === total ? 0 : 1;
