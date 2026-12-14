// Phase 2 Task 10: Dropdown, Select and MultiSelect in the RUNNING app (Debug, Windows, port 9222), on /design's "Choosing" section.
//   Dropdown: grows from its button (origin at the button), raised surface + shadow, 46 px rows; picking closes it (never-again 8);
//   Escape closes and gives focus back to the button; a tap outside closes; it can be reopened while it's still closing;
//   reduce motion: no grow.
//   Select: real label, placeholder, picking closes and shows the choice; 50 options scroll inside a panel that fits a 390 px
//   phone; a 255-character option wraps inside the panel and the button cuts it with "..."; the error state.
//   MultiSelect: whole row taps the round tick; only the options scroll, with a fade, and Clear / Apply stay visible
//   (never-again 4); Apply saves and closes, Escape throws the picks away, Clear empties them.
// Run from this folder (the Debug app must be running, signed in):   node t_selects_live.mjs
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

// a Blazor crash stops every control on the page: report it by name (see t_cards_live.mjs)
const blazorErrors = [];
page.on("console", (message) => {
  const text = message.text();
  if (message.type() === "error" && (text.includes("Microsoft.AspNetCore.Components") || text.includes("Unhandled exception"))) {
    blazorErrors.push(text.split("\n")[0].slice(0, 200));
  }
});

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
const trigger = (name) => `[data-test="${name}"]`;
const wrapper = (name) => `.ui-dropdown:has(> .ui-dropdown__anchor > [data-test="${name}"])`;
const panel = (name) => `${wrapper(name)} .ui-dropdown__panel`;
const expanded = async (name) => page.getAttribute(trigger(name), "aria-expanded");
const panelCount = async (name) => (await page.$$(panel(name))).length;
async function open(name) {
  await page.click(trigger(name));
  await page.waitForTimeout(400);
}
// what a token's colour computes to (so it can be compared with getComputedStyle results)
const tokenBackground = (token) => page.evaluate((t) => {
  const probe = document.createElement("span");
  probe.style.backgroundColor = `var(${t})`;
  document.body.appendChild(probe);
  const value = getComputedStyle(probe).backgroundColor;
  probe.remove();
  return value;
}, token);

await page.click('[data-test="mode-light"]');
await page.waitForTimeout(400);
const section = await page.$("#ds-choosing");
check("/design has a Choosing section (#ds-choosing)", section !== null);
if (section === null) {
  console.log(`${passed}/${total} passed`);
  await browser.close();
  process.exit(1);
}

// ── Dropdown ──
await page.locator(trigger("dd")).scrollIntoViewIfNeeded();
check(`closed to start: aria-expanded false, no panel [${await expanded("dd")}, ${await panelCount("dd")}]`, (await expanded("dd")) === "false" && (await panelCount("dd")) === 0);
await open("dd");
const look = await page.$eval(panel("dd"), (p) => {
  const style = getComputedStyle(p);
  const box = p.getBoundingClientRect();
  const button = p.closest(".ui-dropdown").querySelector(".ui-dropdown__trigger").getBoundingClientRect();
  const rows = [...p.querySelectorAll("button")].map((b) => Math.round(b.getBoundingClientRect().height));
  return { origin: style.transformOrigin, background: style.backgroundColor, shadow: style.boxShadow, opacity: style.opacity,
    gapBelowButton: Math.round(box.top - button.bottom), leftsMatch: Math.abs(box.left - button.left) < 2, rows };
});
const raised = await tokenBackground("--color-surface-raised");
check(`open: aria-expanded true, raised surface + shadow, fully shown [${await expanded("dd")}, ${look.background}, opacity ${look.opacity}]`,
  (await expanded("dd")) === "true" && look.background === raised && look.shadow !== "none" && look.opacity === "1");
check(`grows from its button: just under it, left edges lined up, origin at the top left [gap ${look.gapBelowButton}, ${look.leftsMatch}, ${look.origin}]`,
  look.gapBelowButton >= 0 && look.gapBelowButton <= 12 && look.leftsMatch && look.origin.startsWith("0px 0px"));
