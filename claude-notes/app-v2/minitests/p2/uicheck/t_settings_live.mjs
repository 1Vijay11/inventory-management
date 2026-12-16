// Phase 3.2 (Settings page) in the RUNNING app (Debug, Windows, port 9222). One part per run:
//   node t_settings_live.mjs design   Step 1: Switch, SettingsGroup / SettingsRow, Segmented, SwatchPicker on /design's
//                                     "Settings pieces" (the app must be SIGNED IN). Changes only the demo, never the theme.
//   node t_settings_live.mjs account  Step 3: the Business + Inventory groups on the real /settings, saved on the LOCAL dev
//                                     server (test data only): each change is still there after the page reloads, the
//                                     refusals show under their box, the logo goes up and comes off. Puts every value back.
//   node t_settings_live.mjs offline  Steps 3-4: the same page with the dev server STOPPED: a switch flips back, a typed name goes
//                                     back, a toast says "Connect to the internet..."; Look still changes (works offline), rename
//                                     says it needs the internet. Puts reduce motion back.
//   node t_settings_live.mjs device   Step 4 (+ 7a): the Layout group on /settings, against the LOCAL dev server: one group
//                                     with the theme inside and none of Home's own choices (7a), the theme shows at once and is
//                                     still there after the app reloads, page size, rename,
//                                     a change made on the server (like a matched device), new layout, pick, delete.
//                                     Puts everything back. (C11, "no layout yet", needs a brand-new offline device: by hand.)
//   node t_settings_live.mjs fields   Step 5: the Product fields group on /settings, against the LOCAL dev server: switch on /
//                                     off, rename, refused names under the box, add each of the 8 kinds, pick-list options,
//                                     move up / down, delete with the product count. Only throwaway "P35 ..." fields are
//                                     added (all deleted at the end); a built-in field is switched and renamed, then put back.
// The app window must not be minimised (a minimised window draws no frames, and every click waits for one).
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";
import { fileURLToPath } from "node:url";
import { execFileSync } from "node:child_process";
import { findSmallTargets, findSidewaysScroll } from "./checks.mjs";

const APP_ORIGIN = "https://0.0.0.1";
const part = process.argv[2] || "";

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

const parts = { design: checkDesign, account: checkAccount, offline: checkOffline, device: checkDevice, fields: checkFields };
if (!parts[part]) await stop(`say which part to run: ${Object.keys(parts).join(", ")}`);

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
const sel = (testName) => `[data-test="${testName}"]`;
async function press(testName) {
  await page.click(sel(testName));
  await page.waitForTimeout(400);
}
async function openPage(path) {
  await page.goto(`${APP_ORIGIN}${path}`);
  await page.waitForTimeout(1500);
  return new URL(page.url()).pathname;
}
// what a token's colour computes to (so it can be compared with getComputedStyle results)
const tokenColour = (token) => page.evaluate((t) => {
  const probe = document.createElement("span");
  probe.style.color = `var(${t})`;
  document.body.appendChild(probe);
  const value = getComputedStyle(probe).color;
  probe.remove();
  return value;
}, token);

// Step 3 (parts "account" + "offline"): consts must exist before the part runs, so they sit up here
const OFFLINE_SENTENCE = "Connect to the internet to change this. It changes it on all your devices.";
const LOW_STOCK_PROBLEM = "Low stock level must be a whole number from 0 to 100,000.";
// the app's own logo picture: a real PNG, small, so the upload is quick
const LOGO_FILE = fileURLToPath(new URL(
  "../../../../../Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/wwwroot/Images/logo.png", import.meta.url));

const switchLabel = (name) => `label:has(${sel(name)})`;
const isOn = async (name) => (await page.getAttribute(sel(name), "aria-checked")) === "true";
const boxValue = (name) => page.inputValue(sel(name));
const errorUnder = (name) => page.$eval(sel(name), (input) => {
  const error = input.closest(".ui-field").querySelector(".ui-field__error");
  return error ? error.textContent.trim() : "";
});
const toastTexts = () => page.$$eval(".ui-toast__text", (texts) => texts.map((t) => t.textContent.trim()));
const typeTypeText = async () => (await page.textContent(sel("business-type"))).trim();

// Step 4 (part "device")
const PAGE_SIZE_PROBLEM = "Page size must be a whole number from 10 to 500.";
const DJANGO_DIR = fileURLToPath(new URL("../../../../../Inventory_management_django_backend/", import.meta.url));
// What the page shows right now for each Look / layout item
const chosenSwatch = () => page.$eval(`${sel("look-brand")} [aria-checked="true"]`, (b) => b.getAttribute("data-swatch") || "own");
const chosenMode = () => page.$eval(`${sel("look-mode")} [aria-checked="true"]`, (b) => b.getAttribute("data-value"));
const matchesName = async () => (await page.textContent(`${sel("layout-matches")} .ui-srow__value`)).trim();
// What theme.js put on the page (the theme actually in use, not just what the page says)
const pageTheme = () => page.evaluate(() => ({
  mode: document.documentElement.getAttribute("data-mode"),
  reduceMotion: document.documentElement.getAttribute("data-reduce-motion"),
  accent: document.documentElement.style.getPropertyValue("--color-accent").trim(),
}));

// Step 5 (part "fields"): the test only adds fields whose names start with FIELD_PREFIX
const FIELD_PREFIX = "P35 ";
const fieldNames = () => page.$$eval(sel("field-name"), (names) => names.map((n) => n.textContent.trim()));
const rowOf = (name) => `${sel("field-row")}:has(${sel("field-name")}:text-is("${name}"))`;
const fieldIsOn = async (name) => (await page.getAttribute(`${rowOf(name)} ${sel("field-switch")}`, "aria-checked")) === "true";
const kindLine = async (name) => (await page.textContent(`${rowOf(name)} .fields-row__kind`)).trim();
const sheetOpen = async () => (await page.$(".ui-modal:not(.is-closing)")) !== null;


await page.setViewportSize({ width: 390, height: 844 });
await parts[part]();

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;

