// P3-4 Step 7: "did deleting old CSS change anything you can see?" Takes a full-page screenshot of every page of the RUNNING
// app (Debug, Windows, port 9222) at 390 and 1280 px, light and dark, and compares it pixel by pixel with an earlier run.
//
//   node cssdiff.mjs before     -> saves the pictures in shots/cssdiff/before/
//   node cssdiff.mjs after      -> saves them in shots/cssdiff/after/ and compares each with its "before" picture
//
// Reduce motion is turned on while it runs (no animation half-way through a picture), and the saved Appearance and Reduce
// motion are put back at the end. Pages that need an id (Edit product, a market, a sale) use the first one the app links to.
// Exit code: 0 nothing changed (or "before" done), 1 a page looks different, 2 it couldn't check.

import { chromium } from "playwright-core";
import { mkdirSync, writeFileSync, readFileSync, existsSync } from "node:fs";
import { fileURLToPath } from "node:url";

const APP_ORIGIN = "https://0.0.0.1";
const which = process.argv[2];
if (which !== "before" && which !== "after") {
  console.log("CANNOT CHECK: say 'before' or 'after'.");
  process.exit(2);
}

let browser;
try {
  browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
} catch {
  console.log("CANNOT CHECK: nothing answered on port 9222. Is the Debug app running?");
  process.exit(2);
}
const page = browser.contexts()[0].pages()[0];

async function openPage(where) {
  await page.goto(`${APP_ORIGIN}${where}`);
  await page.waitForTimeout(2000);   // cached data shows at once; give the background refresh time to finish too
  // always keep the scrollbar's room, so a page that is a bit taller or shorter this time doesn't change every width
  await page.addStyleTag({ content: "html { overflow-y: scroll !important; }" });
  return new URL(page.url()).pathname;
}

// the first link on a page whose address starts with the given text, e.g. "/edit-product/" -> "/edit-product/12"
async function firstLink(where, startsWith) {
  await openPage(where);
  const links = await page.$$eval("a[href]", (all) => all.map((a) => a.getAttribute("href")));
  for (const link of links) {
    if (link.startsWith(startsWith) && /\d/.test(link)) return link;
  }
  return null;
}

// ── the pages: [name, address, an optional tab to click] ──
const pages = [
  ["home", "/home"], ["add-product", "/add-product"], ["add-categories", "/add-product", "Categories"],
  ["add-subcategories", "/add-product", "Subcategories"], ["settings", "/settings"], ["account", "/account"],
  ["sync-issues", "/sync-issues"], ["design", "/design"], ["market", "/market"], ["market-start", "/market/start"],
  ["sale-new", "/sale/new"]
];
// Home's rows open Edit product with a tap (no link), so tap the first product's name and note where it went
await openPage("/home");
const firstName = await page.$('[data-test="product-name"]');
if (firstName) {
  await firstName.click();
  await page.waitForTimeout(1500);
  const landed = new URL(page.url()).pathname;
  if (landed.startsWith("/edit-product/")) pages.push(["edit-product", landed]);
}
const market = await firstLink("/market", "/market/");
if (market) {
  pages.push(["market-detail", market]);
  const sale = await firstLink(market, "/sale/");
  if (sale) pages.push(["sale-edit", sale]);
}

// ── the saved look, so it can be put back ──
await openPage("/settings");
const modeBefore = await page.$eval('[data-test="look-mode"] [aria-checked="true"]', (b) => b.getAttribute("data-value"));
const reduceBefore = (await page.getAttribute('[data-test="look-reduce-motion"]', "aria-checked")) === "true";
async function setMode(value) {
  await openPage("/settings");
  await page.click(`[data-test="look-mode"] [data-value="${value}"]`);
  await page.waitForTimeout(500);
}
async function setReduceMotion(on) {
  await openPage("/settings");
  const isOn = (await page.getAttribute('[data-test="look-reduce-motion"]', "aria-checked")) === "true";
  if (isOn !== on) {
    await page.click('label:has([data-test="look-reduce-motion"]) .ui-switch__text');
    await page.waitForTimeout(500);
  }
}

const folder = fileURLToPath(new URL(`./shots/cssdiff/${which}/`, import.meta.url));
const beforeFolder = fileURLToPath(new URL("./shots/cssdiff/before/", import.meta.url));
mkdirSync(folder, { recursive: true });
const changed = [];
const styleChanges = [];
const skipped = [];
let compared = 0;

