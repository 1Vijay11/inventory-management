// Phase 2 Task 11: Table, Tabs, Steps, Toast and Modal in the RUNNING app (Debug, Windows, port 9222), on /design.
//   Table: sticky header; tapping a row opens it, a button inside the row does only its own thing; the name is a real button;
//   sort headers flip; a "fit" table never scrolls sideways at 390 px, a wide one scrolls inside its own box only.
//   Tabs: span the card's full width; tap and arrow keys pick. Steps: "Step 2 of 4", done / current marks.
//   Toast: shows, hides after about 4 s, stays while the pointer is on it, Undo runs and closes it, they stack.
//   Modal: a bottom sheet on phones and a centred dialog on Windows; focus goes in and stays in; Escape and the shade close it
//   and focus goes back to the button; the buttons at the bottom stay in sight; a theme change while a sheet, a dropdown and
//   a toast are open closes none of them (Review Focus 2).
// Run from this folder (the Debug app must be running, signed in):   node t_overlays_live.mjs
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

let passed = 0;
let total = 0;
function check(name, ok) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}`);
}
const text = async (testName) => (await page.textContent(`[data-test="${testName}"]`)).trim();
async function press(testName) {
  await page.click(`[data-test="${testName}"]`);
  await page.waitForTimeout(400);
}
const modalOpen = async () => (await page.$$(".ui-modal:not(.is-closing)")).length === 1;

await page.setViewportSize({ width: 390, height: 844 });
await page.goto(`${APP_ORIGIN}/design`);
await page.waitForTimeout(1500);
if (new URL(page.url()).pathname !== "/design") await stop(`the app showed ${new URL(page.url()).pathname}, not /design.`, browser);
await press("mode-light");

const sections = await page.$$eval("#ds-table, #ds-tabs, #ds-toasts", (s) => s.length);
check(`/design has the Table, Tabs + steps and Toasts + sheets sections [${sections} of 3]`, sections === 3);
if (sections !== 3) {
  console.log(`${passed}/${total} passed`);
  await browser.close();
  process.exit(1);
}

// ── Table ──
await page.locator('[data-test="table-fit"]').scrollIntoViewIfNeeded();
const head = await page.$eval('[data-test="table-fit"] th', (th) => getComputedStyle(th).position);
check(`the header sticks [${head}]`, head === "sticky");
const openBefore = Number(await text("row-open-count"));
await page.click('[data-test="table-fit"] tbody tr >> nth=1', { position: { x: 150, y: 10 } });   // on the row, away from its buttons
await page.waitForTimeout(300);
check(`tapping a row opens it [${openBefore} -> ${await text("row-open-count")}, opened "${await text("row-opened")}"]`,
  Number(await text("row-open-count")) === openBefore + 1 && (await text("row-opened")) !== "");
const stockOf = async (row) => Number((await page.textContent(`[data-test="stepper-${row}"] .ui-stepper__value`)).trim());
const stockBefore = await stockOf(0);
await page.click('[data-test="stepper-0"] .ui-stepper__plus');
await page.waitForTimeout(300);
const stockAfterPlus = await stockOf(0);
await page.click('[data-test="stepper-0"] .ui-stepper__minus');
await page.waitForTimeout(300);
check(`the stock + and - change only the stock, never open the row [${stockBefore} -> ${stockAfterPlus} -> ${await stockOf(0)}, opens still ${await text("row-open-count")}]`,
  stockAfterPlus === stockBefore + 1 && (await stockOf(0)) === stockBefore && Number(await text("row-open-count")) === openBefore + 1);

// screen readers: the number sits in ONE lasting live region (a region that is re-created each tap is usually not read out)
const liveRegion = await page.$('[data-test="stepper-0"] .ui-stepper__count[aria-live="polite"]');
await page.click('[data-test="stepper-0"] .ui-stepper__plus');
await page.waitForTimeout(300);
const liveStayed = liveRegion ? await liveRegion.evaluate((el) => el.isConnected && el.querySelector(".ui-stepper__value") !== null) : false;
await page.click('[data-test="stepper-0"] .ui-stepper__minus');
await page.waitForTimeout(300);
check(`the new stock number is read out: one lasting live region holds it [${liveRegion !== null}, still there after a tap ${liveStayed}]`, liveRegion !== null && liveStayed);

const stepper = await page.$eval('[data-test="stepper-0"]', (box) => {
  const minus = box.querySelector(".ui-stepper__minus").getBoundingClientRect();
  const plus = box.querySelector(".ui-stepper__plus").getBoundingClientRect();
  const look = getComputedStyle(box.querySelector(".ui-stepper__plus"));
  return { minus: `${Math.round(minus.width)}x${Math.round(minus.height)}`, plus: `${Math.round(plus.width)}x${Math.round(plus.height)}`,
    minusLabel: box.querySelector(".ui-stepper__minus").getAttribute("aria-label"), plusLabel: box.querySelector(".ui-stepper__plus").getAttribute("aria-label"),
    plain: look.backgroundColor === "rgba(0, 0, 0, 0)" && look.borderTopWidth === "0px" };
});
check(`the stepper has a plain - and + (no circle), 48 x 52 tap areas, named for the product [${stepper.minus}, ${stepper.plus}, "${stepper.minusLabel}" / "${stepper.plusLabel}", plain ${stepper.plain}]`,
  stepper.minus === "48x52" && stepper.plus === "48x52" && stepper.minusLabel === "One less Pink bunny" && stepper.plusLabel === "One more Pink bunny" && stepper.plain);

const stockColours = await page.evaluate(() => {
  const colourOf = (row) => getComputedStyle(document.querySelector(`[data-test="stepper-${row}"] .ui-stepper__value`)).color;
  const token = (name) => { const probe = document.createElement("span"); probe.style.color = `var(${name})`; document.body.appendChild(probe); const c = getComputedStyle(probe).color; probe.remove(); return c; };
  return { low: colourOf(1), out: colourOf(3), normal: colourOf(2), warning: token("--color-warning"), danger: token("--color-danger"), text: token("--color-text"),
    outMinusDisabled: document.querySelector('[data-test="stepper-3"] .ui-stepper__minus').disabled };
});
check(`low stock is amber, out of stock red, the rest plain; - is off at 0 [${stockColours.low === stockColours.warning}, ${stockColours.out === stockColours.danger}, ${stockColours.normal === stockColours.text}, ${stockColours.outMinusDisabled}]`,
  stockColours.low === stockColours.warning && stockColours.out === stockColours.danger && stockColours.normal === stockColours.text && stockColours.outMinusDisabled);

// room at the edges: nothing sits tight against the table's rounded sides
const edges = await page.$eval('[data-test="table-fit"]', (box) => {
  const outer = box.getBoundingClientRect();
  let left = 999;
  let right = 999;
  for (const row of box.querySelectorAll("tr")) {
    const first = row.firstElementChild;
    const last = row.lastElementChild;
    // the first cell's words (not a sort pill's hover area, which reaches a little further out on purpose)
    const walker = document.createTreeWalker(first, NodeFilter.SHOW_TEXT);
    let words = walker.nextNode();
    while (words && words.textContent.trim() === "") words = walker.nextNode();
    const range = document.createRange();
    range.selectNodeContents(words || first);
    left = Math.min(left, range.getBoundingClientRect().left - outer.left);
    // the last cell's visible ink: the stepper's + icon (not its bigger invisible tap area), or the header's words
    const icon = last.querySelector(".ui-stepper__plus .ui-icon");
    let inkRight;
    if (icon) {
      inkRight = icon.getBoundingClientRect().right;
    } else {
      const inner = document.createRange();
      inner.selectNodeContents(last);
      inkRight = inner.getBoundingClientRect().right;
    }
    right = Math.min(right, outer.right - inkRight);
  }
  return { left: Math.round(left), right: Math.round(right) };
});
check(`room at the edges: the first and last columns keep at least 16 px from the sides [left ${edges.left}, right ${edges.right}]`, edges.left >= 16 && edges.right >= 16);
await page.focus('[data-test="row-name-2"]');
await page.keyboard.press("Enter");
await page.waitForTimeout(300);
check(`the name is a real button: Enter opens the row [opened "${await text("row-opened")}"]`, Number(await text("row-open-count")) === openBefore + 2);

const sortHeader = '[data-test="table-fit"] th:has(button) >> nth=0';
// a roll only follows the stepper's own tap: re-sorting the rows afterwards must not roll any number in
await page.click('[data-test="stepper-1"] .ui-stepper__plus');
await page.waitForTimeout(300);
await page.click('[data-test="table-fit"] th:has(button) >> nth=1 >> button');   // sort by Price
await page.waitForTimeout(300);
const staleRolls = await page.$$eval('[data-test="table-fit"] .ui-stepper__value.rolls-up, [data-test="table-fit"] .ui-stepper__value.rolls-down', (n) => n.length);
check(`numbers only roll for their own tap, not when the rows are sorted afterwards [${staleRolls} rolling]`, staleRolls === 0);

await page.click(`${sortHeader} >> button`);
await page.waitForTimeout(300);
const sortOnce = await page.getAttribute(sortHeader, "aria-sort");
const firstOnce = (await page.textContent('[data-test="table-fit"] tbody tr >> nth=0')).trim().slice(0, 12);
await page.click(`${sortHeader} >> button`);
await page.waitForTimeout(300);
const sortTwice = await page.getAttribute(sortHeader, "aria-sort");
const firstTwice = (await page.textContent('[data-test="table-fit"] tbody tr >> nth=0')).trim().slice(0, 12);
check(`a sort header sorts, and again flips it [${sortOnce} "${firstOnce}" -> ${sortTwice} "${firstTwice}"]`,
  sortOnce === "ascending" && sortTwice === "descending" && firstOnce !== firstTwice);

const priceWrapped = await page.$$eval('[data-test="table-fit"] tbody td:nth-child(2)', (cells) => cells.some((c) => {
  const range = document.createRange();
  range.selectNodeContents(c);
  // "$" and the digits can be separate pieces on ONE line, so count the different line tops instead
  const tops = new Set();
  for (const rect of range.getClientRects()) tops.add(Math.round(rect.top));
  return tops.size > 1;
}));
check(`numbers never break across lines [a price on more than one line: ${priceWrapped}]`, !priceWrapped);
const fit = await page.$eval('[data-test="table-fit"]', (box) => ({ box: box.clientWidth, inner: box.scrollWidth }));
const wide = await page.$eval('[data-test="table-wide"] .ui-table-scroll', (box) => ({ box: box.clientWidth, inner: box.scrollWidth, overflow: getComputedStyle(box).overflowX }));
const pageWidth = await page.evaluate(() => document.documentElement.scrollWidth);
const hint = await page.$eval('[data-test="table-wide"] .ui-table-scroll', (box) => getComputedStyle(box).maskImage || getComputedStyle(box).webkitMaskImage);
const outerBox = await page.$eval('[data-test="table-wide"]', (box) => ({ shadow: getComputedStyle(box).boxShadow, mask: getComputedStyle(box).maskImage || getComputedStyle(box).webkitMaskImage }));
check(`the faded table keeps its shadow (the fade is on the inside, not on the card) [shadow ${outerBox.shadow !== "none"}, card mask ${outerBox.mask}]`,
  outerBox.shadow !== "none" && outerBox.mask === "none");
check(`a table that scrolls sideways fades at its right edge, so it shows there's more [${hint.slice(0, 30)}]`, hint.includes("gradient"));
const hintAtEnd = await page.$eval('[data-test="table-wide"] .ui-table-scroll', async (box) => {
  box.scrollLeft = box.scrollWidth;
  await new Promise((done) => setTimeout(done, 300));
  const mask = getComputedStyle(box).maskImage || getComputedStyle(box).webkitMaskImage;
  box.scrollLeft = 0;
  return mask;
});
check(`scrolled to the end, the fade goes (the last column is fully seen) [${hintAtEnd.slice(0, 20)}]`, hintAtEnd === "none");
check(`at 390 px the fit table fits, the wide one scrolls in its own box, the page doesn't [fit ${fit.inner}/${fit.box}, wide ${wide.inner}/${wide.box} ${wide.overflow}, page ${pageWidth}]`,
  fit.inner <= fit.box + 1 && wide.inner > wide.box + 20 && wide.overflow === "auto" && pageWidth <= 390);

