// Phase 2 Task 6, Step 3: the theme really reaches the RUNNING app (Debug, Windows, port 9222), on the /design page.
//   - Dark / Light / System buttons change the colours on <html> to ThemePalette.Build's values (coral: bg #1A1311 dark,
//     #FFFAF7 light), and set data-mode;
//   - the Reduce motion switch makes every --dur-* 0ms, and turning it off brings 280ms back;
//   - tokens.css loaded (spacing, radius, fonts), and the Nunito fonts are really in the app (no download).
// Run from this folder (the Debug app must be running, signed in):   node t_theme_live.mjs
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";

const APP_ORIGIN = "https://0.0.0.1";

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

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
await page.setViewportSize({ width: 390, height: 844 });
await page.goto(`${APP_ORIGIN}/design`);
await page.waitForTimeout(1500);
const landedOn = new URL(page.url()).pathname;
if (landedOn !== "/design") await stop(`asked for /design but the app showed ${landedOn}.`, browser);

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}

// Straight after the page opens, before any button takes the focus: Blazor moves the focus to the h1 (for screen readers),
// and that must not draw a box round the title
const titleRing = await page.evaluate(() => {
  const title = document.querySelector(".ds-title");
  if (!title) return { focused: false, outline: "missing" };
  return { focused: document.activeElement === title, outline: getComputedStyle(title).outlineStyle };
});
check(`no ring round the title when the page opens [focused ${titleRing.focused}, outline ${titleRing.outline}]`,
  titleRing.focused && titleRing.outline === "none");
// a CSS variable as the page sees it on <html>
const token = (name) => page.evaluate((n) => getComputedStyle(document.documentElement).getPropertyValue(n).trim().toUpperCase(), name);
const htmlAttribute = (name) => page.evaluate((n) => document.documentElement.getAttribute(n), name);

// the buttons on /design (the page's own controls)
async function press(selector) {
  const found = await page.$(selector);
  if (!found) {
    check(`the control ${selector} is on /design`, false);
    return false;
  }
  await found.click();
  await page.waitForTimeout(600);   // apply + the cross-fade (260 ms)
  return true;
}

if (await press('[data-test="mode-dark"]')) {
  const bg = await token("--color-bg");
  const mode = await htmlAttribute("data-mode");
  check(`Dark -> --color-bg is ThemePalette.Build(coral, dark) #1A1311 [got ${bg}], data-mode dark [got ${mode}]`, bg === "#1A1311" && mode === "dark");
  const accent = await token("--color-accent");
  check(`Dark -> --color-accent #EE9C86 [got ${accent}]`, accent === "#EE9C86");
}
if (await press('[data-test="mode-light"]')) {
  const bg = await token("--color-bg");
  const mode = await htmlAttribute("data-mode");
  check(`Light -> --color-bg #FFFAF7 [got ${bg}], data-mode light [got ${mode}]`, bg === "#FFFAF7" && mode === "light");
}
if (await press('[data-test="mode-system"]')) {
  // this PC's own setting decides; either way it must be one of the two coral palettes and match data-mode
  const bg = await token("--color-bg");
  const mode = await htmlAttribute("data-mode");
  const matches = (mode === "dark" && bg === "#1A1311") || (mode === "light" && bg === "#FFFAF7");
  check(`System -> follows this PC (data-mode ${mode}, --color-bg ${bg})`, matches);
}

if (await press('[data-test="reduce-motion"]')) {
  const page280 = await token("--dur-page");
  const press0 = await token("--dur-press");
  const attr = await htmlAttribute("data-reduce-motion");
  check(`Reduce motion on -> --dur-page 0ms [got ${page280}], --dur-press 0ms [got ${press0}], data-reduce-motion true [got ${attr}]`,
    page280 === "0MS" && press0 === "0MS" && attr === "true");
  await press('[data-test="reduce-motion"]');
  const back = await token("--dur-page");
  check(`Reduce motion off -> --dur-page back to 280ms [got ${back}]`, back === "280MS" || (await page.evaluate(() => matchMedia("(prefers-reduced-motion: reduce)").matches) && back === "0MS"));
}

// the new look has no italics (today's app.css makes the whole app italic)
const looks = await page.evaluate(() => {
  const title = document.querySelector(".ds-title");
  const text = document.querySelector(".ds-colour-name");
  return {
    titleStyle: title ? getComputedStyle(title).fontStyle : "missing",
    textStyle: text ? getComputedStyle(text).fontStyle : "missing",
  };
});
check(`no italics on /design [title ${looks.titleStyle}, text ${looks.textStyle}]`, looks.titleStyle === "normal" && looks.textStyle === "normal");

// tokens.css is loaded (not only the colours the script writes)
check(`--space-4 is 16px [got ${await token("--space-4")}]`, (await token("--space-4")) === "16PX");
check(`--radius-lg is 18px [got ${await token("--radius-lg")}]`, (await token("--radius-lg")) === "18PX");
check(`--color-row-group exists [got ${await token("--color-row-group")}]`, /^#[0-9A-F]{6}$/.test(await token("--color-row-group")));

// the fonts ship inside the app: the browser has them loaded, and nothing came from the internet
const fonts = await page.evaluate(async () => {
  // document.fonts.check() says true when no such font is declared at all, so look for the real, loaded font faces instead
  await document.fonts.ready;
  const loaded = (family, weight) => {
    for (const face of document.fonts) {
      if (face.family.replace(/"/g, "") === family && String(face.weight) === weight) {
        if (face.status !== "loaded") face.load();   // fonts load when first used; ask for it so the check doesn't depend on that
        return true;
      }
    }
    return false;
  };
  const head = loaded("Nunito", "700");
  const body = loaded("Nunito Sans", "400");
  await document.fonts.ready;
  let allLoaded = true;
  for (const face of document.fonts) {
    const family = face.family.replace(/"/g, "");
    if ((family === "Nunito" || family === "Nunito Sans") && face.status === "error") allLoaded = false;
  }
  return { head: head && allLoaded, body: body && allLoaded };
});
check(`Nunito 700 and Nunito Sans 400 are loaded [head ${fonts.head}, body ${fonts.body}]`, fonts.head && fonts.body);
const external = await page.evaluate(() => performance.getEntriesByType("resource").map((r) => r.name).filter((n) => !n.startsWith("https://0.0.0.1/") && /font|woff/i.test(n)));
check(`no font came from the internet [${external.length} found]`, external.length === 0);

console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