// ── Part "design" (Step 1) ──
async function checkDesign() {
  const path = await openPage("/design");
  if (path !== "/design") await stop(`the app showed ${path}, not /design. Is it signed in?`, browser);
  await press("mode-light");
  check("/design has a Settings pieces section (#ds-settings)", (await page.$("#ds-settings")) !== null);
  await page.$eval("#ds-settings", (section) => section.scrollIntoView());

  // the echo line: "categories,subcategories,appearance,brand"
  const echo = async () => (await page.textContent(sel("settings-echo"))).trim();
  const start = await echo();
  check(`starts as categories on, subcategories off, Automatic, coral [${start}]`, start === "True,False,system,#E8927C");

  // ── Switch ──
  const cats = sel("switch-categories");
  const row = await page.$eval(cats, (input) => {
    const label = input.closest("label");
    const box = label.getBoundingClientRect();
    const track = label.querySelector(".ui-switch__track").getBoundingClientRect();
    return {
      role: input.getAttribute("role"), type: input.type, inLabel: label !== null,
      height: Math.round(box.height), trackAtRight: Math.round(box.right - track.right) <= 1
    };
  });
  check(`switch: a real checkbox with role=switch inside its label, row ${row.height} px tall (>= 44), the switch at the right`,
    row.role === "switch" && row.type === "checkbox" && row.inLabel && row.height >= 44 && row.trackAtRight);
  const aria = () => page.$eval(cats, (input) => input.getAttribute("aria-checked"));
  check(`switch: aria-checked starts "true" [${await aria()}]`, (await aria()) === "true");
  const onColour = await page.$eval(`${cats} + .ui-switch__track`, (track) => getComputedStyle(track).backgroundColor);
  check(`switch on = a coral track [${onColour}]`, onColour === (await tokenColour("--color-accent")));

  await page.click(`label:has(${cats}) .ui-switch__text`);
  await page.waitForTimeout(400);
  check(`a tap on the words flips it off [${await echo()}], aria-checked "false" [${await aria()}]`,
    (await echo()).startsWith("False,False") && (await aria()) === "false");
  const offColour = await page.$eval(`${cats} + .ui-switch__track`, (track) => getComputedStyle(track).backgroundColor);
  check(`switch off = the soft outline colour [${offColour}]`, offColour === (await tokenColour("--color-border")));

  // a tap on the empty middle of the row (between the words and the switch) flips it too: the whole row is the target
  const middle = await page.$eval(`label:has(${cats})`, (label) => {
    const box = label.getBoundingClientRect();
    return { x: box.left + box.width * 0.75, y: box.top + box.height / 2 };
  });
  await page.mouse.click(middle.x, middle.y);
  await page.waitForTimeout(400);
  check(`a tap on the empty middle of the row flips it back on [${await echo()}]`, (await echo()).startsWith("True,False"));

  await page.focus(sel("switch-subcategories"));
  await page.keyboard.press("Space");
  await page.waitForTimeout(400);
  check(`Space flips the focused switch [${await echo()}]`, (await echo()).startsWith("True,True"));
  const ring = await page.$eval(`${sel("switch-subcategories")} + .ui-switch__track`, (track) => getComputedStyle(track).boxShadow);
  check(`keyboard focus shows a ring round the track [${ring.slice(0, 30)}…]`, ring !== "none");
  const hint = await page.$eval(`label:has(${sel("switch-subcategories")}) .ui-switch__hint`, (h) => h.textContent.trim());
  check(`switch: the hint line shows under the words ["${hint}"]`, hint === "Groups products inside a category.");

  await page.click(`label:has(${sel("switch-disabled")}) .ui-switch__text`, { force: true });
  await page.waitForTimeout(300);
  const disabled = await page.$eval(sel("switch-disabled"), (input) => ({ off: input.disabled, on: input.checked }));
  check("a switched-off switch can't be changed", disabled.off && disabled.on);

  // ── SettingsGroup / SettingsRow ──
  const group = await page.$eval(sel("sgroup"), (section) => ({
    title: section.querySelector("h2").textContent.trim(),
    labelled: section.getAttribute("aria-labelledby") === section.querySelector("h2").id,
    where: section.querySelector(".ui-settings-group__where").textContent.trim(),
    note: section.querySelector(".ui-settings-group__note").textContent.trim(),
    firstLine: getComputedStyle(section.querySelectorAll(".ui-row-line")[0]).borderTopWidth,
    secondLine: getComputedStyle(section.querySelectorAll(".ui-row-line")[1]).borderTopWidth
  }));
  check(`group: heading "${group.title}" names the section, "${group.where}", note under the card`,
    group.title === "Inventory" && group.labelled && group.where === "All your devices" && group.note.startsWith("Empty"));
  // a 1 px line on a 150 % screen computes as 0.67 px, so "there" means more than 0 and at most 1
  const secondLine = parseFloat(group.secondLine);
  check(`group: a thin line between rows, none above the first [${group.firstLine} / ${group.secondLine}]`,
    group.firstLine === "0px" && secondLine > 0 && secondLine <= 1);

  const countText = async () => (await page.textContent(sel("srow-count"))).trim();
  const nav = await page.$eval(sel("srow-nav"), (button) => {
    const card = button.closest(".ui-settings-group__card").getBoundingClientRect();
    const box = button.getBoundingClientRect();
    return {
      tag: button.tagName, height: Math.round(box.height), value: button.querySelector(".ui-srow__value").textContent.trim(),
      chevron: button.querySelector(".ui-srow__chevron .ui-icon") !== null,
      fullWidth: Math.abs(card.width - box.width) <= 1
    };
  });
  check(`row with OnClick: one button the card's full width, "${nav.value}" + chevron, ${nav.height} px tall`,
    nav.tag === "BUTTON" && nav.fullWidth && nav.value === "Desktop" && nav.chevron && nav.height >= 44);
  await press("srow-nav");
  check(`a tap on the row runs it [${await countText()}]`, (await countText()) === "1");
  await page.focus(sel("srow-nav"));
  await page.keyboard.press("Enter");
  await page.waitForTimeout(400);
  check(`Enter on the row runs it [${await countText()}]`, (await countText()) === "2");
  const longRow = await page.$eval(sel("srow-long"), (button) => {
    const value = button.querySelector(".ui-srow__value");
    return { cut: value.scrollWidth > value.clientWidth, label: button.querySelector(".ui-srow__label").getBoundingClientRect().height };
  });
  check(`a long label wraps (${Math.round(longRow.label)} px tall) and a long value ends in ... [${longRow.cut}]`, longRow.label > 30 && longRow.cut);

  // ── Segmented ──
  const seg = sel("segmented");
  const radios = await page.$eval(seg, (group) => ({
    role: group.getAttribute("role"),
    count: group.querySelectorAll("[role=radio]").length,
    tabbable: group.querySelectorAll("[role=radio][tabindex='0']").length
  }));
  check(`segmented: a radiogroup of ${radios.count} radios, only the chosen one in the Tab order [${radios.tabbable}]`,
    radios.role === "radiogroup" && radios.count === 3 && radios.tabbable === 1);
  await page.click(`${seg} [data-value="light"]`);
  await page.waitForTimeout(400);
  const lightChosen = await page.$eval(`${seg} [data-value="light"]`, (b) => b.getAttribute("aria-checked"));
  check(`a tap on Light picks it [${await echo()}], aria-checked [${lightChosen}]`, (await echo()).includes(",light,") && lightChosen === "true");
  await page.keyboard.press("ArrowRight");
  await page.waitForTimeout(400);
  const focusedDark = await page.evaluate(() => document.activeElement && document.activeElement.dataset.value);
  check(`ArrowRight picks Dark and moves the focus there [${await echo()}, focus ${focusedDark}]`,
    (await echo()).includes(",dark,") && focusedDark === "dark");
  await page.keyboard.press("ArrowRight");
  await page.waitForTimeout(400);
  check(`ArrowRight past the last goes round to Automatic [${await echo()}]`, (await echo()).includes(",system,"));
  const segHeight = await page.$eval(`${seg} [data-value="light"]`, (b) => Math.round(b.getBoundingClientRect().height));
  check(`segmented: each choice is 44 px tall [${segHeight}]`, segHeight >= 44);
  // found by looking (2026-12-15): at 390 px the pill squeezed its label to "Appea / rance"
  const segLabel = await page.$eval(seg, (group) => {
    const label = group.closest(".ui-srow").querySelector(".ui-srow__label");
    return Math.round(label.getBoundingClientRect().height);
  });
  check(`segmented: its row's label "Appearance" stays on one line at 390 px [${segLabel} px tall]`, segLabel <= 30);

  // ── SwatchPicker ──
  const sw = sel("swatches");
  const swatches = await page.$eval(sw, (picker) => {
    const group = picker.querySelector("[role=radiogroup]");
    const all = [...group.querySelectorAll("[role=radio]")];
    return {
      count: all.length,
      names: all.map((b) => b.getAttribute("aria-label")).join(","),
      chosen: all.filter((b) => b.getAttribute("aria-checked") === "true").map((b) => b.getAttribute("aria-label")).join(",")
    };
  });
  check(`swatches: 8 radios with names, Coral chosen [${swatches.names}]`,
    swatches.count === 8 && swatches.names.startsWith("Coral,Blush") && swatches.chosen === "Coral");
  // found by looking (2026-12-15): "Your own colour" dropped onto a line of its own instead of following Lilac
  const ownLine = await page.$eval(sw, (picker) => {
    const lilac = picker.querySelector('[data-swatch="#C4B3E3"]').getBoundingClientRect();
    const own = picker.querySelector(".ui-swatch--own").getBoundingClientRect();
    return { same: Math.abs(lilac.top - own.top) <= 1 };
  });
  check(`swatches: "Your own colour" follows Lilac on the same line at 390 px`, ownLine.same);
  await page.click(`${sw} [data-swatch="#EFA9B3"]`);
  await page.waitForTimeout(400);
  const afterBlush = await page.$$eval(`${sw} [role=radio][aria-checked=true]`, (all) => all.map((b) => b.getAttribute("aria-label")).join(","));
  check(`a tap on Blush picks it [${await echo()}], the tick moves [${afterBlush}]`, (await echo()).endsWith("#EFA9B3") && afterBlush === "Blush");
  const tickShown = await page.$eval(`${sw} [data-swatch="#EFA9B3"] .ui-icon`, (icon) => getComputedStyle(icon).transform);
  check(`the chosen swatch shows its tick [${tickShown}]`, tickShown === "none" || tickShown === "matrix(1, 0, 0, 1, 0, 0)");
  await page.keyboard.press("ArrowLeft");
  await page.waitForTimeout(400);
  check(`ArrowLeft goes back to Coral [${await echo()}]`, (await echo()).endsWith("#E8927C"));

  // "Your own colour": the device's picker can't be driven, so set its value the way the picker does, then "change"
  const own = sel("swatch-own");
  await page.$eval(own, (input) => {
    input.value = "#3366cc";
    input.dispatchEvent(new Event("change", { bubbles: true }));
  });
  await page.waitForTimeout(400);
  const ownState = await page.evaluate((selector) => {
    const input = document.querySelector(selector);
    const circle = input.closest(".ui-swatch--own");
    const checked = document.querySelectorAll(`[data-test="swatches"] [role=radio][aria-checked=true]`).length;
    return { chosen: circle.classList.contains("is-chosen"), tick: circle.querySelector(".ui-icon").className, swatchesChecked: checked };
  }, own);
  check(`your own colour: the page gets "#3366CC" [${await echo()}], its circle gets the tick, no swatch is ticked`,
    (await echo()).endsWith("#3366CC") && ownState.chosen && ownState.swatchesChecked === 0);
  const ownSize = await page.$eval(own, (input) => {
    const box = input.getBoundingClientRect();
    return `${Math.round(box.width)}x${Math.round(box.height)}`;
  });
  check(`your own colour: the picker covers the whole 44 px circle [${ownSize}]`, ownSize === "44x44");
  await page.click(`${sw} [data-swatch="#E8927C"]`);
  await page.waitForTimeout(400);
  check(`back to Coral [${await echo()}]`, (await echo()).endsWith("#E8927C"));

  // ── sizes and sideways scroll, phone and Windows ──
  for (const width of [390, 1280]) {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    await page.waitForTimeout(400);
    const small = await page.evaluate(findSmallTargets, "#ds-settings");
    const sideways = await page.evaluate(findSidewaysScroll);
    check(`${width} px: every target >= 44 px [${small.join("; ") || "ok"}], no sideways scroll [${sideways.join("; ") || "ok"}]`,
      small.length === 0 && sideways.length === 0);
  }
  await page.setViewportSize({ width: 390, height: 844 });

  // ── dark ──
  await press("mode-dark");
  const darkKnob = await page.$eval(`${cats} + .ui-switch__track .ui-switch__knob`, (knob) => getComputedStyle(knob).backgroundColor);
  check(`dark: the knob is the near-white text colour [${darkKnob}]`, darkKnob === (await tokenColour("--color-text")));
  const darkCard = await page.$eval(`${sel("sgroup")} .ui-settings-group__card`, (card) => getComputedStyle(card).backgroundColor);
  check(`dark: the group's card is the dark surface [${darkCard}]`, darkCard === (await tokenColour("--color-surface")));
  const darkChosen = await page.$eval(`${seg} .is-chosen`, (b) => getComputedStyle(b).color);
  check(`dark: the chosen segment uses the coral text colour [${darkChosen}]`, darkChosen === (await tokenColour("--color-accent-text")));
  await press("mode-light");

  // ── Step 5: a switch with no words of its own (AriaLabel) ──
  const bare = sel("switch-bare");
  const bareEcho = async () => (await page.textContent(sel("switch-bare-echo"))).trim();
  const bareInfo = await page.$eval(bare, (input) => {
    const label = input.closest("label");
    const box = label.getBoundingClientRect();
    return {
      name: input.getAttribute("aria-label"), words: label.querySelector(".ui-switch__words") !== null,
      size: `${Math.round(box.width)}x${Math.round(box.height)}`, big: box.width >= 44 && box.height >= 44,
      line: label.classList.contains("ui-row-line"),
    };
  });
  check(`Step 5 words-less switch: read out as "${bareInfo.name}", no words drawn, target ${bareInfo.size} (>= 44), not a row of its own`,
    bareInfo.name === "Show Cost on the product form" && !bareInfo.words && bareInfo.big && !bareInfo.line);
  await page.click(`label:has(${bare})`);
  await page.waitForTimeout(400);
  check(`   a tap flips it off [${await bareEcho()}], aria-checked "${await page.getAttribute(bare, "aria-checked")}"`,
    (await bareEcho()) === "False" && (await page.getAttribute(bare, "aria-checked")) === "false");
  await page.focus(bare);
  await page.keyboard.press("Space");
  await page.waitForTimeout(400);
  check(`   Space flips it back on [${await bareEcho()}]`, (await bareEcho()) === "True");

  // put everything back the way it started, so a second run gives the same answers
  await page.focus(sel("switch-subcategories"));
  await page.keyboard.press("Space");
  await page.waitForTimeout(300);
  const end = await echo();
  check(`put back as it started [${end}]`, end === start);
}