// ── Tabs + Steps ──
await page.locator('[data-test="tabs"]').scrollIntoViewIfNeeded();
const tabs = await page.$eval('[data-test="tabs"]', (list) => {
  const card = list.parentElement;   // the card's inside: its width minus its padding
  const style = getComputedStyle(card);
  const inside = card.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
  return { role: list.getAttribute("role"), tabs: list.querySelectorAll('[role="tab"]').length, width: Math.round(list.getBoundingClientRect().width), card: Math.round(inside) };
});
check(`tabs: a tablist spanning the full width [${tabs.role}, ${tabs.tabs} tabs, ${tabs.width}/${tabs.card} px]`, tabs.role === "tablist" && tabs.tabs === 3 && Math.abs(tabs.width - tabs.card) <= 1);
await page.click('[data-test="tabs"] [role="tab"] >> nth=1');
await page.waitForTimeout(300);
const afterTap = await text("tabs-echo");
await page.keyboard.press("ArrowRight");
await page.waitForTimeout(300);
const afterArrow = await text("tabs-echo");
const focusedTab = await page.evaluate(() => document.activeElement?.getAttribute("aria-selected"));
check(`tap picks a tab; the right arrow moves to the next and focuses it [${afterTap} -> ${afterArrow}, focus on selected ${focusedTab}]`,
  afterTap === "sold" && afterArrow === "markets" && focusedTab === "true");