// The styles the browser worked out for every element (and its ::before / ::after), for the props that change how it
// looks. Deleting CSS nothing uses must leave every one of these the same. Unlike pixels, a clock ticking or a "2 min ago"
// doesn't change them. Each element is keyed "tag.class.class" so a list that grew by a row doesn't shift every other one.
const STYLE_PROPS = [
  "display", "position", "top", "right", "bottom", "left", "z-index", "float", "box-sizing", "width", "height", "min-width",
  "min-height", "max-width", "max-height", "margin-top", "margin-right", "margin-bottom", "margin-left", "padding-top",
  "padding-right", "padding-bottom", "padding-left", "border-top-width", "border-right-width", "border-bottom-width",
  "border-left-width", "border-top-style", "border-top-color", "border-right-color", "border-bottom-color", "border-left-color",
  "border-top-left-radius", "border-top-right-radius", "border-bottom-left-radius", "border-bottom-right-radius",
  "color", "background-color", "background-image", "box-shadow", "outline-style", "outline-color", "outline-width", "opacity",
  "visibility", "overflow-x", "overflow-y", "transform", "font-family", "font-size", "font-weight", "font-style", "line-height",
  "letter-spacing", "text-align", "text-transform", "text-decoration-line", "white-space", "flex-direction", "flex-wrap",
  "flex-grow", "flex-shrink", "flex-basis", "justify-content", "align-items", "align-self", "gap", "row-gap", "column-gap",
  "grid-template-columns", "grid-template-rows", "grid-column-start", "grid-column-end", "order", "cursor", "list-style-type",
  "vertical-align", "object-fit", "transition-duration", "animation-name", "content", "pointer-events", "user-select"
];
async function readStyles() {
  return await page.evaluate((props) => {
    const result = {};
    function add(key, style) {
      const values = [];
      // a running animation (the market's pulsing live dot) changes these every frame: not something CSS deletion did
      const animated = style.getPropertyValue("animation-name") !== "none";
      for (const prop of props) {
        if (animated && ["box-shadow", "transform", "opacity", "background-color"].includes(prop)) values.push("(animated)");
        else values.push(style.getPropertyValue(prop));
      }
      if (!result[key]) result[key] = [];
      result[key].push(values.join("|"));
    }
    for (const element of document.querySelectorAll("body *")) {
      if (element.closest("svg") && element.tagName.toLowerCase() !== "svg") continue;   // icon insides: drawn by the icon
      const key = element.tagName.toLowerCase() + (element.classList.length ? "." + [...element.classList].sort().join(".") : "");
      add(key, getComputedStyle(element));
      for (const pseudo of ["::before", "::after"]) {
        const style = getComputedStyle(element, pseudo);
        if (style.getPropertyValue("content") !== "none") add(key + pseudo, style);
      }
    }
    return result;
  }, STYLE_PROPS);
}

// what differs between two readStyles results: "key: prop a -> b" lines (at most a few per page)
function styleDifferences(before, after) {
  const lines = [];
  const keys = new Set([...Object.keys(before), ...Object.keys(after)]);
  for (const key of keys) {
    const a = before[key] || [];
    const b = after[key] || [];
    if (a.length !== b.length) {
      lines.push(`${key}: ${a.length} elements -> ${b.length}`);
      continue;
    }
    for (let i = 0; i < a.length; i++) {
      if (a[i] === b[i]) continue;
      const oldValues = a[i].split("|");
      const newValues = b[i].split("|");
      for (let j = 0; j < STYLE_PROPS.length; j++) {
        if (oldValues[j] !== newValues[j]) lines.push(`${key}: ${STYLE_PROPS[j]} ${oldValues[j]} -> ${newValues[j]}`);
      }
      break;   // one element of this kind is enough to show it
    }
  }
  return lines;
}

// The mouse is moved out of the way (no hover look), then pictures are taken until two in a row are the same, so a page
// still loading or a background refresh landing doesn't count as "changed". At most 6 tries.
async function steadyScreenshot() {
  await page.mouse.move(0, 0);
  // Blazor puts the focus on the page's title after a page change (sometimes in time for the picture, sometimes not)
  await page.evaluate(() => { if (document.activeElement) document.activeElement.blur(); });
  let previous = await page.screenshot({ fullPage: true, animations: "disabled", caret: "hide" });
  for (let tries = 0; tries < 6; tries++) {
    await page.waitForTimeout(700);
    const next = await page.screenshot({ fullPage: true, animations: "disabled", caret: "hide" });
    if (next.equals(previous)) return next;
    previous = next;
  }
  return previous;
}