// ── Part "account" (Step 3): Business + Inventory on the real /settings, against the local dev server ──
// The settings page, freshly read from the cache (a new visit, like coming back to it later)
async function openSettings() {
  const path = await openPage("/settings");
  if (path !== "/settings") await stop(`the app showed ${path}, not /settings. Is it signed in?`, browser);
  await page.waitForSelector(sel("group-business"), { timeout: 10000 });
}
async function flip(name) {
  await page.click(`${switchLabel(name)} .ui-switch__text`);
  await page.waitForTimeout(1500);   // the save goes to the server
}
async function typeThen(name, text, key) {
  await page.fill(sel(name), text);
  await page.press(sel(name), key);   // "Tab" = leave the box, "Enter" = press Enter
  await page.waitForTimeout(1500);
}
async function pickType(label) {
  await page.click(sel("business-type"));
  await page.waitForTimeout(400);
  await page.click(`.ui-dropdown:has(${sel("business-type")}) [role="option"]:has-text("${label}")`);
  await page.waitForTimeout(1500);
}

async function checkAccount() {
  await openSettings();
  check("the page has the Business, Inventory and Product fields groups (the temporary More settings group is gone)",
    (await page.$(sel("group-business"))) !== null && (await page.$(sel("group-inventory"))) !== null
    && (await page.$(sel("group-fields"))) !== null && (await page.$(sel("group-old"))) === null);
  check("no Save button anywhere on the page (Q-S1: saves as you go)",
    (await page.$$eval(".settings-page button", (b) => b.filter((x) => /save/i.test(x.textContent)).length)) === 0);

  const start = {
    categories: await isOn("use-categories"),
    subcategories: await isOn("use-subcategories"),
    lowStock: await boxValue("low-stock"),
    businessName: await boxValue("business-name"),
    displayName: await boxValue("display-name"),
    type: await typeTypeText(),
    hadLogo: (await page.$(sel("logo-image"))) !== null,
  };
  console.log(`     starting values: ${JSON.stringify(start)}`);

  // ── A1 + A2: the two switches save at once ──
  await flip("use-categories");
  await openSettings();
  check(`A1 Use categories flipped and still flipped after a reload [${await isOn("use-categories")}]`,
    (await isOn("use-categories")) === !start.categories);
  await flip("use-subcategories");
  await openSettings();
  check(`A2 Use subcategories flipped and still flipped after a reload [${await isOn("use-subcategories")}]`,
    (await isOn("use-subcategories")) === !start.subcategories);

  // ── A3: low stock saves on Enter, with the tick; a bad number stays in the box with the reason ──
  const newLevel = start.lowStock === "7" ? "8" : "7";
  await typeThen("low-stock", newLevel, "Enter");
  const tick = (await page.textContent(sel("saved-low-stock"))).trim();
  check(`A3 Enter saves the low stock level and the "Saved" tick shows [${tick}]`, tick === "Saved");
  await page.waitForTimeout(2300);
  check("   the tick goes away after 2 seconds", (await page.textContent(sel("saved-low-stock"))).trim() === "");
  await openSettings();
  check(`   still ${newLevel} after a reload [${await boxValue("low-stock")}]`, (await boxValue("low-stock")) === newLevel);
  for (const bad of ["abc", "100001", "-1", "2.5"]) {
    await typeThen("low-stock", bad, "Tab");
    const error = await errorUnder("low-stock");
    check(`   "${bad}" is refused under the box, the text stays [${error}]`,
      error === LOW_STOCK_PROBLEM && (await boxValue("low-stock")) === bad);
  }
  await openSettings();
  check(`   none of them was saved [${await boxValue("low-stock")}]`, (await boxValue("low-stock")) === newLevel);
  await typeThen("low-stock", "", "Tab");
  await openSettings();
  check(`   empty = no warnings, saved as empty [${await boxValue("low-stock")}]`, (await boxValue("low-stock")) === "");

  // ── B6: business name saves when you leave the box, and the top bar follows ──
  const shopName = `P32 Shop ${Date.now() % 10000}`;
  await typeThen("business-name", `  ${shopName}  `, "Tab");
  const nameTick = (await page.textContent(sel("saved-business-name"))).trim();
  const brand = (await page.textContent(sel("brand-name"))).trim();
  check(`B6 leaving the box saves the business name (tick "${nameTick}"), the top bar shows it [${brand}]`,
    nameTick === "Saved" && brand === shopName);
  await openSettings();
  check(`   still there after a reload, spaces trimmed ["${await boxValue("business-name")}"]`, (await boxValue("business-name")) === shopName);

  // ── B5: your name; empty is refused under the box ──
  await typeThen("display-name", "", "Tab");
  check(`B5 an empty name is refused under the box [${await errorUnder("display-name")}]`,
    (await errorUnder("display-name")) === "Display name can't be empty.");
  await typeThen("display-name", "P32 Tester", "Enter");
  check(`   a good one clears the reason [${await errorUnder("display-name")}]`, (await errorUnder("display-name")) === "");
  await openSettings();
  check(`   still there after a reload [${await boxValue("display-name")}]`, (await boxValue("display-name")) === "P32 Tester");
  const maxLength = await page.getAttribute(sel("display-name"), "maxlength");
  check(`   the box takes at most 50 letters (maxlength ${maxLength}), so too long can't be typed`, maxLength === "50");

  // ── B7: business type saves the moment it's picked ──
  const newType = start.type === "Food" ? "Art" : "Food";
  await pickType(newType);
  await openSettings();
  check(`B7 business type "${newType}" saved and still there after a reload [${await typeTypeText()}]`, (await typeTypeText()) === newType);

  // ── B9: the logo goes up, shows, and comes off ──
  if (start.hadLogo) {
    console.log("     SKIP B9: this account already has a logo; the check won't replace it.");
  } else {
    await page.setInputFiles(sel("logo-file"), LOGO_FILE);
    await page.waitForSelector(sel("logo-image"), { timeout: 20000 }).catch(() => {});
    check(`B9 a picked logo is shrunk, uploaded and shown [${(await toastTexts()).join(" / ")}]`, (await page.$(sel("logo-image"))) !== null);
    await openSettings();
    check("   still there after a reload", (await page.$(sel("logo-image"))) !== null);
    await page.click(sel("logo-remove"));
    await page.waitForSelector(sel("logo-empty"), { timeout: 10000 }).catch(() => {});
    await openSettings();
    check("   Remove takes it off (still off after a reload)", (await page.$(sel("logo-empty"))) !== null);
  }

  // ── 44 px and no sideways scroll, phone and Windows ──
  for (const width of [390, 1280]) {
    await page.setViewportSize({ width, height: 844 });
    await page.waitForTimeout(400);
    const small = await page.evaluate(findSmallTargets, ".settings-page");
    const sideways = await page.evaluate(findSidewaysScroll);
    check(`at ${width} px: every target >= 44 px [${small.join("; ")}] and no sideways scroll [${sideways.join("; ")}]`,
      small.length === 0 && sideways.length === 0);
  }
  await page.setViewportSize({ width: 390, height: 844 });

  // ── put everything back ──
  if ((await isOn("use-categories")) !== start.categories) await flip("use-categories");
  if ((await isOn("use-subcategories")) !== start.subcategories) await flip("use-subcategories");
  await typeThen("low-stock", start.lowStock, "Tab");
  await typeThen("business-name", start.businessName, "Tab");
  await typeThen("display-name", start.displayName, "Tab");
  if ((await typeTypeText()) !== start.type) await pickType(start.type);
  await openSettings();
  const end = {
    categories: await isOn("use-categories"),
    subcategories: await isOn("use-subcategories"),
    lowStock: await boxValue("low-stock"),
    businessName: await boxValue("business-name"),
    displayName: await boxValue("display-name"),
    type: await typeTypeText(),
    hadLogo: (await page.$(sel("logo-image"))) !== null,
  };
  check(`put back as it started [${JSON.stringify(end)}]`, JSON.stringify(end) === JSON.stringify(start));
}