const steps = await page.$eval('[data-test="steps"]', (s) => ({
  text: s.textContent.replace(/\s+/g, " ").trim(),
  done: s.querySelectorAll(".is-done").length,
  current: s.querySelectorAll('[aria-current="step"]').length
}));
await press("steps-next");
const stepsNext = await page.$eval('[data-test="steps"]', (s) => s.querySelectorAll(".is-done").length);
check(`steps: "Step 2 of 4", one done, one current; Next moves on [${steps.text.slice(0, 30)}; done ${steps.done} -> ${stepsNext}, current ${steps.current}]`,
  steps.text.includes("Step 2 of 4") && steps.done === 1 && steps.current === 1 && stepsNext === 2);

// ── Toasts ──
await page.locator('[data-test="toast-success"]').scrollIntoViewIfNeeded();
await press("toast-success");
await page.mouse.move(10, 10);   // the toast may appear under the pointer, which would pause it
const toast = await page.$eval(".ui-toast", (t) => {
  const host = t.closest(".ui-toasts");
  const box = t.getBoundingClientRect();
  return { text: t.textContent.trim(), live: host.getAttribute("aria-live") || host.getAttribute("role"), bottom: Math.round(innerHeight - box.bottom) };
}).catch(() => null);
check(`a toast shows at the bottom, read out politely [${toast ? `"${toast.text.slice(0, 20)}", ${toast.live}, ${toast.bottom} px from the bottom` : "none"}]`,
  toast !== null && toast.text.includes("Product saved") && toast.live !== null && toast.bottom >= 0 && toast.bottom <= 120);
