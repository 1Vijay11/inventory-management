// Phase 2 Task 8: Card, StatCard, Badge, EmptyState, Skeleton and the ui-stagger helper in the RUNNING app (Debug, Windows,
// port 9222), on /design's "Cards" section (#ds-cards).
//   - Card: three shadow levels; with OnClick the whole card is one button (Tab + Enter work), without it nothing to tap;
//   - StatCard: three fit in one row on a phone; value 20 px on a phone, 28 px on Windows with the hint shown; a long value
//     ends in "…" with the full value as the tooltip; Loading = skeletons in a card of the same height;
//   - Badge: every tone reads at 4.5:1 in light and dark; long text stays inside;
//   - EmptyState: title, words and a working button; fades in (not with reduce motion);
//   - Skeleton: line / box / circle shapes; the shimmer runs, and stops with reduce motion;
//   - ui-stagger: children start 45 ms apart; with reduce motion, at once.
// Run from this folder (the Debug app must be running, signed in):   node t_cards_live.mjs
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

// Blazor writes its crashes to the console ("...at Microsoft.AspNetCore.Components..."). After one, no button on the page
// works, so the checks below would fail one by one for no clear reason: collect them and report them as their own check.
const blazorErrors = [];
page.on("console", (message) => {
  const text = message.text();
  if (message.type() === "error" && (text.includes("Microsoft.AspNetCore.Components") || text.includes("Unhandled exception"))) {
    blazorErrors.push(text.split("\n")[0].slice(0, 200));
  }
});

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}

async function open(width) {
  await page.setViewportSize({ width, height: width <= 500 ? 844 : 900 });
  await page.goto(`${APP_ORIGIN}/design`);
  await page.waitForTimeout(1500);
  if (new URL(page.url()).pathname !== "/design") await stop(`the app showed ${new URL(page.url()).pathname}, not /design.`, browser);
}
async function press(testName) {
  await page.click(`[data-test="${testName}"]`);
  await page.waitForTimeout(600);
}

await open(390);
await press("mode-light");
const section = await page.$("#ds-cards");
check("/design has a Cards section (#ds-cards)", section !== null);
if (section === null) {
  console.log(`${passed}/${total} passed`);
  await browser.close();
  process.exit(1);
}
const count = async () => Number(await page.textContent('[data-test="card-count"]'));

// ── Card ──
const shadows = await page.evaluate(() => {
  const list = [];
  for (const level of [1, 2, 3]) {
    const card = document.querySelector(`[data-test="card-e${level}"]`);
    list.push(card ? getComputedStyle(card).boxShadow : "missing");
  }
  return list;
});
check(`Card: three different shadow levels [${shadows.map((s) => s.slice(0, 24)).join(" | ")}]`,
  shadows.every((s) => s !== "none" && s !== "missing") && new Set(shadows).size === 3);

const plain = await page.$eval('[data-test="card-e1"]', (c) => ({ tag: c.tagName, tab: c.tabIndex }));
check(`Card without OnClick: nothing to tap or Tab to [${plain.tag}, tabIndex ${plain.tab}]`, plain.tag !== "BUTTON" && plain.tab < 0);

const clickable = await page.$eval('[data-test="card-click"]', (c) => ({ tag: c.tagName, height: c.getBoundingClientRect().height }));
check(`Card with OnClick: the whole card is one button [${clickable.tag}, ${Math.round(clickable.height)} px tall]`,
  clickable.tag === "BUTTON" && clickable.height >= 44);
await page.click("#ds-cards-heading");
let reached = false;
for (let tries = 0; tries < 30 && !reached; tries++) {
  await page.keyboard.press("Tab");
  reached = await page.evaluate(() => document.activeElement?.getAttribute("data-test") === "card-click");
}
let before = await count();
if (reached) await page.keyboard.press("Enter");
await page.waitForTimeout(200);
check(`Tab reaches the clickable card and Enter opens it [${before} -> ${await count()}]`, reached && (await count()) === before + 1);

