// Phase 2 Task 7: Icon, Button and IconButton in the RUNNING app (Debug, Windows, port 9222), on /design's "Buttons" section.
//   - sizes: every button at least 44 px tall, icon buttons exactly 44 x 44 with a label (aria-label = tooltip);
//   - keyboard: Tab reaches a button, the focus ring shows, Enter and Space both press it (plan Review Focus 5);
//   - Loading: taps do nothing, the width doesn't change; a quick double tap on a slow button runs it once;
//   - Disabled does nothing; an unknown icon name is an empty box of the right size (no crash); known icons load from the app;
//   - press: scales down; with reduce motion on, no transition time;
//   - every kind (Primary, Secondary, Ghost, Danger) reads at 4.5:1 in light AND dark.
// Run from this folder (the Debug app must be running, signed in):   node t_buttons_live.mjs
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
if (new URL(page.url()).pathname !== "/design") await stop(`the app showed ${new URL(page.url()).pathname}, not /design.`, browser);

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}

const section = await page.$("#ds-buttons");
check("/design has a Buttons section (#ds-buttons)", section !== null);
if (section === null) {
  console.log(`${passed}/${total} passed`);
  await browser.close();
  process.exit(1);
}

// the number the demo buttons add to
const count = async () => Number(await page.textContent('[data-test="btn-count"]'));
// a theme button on /design (Task 6)
async function themeButton(name) {
  await page.click(`[data-test="${name}"]`);
  await page.waitForTimeout(500);
}
await themeButton("mode-light");

// ── sizes and labels ──
const sizes = await page.evaluate(() => {
  const problems = [];
  for (const b of document.querySelectorAll("#ds-buttons .ui-button")) {
    const box = b.getBoundingClientRect();
    if (box.height < 44) problems.push(`button "${b.innerText.trim()}" is ${Math.round(box.height)} px tall`);
  }
  const iconButtons = document.querySelectorAll("#ds-buttons .ui-icon-button");
  for (const b of iconButtons) {
    const box = b.getBoundingClientRect();
    if (Math.round(box.width) !== 44 || Math.round(box.height) !== 44) problems.push(`icon button is ${Math.round(box.width)} x ${Math.round(box.height)}`);
    const label = b.getAttribute("aria-label");
    if (!label || label !== b.getAttribute("title")) problems.push(`icon button label "${label}" / tooltip "${b.getAttribute("title")}"`);
  }
  return { problems, buttons: document.querySelectorAll("#ds-buttons .ui-button").length, iconButtons: iconButtons.length };
});
check(`sizes: ${sizes.buttons} buttons >= 44 px tall, ${sizes.iconButtons} icon buttons 44 x 44 with label = tooltip` +
  (sizes.problems.length ? ` [${sizes.problems.slice(0, 4).join("; ")}]` : ""), sizes.problems.length === 0 && sizes.buttons >= 8 && sizes.iconButtons >= 2);

// ── keyboard ──
await page.click("#ds-buttons-heading");   // start from just before the buttons
let reached = false;
for (let tries = 0; tries < 30 && !reached; tries++) {
  await page.keyboard.press("Tab");
  reached = await page.evaluate(() => document.activeElement?.getAttribute("data-test") === "btn-demo");
}
const ring = reached ? await page.evaluate(() => getComputedStyle(document.activeElement).outlineStyle) : "not reached";
check(`Tab reaches the demo button and shows a focus ring [outline ${ring}]`, reached && ring !== "none");
let before = await count();
await page.keyboard.press("Enter");
await page.waitForTimeout(200);
const afterEnter = await count();
await page.keyboard.press("Space");
await page.waitForTimeout(200);
const afterSpace = await count();
check(`Enter and Space press it [${before} -> ${afterEnter} -> ${afterSpace}]`, afterEnter === before + 1 && afterSpace === before + 2);

// ── Loading, slow, Disabled ──
before = await count();
await page.click('[data-test="btn-loading"]', { force: true });
await page.click('[data-test="btn-loading"]', { force: true });
await page.waitForTimeout(300);
const busy = await page.getAttribute('[data-test="btn-loading"]', "aria-busy");
check(`a Loading button ignores taps [count ${before} -> ${await count()}, aria-busy ${busy}]`, (await count()) === before && busy === "true");

before = await count();
await page.dblclick('[data-test="btn-slow"]');
await page.waitForTimeout(1500);   // the slow button takes 800 ms
check(`a quick double tap on a slow button runs it once [${before} -> ${await count()}]`, (await count()) === before + 1);