check(`rows are at least 46 px tall [${look.rows.join(", ")}]`, look.rows.length >= 3 && look.rows.every((h) => h >= 46));

const countBefore = Number(await page.textContent('[data-test="dd-count"]'));
await page.click('[data-test="dd-copy"]');
await page.waitForTimeout(500);
check(`picking an item runs it and closes the menu [count ${countBefore} -> ${await page.textContent('[data-test="dd-count"]')}, ${await expanded("dd")}, panels ${await panelCount("dd")}]`,
  Number(await page.textContent('[data-test="dd-count"]')) === countBefore + 1 && (await expanded("dd")) === "false" && (await panelCount("dd")) === 0);

await open("dd");
await page.keyboard.press("Escape");
await page.waitForTimeout(500);
const focusedAfterEscape = await page.evaluate(() => document.activeElement?.getAttribute("data-test"));
check(`Escape closes and the focus goes back to the button [${await expanded("dd")}, focus on ${focusedAfterEscape}]`,
  (await expanded("dd")) === "false" && (await panelCount("dd")) === 0 && focusedAfterEscape === "dd");

await open("dd");
await page.mouse.click(370, 820);   // far from the menu
await page.waitForTimeout(500);
check(`a tap outside closes it [${await expanded("dd")}, panels ${await panelCount("dd")}]`, (await expanded("dd")) === "false" && (await panelCount("dd")) === 0);

// open, close, and open again while it's still closing: it must end up open
await open("dd");
await page.click(trigger("dd"));
await page.waitForTimeout(30);
const midClose = await page.$$eval(`${panel("dd")}.is-closing`, (p) => p.length);
await page.click(trigger("dd"), { force: true });
await page.waitForTimeout(500);
const reopened = await page.$eval(panel("dd"), (p) => getComputedStyle(p).opacity).catch(() => "none");
check(`can be reopened while still closing [was closing ${midClose === 1}, now ${await expanded("dd")}, opacity ${reopened}]`,
  midClose === 1 && (await expanded("dd")) === "true" && reopened === "1");
await page.keyboard.press("Escape");
await page.waitForTimeout(400);

await open("dd-end");
const endLook = await page.$eval(panel("dd-end"), (p) => {
  const box = p.getBoundingClientRect();
  const button = p.closest(".ui-dropdown").querySelector(".ui-dropdown__trigger").getBoundingClientRect();
  return { origin: getComputedStyle(p).transformOrigin, rightsMatch: Math.abs(box.right - button.right) < 2, left: Math.round(box.left) };
});
check(`a menu at the right edge opens leftwards and grows from the top right [${endLook.rightsMatch}, left ${endLook.left}, ${endLook.origin}]`,
  endLook.rightsMatch && endLook.left >= 0 && !endLook.origin.startsWith("0px"));
await page.keyboard.press("Escape");
await page.waitForTimeout(400);

await page.click('[data-test="reduce-motion"]');
await page.waitForTimeout(300);
await page.click(trigger("dd"));
await page.waitForTimeout(20);
const calm = await page.$eval(panel("dd"), (p) => ({ duration: getComputedStyle(p).transitionDuration, opacity: getComputedStyle(p).opacity }));
await page.keyboard.press("Escape");
await page.waitForTimeout(300);
await page.click('[data-test="reduce-motion"]');
await page.waitForTimeout(300);
check(`reduce motion: no grow, it's simply there [${calm.duration}, opacity ${calm.opacity}]`, calm.duration.split(",").every((d) => parseFloat(d) === 0) && calm.opacity === "1");

// ── Select ──
const sel = await page.$eval(trigger("sel"), (b) => {
  const label = document.querySelector(`label[for="${b.id}"]`);
  return { label: label ? label.textContent.trim() : null, text: b.textContent.trim(), height: Math.round(b.getBoundingClientRect().height), popup: b.getAttribute("aria-haspopup") };
});
check(`Select: a real label, the placeholder, 48 px [${sel.label}, "${sel.text}", ${sel.height}, haspopup ${sel.popup}]`,
  sel.label === "Category" && sel.text.includes("Choose a category") && sel.height === 48 && sel.popup === "listbox");
