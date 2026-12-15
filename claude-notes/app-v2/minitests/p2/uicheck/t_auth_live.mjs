// Phase 3.1 (auth pages) in the RUNNING app (Debug, Windows, port 9222). One part per run:
//   node t_auth_live.mjs design   Step 1: Checkbox + AuthCard on /design's "Sign-in pieces" (the app must be SIGNED IN)
//   (more parts are added by Steps 3-5)
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";

const APP_ORIGIN = "https://0.0.0.1";
const part = process.argv[2] || "";

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

const parts = { design: checkDesign };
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

await page.setViewportSize({ width: 390, height: 844 });
await parts[part]();

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;

// ── Part "design" (Step 1): Checkbox and AuthCard ──
async function checkDesign() {
  const path = await openPage("/design");
  if (path !== "/design") await stop(`the app showed ${path}, not /design. Is it signed in?`, browser);
  await press("mode-light");
  check("/design has a Sign-in pieces section (#ds-auth)", (await page.$("#ds-auth")) !== null);

  // Checkbox: the row is the target, ticks on a tap on the words, Space works, screen readers see a checkbox
  const agree = sel("check-agree");
  const row = await page.$eval(agree, (input) => {
    const label = input.closest("label");
    const box = label.getBoundingClientRect();
    return { type: input.type, inLabel: label !== null, height: Math.round(box.height) };
  });
  check(`tick: a real checkbox inside its label, row ${row.height} px tall (>= 44)`, row.type === "checkbox" && row.inLabel && row.height >= 44);

  const echo = () => page.textContent(sel("check-echo"));
  await page.click(`${agree} ~ .ui-check__text`);
  await page.waitForTimeout(300);
  check(`a tap on the words ticks it [${await echo()}]`, (await echo()) === "True,False");

  const tickColour = await page.$eval(`${agree} + .ui-check__tick`, (tick) => getComputedStyle(tick).backgroundColor);
  check(`ticked = a coral circle [${tickColour}]`, tickColour === (await tokenColour("--color-accent")));
  const round = await page.$eval(`${agree} + .ui-check__tick`, (tick) => getComputedStyle(tick).borderRadius);
  check(`the tick is round, never square [${round}]`, round === "50%");

  await page.click(`${agree} ~ .ui-check__text`);
  await page.waitForTimeout(300);
  check(`a second tap unticks it [${await echo()}]`, (await echo()) === "False,False");

  await page.focus(sel("check-adult"));
  await page.keyboard.press("Space");
  await page.waitForTimeout(300);
  check(`Space ticks the focused box [${await echo()}]`, (await echo()) === "False,True");
  const ring = await page.$eval(`${sel("check-adult")} + .ui-check__tick`, (tick) => getComputedStyle(tick).boxShadow);
  check(`keyboard focus shows a ring round the tick [${ring.slice(0, 30)}…]`, ring !== "none");

  const disabled = await page.$eval(sel("check-disabled"), (input) => input.disabled);
  await page.click(`${sel("check-disabled")} ~ .ui-check__text`, { force: true });
  await page.waitForTimeout(300);
  const stillTicked = await page.$eval(sel("check-disabled"), (input) => input.checked);
  check("a switched-off tick can't be changed", disabled && stillTicked);

  // AuthCard: title, logo, error line that appears / goes and is read out, full-width button, 44 px link
  const card = await page.$eval(".ds-auth-demo .ui-auth__card", (element) => {
    const title = element.querySelector("h1");
    const logo = element.querySelector("img.ui-auth__logo");
    const button = element.querySelector(".ui-button");
    const link = element.querySelector(".ui-auth__footer a");
    return {
      title: title ? title.textContent.trim() : null,
      logo: logo !== null && logo.naturalWidth > 0,
      cardWidth: Math.round(element.getBoundingClientRect().width),
      buttonWidth: Math.round(button.getBoundingClientRect().width),
      linkHeight: Math.round(link.getBoundingClientRect().height),
      alertRole: element.querySelector(".ui-auth__alert").getAttribute("role"),
      font: getComputedStyle(title).fontStyle
    };
  });
  check(`card: title "${card.title}", upright, the logo loaded`, card.title === "Welcome back" && card.font === "normal" && card.logo);
  check(`card: no wider than 400 px [${card.cardWidth}]`, card.cardWidth <= 400);
  check(`card: the button fills the card's width [${card.buttonWidth} of ${card.cardWidth}]`, card.cardWidth - card.buttonWidth <= 2 * 16 + 2);
  check(`card: the footer link is 44 px tall [${card.linkHeight}]`, card.linkHeight >= 44);
  check(`card: the error area is always there for screen readers (role=alert) [${card.alertRole}]`, card.alertRole === "alert");

  check("card: no error line to start with", (await page.$(".ds-auth-demo [data-test='auth-error']")) === null);
  await press("auth-toggle-error");
  const error = await page.$eval(".ds-auth-demo [data-test='auth-error']", (element) => ({
    text: element.textContent.trim(),
    colour: getComputedStyle(element).color,
    icon: element.querySelector(".ui-icon") !== null,
    inAlert: element.closest("[role=alert]") !== null
  }));
  check(`card: the error line appears, red, with an icon, inside the alert area ["${error.text.slice(0, 25)}…"]`,
    error.text.startsWith("That username") && error.colour === (await tokenColour("--color-danger")) && error.icon && error.inAlert);
  await press("auth-toggle-error");
  check("card: and goes again", (await page.$(".ds-auth-demo [data-test='auth-error']")) === null);

  // dark: the card is the dark surface, the tick stays readable
  await press("mode-dark");
  const darkCard = await page.$eval(".ds-auth-demo .ui-auth__card", (element) => getComputedStyle(element).backgroundColor);
  check(`dark: the card uses the dark surface [${darkCard}]`, darkCard === (await tokenColour("--color-surface")));
  await press("mode-light");

  // put the ticks back the way they started, so a second run gives the same answers
  await page.focus(sel("check-adult"));
  await page.keyboard.press("Space");
  await page.waitForTimeout(200);
}