// ── Part "offline" (Step 3): the dev server is stopped ──
async function checkOffline() {
  await openSettings();
  const categories = await isOn("use-categories");
  const businessName = await boxValue("business-name");

  await page.click(`${switchLabel("use-categories")} .ui-switch__text`);
  await page.waitForTimeout(4000);   // the save has to fail first
  const toasts = await toastTexts();
  check(`the switch flips back by itself [${await isOn("use-categories")}] and a toast says why [${toasts.join(" / ")}]`,
    (await isOn("use-categories")) === categories && toasts.includes(OFFLINE_SENTENCE));

  await page.fill(sel("business-name"), "Typed while offline");
  await page.press(sel("business-name"), "Enter");
  await page.waitForTimeout(4000);
  check(`a typed business name goes back ["${await boxValue("business-name")}"], nothing under the box ["${await errorUnder("business-name")}"]`,
    (await boxValue("business-name")) === businessName && (await errorUnder("business-name")) === "");

  await typeThen("low-stock", "abc", "Tab");
  check(`a bad low stock level is still refused under the box (checked on the phone) [${await errorUnder("low-stock")}]`,
    (await errorUnder("low-stock")) === LOW_STOCK_PROBLEM);
  await openSettings();   // leaves "abc" behind (never saved)

  // Step 4: Look + layout work offline (saved on the device, sent later). Reduce motion is flipped and flipped back.
  const reduce = await isOn("look-reduce-motion");
  await page.click(`${switchLabel("look-reduce-motion")} .ui-switch__text`);
  await page.waitForTimeout(1500);
  check(`Step 4: reduce motion changes offline and stays [${await isOn("look-reduce-motion")}], no "internet" toast [${(await toastTexts()).join(" / ")}]`,
    (await isOn("look-reduce-motion")) === !reduce && !(await toastTexts()).some((t) => t.includes("internet")));
  await openSettings();
  check(`   still changed after the app reloads, offline [${await isOn("look-reduce-motion")}]`, (await isOn("look-reduce-motion")) === !reduce);
  await page.click(sel("layout-rename"));
  await page.waitForTimeout(500);
  await page.fill(sel("layout-rename-box"), "Offline name");
  await page.click(sel("layout-rename-save"));
  await page.waitForTimeout(4000);
  check(`   rename needs the internet: the toast says so [${(await toastTexts()).join(" / ")}], the sheet stays open`,
    (await toastTexts()).some((t) => t.includes("Connect to the internet")) && (await page.$(sel("layout-rename-box"))) !== null);
  await page.keyboard.press("Escape");
  await page.waitForTimeout(500);
  await page.click(`${switchLabel("look-reduce-motion")} .ui-switch__text`);   // back as it was (sent when the server is back)
  await page.waitForTimeout(1500);

  // Step 5: product fields need the internet. A field switch flips back; a sheet stays open with what was typed.
  const firstSwitch = `${sel("field-row")} >> nth=0 >> ${sel("field-switch")}`;
  const fieldOn = (await page.getAttribute(firstSwitch, "aria-checked")) === "true";
  await page.click(`${sel("field-row")} >> nth=0 >> label.ui-switch`);
  await page.waitForTimeout(4000);
  check(`Step 5: a field switch flips back by itself [${(await page.getAttribute(firstSwitch, "aria-checked")) === "true"}] and a toast says why [${(await toastTexts()).join(" / ")}]`,
    ((await page.getAttribute(firstSwitch, "aria-checked")) === "true") === fieldOn && (await toastTexts()).includes(OFFLINE_SENTENCE));
  await page.click(`${sel("field-row")} >> nth=0 >> ${sel("field-open")}`);
  await page.waitForTimeout(600);
  await page.fill(sel("field-edit-name"), "Typed offline");
  await page.click(sel("field-edit-save"));
  await page.waitForTimeout(4000);
  check(`   Save in a field's sheet: the toast says so, the sheet stays open with the name typed ["${await boxValue("field-edit-name")}"]`,
    (await toastTexts()).includes(OFFLINE_SENTENCE) && (await boxValue("field-edit-name")) === "Typed offline");
  await page.keyboard.press("Escape");
  await page.waitForTimeout(500);

  // Review fix (Important #2): two quick taps on a field switch while offline. Both saves fail; the switch must end up
  // showing what is SAVED. (Before the fix each failure flipped "the opposite of its own tap", so tap on + tap off ended
  // showing ON while the saved value was OFF.) Both taps go in one go, so the second waits behind the first like a fast finger.
  await page.evaluate(() => {
    const label = document.querySelector('[data-test="field-row"] label.ui-switch');
    label.click();
    label.click();
  });
  await page.waitForTimeout(6000);   // both saves try and fail
  const shownAfterTwo = (await page.getAttribute(firstSwitch, "aria-checked")) === "true";
  check(`two quick taps offline: the switch shows what is saved [${shownAfterTwo}, saved ${fieldOn}]`, shownAfterTwo === fieldOn);
  await openSettings();
  await page.waitForTimeout(1000);
  check(`   still that after a reload [${(await page.getAttribute(firstSwitch, "aria-checked")) === "true"}]`,
    ((await page.getAttribute(firstSwitch, "aria-checked")) === "true") === fieldOn);
}