await page.waitForTimeout(4600);
check(`it hides by itself after about 4 s [${(await page.$$(".ui-toast")).length} left]`, (await page.$$(".ui-toast")).length === 0);

await press("toast-problem");
await page.hover(".ui-toast");
await page.waitForTimeout(5000);
const stayed = (await page.$$(".ui-toast")).length;
await page.mouse.move(10, 10);
await page.waitForTimeout(4800);
check(`it stays while the pointer is on it, then hides [${stayed} while hovered, ${(await page.$$(".ui-toast")).length} after]`, stayed === 1 && (await page.$$(".ui-toast")).length === 0);

const undoBefore = Number(await text("undo-count"));
await press("toast-undo");
await press("toast-success");
await page.mouse.move(10, 10);
const stacked = (await page.$$(".ui-toast")).length;
await page.click('.ui-toast button >> text=Undo');
await page.waitForTimeout(500);
check(`toasts stack; Undo runs and closes its toast [${stacked} shown, undo ${undoBefore} -> ${await text("undo-count")}, ${(await page.$$(".ui-toast")).length} left]`,
  stacked === 2 && Number(await text("undo-count")) === undoBefore + 1 && (await page.$$(".ui-toast")).length === 1);
await page.waitForTimeout(4500);

// ── Modal: phone = bottom sheet ──
await page.locator('[data-test="modal-open"]').scrollIntoViewIfNeeded();
await press("modal-open");
const sheet = await page.evaluate(() => {
  const dialog = document.querySelector(".ui-modal");
  const panel = dialog.querySelector(".ui-modal__panel").getBoundingClientRect();
  const footer = dialog.querySelector(".ui-modal__footer").getBoundingClientRect();
  return { open: !dialog.classList.contains("is-closing"), title: dialog.querySelector(".ui-modal__title")?.textContent.trim(), focusInside: dialog.contains(document.activeElement),
    bottomGap: Math.round(innerHeight - panel.bottom), width: Math.round(panel.width), screen: document.documentElement.clientWidth,
    footer: `${Math.round(footer.top)}..${Math.round(footer.bottom)}`, panelBox: `${Math.round(panel.top)}..${Math.round(panel.bottom)}`, footerShown: footer.bottom <= innerHeight + 1 && footer.top >= panel.top };
});
check(`phone: a bottom sheet, full width, focus inside, title [${sheet.open}, "${sheet.title}", gap ${sheet.bottomGap}, ${sheet.width}/${sheet.screen} px, focus in ${sheet.focusInside}]`,
  sheet.open && sheet.title === "Edit market" && sheet.bottomGap === 0 && sheet.width === sheet.screen && sheet.focusInside);