await open("sel");
const options = await page.$$eval(`${panel("sel")} [role="option"]`, (o) => o.map((x) => x.textContent.trim()));
await page.click(`${panel("sel")} [role="option"] >> text=Keychains`);
await page.waitForTimeout(500);
check(`picking closes it and shows the choice [${options.length} options; "${(await page.textContent(trigger("sel"))).trim()}", value "${await page.textContent('[data-test="sel-echo"]')}", ${await expanded("sel")}]`,
  options.length >= 4 && (await page.textContent(trigger("sel"))).includes("Keychains") && (await page.textContent('[data-test="sel-echo"]')) === "keychains" && (await panelCount("sel")) === 0);
await open("sel");
const selected = await page.$$eval(`${panel("sel")} [aria-selected="true"]`, (o) => o.map((x) => x.textContent.trim()));
check(`the chosen option is marked when it opens again [${selected.join(", ")}]`, selected.length === 1 && selected[0].includes("Keychains"));
await page.keyboard.press("Escape");
await page.waitForTimeout(400);

// 50 options and a 255-character label, at 390 px
await page.locator(trigger("sel-long")).scrollIntoViewIfNeeded();
await open("sel-long");
const long = await page.$eval(panel("sel-long"), (p) => {
  const list = p.querySelector('[role="listbox"]');
  const box = p.getBoundingClientRect();
  const longest = [...p.querySelectorAll('[role="option"]')].sort((a, b) => b.textContent.length - a.textContent.length)[0];
  return { options: p.querySelectorAll('[role="option"]').length, height: Math.round(box.height), left: Math.round(box.left), right: Math.round(box.right),
    scrolls: list.scrollHeight > list.clientHeight + 10, longestChars: longest.textContent.trim().length,
    longestFits: longest.scrollWidth <= longest.clientWidth + 1, pageWidth: document.documentElement.scrollWidth };
});
check(`50 options scroll inside a panel that fits the phone [${long.options} options, panel ${long.height} px tall, x ${long.left}..${long.right}, scrolls ${long.scrolls}, page ${long.pageWidth}]`,
  long.options === 50 && long.height <= 420 && long.left >= 0 && long.right <= 390 && long.scrolls && long.pageWidth <= 390);
check(`a ${long.longestChars}-character option wraps inside the panel [fits ${long.longestFits}]`, long.longestChars >= 255 && long.longestFits);
await page.click(`${panel("sel-long")} [role="option"] >> nth=3`);   // the long one
await page.waitForTimeout(500);
const cut = await page.$eval(trigger("sel-long"), (b) => {
  const text = b.querySelector(".ui-dropdown__value");
  return { overflow: getComputedStyle(text).textOverflow, height: Math.round(b.getBoundingClientRect().height), right: Math.round(b.getBoundingClientRect().right) };
});
check(`the button cuts a long choice with "..." and keeps its size [${cut.overflow}, ${cut.height} px, right ${cut.right}]`, cut.overflow === "ellipsis" && cut.height === 48 && cut.right <= 390);

const selError = await page.$eval(trigger("sel-error"), (b) => {
  const ids = (b.getAttribute("aria-describedby") || "").split(" ").filter((x) => x);
  return { invalid: b.getAttribute("aria-invalid"), message: ids.map((id) => document.getElementById(id)?.textContent.trim() ?? "").join(" ") };
});
check(`Select error: marked + message linked [${selError.invalid}, "${selError.message.slice(0, 30)}"]`, selError.invalid === "true" && selError.message.startsWith("Pick a category"));