// ── Part "device" (Step 4, Step 7a): the Layout group on the real /settings, against the local dev server ──
async function layoutNames() {
  await page.click(sel("layout-matches"));
  await page.waitForTimeout(500);
  const names = await page.$$eval(sel("layout-choice"), (rows) => rows.map((r) => r.querySelector(".settings-choice__name").textContent.trim()));
  await page.click(`.ui-modal:has(${sel("layout-choices")}) button:has-text("Close")`);
  await page.waitForTimeout(500);
  return names;
}
async function pickLayout(name) {
  await page.click(sel("layout-matches"));
  await page.waitForTimeout(500);
  await page.click(`${sel("layout-choice")}:has-text("${name}")`);
  await page.waitForTimeout(1500);
}
async function sheetSave(box, text, button) {
  await page.fill(sel(box), text);
  await page.click(sel(button));
  await page.waitForTimeout(2500);   // make / rename go to the server
}
// The same change a matched device would make, straight in the dev server's database (test data only)
function serverSetMode(profileName, mode) {
  const code = "from inventory.models import LayoutProfile\n" +
    `p = LayoutProfile.objects.get(name=${JSON.stringify(profileName)})\n` +
    `s = p.settings; s.setdefault('theme', {})['mode'] = ${JSON.stringify(mode)}; p.settings = s; p.save()\n` +
    "print('ok')";
  return execFileSync(`${DJANGO_DIR}venv/Scripts/python.exe`, ["manage.py", "shell", "-c", code], { cwd: DJANGO_DIR }).toString().trim();
}