check(`the buttons at the bottom are in sight even with a long body [${sheet.footerShown}; panel ${sheet.panelBox}, buttons ${sheet.footer}, screen ${await page.evaluate(() => innerHeight)}]`, sheet.footerShown);
for (let i = 0; i < 12; i++) await page.keyboard.press("Tab");
const stillInside = await page.evaluate(() => document.querySelector(".ui-modal").contains(document.activeElement));
check(`Tab keeps the focus inside [${stillInside}]`, stillInside);
await page.keyboard.press("Escape");
await page.waitForTimeout(600);
const focusBack = await page.evaluate(() => document.activeElement?.getAttribute("data-test"));
check(`Escape closes it and the focus goes back to its button [open ${await modalOpen()}, focus on ${focusBack}]`, !(await modalOpen()) && focusBack === "modal-open");

await press("modal-open");
await page.mouse.click(195, 40);   // the shade above the sheet
await page.waitForTimeout(600);
check(`tapping the shade closes it [open ${await modalOpen()}]`, !(await modalOpen()));

// Review Focus 2: sheet + dropdown + toast open, the theme changes: nothing closes
await press("modal-open");
await page.click('[data-test="modal-theme-later"]');   // switches light / dark in 1.5 s
await page.click('[data-test="modal-toast"]');
await page.click('[data-test="modal-select"]');
await page.waitForTimeout(2200);
const after = await page.evaluate(() => ({
  mode: document.documentElement.getAttribute("data-mode"),
  sheet: document.querySelectorAll(".ui-modal:not(.is-closing)").length === 1,
  dropdown: document.querySelector('[data-test="modal-select"]')?.getAttribute("aria-expanded"),
  toasts: document.querySelectorAll(".ui-toast").length
}));
const overlap = await page.evaluate(() => {
  const toastBox = document.querySelector(".ui-toast")?.getBoundingClientRect();
  const footer = document.querySelector(".ui-modal__footer")?.getBoundingClientRect();
  return toastBox && footer ? Math.round(toastBox.bottom - footer.top) : 999;
});
check(`phone: a toast over a sheet sits above its buttons, not on them [overlap ${overlap} px]`, overlap <= 0);
check(`a theme change while a sheet, a dropdown and a toast are open closes none of them [mode ${after.mode}, sheet ${after.sheet}, dropdown ${after.dropdown}, toasts ${after.toasts}]`,
  after.mode === "dark" && after.sheet && after.dropdown === "true" && after.toasts === 1);
await page.keyboard.press("Escape");
await page.waitForTimeout(400);
await page.keyboard.press("Escape");
await page.waitForTimeout(600);
await page.evaluate(() => window.scrollTo(0, 0));
await press("mode-light");

// ── Modal: Windows = centred dialog ──
await page.setViewportSize({ width: 1280, height: 800 });
await page.waitForTimeout(400);
const wideAtWindows = await page.$eval('[data-test="table-wide"] .ui-table-scroll', (box) => ({
  fits: box.scrollWidth <= box.clientWidth + 1, mask: getComputedStyle(box).maskImage || getComputedStyle(box).webkitMaskImage }));