// counts the pixels that differ between two PNG pictures, inside the app's own web view (no image library needed)
async function countDifferentPixels(pngA, pngB) {
  return await page.evaluate(async ([a, b]) => {
    async function pixels(base64) {
      const image = new Image();
      image.src = "data:image/png;base64," + base64;
      await image.decode();
      const canvas = document.createElement("canvas");
      canvas.width = image.width;
      canvas.height = image.height;
      const context = canvas.getContext("2d");
      context.drawImage(image, 0, 0);
      return { width: image.width, height: image.height, data: context.getImageData(0, 0, image.width, image.height).data };
    }
    const first = await pixels(a);
    const second = await pixels(b);
    if (first.width !== second.width || first.height !== second.height) {
      return { sizeChanged: `${first.width}x${first.height} -> ${second.width}x${second.height}`, count: -1 };
    }
    let count = 0;
    for (let i = 0; i < first.data.length; i += 4) {
      if (first.data[i] !== second.data[i] || first.data[i + 1] !== second.data[i + 1] || first.data[i + 2] !== second.data[i + 2]) count++;
    }
    return { sizeChanged: null, count };
  }, [pngA.toString("base64"), pngB.toString("base64")]);
}

// opens one page (and tab) and returns its picture and styles, or null if the app sent us elsewhere
async function capture(address, tab) {
  const landed = await openPage(address);
  if (landed !== address) return null;
  if (tab) {
    await page.click(`[role="tab"]:has-text("${tab}")`);
    await page.waitForTimeout(800);
  }
  const picture = await steadyScreenshot();
  const styles = await readStyles();
  return { picture, styles };
}

try {
  await setReduceMotion(true);
  for (const mode of ["light", "dark"]) {
    await setMode(mode);
    for (const width of [390, 1280]) {
      await page.setViewportSize({ width, height: 844 });
      for (const [name, address, tab] of pages) {
        const file = `${name}-${mode}-${width}.png`;
        let shot = await capture(address, tab);
        if (shot === null) {
          skipped.push(`${name} (the app went somewhere else)`);
          continue;
        }
        // "after": a page that differs is opened again up to 3 more times. A change made by deleting CSS shows every
        // time; a page caught half-loaded (or with a scrollbar it doesn't usually have) doesn't.
        if (which === "after" && existsSync(beforeFolder + file.replace(".png", ".json"))) {
          const before = JSON.parse(readFileSync(beforeFolder + file.replace(".png", ".json"), "utf8"));
          for (let again = 0; again < 3 && styleDifferences(before, shot.styles).length > 0; again++) {
            shot = await capture(address, tab);
          }
        }
        const picture = shot.picture;
        const styles = shot.styles;
        writeFileSync(folder + file, picture);
        writeFileSync(folder + file.replace(".png", ".json"), JSON.stringify(styles));
        if (which === "after") {
          if (!existsSync(beforeFolder + file)) {
            skipped.push(`${file} (no "before" picture)`);
            continue;
          }
          compared++;
          const stylesFile = beforeFolder + file.replace(".png", ".json");
          if (existsSync(stylesFile)) {
            const lines = styleDifferences(JSON.parse(readFileSync(stylesFile, "utf8")), styles);
            if (lines.length > 0) styleChanges.push(`${file}:\n      ${lines.slice(0, 8).join("\n      ")}${lines.length > 8 ? `\n      ... ${lines.length - 8} more` : ""}`);
          }
          const result = await countDifferentPixels(readFileSync(beforeFolder + file), picture);
          if (result.sizeChanged) changed.push(`${file}: size ${result.sizeChanged}`);
          else if (result.count > 0) changed.push(`${file}: ${result.count} pixels`);
        }
      }
    }
  }
} finally {
  await setMode(modeBefore);
  await setReduceMotion(reduceBefore);
  await page.setViewportSize({ width: 1280, height: 844 });
}

console.log(`pages: ${pages.map((p) => p[0]).join(", ")}`);
if (skipped.length > 0) console.log(`skipped: ${[...new Set(skipped)].join("; ")}`);
if (which === "before") {
  console.log(`saved in shots/cssdiff/before/`);
} else {
  // the styles are the real test; pixels can also differ because of a clock or a refresh, so they're only a hint
  for (const line of styleChanges) console.log(`STYLE CHANGED ${line}`);
  for (const line of changed) console.log(`pixels differ (look if a style changed too) ${line}`);
  console.log(`${compared - styleChanges.length}/${compared} pages have exactly the same styles; ${compared - changed.length}/${compared} same pixels`);
}
await browser.close();   // only disconnects; the app keeps running
process.exitCode = which === "after" && styleChanges.length > 0 ? 1 : 0;