// ── MultiSelect ──
await page.locator(trigger("ms")).scrollIntoViewIfNeeded();
await open("ms");
const ms = await page.$eval(panel("ms"), (p) => {
  const list = p.querySelector(".ui-multi__list");
  const row = p.querySelector('[role="checkbox"]');
  const tick = row.querySelector(".ui-multi__tick");
  const apply = p.querySelector(".ui-multi__apply").getBoundingClientRect();
  const box = p.getBoundingClientRect();
  return { rows: p.querySelectorAll('[role="checkbox"]').length, listScrolls: list.scrollHeight > list.clientHeight + 10,
    panelScrolls: p.scrollHeight > p.clientHeight + 1, fade: getComputedStyle(list).maskImage || getComputedStyle(list).webkitMaskImage,
    rowWidth: Math.round(row.getBoundingClientRect().width), listWidth: Math.round(list.clientWidth), rowHeight: Math.round(row.getBoundingClientRect().height),
    tick: { w: Math.round(tick.getBoundingClientRect().width), radius: getComputedStyle(tick).borderRadius },
    applyShown: apply.top >= box.top && apply.bottom <= box.bottom && apply.bottom <= innerHeight,
    where: `panel ${Math.round(box.top)}..${Math.round(box.bottom)}, Apply ..${Math.round(apply.bottom)}, screen ${innerHeight}` };
});
check(`only the options scroll, with a fade [list ${ms.listScrolls}, panel ${ms.panelScrolls}, fade ${ms.fade.slice(0, 24)}]`, ms.listScrolls && !ms.panelScrolls && ms.fade.includes("gradient"));
check(`Apply is visible without scrolling [${ms.applyShown}; ${ms.where}]`, ms.applyShown);
check(`whole row is the tap target, 46 px+, round 24 px tick [row ${ms.rowWidth}/${ms.listWidth} wide, ${ms.rowHeight} tall, tick ${ms.tick.w} ${ms.tick.radius}]`,
  ms.rowWidth >= ms.listWidth - 16 && ms.rowHeight >= 46 && ms.tick.w === 24 && (ms.tick.radius === "50%" || parseFloat(ms.tick.radius) >= 12));

await page.click(`${panel("ms")} [role="checkbox"] >> nth=0`);
await page.click(`${panel("ms")} [role="checkbox"] >> nth=2`);
await page.locator(`${panel("ms")} [role="checkbox"] >> nth=40`).scrollIntoViewIfNeeded();
await page.click(`${panel("ms")} [role="checkbox"] >> nth=40`);
await page.waitForTimeout(300);
const ticked = await page.$$eval(`${panel("ms")} [aria-checked="true"]`, (r) => r.length);
const applyAfterScroll = await page.$eval(`${panel("ms")} .ui-multi__apply`, (a) => { const r = a.getBoundingClientRect(); return r.bottom <= innerHeight && r.top >= 0; });
check(`tapping rows ticks them; Apply still visible after scrolling the list [${ticked} ticked, ${applyAfterScroll}]`, ticked === 3 && applyAfterScroll);
check(`nothing is saved before Apply [echo "${await page.textContent('[data-test="ms-echo"]')}"]`, (await page.textContent('[data-test="ms-echo"]')) === "");
await page.click(`${panel("ms")} .ui-multi__actions button >> text=Apply`);
await page.waitForTimeout(500);
const applied = await page.textContent('[data-test="ms-echo"]');
check(`Apply saves and closes [echo "${applied}", ${await expanded("ms")}, button "${(await page.textContent(trigger("ms"))).trim()}"]`,
  applied.split(",").length === 3 && (await panelCount("ms")) === 0 && (await page.textContent(trigger("ms"))).includes("3"));

await open("ms");
await page.click(`${panel("ms")} [role="checkbox"] >> nth=5`);
await page.keyboard.press("Escape");
await page.waitForTimeout(400);
check(`Escape throws away unsaved picks [echo "${await page.textContent('[data-test="ms-echo"]')}"]`, (await page.textContent('[data-test="ms-echo"]')) === applied);

await open("ms");
await page.click(`${panel("ms")} .ui-multi__actions button >> text=Clear`);
await page.waitForTimeout(200);
const afterClear = await page.$$eval(`${panel("ms")} [aria-checked="true"]`, (r) => r.length);
await page.click(`${panel("ms")} .ui-multi__actions button >> text=Apply`);
await page.waitForTimeout(400);
check(`Clear empties the picks [${afterClear} ticked, echo "${await page.textContent('[data-test="ms-echo"]')}"]`, afterClear === 0 && (await page.textContent('[data-test="ms-echo"]')) === "");

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);
await page.click('[data-test="back-to-profile"]');
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