async function checkDevice() {
  await openSettings();
  // Step 7a: ONE "Layout" group holds the theme (it is saved in the layout), "Matches" is its first row, and Home's own
  // choices (sort, show out of stock, show discontinued) are gone: Home changes them itself.
  const group = await page.evaluate(() => {
    const layout = document.querySelector('[data-test="group-layout"]');
    if (layout === null) return null;
    const firstRow = layout.querySelector('[data-test="layout-matches"]');
    const firstTarget = layout.querySelector("button, input");
    return {
      title: layout.querySelector("h2, h3") ? layout.querySelector("h2, h3").textContent.trim() : "",
      themeInside: ["look-brand", "look-mode", "look-reduce-motion"].every((t) => layout.querySelector(`[data-test="${t}"]`) !== null),
      matchesFirst: firstRow !== null && firstTarget !== null && (firstRow === firstTarget || firstRow.contains(firstTarget)),
      lookGroupGone: document.querySelector('[data-test="group-look"]') === null,
      homeChoicesGone: ["layout-sort", "layout-out-of-stock", "layout-discontinued"].every((t) => document.querySelector(`[data-test="${t}"]`) === null),
    };
  });
  check(`7a one "Layout" group [${group && group.title}] with the theme inside [${group && group.themeInside}], no separate Look group [${group && group.lookGroupGone}]`,
    group !== null && group.title === "Layout" && group.themeInside && group.lookGroupGone);
  check(`7a "Matches" is the group's first row [${group && group.matchesFirst}]`, group !== null && group.matchesFirst);
  check(`7a Home's own choices (sort, show out of stock, show discontinued) are not on Settings [${group && group.homeChoicesGone}]`,
    group !== null && group.homeChoicesGone);
  const start = {
    brand: await chosenSwatch(), mode: await chosenMode(), reduceMotion: await isOn("look-reduce-motion"),
    pageSize: await boxValue("layout-page-size"), matches: await matchesName(),
  };
  const startLayouts = await layoutNames();
  console.log(`     starting values: ${JSON.stringify(start)}, layouts ${JSON.stringify(startLayouts)}`);
  if (start.brand === "own") await stop("this layout uses a colour of its own; the check only puts back a swatch.", browser);
  const startTheme = await pageTheme();

  // ── Look: each change shows at once (theme.js), and is still there after the app reloads ──
  const newBrand = start.brand === "#EFA9B3" ? "#E8927C" : "#EFA9B3";   // blush, or coral if it's blush now
  await page.click(`${sel("look-brand")} [data-swatch="${newBrand}"]`);
  await page.waitForTimeout(300);
  const afterBrand = await pageTheme();
  check(`brand colour: the page's coral changes at once [${startTheme.accent} -> ${afterBrand.accent}]`, afterBrand.accent !== startTheme.accent);
  const newMode = start.mode === "dark" ? "light" : "dark";
  await page.click(`${sel("look-mode")} [data-value="${newMode}"]`);
  await page.waitForTimeout(300);
  check(`appearance ${newMode}: the page turns ${newMode} at once [${(await pageTheme()).mode}]`, (await pageTheme()).mode === newMode);
  await page.click(`${switchLabel("look-reduce-motion")} .ui-switch__text`);
  await page.waitForTimeout(300);
  check(`reduce motion: the page follows at once [${(await pageTheme()).reduceMotion}]`,
    (await pageTheme()).reduceMotion === String(!start.reduceMotion));
  await page.waitForTimeout(800);
  // The page's accent colour is worked out for the CURRENT mode (dark mode gets its own shade of some brands, like coral),
  // so compare the page after the reload with the page just before it, both in the new mode (B-47: comparing with the
  // light-mode shade failed whenever the run switched to coral).
  const beforeReload = await pageTheme();
  await openSettings();   // page.goto restarts the app's page: MainLayout reads the theme from the cache again
  await page.waitForTimeout(1000);
  const reloaded = await pageTheme();
  check(`after the app reloads: swatch ${await chosenSwatch()}, ${await chosenMode()}, reduce motion ${await isOn("look-reduce-motion")}, page ${reloaded.mode} / ${reloaded.reduceMotion}`,
    (await chosenSwatch()) === newBrand && (await chosenMode()) === newMode && (await isOn("look-reduce-motion")) === !start.reduceMotion
    && reloaded.mode === newMode && reloaded.accent === beforeReload.accent);

  // ── C15: page size (Home's sort / show out of stock / discontinued moved to Home itself in Step 7a) ──
  for (const bad of ["9", "501", "", "abc"]) {
    await typeThen("layout-page-size", bad, "Tab");
    check(`page size "${bad}" is refused under the box [${await errorUnder("layout-page-size")}]`,
      (await errorUnder("layout-page-size")) === PAGE_SIZE_PROBLEM);
  }
  const newSize = start.pageSize === "50" ? "60" : "50";
  await typeThen("layout-page-size", newSize, "Enter");
  check(`page size ${newSize}: Enter saves it, the "Saved" tick shows [${(await page.textContent(sel("saved-page-size"))).trim()}]`,
    (await page.textContent(sel("saved-page-size"))).trim() === "Saved" && (await errorUnder("layout-page-size")) === "");
  await openSettings();
  check(`C15 still there after a reload: page size ${await boxValue("layout-page-size")}`, (await boxValue("layout-page-size")) === newSize);

  // ── C19: rename ──
  const devName = `P32 Dev ${Date.now() % 100000}`;
  await page.click(sel("layout-rename"));
  await page.waitForTimeout(500);
  await sheetSave("layout-rename-box", "", "layout-rename-save");
  check(`C19 an empty name is refused under the box [${await errorUnder("layout-rename-box")}]`,
    (await errorUnder("layout-rename-box")) !== "");
  await sheetSave("layout-rename-box", devName, "layout-rename-save");
  check(`C19 renamed: the sheet closed, Matches shows "${await matchesName()}"`,
    (await page.$(sel("layout-rename-box"))) === null && (await matchesName()) === devName);

  // ── a matched device changes the theme: this device follows after a refresh ──
  const serverMode = newMode === "dark" ? "light" : "dark";
  const said = serverSetMode(devName, serverMode);
  await openSettings();          // shows the cache, asks the server in the background
  await page.waitForTimeout(3000);
  check(`a change made on the server (${serverMode}, "${said}") shows here after a refresh [${await chosenMode()} / page ${(await pageTheme()).mode}]`,
    (await chosenMode()) === serverMode && (await pageTheme()).mode === serverMode);
  check("   and it didn't undo this device's other changes (B-29 area: page size and name kept too)",
    (await boxValue("layout-page-size")) === newSize && (await matchesName()) === devName);

  // ── C20: a new layout from this one; this device moves to it ──
  const copyName = `P32 Copy ${Date.now() % 100000}`;
  await page.click(sel("layout-new"));
  await page.waitForTimeout(500);
  await sheetSave("layout-new-box", devName, "layout-new-save");
  check(`C20 a name already used is refused under the box [${await errorUnder("layout-new-box")}]`,
    (await errorUnder("layout-new-box")).includes("already exists"));
  await sheetSave("layout-new-box", copyName, "layout-new-save");
  check(`C20 made: Matches shows "${await matchesName()}", same page size as the one it copied [${await boxValue("layout-page-size")}]`,
    (await matchesName()) === copyName && (await boxValue("layout-page-size")) === newSize);

  // ── C10: pick another layout = link this device to it ──
  await pickLayout(devName);
  check(`C10 picked "${devName}": Matches shows "${await matchesName()}"`, (await matchesName()) === devName);

  // ── C21: delete (asks first); the device moves to the first one left ──
  await pickLayout(copyName);
  await page.click(sel("layout-delete"));
  await page.waitForTimeout(500);
  const question = (await page.textContent(sel("layout-delete-text"))).trim();
  check(`C21 Delete asks first [${question}]`, question.includes(copyName));
  await page.click(sel("layout-delete-yes"));
  await page.waitForTimeout(2500);
  const afterDelete = await layoutNames();
  check(`C21 deleted: it's gone from the list [${afterDelete.join(", ")}], Matches shows another ["${await matchesName()}"]`,
    !afterDelete.includes(copyName) && (await matchesName()) !== copyName);

  // ── 44 px and no sideways scroll, phone and Windows ──
  for (const width of [390, 1280]) {
    await page.setViewportSize({ width, height: 844 });
    await page.waitForTimeout(400);
    const small = await page.evaluate(findSmallTargets, ".settings-page");
    const sideways = await page.evaluate(findSidewaysScroll);
    check(`at ${width} px: every target >= 44 px [${small.join("; ")}] and no sideways scroll [${sideways.join("; ")}]`,
      small.length === 0 && sideways.length === 0);
  }
  await page.setViewportSize({ width: 390, height: 844 });

  // ── put everything back (on the layout this device used at the start) ──
  await pickLayout(devName);
  await page.click(sel("layout-rename"));
  await page.waitForTimeout(500);
  await sheetSave("layout-rename-box", start.matches, "layout-rename-save");
  if ((await chosenSwatch()) !== start.brand) await page.click(`${sel("look-brand")} [data-swatch="${start.brand}"]`);
  await page.waitForTimeout(500);
  if ((await chosenMode()) !== start.mode) await page.click(`${sel("look-mode")} [data-value="${start.mode}"]`);
  await page.waitForTimeout(500);
  if ((await isOn("look-reduce-motion")) !== start.reduceMotion) await page.click(`${switchLabel("look-reduce-motion")} .ui-switch__text`);
  await page.waitForTimeout(500);
  await typeThen("layout-page-size", start.pageSize, "Tab");
  await openSettings();
  const end = {
    brand: await chosenSwatch(), mode: await chosenMode(), reduceMotion: await isOn("look-reduce-motion"),
    pageSize: await boxValue("layout-page-size"), matches: await matchesName(),
  };
  const endLayouts = await layoutNames();
  check(`put back as it started [${JSON.stringify(end)}, ${JSON.stringify(endLayouts)}]`,
    JSON.stringify(end) === JSON.stringify(start) && JSON.stringify(endLayouts) === JSON.stringify(startLayouts));
}


