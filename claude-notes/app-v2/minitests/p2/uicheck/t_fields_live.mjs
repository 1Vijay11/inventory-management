// Phase 2 Task 9: TextField and CodeInput in the RUNNING app (Debug, Windows, port 9222), on /design's "Text boxes" section.
//   TextField: a real <label for>, 48 px box; focus warms the label to coral; typing reaches the page; hint and error are linked
//   for screen readers; the error box is red-tinted and its message slides in; the password eye shows / hides; live rules turn
//   green as they're met; "$" sits inside money boxes with the decimal keyboard; disabled can't be typed in; the shake moves
//   focus to the box (and doesn't move with reduce motion).
//   CodeInput: phone auto-fill hint + number keyboard, 6 boxes; typing fills them in order, Backspace goes back, letters are
//   ignored, pasting a whole code fills all six even with digits already there; the error state.
// Run from this folder (the Debug app must be running, signed in):   node t_fields_live.mjs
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
async function press(testName) {
  await page.click(`[data-test="${testName}"]`);
  await page.waitForTimeout(500);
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

await press("mode-light");
const section = await page.$("#ds-fields");
check("/design has a Text boxes section (#ds-fields)", section !== null);
if (section === null) {
  console.log(`${passed}/${total} passed`);
  await browser.close();
  process.exit(1);
}

// ── TextField: label, size, typing, focus ──
const name = '[data-test="field-name"]';
const basics = await page.$eval(name, (input) => {
  const label = document.querySelector(`label[for="${input.id}"]`);
  return { id: input.id, label: label ? label.textContent.trim() : null, height: Math.round(input.closest(".ui-field__box").getBoundingClientRect().height) };
});
check(`a real <label for> [id "${basics.id}", label "${basics.label}"], box 48 px [${basics.height}]`, !!basics.id && basics.label === "Product name" && basics.height === 48);

await page.click(name);
await page.waitForTimeout(300);
const focusLook = await page.$eval(name, (input) => ({
  label: getComputedStyle(document.querySelector(`label[for="${input.id}"]`)).color,
  ring: getComputedStyle(input.closest(".ui-field__box")).boxShadow
}));
const accentText = await tokenColour("--color-accent-text");
check(`focus: the label warms to coral and a soft ring shows [label ${focusLook.label} vs ${accentText}, ring ${focusLook.ring.slice(0, 30)}]`,
  focusLook.label === accentText && focusLook.ring !== "none");

await page.fill(name, "");
await page.type(name, "Tulip bunny, large");   // long and fast: a dropped letter shows (the app once lost them)
await page.waitForTimeout(200);
check(`typing reaches the page [echo "${await page.textContent('[data-test="field-echo"]')}"]`, (await page.textContent('[data-test="field-echo"]')) === "Tulip bunny, large");

const hint = await page.$eval(name, (input) => {
  const ids = (input.getAttribute("aria-describedby") || "").split(" ").filter((x) => x);
  return ids.map((id) => document.getElementById(id)?.textContent.trim() ?? "(missing)").join(" | ");
});
check(`the hint is linked for screen readers [${hint}]`, hint.includes("Shown on the price label."));

// ── error ──
const error = await page.$eval('[data-test="field-error"]', (input) => {
  const ids = (input.getAttribute("aria-describedby") || "").split(" ").filter((x) => x);
  const message = ids.map((id) => document.getElementById(id)).find((e) => e && e.classList.contains("ui-field__error"));
  return {
    invalid: input.getAttribute("aria-invalid"),
    message: message ? message.textContent.trim() : "",
    animation: message ? getComputedStyle(message).animationName : "",
    background: getComputedStyle(input.closest(".ui-field__box")).backgroundColor
  };
});
const dangerSoft = await page.evaluate(() => {
  const probe = document.createElement("span");
  probe.style.backgroundColor = "var(--color-danger-soft)";
  document.body.appendChild(probe);
  const value = getComputedStyle(probe).backgroundColor;
  probe.remove();
  return value;
});
check(`error: aria-invalid, message linked, red-tinted box, message slides in [${error.invalid}, "${error.message.slice(0, 30)}…", ${error.background}, ${error.animation}]`,
  error.invalid === "true" && error.message.startsWith("That SKU") && error.background === dangerSoft && error.animation !== "none" && error.animation !== "");

// ── password eye + live rules ──
const password = '[data-test="field-password"]';
const eye = `.ui-field:has(${password}) .ui-field__eye`;
const eyeBefore = await page.$eval(eye, (b) => ({ label: b.getAttribute("aria-label"), w: Math.round(b.getBoundingClientRect().width), h: Math.round(b.getBoundingClientRect().height) }));
const typeBefore = await page.getAttribute(password, "type");
await page.click(eye);
await page.waitForTimeout(200);
const typeShown = await page.getAttribute(password, "type");
const eyeShown = await page.$eval(eye, (b) => ({ label: b.getAttribute("aria-label"), pressed: b.getAttribute("aria-pressed") }));
await page.click(eye);
await page.waitForTimeout(200);
check(`password eye: ${typeBefore} -> ${typeShown} -> ${await page.getAttribute(password, "type")}, "${eyeBefore.label}" -> "${eyeShown.label}" (pressed ${eyeShown.pressed}), ${eyeBefore.w} x ${eyeBefore.h}`,
  typeBefore === "password" && typeShown === "text" && (await page.getAttribute(password, "type")) === "password"
  && eyeBefore.label === "Show password" && eyeShown.label === "Hide password" && eyeShown.pressed === "true" && eyeBefore.w >= 44 && eyeBefore.h >= 44);

const rulesBefore = await page.$$eval(`.ui-field:has(${password}) .ui-field__rule.is-met`, (r) => r.length);
await page.fill(password, "");
await page.type(password, "Abcdefghij1!");   // P3-1: the real rules (PasswordRules) need all five
await page.waitForTimeout(200);
const rulesAfter = await page.$$eval(`.ui-field:has(${password}) .ui-field__rule`, (rules) => rules.map((r) => ({ met: r.classList.contains("is-met"), colour: getComputedStyle(r).color })));
const success = await tokenColour("--color-success");
check(`live rules turn green as they're met [${rulesBefore} met -> ${rulesAfter.filter((r) => r.met).length} of ${rulesAfter.length}]`,
  rulesBefore === 0 && rulesAfter.length >= 2 && rulesAfter.every((r) => r.met && r.colour === success));

// ── money, disabled ──
const money = await page.$eval('[data-test="field-price"]', (input) => ({
  prefix: input.closest(".ui-field__box").querySelector(".ui-field__prefix")?.textContent.trim(), keyboard: input.getAttribute("inputmode"), type: input.type
}));
check(`money box: "$" inside, decimal keyboard, plain text type [${money.prefix}, ${money.keyboard}, ${money.type}]`, money.prefix === "$" && money.keyboard === "decimal" && money.type === "text");
check("disabled box can't be typed in", await page.$eval('[data-test="field-disabled"]', (i) => i.disabled));

// ── shake ──
await page.click("#ds-fields-heading");
await page.click('[data-test="field-shake"]');
await page.waitForTimeout(100);   // the shake lasts 340 ms: look while it runs
const shaking = await page.evaluate(() => {
  const input = document.querySelector('[data-test="field-name"]');
  return { focused: document.activeElement === input, shaking: input.closest(".ui-field").classList.contains("is-shaking"), animation: getComputedStyle(input.closest(".ui-field__box")).animationName };
});
check(`"Save while wrong": the box shakes and gets the focus [focused ${shaking.focused}, shaking ${shaking.shaking}, ${shaking.animation}]`,
  shaking.focused && shaking.shaking && shaking.animation !== "none");
await page.waitForTimeout(600);
await press("reduce-motion");
await page.click("#ds-fields-heading");
await press("field-shake");
const calm = await page.evaluate(() => {
  const input = document.querySelector('[data-test="field-name"]');
  return { focused: document.activeElement === input, animation: getComputedStyle(input.closest(".ui-field__box")).animationName,
    message: getComputedStyle(document.querySelector(".ui-field__error")).animationName };
});
await press("reduce-motion");
check(`reduce motion: no shake, no slide, focus still moves [${calm.animation}, ${calm.message}, focused ${calm.focused}]`,
  calm.animation === "none" && calm.message === "none" && calm.focused);

// ── CodeInput ──
const code = '[data-test="code"]';
const codeEcho = async () => (await page.textContent('[data-test="code-echo"]')).trim();
const boxes = async () => page.$$eval(`.ui-code:has(${code}) .ui-code__box`, (b) => b.map((x) => x.textContent.trim()));
const codeSetup = await page.$eval(code, (input) => ({ auto: input.getAttribute("autocomplete"), keyboard: input.getAttribute("inputmode"), boxes: input.closest(".ui-code").querySelectorAll(".ui-code__box").length }));
check(`code: phone auto-fill + number keyboard, 6 boxes [${codeSetup.auto}, ${codeSetup.keyboard}, ${codeSetup.boxes}]`,
  codeSetup.auto === "one-time-code" && codeSetup.keyboard === "numeric" && codeSetup.boxes === 6);

await page.click(`.ui-code:has(${code}) .ui-code__box >> nth=0`, { force: true });   // the real input lies on top of the drawn boxes
await page.keyboard.type("12");
await page.waitForTimeout(200);
const afterTyping = await boxes();
const current = await page.$$eval(`.ui-code:has(${code}) .ui-code__box`, (b) => b.findIndex((x) => x.classList.contains("is-current")));
check(`typing fills the boxes in order [${afterTyping.join(",")}; echo "${await codeEcho()}"; current box ${current + 1}]`,
  afterTyping.join(",") === "1,2,,,," && (await codeEcho()) === "12" && current === 2);

await page.keyboard.press("Backspace");
await page.waitForTimeout(200);
check(`Backspace goes back a box [echo "${await codeEcho()}"]`, (await codeEcho()) === "1");

await page.keyboard.type("a");
await page.waitForTimeout(200);
check(`letters are ignored [echo "${await codeEcho()}", input "${await page.$eval(code, (i) => i.value)}"]`, (await codeEcho()) === "1" && (await page.$eval(code, (i) => i.value)) === "1");

await page.click(`.ui-code:has(${code}) .ui-code__box >> nth=0`, { force: true });   // the real input lies on top of the drawn boxes   // into the FIRST box, with "1" already there
await page.keyboard.insertText("123456");                            // what a paste or the phone's auto-fill does
await page.waitForTimeout(200);
check(`pasting a whole code into a box that already has digits fills all six [${(await boxes()).join(",")}; echo "${await codeEcho()}"]`,
  (await boxes()).join(",") === "1,2,3,4,5,6" && (await codeEcho()) === "123456");

await page.keyboard.type("7");
await page.waitForTimeout(200);
check(`a 7th digit is ignored [echo "${await codeEcho()}"]`, (await codeEcho()) === "123456");

const codeError = await page.$eval('[data-test="code-error"]', (input) => {
  const ids = (input.getAttribute("aria-describedby") || "").split(" ").filter((x) => x);
  return { invalid: input.getAttribute("aria-invalid"), message: ids.map((id) => document.getElementById(id)?.textContent.trim() ?? "").join(" ") };
});
check(`code error: aria-invalid + message linked [${codeError.invalid}, "${codeError.message.slice(0, 30)}…"]`, codeError.invalid === "true" && codeError.message.startsWith("That code"));

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);
await page.click('[data-test="back-to-profile"]');
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
