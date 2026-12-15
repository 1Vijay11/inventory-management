// Phase 3.1 (auth pages) in the RUNNING app (Debug, Windows, port 9222). One part per run:
//   node t_auth_live.mjs design   Step 1: Checkbox + AuthCard on /design's "Sign-in pieces" (the app must be SIGNED IN)
//   node t_auth_live.mjs pages <django log>   Steps 3-5: the six pages for real, on the LOCAL dev server (test data only):
//        signs this app out (stops if changes are still waiting to send), checks Login, Link Google + Verify "expired",
//        signs up a new throwaway account "p31_<time>" (Signup -> Verify, the code read from the server's console log),
//        signs out, resets its password (Forgot), and signs in with the new one (Login -> Verify). Ends signed in as it.
//        <django log> = the file runserver's output goes to (console email prints every code there).
// Accept Terms can't be reached this way (it needs new terms on the server): it's in the user's app test (plan Step 7).
// The app window must not be minimised (a minimised window draws no frames, and every click waits for one).
// Exit code: 0 all passed, 1 a check failed, 2 it couldn't check.

import { chromium } from "playwright-core";
import { readFileSync } from "node:fs";
import { findSmallTargets, findSidewaysScroll } from "./checks.mjs";

const APP_ORIGIN = "https://0.0.0.1";
const part = process.argv[2] || "";
const djangoLog = process.argv[3] || "";

async function stop(reason, browser) {
  console.log(`CANNOT CHECK: ${reason}`);
  if (browser) await browser.close();
  process.exit(2);
}

const parts = { design: checkDesign, pages: checkPages };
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
    const logo = element.querySelector("img");   // no logo on the card (user, 2026-12-15)
    const button = element.querySelector(".ui-button");
    const link = element.querySelector(".ui-auth__footer a");
    return {
      title: title ? title.textContent.trim() : null,
      noLogo: logo === null,
      cardWidth: Math.round(element.getBoundingClientRect().width),
      buttonWidth: Math.round(button.getBoundingClientRect().width),
      linkHeight: Math.round(link.getBoundingClientRect().height),
      alertRole: element.querySelector(".ui-auth__alert").getAttribute("role"),
      font: getComputedStyle(title).fontStyle
    };
  });
  check(`card: title "${card.title}", upright, no logo`, card.title === "Welcome back" && card.font === "normal" && card.noLogo);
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

// ── Part "pages" (Steps 3-5): the six pages for real ──

// The newest 6-digit code the server's console email printed (each email's subject ends with ": 123456")
function newestCode() {
  const text = readFileSync(djangoLog, "utf8");
  const found = [...text.matchAll(/^Subject: .*: (\d{6})\s*$/gm)];
  return found.length ? found[found.length - 1][1] : null;
}
async function waitForNewCode(before) {
  for (let i = 0; i < 20; i++) {
    const code = newestCode();
    if (code && code !== before) return code;
    await page.waitForTimeout(500);
  }
  return null;
}

// What every sign-in page must have: the card, exactly one coral button, 44 px targets, no sideways scroll
async function cardBasics(name, title) {
  const shown = await page.$eval(".ui-auth__title", (h) => h.textContent.trim()).catch(() => null);
  const primaries = await page.$$eval(".ui-auth .ui-button--primary", (b) => b.filter((x) => x.offsetParent !== null).length);
  const small = await page.evaluate(findSmallTargets, ".ui-auth");
  const sideways = await page.evaluate(findSidewaysScroll);
  check(`${name}: card titled "${shown}", one coral button [${primaries}], taps >= 44 px [${small.join("; ") || "ok"}], no sideways scroll [${sideways.join("; ") || "ok"}]`,
    shown === title && primaries === 1 && small.length === 0 && sideways.length === 0);
}
async function cardError() {
  return page.$eval("[data-test='auth-error']", (e) => e.textContent.trim()).catch(() => "");
}
async function fieldError(testName) {
  return page.$eval(sel(testName), (input) => {
    const message = input.closest(".ui-field, .ui-code").querySelector(".ui-field__error, .ui-code__error");
    return message ? message.textContent.trim() : "";
  }).catch(() => "");
}
async function typeInto(testName, text) {
  await page.fill(sel(testName), "");
  await page.type(sel(testName), text);
  await page.waitForTimeout(250);
}
async function metRules(testName) {
  return page.$eval(sel(testName), (input) => {
    const rules = [...input.closest(".ui-field").querySelectorAll(".ui-field__rule")];
    return `${rules.filter((r) => r.classList.contains("is-met")).length}/${rules.length}`;
  });
}
// a legal link opens the panel over the page (what was typed stays), Close shuts it
async function legalLink(name, testName, typedBox, typedText) {
  await press(testName);
  await page.waitForTimeout(800);
  const open = (await page.$(".legal-panel")) !== null;
  await page.click(".legal-panel__close");
  await page.waitForTimeout(300);
  const kept = typedBox ? (await page.inputValue(sel(typedBox))) === typedText : true;
  check(`${name}: the link opens the document over the page and Close shuts it; what was typed stays`, open && (await page.$(".legal-panel")) === null && kept);
}