// ── Part "fields" (Step 5): the Product fields group on the real /settings, against the local dev server ──
async function openField(name) {
  await page.click(`${rowOf(name)} ${sel("field-open")}`);
  await page.waitForTimeout(600);
}
async function flipField(name) {
  await page.click(`${rowOf(name)} label.ui-switch`);
  await page.waitForTimeout(2000);   // the change goes to the server
}
async function saveSheet(button) {
  await page.click(sel(button));
  await page.waitForTimeout(2500);
}
async function closeSheet() {
  await page.keyboard.press("Escape");
  await page.waitForTimeout(500);
}
// Opens "Add a field", types a name, picks a kind, types options (pick lists), presses Add
async function addField(name, kindLabel, options) {
  // On a phone, while a sheet is open the last toast floats over the sheet's lower boxes (B-43): wait for it to fade, as a person would
  // (the mouse moves off first: a toast under the mouse waits until it leaves, on purpose)
  await page.mouse.move(5, 200);
  await page.waitForSelector(".ui-toast__text", { state: "detached", timeout: 15000 }).catch(() => {});
  await page.click(sel("field-add"));
  await page.waitForTimeout(600);
  await page.fill(sel("field-add-name"), name);
  await page.click(sel("field-add-kind"));
  await page.waitForTimeout(400);
  await page.click(`.ui-dropdown:has(${sel("field-add-kind")}) [role="option"]:has(.ui-select__text:text-is("${kindLabel}"))`);
  await page.waitForTimeout(400);
  if (options !== undefined) await page.fill(sel("field-add-options"), options);
  await saveSheet("field-add-save");
}
// Deletes every left-over "P35 ..." field (from this run, or a run that stopped half way)
async function deleteTestFields() {
  for (const name of await fieldNames()) {
    if (!name.startsWith(FIELD_PREFIX)) continue;
    await openField(name);
    await page.click(sel("field-delete"));
    await page.waitForTimeout(600);
    await saveSheet("field-delete-yes");
  }
}

// ── Step 7a (B-46): a select list inside a sheet must be reachable to its last option ──
// Before the fix, the Kind list opened inside the sheet's small scrolling middle with a scroll of its own, so on a phone its
// last options sat under Cancel / Add and scrolling the list never moved the sheet. Now the list must have NO scroll of its
// own (the sheet is the only scroll box), and once the sheet's middle is scrolled to its end, the last option must be fully
// inside it (so above the Cancel / Add bar), and a tap must pick it.
async function checkSelectInSheet(width) {
  await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
  await openSettings();
  await page.click(sel("field-add"));
  await page.waitForTimeout(700);
  await page.click(sel("field-add-kind"));
  await page.waitForTimeout(700);
  const seen = await page.evaluate(() => {
    const list = document.querySelector(".ui-modal .ui-select__list");
    const middle = document.querySelector(".ui-modal__body");
    if (list === null || middle === null) return { found: false };
    middle.scrollTop = middle.scrollHeight;   // what a person does: scroll the sheet to its end
    const options = list.querySelectorAll('[role="option"]');
    const last = options[options.length - 1].getBoundingClientRect();
    const box = middle.getBoundingClientRect();
    return {
      found: true,
      listScrolls: list.scrollHeight > list.clientHeight + 1,
      lastInside: last.top >= box.top - 1 && last.bottom <= box.bottom + 1,
      lastText: options[options.length - 1].textContent.trim(),
    };
  });
  if (!seen.found) {
    check(`B-46 at ${width} px: the Kind list opens inside the Add a field sheet`, false);
  } else {
    check(`B-46 at ${width} px: the Kind list has no scroll of its own [${seen.listScrolls ? "it scrolls" : "none"}]`, !seen.listScrolls);
    check(`   after scrolling the sheet to its end, the last option "${seen.lastText}" is fully above Cancel / Add [${seen.lastInside}]`, seen.lastInside);
    await page.click(`.ui-modal [role="option"]:has-text("${seen.lastText}")`);
    await page.waitForTimeout(500);
    const boxText = (await page.textContent(`${sel("field-add-kind")} .ui-dropdown__value`)).trim();
    check(`   a tap picks it [${boxText}]`, boxText === seen.lastText);
  }
  await closeSheet();
  await page.setViewportSize({ width: 390, height: 844 });
}