before = await count();
await page.click('[data-test="btn-disabled"]', { force: true });
await page.waitForTimeout(300);
check(`a Disabled button does nothing [${before} -> ${await count()}]`, (await count()) === before);

const widthBefore = (await page.$eval('[data-test="btn-save"]', (b) => b.getBoundingClientRect().width));
await page.click('[data-test="btn-save-toggle"]');
await page.waitForTimeout(300);
const widthLoading = (await page.$eval('[data-test="btn-save"]', (b) => b.getBoundingClientRect().width));
const loadingClass = await page.$eval('[data-test="btn-save"]', (b) => b.classList.contains("is-loading"));
await page.click('[data-test="btn-save-toggle"]');
check(`Loading keeps the width [${widthBefore.toFixed(1)} -> ${widthLoading.toFixed(1)} px, loading ${loadingClass}]`,
  loadingClass && Math.abs(widthBefore - widthLoading) < 0.5);

// ── icons ──
const unknown = await page.$eval('[data-test="icon-unknown"]', (i) => {
  const box = i.getBoundingClientRect();
  return { width: Math.round(box.width), height: Math.round(box.height) };
});
check(`an unknown icon name is an empty 20 x 20 box [${unknown.width} x ${unknown.height}]`, unknown.width === 20 && unknown.height === 20);
const iconFiles = await page.evaluate(async () => {
  const names = new Set();
  for (const i of document.querySelectorAll("#ds-buttons .ui-icon[data-icon]")) names.add(i.getAttribute("data-icon"));
  names.delete("not-a-real-icon");
  const missing = [];
  for (const name of names) {
    const reply = await fetch(`icons/${name}.svg`);
    if (!reply.ok) missing.push(name);
  }
  return { count: names.size, missing };
});
check(`the icons on the page load from the app [${iconFiles.count} icons, missing: ${iconFiles.missing.join(", ") || "none"}]`,
  iconFiles.count >= 3 && iconFiles.missing.length === 0);

// ── press ──
const demo = await page.$('[data-test="btn-demo"]');
const box = await demo.boundingBox();
await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
await page.mouse.down();
await page.waitForTimeout(250);
const pressed = await demo.evaluate((b) => getComputedStyle(b).transform);
await page.mouse.up();
const scale = pressed.startsWith("matrix(") ? Number(pressed.slice(7).split(",")[0]) : 1;
check(`pressing scales it down to 0.96 [${pressed}]`, Math.abs(scale - 0.96) < 0.005);

await themeButton("reduce-motion");
const durations = await demo.evaluate((b) => getComputedStyle(b).transitionDuration);
await themeButton("reduce-motion");
check(`reduce motion: no transition time [${durations}]`, durations.split(",").every((d) => parseFloat(d) === 0));

// ── contrast of every kind, light and dark ──
async function kindContrast() {
  return page.evaluate(() => {
    function rgb(text) {
      const m = text.match(/rgba?\(([^)]+)\)/);
      const parts = m[1].split(",").map((p) => parseFloat(p));
      return { r: parts[0], g: parts[1], b: parts[2], a: parts.length > 3 ? parts[3] : 1 };
    }
    function luminance(c) {
      const channel = (v) => {
        v = v / 255;
        return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
      };
      return 0.2126 * channel(c.r) + 0.7152 * channel(c.g) + 0.0722 * channel(c.b);
    }
    // the background really behind an element: its own, or the first parent with one
    function backgroundOf(element) {
      for (let e = element; e; e = e.parentElement) {
        const c = rgb(getComputedStyle(e).backgroundColor);
        if (c.a > 0) return c;
      }
      return { r: 255, g: 255, b: 255, a: 1 };
    }
    const results = [];
    for (const kind of ["primary", "secondary", "ghost", "danger"]) {
      const b = document.querySelector(`[data-test="kind-${kind}"]`);
      if (!b) {
        results.push({ kind, ratio: 0 });
        continue;
      }
      const a = luminance(rgb(getComputedStyle(b).color));
      const z = luminance(backgroundOf(b));
      results.push({ kind, ratio: (Math.max(a, z) + 0.05) / (Math.min(a, z) + 0.05) });
    }
    return results;
  });
}
for (const mode of ["light", "dark"]) {
  await themeButton(`mode-${mode}`);
  await page.waitForTimeout(400);   // the colour fade
  const results = await kindContrast();
  const text = results.map((r) => `${r.kind} ${r.ratio.toFixed(2)}`).join(", ");
  check(`${mode}: every kind reads at 4.5:1 [${text}]`, results.every((r) => r.ratio >= 4.5));
}
await page.click('[data-test="back-to-profile"]');

console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