check(`Windows: the wide table fits, so its edge doesn't fade (nothing looks cut off) [fits ${wideAtWindows.fits}, ${wideAtWindows.mask.slice(0, 20)}]`,
  wideAtWindows.fits && wideAtWindows.mask === "none");
await page.evaluate(() => {
  const box = document.querySelector('[data-test="table-wide"] .ui-table-scroll');
  box.scrollLeft = box.scrollWidth;
});
await page.locator('[data-test="modal-open"]').scrollIntoViewIfNeeded();
await press("modal-open");
const dialog = await page.$eval(".ui-modal__panel", (p) => {
  const box = p.getBoundingClientRect();
  return { centreX: Math.round(box.left + box.width / 2), centreY: Math.round(box.top + box.height / 2), width: Math.round(box.width),
    screenX: Math.round(document.documentElement.clientWidth / 2), screenY: Math.round(innerHeight / 2) };
});
check(`Windows: a centred dialog, not full width [centre ${dialog.centreX},${dialog.centreY}, ${dialog.width} px]`,
  Math.abs(dialog.centreX - dialog.screenX) <= 2 && Math.abs(dialog.centreY - dialog.screenY) <= 40 && dialog.width < 700);
await page.keyboard.press("Escape");
await page.waitForTimeout(600);
await page.setViewportSize({ width: 390, height: 844 });

// reduce motion: the sheet is simply there
await press("reduce-motion");
await press("modal-open");
const calm = await page.$eval(".ui-modal__panel", (p) => getComputedStyle(p).transitionDuration);
await page.keyboard.press("Escape");
await page.waitForTimeout(400);
await press("reduce-motion");
check(`reduce motion: no slide [${calm}]`, calm.split(",").every((d) => parseFloat(d) === 0));

// ── branch review fixes ──
// a leaving toast really fades (an entrance animation that held its last frame used to stop the fade)
await page.locator('[data-test="toast-undo"]').scrollIntoViewIfNeeded();
await press("toast-undo");
await page.mouse.move(10, 10);
const fadeBefore = Number(await text("undo-count"));
await page.dblclick('.ui-toast button >> text=Undo');   // a double tap
await page.waitForTimeout(70);
const midLeave = await page.$eval(".ui-toast.is-leaving", (t) => getComputedStyle(t).opacity).catch(() => "gone");
await page.waitForTimeout(500);
check(`a leaving toast fades (opacity mid-leave ${midLeave})`, midLeave !== "gone" && Number(midLeave) < 0.95);
check(`a double-tapped Undo runs once [${fadeBefore} -> ${await text("undo-count")}]`, Number(await text("undo-count")) === fadeBefore + 1);

// leaving the page with a sheet open cleans up (no "sheet open" mark left on the page, which moves phone toasts up)
await page.locator('[data-test="modal-open"]').scrollIntoViewIfNeeded();
await press("modal-open");
const markWhileOpen = await page.evaluate(() => document.documentElement.classList.contains("ui-has-sheet"));
await page.evaluate(() => window.Blazor.navigateTo("/"));
await page.waitForTimeout(1200);
const markAfter = await page.evaluate(() => document.documentElement.classList.contains("ui-has-sheet"));
check(`leaving the page with a sheet open cleans up [mark while open ${markWhileOpen}, after leaving ${markAfter}]`, markWhileOpen && !markAfter);
await page.evaluate(() => window.Blazor.navigateTo("/design"));
await page.waitForTimeout(1500);

// the focus glow follows the brand colour (it was always coral)
await page.click('[aria-label="Brand colour #A9C2E2"]');
await page.waitForTimeout(600);
await page.locator('[data-test="field-name"]').scrollIntoViewIfNeeded();
await page.click('[data-test="field-name"]');
await page.waitForTimeout(400);
const glow = await page.$eval('[data-test="field-name"]', (input) => {
  const colours = getComputedStyle(input.closest(".ui-field__box")).boxShadow.match(/rgba?\([^)]*\)/g) || [];
  return colours[colours.length - 1] || "none";
});
const glowParts = (glow.match(/[\d.]+/g) || []).map(Number);
check(`the focus glow follows the brand: powder blue gives a blue glow [${glow}]`, glowParts.length >= 3 && glowParts[2] > glowParts[0]);

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);
await page.click('[data-test="back-to-profile"]');
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