// The phone menu's Sign out, pressed with a plain JavaScript click: when the app's window isn't in front, the browser slows
// animations down, so the page's fade-in and the menu's slide can still be "moving" and Playwright would wait for them.
async function signOut() {
  await page.$eval(sel("menu-open"), (button) => button.click());
  await page.waitForTimeout(500);
  await page.$eval(sel("side-sign-out"), (button) => button.click());
  // Sign out tells the server first, so wait for /login (at most 10 s) rather than a fixed time
  await page.waitForURL("**/login", { timeout: 10000 }).catch(() => {});
  await page.waitForTimeout(800);
}

async function checkPages() {
  if (!djangoLog) await stop("give the django log file: node t_auth_live.mjs pages <file>");
  await page.bringToFront();   // a window behind others gets its animations slowed right down, and clicks wait for them
  try { readFileSync(djangoLog, "utf8"); } catch { await stop(`can't read ${djangoLog}`); }

  // ── sign out (never throws away waiting changes: a "Sign out anyway?" box means stop) ──
  let askedToConfirm = false;
  page.on("dialog", async (dialog) => { askedToConfirm = true; await dialog.dismiss(); });
  let path = await openPage("/home");
  if (path !== "/login") {
    await signOut();
    if (askedToConfirm) await stop("this app still has changes waiting to send; sign out by hand first.", browser);
    path = new URL(page.url()).pathname;
  }
  check(`signed out: on /login [${path}]`, path === "/login");

  // ── Login ──
  await cardBasics("Login", "Welcome back");
  const google = await page.$eval(sel("login-google"), (b) => b.className).catch(() => "");
  check(`Login: Continue with Google is there, not coral [${google}]`, google.includes("ui-button--secondary"));
  const autocompletes = [await page.getAttribute(sel("login-username"), "autocomplete"), await page.getAttribute(sel("login-password"), "autocomplete")];
  check(`Login: password managers can fill it [${autocompletes}]`, autocompletes[0] === "username" && autocompletes[1] === "current-password");
  await typeInto("login-username", "nobody_here_p31");
  await legalLink("Login Terms", "login-terms", "login-username", "nobody_here_p31");
  await legalLink("Login Privacy", "login-privacy", "login-username", "nobody_here_p31");

  const eye = `.ui-field:has(${sel("login-password")}) .ui-field__eye`;
  await typeInto("login-password", "Wrong-password-1");
  await page.click(eye);
  const shown = await page.getAttribute(sel("login-password"), "type");
  await page.click(eye);
  check(`Login: the eye shows the password, then hides it [${shown} -> ${await page.getAttribute(sel("login-password"), "type")}]`,
    shown === "text" && (await page.getAttribute(sel("login-password"), "type")) === "password");

  await page.press(sel("login-password"), "Enter");   // Enter signs in, like the other forms
  await page.waitForTimeout(2500);
  const wrong = await cardError();
  check(`Login: a wrong password shows the server's sentence in the card's error line ["${wrong.slice(0, 50)}"]`,
    wrong.length > 0 && !/\b(HTTP|server|40\d|50\d)\b/i.test(wrong) && new URL(page.url()).pathname === "/login");

  await press("login-forgot");
  check(`Login: "Forgot password?" opens /forgot-password [${new URL(page.url()).pathname}]`, new URL(page.url()).pathname === "/forgot-password");

  // ── Link Google + Verify with nothing waiting: the expired states ──
  path = await openPage("/link-google");
  await cardBasics("Link Google (expired)", "Connect Google");
  await press("link-back");
  check(`Link Google: "Back to sign in" goes to /login [${new URL(page.url()).pathname}]`, new URL(page.url()).pathname === "/login");
  path = await openPage("/verify-code");
  await cardBasics("Verify (expired)", "Enter your code");
  const expired = await page.textContent(".ui-auth__sub");
  check(`Verify: says the sign-in expired ["${expired.trim()}"]`, expired.includes("expired"));

  // ── Signup ──
  path = await openPage("/signup");
  await cardBasics("Signup", "Create account");
  const name = `p31_${Date.now().toString().slice(-8)}`;
  const email = `${name}@example.com`;
  const password = "First-pass-p31!";
  await typeInto("signup-username", "x");             // too short: the app's own check
  await press("signup-submit");
  const nameError = await fieldError("signup-username");
  check(`Signup: a bad username shows under its box, not in the card ["${nameError.slice(0, 40)}"; card "${await cardError()}"]`,
    nameError.length > 0 && (await cardError()) === "");
  await typeInto("signup-username", name);
  check(`Signup: typing takes the box's message away`, (await fieldError("signup-username")) === "");
  await typeInto("signup-email", email);

  await typeInto("signup-password", "abc");
  const fewRules = await metRules("signup-password");
  await typeInto("signup-password", password);
  const allRules = await metRules("signup-password");
  check(`Signup: the password ticks turn green as they're met [${fewRules} -> ${allRules}]`, fewRules === "1/5" && allRules === "5/5");

  await typeInto("signup-confirm", "Something-else-1!");
  const noMatch = await metRules("signup-confirm");
  await press("signup-submit");
  const mismatch = await fieldError("signup-confirm");
  check(`Signup: different passwords: no green tick [${noMatch}], "${mismatch}" under the box`, noMatch === "0/1" && mismatch === "Passwords don't match.");
  await typeInto("signup-confirm", password);
  check(`Signup: the same password ticks "Both passwords match" [${await metRules("signup-confirm")}]`, (await metRules("signup-confirm")) === "1/1");

  await legalLink("Signup Terms", "signup-terms", "signup-username", name);
  const ticked = await page.$eval(sel("signup-agree"), (i) => i.checked);
  check("Signup: opening the Terms doesn't tick the box", ticked === false);

  await press("signup-submit");
  check(`Signup: no "I agree" tick -> the card says so ["${await cardError()}"]`, (await cardError()) === "Please accept the Terms of Service and Privacy Policy.");
  await page.click(`${sel("signup-agree")} ~ .ui-check__text`);
  await press("signup-submit");
  check(`Signup: no 18+ tick -> the card says so ["${await cardError()}"]`, (await cardError()).startsWith("You must be 18 or older"));
  await page.click(`${sel("signup-adult")} ~ .ui-check__text`);

  const codeBefore = newestCode();
  await press("signup-submit");
  await page.waitForTimeout(2500);
  path = new URL(page.url()).pathname;
  check(`Signup: a new account -> /verify-code [${path}; card "${await cardError()}"]`, path === "/verify-code");

  // ── Verify (finishing the sign-up) ──
  await cardBasics("Verify", "Verify your email");
  const sub = (await page.textContent(".ui-auth__sub")).trim();
  check(`Verify: "We emailed a code to …" (no "6-digit", FIX-2) ["${sub.slice(0, 60)}…"]`, sub.startsWith("We emailed a code to") && !sub.includes("6-digit"));
  const boxes = await page.$$eval(".ui-code__box", (b) => b.length);
  const placeholder = await page.getAttribute(sel("verify-code"), "placeholder");
  check(`Verify: six boxes, no "123456" placeholder [${boxes}, ${placeholder}]`, boxes === 6 && !placeholder);
  const resend = await page.$eval(sel("verify-resend"), (b) => ({ disabled: b.disabled, text: b.textContent.trim() }));
  check(`Verify: Resend waits with a countdown ["${resend.text}", disabled ${resend.disabled}]`, resend.disabled && /Resend code \(\d+s\)/.test(resend.text));

  const realCode = await waitForNewCode(codeBefore);
  if (!realCode) await stop("no new code appeared in the django log.", browser);
  const wrongCode = realCode === "000000" ? "111111" : "000000";
  await page.click(sel("verify-code"));
  await page.keyboard.type(wrongCode);          // the 6th digit sends it by itself (Q-A1)
  await page.waitForTimeout(2500);
  const wrongCodeText = await cardError();
  const cleared = await page.inputValue(sel("verify-code"));
  check(`Verify: a wrong code is sent on the 6th digit, the card says so, the boxes empty ["${wrongCodeText.slice(0, 40)}", "${cleared}"]`,
    wrongCodeText.length > 0 && cleared === "" && new URL(page.url()).pathname === "/verify-code");

  await page.click(sel("verify-code"));
  await page.keyboard.insertText(realCode);      // what a paste or the phone's auto-fill does
  await page.waitForTimeout(3500);
  path = new URL(page.url()).pathname;
  check(`Verify: pasting the right code signs in by itself [${path}]`, path !== "/verify-code" && path !== "/login");

  // ── sign out the new account, then Forgot password ──
  await page.goto(`${APP_ORIGIN}/home`);
  await page.waitForTimeout(1500);
  await signOut();
  path = await openPage("/forgot-password");
  await cardBasics("Forgot (email)", "Reset password");
  await press("forgot-send");
  check(`Forgot: no email -> "Enter your email." under the box ["${await fieldError("forgot-email")}"]`, (await fieldError("forgot-email")) === "Enter your email.");
  await typeInto("forgot-email", email);
  const resetBefore = newestCode();
  await press("forgot-send");
  await page.waitForTimeout(2000);
  await cardBasics("Forgot (code)", "Reset password");
  const forgotSub = (await page.textContent(".ui-auth__sub")).trim();
  check(`Forgot: "If … has an account, we've emailed it a code." ["${forgotSub.slice(0, 70)}"]`, forgotSub.startsWith("If ") && forgotSub.endsWith("we've emailed it a code."));
  const resetCode = await waitForNewCode(resetBefore);
  if (!resetCode) await stop("no reset code appeared in the django log.", browser);

  const newPassword = "Second-pass-p31!";
  await typeInto("forgot-new", newPassword);
  check(`Forgot: the new password's ticks turn green [${await metRules("forgot-new")}]`, (await metRules("forgot-new")) === "5/5");
  await typeInto("forgot-confirm", "Not-the-same-1!");
  await page.click(sel("forgot-code"));
  await page.keyboard.insertText(resetCode === "000000" ? "111111" : "000000");
  await press("forgot-save");
  check(`Forgot: different new passwords -> under the second box ["${await fieldError("forgot-confirm")}"]`, (await fieldError("forgot-confirm")) === "The new passwords don't match.");
  await typeInto("forgot-confirm", newPassword);
  await press("forgot-save");
  await page.waitForTimeout(2000);
  check(`Forgot: a wrong code -> the card says so and the code boxes empty ["${(await cardError()).slice(0, 40)}"]`,
    (await cardError()).length > 0 && (await page.inputValue(sel("forgot-code"))) === "");

  await page.click(sel("forgot-code"));
  await page.keyboard.insertText(resetCode);
  await press("forgot-save");
  await page.waitForTimeout(2500);
  check(`Forgot: the right code -> "Go to sign in" [${(await page.$(sel("forgot-done"))) !== null}]`, (await page.$(sel("forgot-done"))) !== null);
  await press("forgot-done");

  // ── sign in with the new password: Login -> Verify -> in ──
  await typeInto("login-username", name.toUpperCase());   // FIX-4: capitals don't matter
  await typeInto("login-password", newPassword);
  const loginBefore = newestCode();
  await press("login-submit");
  await page.waitForTimeout(2500);
  path = new URL(page.url()).pathname;
  check(`Login: the new password (username in capitals) -> /verify-code [${path}; card "${await cardError()}"]`, path === "/verify-code");
  await cardBasics("Verify (sign-in)", "Enter your code");
  const loginCode = await waitForNewCode(loginBefore);
  if (!loginCode) await stop("no sign-in code appeared in the django log.", browser);
  await page.click(sel("verify-code"));
  await page.keyboard.type(loginCode);
  await page.waitForTimeout(3500);
  path = new URL(page.url()).pathname;
  check(`Verify: typing the right code signs in [${path}]`, path !== "/verify-code" && path !== "/login");
  console.log(`(the app is now signed in as the test account ${name})`);
}