async function checkFields() {
  await openSettings();
  await page.waitForSelector(sel("group-fields"), { timeout: 10000 });
  await deleteTestFields();
  await openSettings();
  const startNames = await fieldNames();
  console.log(`     starting fields: ${JSON.stringify(startNames)}`);
  check(`the Product fields group lists the fields [${startNames.length}] and ends with "Add a field"`,
    startNames.length > 0 && (await page.$(sel("field-add"))) !== null);
  await checkSelectInSheet(390);
  await checkSelectInSheet(1280);

  // ── D22: a built-in field: switch, Built-in badge, no Delete ──
  const builtin = startNames.includes("Cost") ? "Cost" : startNames[0];
  const startOn = await fieldIsOn(builtin);
  check(`"${builtin}" shows the Built-in badge`, (await page.$(`${rowOf(builtin)} ${sel("field-builtin")}`)) !== null);
  await flipField(builtin);
  check(`D22 switch: "${builtin}" flipped at once [${await fieldIsOn(builtin)}], toast [${(await toastTexts()).join(" / ")}]`,
    (await fieldIsOn(builtin)) === !startOn);
  await openSettings();
  check(`   still flipped after a reload [${await fieldIsOn(builtin)}]`, (await fieldIsOn(builtin)) === !startOn);
  await flipField(builtin);
  await openSettings();
  check(`   flipped back [${await fieldIsOn(builtin)}]`, (await fieldIsOn(builtin)) === startOn);

  await openField(builtin);
  check("a built-in field's sheet has no Delete (Q-S4)", (await page.$(sel("field-delete"))) === null);

  // ── refused names show under the box, the sheet stays open ──
  const other = startNames.find((n) => n !== builtin);
  await page.fill(sel("field-edit-name"), other.toUpperCase());
  await saveSheet("field-edit-save");
  check(`a name another field has ("${other.toUpperCase()}") is refused under the box [${await errorUnder("field-edit-name")}], the sheet stays open`,
    (await errorUnder("field-edit-name")).includes("already exists") && (await sheetOpen()));
  const maxLength = await page.getAttribute(sel("field-edit-name"), "maxlength");
  check(`   the box takes at most 40 letters (maxlength ${maxLength}), so too long can't be typed`, maxLength === "40");
  await page.fill(sel("field-edit-name"), "   ");
  await saveSheet("field-edit-save");
  check(`   an empty name is refused under the box [${await errorUnder("field-edit-name")}]`, (await errorUnder("field-edit-name")) !== "");

  // ── D22 rename (a built-in can be renamed), then put back ──
  const renamed = `${FIELD_PREFIX}Renamed`;
  await page.fill(sel("field-edit-name"), renamed);
  await saveSheet("field-edit-save");
  await openSettings();
  check(`D22 rename: "${builtin}" is now "${renamed}" after a reload, the sheet closed`,
    (await fieldNames()).includes(renamed) && !(await fieldNames()).includes(builtin));
  await openField(renamed);
  await page.fill(sel("field-edit-name"), builtin);
  await saveSheet("field-edit-save");
  await openSettings();
  check(`   renamed back to "${builtin}"`, (await fieldNames()).includes(builtin));

  // ── D25: add each of the 8 kinds ──
  const kinds = [
    ["Short text", "Short text"], ["Long text", "Long text"], ["Whole number", "Whole number"],
    ["Number with decimals", "Number with decimals"], ["Money", "Money"], ["Yes / no", "Yes / no"], ["Date", "Date"],
  ];
  for (const [label, line] of kinds) {
    const name = `${FIELD_PREFIX}${label.replace(/[^A-Za-z]/g, "")}`;
    await addField(name, label);
    const shown = (await fieldNames()).includes(name);
    check(`D25 add "${label}": a new row [${shown}], kind line "${shown ? await kindLine(name) : "-"}", "your own" (no Built-in badge)`,
      shown && (await kindLine(name)) === line && (await page.$(`${rowOf(name)} ${sel("field-builtin")}`)) === null);
  }

  // ── D23 + D25: a pick list. Empty options are refused under the options box. ──
  const pick = `${FIELD_PREFIX}Yarn`;
  await addField(pick, "Pick list", "\n  \n");
  check(`a pick list with no options is refused under the options box [${await errorUnder("field-add-options")}], the sheet stays open`,
    (await errorUnder("field-add-options")) === "A pick list needs at least one option." && (await sheetOpen()));
  await page.fill(sel("field-add-options"), "Fine\nDK\n\nChunky\n");
  await saveSheet("field-add-save");
  check(`D25 add "Pick list" with 3 options (blank lines skipped): "${await kindLine(pick)}"`, (await kindLine(pick)) === "Pick list · 3 options");
  await openField(pick);
  await page.fill(sel("field-edit-options"), "Fine\nDK");
  await saveSheet("field-edit-save");
  await openSettings();
  check(`D23 options edited and still there after a reload: "${await kindLine(pick)}"`, (await kindLine(pick)) === "Pick list · 2 options");
  await openField(pick);
  check(`   the sheet shows them one per line ["${(await boxValue("field-edit-options")).replace(/\n/g, "|")}"]`,
    (await boxValue("field-edit-options")) === "Fine\nDK");

  // ── D22 move: Move up (saves at once, the sheet stays open), then down; off at the ends ──
  const before = await fieldNames();
  await page.click(sel("field-move-up"));
  await page.waitForTimeout(2500);
  const afterUp = await fieldNames();
  check(`Move up: "${pick}" went up one [${afterUp.indexOf(pick)} was ${before.indexOf(pick)}] and the sheet stayed open`,
    afterUp.indexOf(pick) === before.indexOf(pick) - 1 && (await sheetOpen()));
  await page.click(sel("field-move-down"));
  await page.waitForTimeout(2500);
  await closeSheet();
  await openSettings();
  check(`Move down: back where it was after a reload [${(await fieldNames()).indexOf(pick)}]`, (await fieldNames()).indexOf(pick) === before.indexOf(pick));
  await openField(pick);
  check(`   it's the last field: Move down is off, Move up is on`,
    (await page.isDisabled(sel("field-move-down"))) && !(await page.isDisabled(sel("field-move-up"))));
  await closeSheet();
  await openField((await fieldNames())[0]);
  check(`   the first field: Move up is off`, await page.isDisabled(sel("field-move-up")));
  await closeSheet();

  // ── D24: delete asks first, with the product count, then the row is gone ──
  const doomed = `${FIELD_PREFIX}Date`;
  await openField(doomed);
  await page.click(sel("field-delete"));
  await page.waitForTimeout(600);
  const question = (await page.textContent(sel("field-delete-text"))).trim();
  check(`D24 Delete asks first [${question}]`, question === `Delete ${doomed}? This removes it from 0 products.`);
  await page.click(`.ui-modal:not(.is-closing) button:has-text("Cancel")`);
  await page.waitForTimeout(400);
  check("   Cancel goes back to the boxes", (await page.$(sel("field-edit-name"))) !== null);
  await page.click(sel("field-delete"));
  await page.waitForTimeout(600);
  await saveSheet("field-delete-yes");
  await openSettings();
  check(`   Delete: "${doomed}" is gone after a reload`, !(await fieldNames()).includes(doomed));

  // ── 44 px and no sideways scroll, phone and Windows (with a sheet open too) ──
  for (const width of [390, 1280]) {
    await page.setViewportSize({ width, height: 844 });
    await page.waitForTimeout(400);
    const small = await page.evaluate(findSmallTargets, sel("group-fields"));
    const sideways = await page.evaluate(findSidewaysScroll);
    await openField(pick);
    const smallInSheet = await page.evaluate(findSmallTargets, ".ui-modal__panel");
    await closeSheet();
    check(`at ${width} px: every target >= 44 px [${small.concat(smallInSheet).join("; ")}] and no sideways scroll [${sideways.join("; ")}]`,
      small.length === 0 && smallInSheet.length === 0 && sideways.length === 0);
  }
  await page.setViewportSize({ width: 390, height: 844 });

  // ── put everything back: the test fields go ──
  await deleteTestFields();
  await openSettings();
  const endNames = await fieldNames();
  check(`put back as it started [${JSON.stringify(endNames)}]`, JSON.stringify(endNames) === JSON.stringify(startNames)
    && (await fieldIsOn(builtin)) === startOn);
}