// ── StatCard on a phone ──
const phoneStats = await page.evaluate(() => {
  const cards = [...document.querySelectorAll('[data-test="stat-row"] .ui-stat-card')];
  const result = { count: cards.length, tops: new Set(), overflow: [], valueSize: "", hintShown: false };
  for (const card of cards) {
    result.tops.add(Math.round(card.getBoundingClientRect().top));
    if (card.scrollWidth > card.clientWidth + 1) result.overflow.push(card.innerText.split("\n")[0]);
  }
  result.tops = result.tops.size;
  const value = document.querySelector('[data-test="stat-row"] .ui-stat-card__value');
  if (value) result.valueSize = getComputedStyle(value).fontSize;
  const hint = document.querySelector('[data-test="stat-row"] .ui-stat-card__hint');
  result.hintShown = hint ? hint.getBoundingClientRect().height > 0 : false;
  return result;
});
check(`phone: three stat cards in one row, nothing spills [${phoneStats.count} cards, ${phoneStats.tops} row(s), spills: ${phoneStats.overflow.join(", ") || "none"}]`,
  phoneStats.count === 3 && phoneStats.tops === 1 && phoneStats.overflow.length === 0);
check(`phone: value 20 px, hint hidden [${phoneStats.valueSize}, hint shown ${phoneStats.hintShown}]`, phoneStats.valueSize === "20px" && !phoneStats.hintShown);

const cutLabels = await page.$$eval('[data-test="stat-row"] .ui-stat-card__label', (labels) =>
  labels.filter((l) => l.scrollWidth > l.clientWidth).map((l) => l.textContent));
check(`phone: the stat labels fit, none cut short [cut: ${cutLabels.join(", ") || "none"}]`, cutLabels.length === 0);

const longValue = await page.$eval('[data-test="stat-long"] .ui-stat-card__value', (v) => ({
  cut: v.scrollWidth > v.clientWidth, ending: getComputedStyle(v).textOverflow, tooltip: v.getAttribute("title"), text: v.textContent
}));
check(`a long value ends in "…" with the full value as tooltip [cut ${longValue.cut}, ${longValue.ending}, title "${longValue.tooltip}"]`,
  longValue.cut && longValue.ending === "ellipsis" && longValue.tooltip === longValue.text);

const loadedHeight = await page.$eval('[data-test="stat-row"] .ui-stat-card', (c) => c.getBoundingClientRect().height);
await press("stat-loading-toggle");
const loading = await page.evaluate(() => {
  const card = document.querySelector('[data-test="stat-row"] .ui-stat-card');
  return { height: card.getBoundingClientRect().height, busy: card.getAttribute("aria-busy"), skeletons: card.querySelectorAll(".ui-skeleton").length };
});
await press("stat-loading-toggle");
check(`StatCard Loading: skeletons, same height [${Math.round(loadedHeight)} -> ${Math.round(loading.height)} px, ${loading.skeletons} skeletons, aria-busy ${loading.busy}]`,
  loading.skeletons >= 2 && Math.abs(loadedHeight - loading.height) <= 1 && loading.busy === "true");

// ── Badge ──
async function badgeContrast() {
  return page.evaluate(() => {
    function rgb(text) {
      const parts = text.match(/rgba?\(([^)]+)\)/)[1].split(",").map((p) => parseFloat(p));
      return { r: parts[0], g: parts[1], b: parts[2], a: parts.length > 3 ? parts[3] : 1 };
    }
    function luminance(c) {
      const channel = (v) => {
        v = v / 255;
        return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
      };
      return 0.2126 * channel(c.r) + 0.7152 * channel(c.g) + 0.0722 * channel(c.b);
    }
    const results = [];
    for (const tone of ["neutral", "accent", "success", "warning", "danger"]) {
      const badge = document.querySelector(`[data-test="badge-${tone}"]`);
      if (!badge) {
        results.push({ tone, ratio: 0 });
        continue;
      }
      const a = luminance(rgb(getComputedStyle(badge).color));
      const b = luminance(rgb(getComputedStyle(badge).backgroundColor));
      results.push({ tone, ratio: (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05) });
    }
    return results;
  });
}
for (const mode of ["light", "dark"]) {
  await press(`mode-${mode}`);
  await page.waitForTimeout(300);
  const results = await badgeContrast();
  check(`${mode}: every badge tone reads at 4.5:1 [${results.map((r) => `${r.tone} ${r.ratio.toFixed(2)}`).join(", ")}]`, results.every((r) => r.ratio >= 4.5));
}
await press("mode-light");
const longBadge = await page.$eval('[data-test="badge-long"]', (b) => {
  const box = b.getBoundingClientRect();
  const parent = b.closest(".ds-section").getBoundingClientRect();
  return { inside: box.right <= parent.right + 0.5, ending: getComputedStyle(b).textOverflow, tooltip: b.getAttribute("title") };
});
check(`a long badge stays inside and ends in "…" [inside ${longBadge.inside}, ${longBadge.ending}, title ${longBadge.tooltip ? "yes" : "no"}]`,
  longBadge.inside && longBadge.ending === "ellipsis" && !!longBadge.tooltip);

// ── EmptyState ──
const empty = await page.evaluate(() => {
  const box = document.querySelector('[data-test="empty-demo"]');
  if (!box) return null;
  return {
    title: box.querySelector(".ui-empty__title")?.textContent ?? "",
    text: box.querySelector(".ui-empty__text")?.textContent ?? "",
    hasButton: !!box.querySelector(".ui-button"),
    animation: getComputedStyle(box).animationName
  };
});
check(`EmptyState: title, words, a button, fades in [${empty ? `"${empty.title}", button ${empty.hasButton}, animation ${empty.animation}` : "missing"}]`,
  empty !== null && empty.title.length > 0 && empty.text.length > 0 && empty.hasButton && empty.animation !== "none");
before = await count();
await page.click('[data-test="empty-demo"] .ui-button');
await page.waitForTimeout(200);
check(`EmptyState's button works [${before} -> ${await count()}]`, (await count()) === before + 1);

// ── Skeleton ──
const shapes = await page.evaluate(() => {
  const read = (name) => {
    const s = document.querySelector(`[data-test="skeleton-${name}"]`);
    if (!s) return null;
    const box = s.getBoundingClientRect();
    return { width: Math.round(box.width), height: Math.round(box.height), radius: getComputedStyle(s).borderRadius, animation: getComputedStyle(s).animationName };
  };
  return { line: read("line"), box: read("box"), circle: read("circle") };
});
const shapesOk = shapes.line && shapes.box && shapes.circle && shapes.circle.width === shapes.circle.height && shapes.circle.width > 0
  && shapes.line.height < shapes.box.height && shapes.line.animation !== "none";
check(`Skeleton: line, box and circle; the shimmer runs [${JSON.stringify(shapes)}]`, !!shapesOk);

// ── ui-stagger ──
const delays = await page.$$eval('[data-test="stagger-demo"] > *', (items) => items.map((i) => getComputedStyle(i).animationDelay));
check(`ui-stagger: children start 45 ms apart [${delays.slice(0, 4).join(", ")}]`,
  delays.length >= 4 && delays[0] === "0s" && delays[1] === "0.045s" && delays[2] === "0.09s" && delays[3] === "0.135s");

// ── reduce motion: no shimmer, no fade, no stagger ──
await press("reduce-motion");
const calm = await page.evaluate(() => ({
  skeleton: getComputedStyle(document.querySelector('[data-test="skeleton-line"]')).animationName,
  empty: getComputedStyle(document.querySelector('[data-test="empty-demo"]')).animationName,
  stagger: getComputedStyle(document.querySelector('[data-test="stagger-demo"] > :nth-child(3)')).animationName
}));
await press("reduce-motion");
check(`reduce motion: shimmer, fade and stagger all off [${calm.skeleton}, ${calm.empty}, ${calm.stagger}]`,
  calm.skeleton === "none" && calm.empty === "none" && calm.stagger === "none");

// ── StatCard on Windows ──
await open(1280);
const wide = await page.evaluate(() => {
  const value = document.querySelector('[data-test="stat-row"] .ui-stat-card__value');
  const hint = document.querySelector('[data-test="stat-row"] .ui-stat-card__hint');
  return { valueSize: value ? getComputedStyle(value).fontSize : "", hintShown: hint ? hint.getBoundingClientRect().height > 0 : false };
});
check(`Windows: value 28 px with the hint shown [${wide.valueSize}, hint shown ${wide.hintShown}]`, wide.valueSize === "28px" && wide.hintShown);
const wideLoaded = await page.$eval('[data-test="stat-row"] .ui-stat-card', (c) => c.getBoundingClientRect().height);
await press("stat-loading-toggle");
const wideLoading = await page.$eval('[data-test="stat-row"] .ui-stat-card', (c) => c.getBoundingClientRect().height);
await press("stat-loading-toggle");
check(`Windows: StatCard the same height loading [${Math.round(wideLoaded)} -> ${Math.round(wideLoading)} px]`, Math.abs(wideLoaded - wideLoading) <= 1);

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);

await page.click('[data-test="back-to-profile"]');
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
