// Phase 2 Task 13: the new top bar and menu in the RUNNING app (Debug, Windows, port 9222).
//   Phone (390 px): sticky bar, business name / app name + round logo, the bell, the menu button; the menu slides in from the
//   right as a dialog, shows the current page, keeps the focus inside, and closes on Escape, on the shade and after a pick.
//   Windows (1280 px): the page links sit in the bar (current one marked), the name button opens a small menu that closes
//   after a pick. No footer. A new page fades in (instantly with reduce motion). The mouse back button goes back.
//   Windows only: scrolling past the top pulls the page a little and it springs back.
// Run from this folder (the Debug app must be running, signed in):   node t_shell_live.mjs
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
async function press(testName) {
  await page.click(`[data-test="${testName}"]`);
  await page.waitForTimeout(450);
}
const pathNow = () => new URL(page.url()).pathname;
const sizeOf = (selector) => page.$eval(selector, (el) => {
  const box = el.getBoundingClientRect();
  return { width: Math.round(box.width), height: Math.round(box.height) };
});
const isShown = (selector) => page.$eval(selector, (el) => {
  const look = getComputedStyle(el);
  const box = el.getBoundingClientRect();
  return look.display !== "none" && look.visibility !== "hidden" && box.width > 0 && box.right > 0 && box.left < innerWidth;
}).catch(() => false);
const menuOpen = () => isShown('[data-test="side-menu"]');

// ── phone ──
await page.setViewportSize({ width: 390, height: 844 });
await page.goto(`${APP_ORIGIN}/home`);
await page.waitForTimeout(2000);
if (pathNow() !== "/home") await stop(`the app showed ${pathNow()}, not /home (signed in?).`, browser);

check(`no footer [${await page.$$eval(".site-footer, footer", (n) => n.length)}]`, (await page.$$(".site-footer, footer")).length === 0);

const bar = await page.$eval('[data-test="app-bar"]', (el) => ({ position: getComputedStyle(el).position, top: getComputedStyle(el).top }));
check(`the top bar sticks to the top [${bar.position}, top ${bar.top}]`, bar.position === "sticky" && bar.top === "0px");

const brand = await page.$eval('[data-test="app-bar"]', (el) => {
  const name = el.querySelector('[data-test="brand-name"]');
  const logo = el.querySelector('[data-test="brand-logo"]');
  return { name: name ? name.textContent.trim() : "", logo: logo ? `${logo.width}x${logo.height} ${getComputedStyle(logo).borderRadius}` : "none",
    logoAlt: logo ? logo.getAttribute("alt") : null };
});
check(`top-left: a name and a round 36 px logo [${brand.name}, ${brand.logo}]`, brand.name.length > 0 && brand.logo.startsWith("36x36 50%"));
check(`the logo is decoration next to the name (empty alt) [alt "${brand.logoAlt}"]`, brand.logoAlt === "");

const bell = await sizeOf('[data-test="bell"]');
const bellName = await page.getAttribute('[data-test="bell"]', "aria-label");
check(`the bell is a 44 px button named "Notifications…" [${bell.width}x${bell.height}, "${bellName}"]`,
  bell.width >= 44 && bell.height >= 44 && (bellName || "").startsWith("Notifications"));
await press("bell");
const bellPanel = await page.$$eval(".ui-dropdown__panel", (panels) => panels.map((p) => p.textContent.trim()).join(" | "));
const hasDot = (await page.$$('[data-test="bell"] .app-bell__dot')).length === 1;
const hasSyncItem = (await page.$$('[data-test="bell-sync"]')).length === 1;
check(`the bell opens a small panel; the red dot shows only when a change couldn't be sent [${bellPanel.slice(0, 50)}; dot ${hasDot}, sync item ${hasSyncItem}]`,
  bellPanel.length > 0 && hasDot === hasSyncItem);
const pulse = await page.$eval('[data-test="bell"]', (button) => {
  const dot = button.querySelector(".app-bell__dot");
  return { dot: dot !== null, pulsing: dot !== null && getComputedStyle(dot, "::after").animationName !== "none" && getComputedStyle(button).animationName !== "none" };
});
check(`the bell pulses for attention exactly when a change couldn't be sent [dot ${pulse.dot}, pulsing ${pulse.pulsing}]`, pulse.dot === pulse.pulsing);
// the pulse itself, shown the way the bar shows it when a change couldn't be sent (the wrapper's class + the dot), because a
// real failed change can't be made on purpose here
const pulseLook = async () => page.evaluate(() => {
  const wrapper = document.querySelector(".app-bell");
  const button = wrapper.querySelector('[data-test="bell"]');
  wrapper.classList.add("needs-you");
  const dot = document.createElement("span");
  dot.className = "app-bell__dot";
  button.appendChild(dot);
  const ring = getComputedStyle(dot, "::after");
  const result = { rock: getComputedStyle(button).animationName !== "none" && getComputedStyle(button).animationDuration !== "0s",
    ring: ring.animationName !== "none" && ring.animationDuration !== "0s", repeats: ring.animationIterationCount };
  dot.remove();
  wrapper.classList.remove("needs-you");
  return result;
});
const looking = await pulseLook();
check(`with a change that couldn't be sent, the bell rocks and its dot rings, over and over [rock ${looking.rock}, ring ${looking.ring}, ${looking.repeats}]`,
  looking.rock && looking.ring && looking.repeats === "infinite");
await page.keyboard.press("Escape");
await page.waitForTimeout(300);

const linksHidden = !(await isShown('[data-test="bar-link-home"]')) && !(await isShown('[data-test="user-menu"]'));
const menuButton = await sizeOf('[data-test="menu-open"]');
check(`phone: no links in the bar, a 44 px menu button instead [links hidden ${linksHidden}, ${menuButton.width}x${menuButton.height}]`,
  linksHidden && menuButton.width >= 44 && menuButton.height >= 44);

check("the menu starts closed", !(await menuOpen()));
await press("menu-open");
const menu = await page.$eval('[data-test="side-menu"]', (el) => ({
  role: el.getAttribute("role"), modal: el.getAttribute("aria-modal"), label: el.getAttribute("aria-label"),
  focusInside: el.contains(document.activeElement),
  // against the visible width: on Windows the page's scrollbar takes the last 15 px (a fixed panel stops before it)
  gapRight: document.documentElement.clientWidth - Math.round(el.getBoundingClientRect().right), current: [...el.querySelectorAll('[aria-current="page"]')].map((a) => a.dataset.test),
}));
check(`the menu slides in at the right as a dialog with the focus inside [${menu.role}, modal ${menu.modal}, "${menu.label}", gap at the right ${menu.gapRight}, focus ${menu.focusInside}]`,
  (await menuOpen()) && menu.role === "dialog" && menu.modal === "true" && menu.gapRight === 0 && menu.focusInside);
check(`the menu marks the page you're on [${menu.current.join(", ")}]`, menu.current.length === 1 && menu.current[0] === "side-link-home");

const linkHeights = await page.$$eval('[data-test="side-menu"] a, [data-test="side-menu"] button', (items) =>
  items.filter((i) => i.getBoundingClientRect().width > 0).map((i) => Math.round(i.getBoundingClientRect().height)));
check(`every menu row is at least 44 px tall [${Math.min(...linkHeights)} px smallest of ${linkHeights.length}]`, Math.min(...linkHeights) >= 44);

const order = await page.$$eval('[data-test="side-menu"] [data-test^="side-"]', (items) => items.map((i) => i.dataset.test));
check(`menu order: pages, Settings, your name, Sign out [${order.join(" ")}]`,
  order.indexOf("side-link-home") < order.indexOf("side-link-settings") && order.indexOf("side-link-settings") < order.indexOf("side-account")
  && order.indexOf("side-account") < order.indexOf("side-sign-out"));
// user, 2026-12-14: Sync problems is not a normal menu item; it only shows when a change couldn't be sent, and the bell pulses
const syncRow = order.includes("side-link-sync");
check(`"Sync problems" is in the menu only when a change couldn't be sent [row ${syncRow}, red dot ${hasDot}]`, syncRow === hasDot);

await page.keyboard.press("Escape");
await page.waitForTimeout(450);
const focusBack = await page.evaluate(() => document.activeElement?.dataset.test || document.activeElement?.tagName);
check(`Escape closes the menu and the focus goes back to the menu button [open ${await menuOpen()}, focus ${focusBack}]`,
  !(await menuOpen()) && focusBack === "menu-open");

await press("menu-open");
await page.mouse.click(30, 500);   // on the shade, left of the menu
await page.waitForTimeout(450);
check("a tap on the shade closes the menu", !(await menuOpen()));

await press("menu-open");
await press("side-link-add-product");
await page.waitForTimeout(600);
check(`picking a page goes there and closes the menu [${pathNow()}, open ${await menuOpen()}]`, pathNow() === "/add-product" && !(await menuOpen()));

const entry = await page.$eval(".app-page", (el) => ({ name: getComputedStyle(el).animationName, time: getComputedStyle(el).animationDuration }));
check(`the new page fades in [${entry.name} ${entry.time}]`, entry.name !== "none" && entry.time !== "0s");

// the mouse back button goes back (WebView2 does it; this guards it)
const cdp = await page.context().newCDPSession(page);
for (const type of ["mousePressed", "mouseReleased"]) {
  await cdp.send("Input.dispatchMouseEvent", { type, x: 200, y: 500, button: "back", buttons: 8, clickCount: 1 });
}
await page.waitForTimeout(900);
check(`the mouse back button goes back [${pathNow()}]`, pathNow() === "/home");

// a page whose address only changes its number (a market made offline gets its real id) stays the same page: no rebuild
await page.evaluate(() => Blazor.navigateTo("/market"));
await page.waitForTimeout(1500);
const marketLinks = await page.$$eval('a[href^="/market/"], a[href^="market/"]', (links) => [...new Set(links.map((a) => a.getAttribute("href").replace(/^\//, "")).filter((h) => /^market\/-?\d+$/.test(h)))]);
if (marketLinks.length >= 1) {
  await page.evaluate((to) => Blazor.navigateTo("/" + to), marketLinks[0]);
  await page.waitForTimeout(1500);
  await page.evaluate(() => { document.querySelector(".app-page").dataset.sameBox = "yes"; });
  const other = marketLinks.length >= 2 ? marketLinks[1] : `${marketLinks[0]}?again=1`;
  await page.evaluate((to) => Blazor.navigateTo("/" + to), other);
  await page.waitForTimeout(1500);
  const sameBox = await page.$eval(".app-page", (el) => el.dataset.sameBox === "yes");
  check(`a market page swapping its number keeps the page (nothing typed is lost) [${marketLinks[0]} -> ${other}, same page ${sameBox}]`, sameBox);
} else {
  check("a market page swapping its number keeps the page [no market to try: make one first]", false);
}
await page.evaluate(() => Blazor.navigateTo("/home"));
await page.waitForTimeout(1200);

// a narrower Windows window: the bar never runs out of room (the links only move into the bar once they fit)
for (const width of [1000, 1100]) {
  await page.setViewportSize({ width, height: 800 });
  await page.waitForTimeout(400);
  const room = await page.$eval('[data-test="app-bar"]', (bar) => {
    const last = bar.querySelector(".app-user .ui-dropdown__trigger");
    const lastShown = last && getComputedStyle(last.closest(".app-user")).display !== "none";
    return { fits: bar.scrollWidth <= bar.clientWidth + 1, nameButtonInside: !lastShown || last.getBoundingClientRect().right <= document.documentElement.clientWidth,
      pageScrolls: document.documentElement.scrollWidth > document.documentElement.clientWidth + 1 };
  });
  check(`at ${width} px the bar fits: nothing pushed off the edge, no sideways page scroll [fits ${room.fits}, name button inside ${room.nameButtonInside}, page scrolls ${room.pageScrolls}]`,
    room.fits && room.nameButtonInside && !room.pageScrolls);
}

// ── Windows ──
await page.setViewportSize({ width: 1280, height: 900 });
await page.waitForTimeout(500);
const wide = { linksShown: await isShown('[data-test="bar-link-home"]'), menuHidden: !(await isShown('[data-test="menu-open"]')),
  current: await page.$$eval('[data-test^="bar-link-"][aria-current="page"]', (n) => n.map((a) => a.dataset.test)) };
check(`Windows: the links sit in the bar, no menu button, the current page marked [links ${wide.linksShown}, menu hidden ${wide.menuHidden}, ${wide.current.join(",")}]`,
  wide.linksShown && wide.menuHidden && wide.current.length === 1 && wide.current[0] === "bar-link-home");
const barLinkHeights = await page.$$eval('[data-test^="bar-link-"]', (n) => n.map((a) => Math.round(a.getBoundingClientRect().height)));
check(`the bar links are at least 44 px tall [${barLinkHeights.join(", ")}]`, Math.min(...barLinkHeights) >= 44);

await press("user-menu");
const userItems = await page.$$eval('[data-test^="user-"]', (n) => n.map((i) => i.dataset.test));
check(`the name button opens: your name, Settings, Sign out [${userItems.join(" ")}]`,
  userItems.includes("user-account") && userItems.includes("user-settings") && userItems.includes("user-sign-out"));
await press("user-settings");
await page.waitForTimeout(600);
const userMenuClosed = (await page.$$(".ui-dropdown__panel")).length === 0;
check(`picking Settings goes there and closes the menu [${pathNow()}, closed ${userMenuClosed}]`, pathNow() === "/settings" && userMenuClosed);

// elastic overscroll (Windows): at the top, scrolling further up pulls the page down a little, then it springs back
await page.evaluate(() => window.scrollTo(0, 0));
await page.mouse.move(640, 500);
for (let i = 0; i < 4; i++) await page.mouse.wheel(0, -120);
await page.waitForTimeout(60);
const pulled = await page.$eval(".app-page", (el) => new DOMMatrix(getComputedStyle(el).transform).m42);
await page.waitForTimeout(900);
const settled = await page.$eval(".app-page", (el) => new DOMMatrix(getComputedStyle(el).transform).m42);
check(`scrolling past the top pulls the page a little and it springs back [${pulled.toFixed(1)} px, then ${settled.toFixed(1)} px]`,
  pulled > 2 && pulled <= 24 && Math.abs(settled) < 0.5);

// a box floating over the page (a dialog, a menu's tap-catcher) never moves with the stretch
await page.evaluate(() => {
  const box = document.createElement("div");
  box.id = "floating-test";
  box.style.cssText = "position:fixed;left:100px;top:300px;width:300px;height:200px;z-index:950";
  document.querySelector(".app-page").appendChild(box);
});
await page.evaluate(() => window.scrollTo(0, 0));
await page.mouse.move(250, 400);
for (let i = 0; i < 4; i++) await page.mouse.wheel(0, -120);
await page.waitForTimeout(60);
const overFloating = await page.$eval(".app-page", (el) => new DOMMatrix(getComputedStyle(el).transform).m42);
await page.evaluate(() => document.getElementById("floating-test").remove());
await page.waitForTimeout(700);
check(`scrolling over a box floating above the page leaves the page still [${overFloating.toFixed(1)} px]`, Math.abs(overFloating) < 0.5);

// reduce motion: no fade, no pull
await page.goto(`${APP_ORIGIN}/design`);
await page.waitForTimeout(1500);
if ((await page.getAttribute('[data-test="reduce-motion"]', "aria-pressed")) !== "true") await press("reduce-motion");
await press("bar-link-home");
await page.waitForTimeout(400);
const still = await page.$eval(".app-page", (el) => getComputedStyle(el).animationDuration);
for (let i = 0; i < 4; i++) await page.mouse.wheel(0, -120);
await page.waitForTimeout(60);
const stillPull = await page.$eval(".app-page", (el) => new DOMMatrix(getComputedStyle(el).transform).m42);
check(`with reduce motion the page appears at once and doesn't stretch [${still}, ${stillPull.toFixed(1)} px]`, still === "0s" && Math.abs(stillPull) < 0.5);
const stillBell = await pulseLook();
check(`with reduce motion the bell keeps still (just the red dot) [rock ${stillBell.rock}, ring ${stillBell.ring}]`, !stillBell.rock && !stillBell.ring);

check(`no Blazor error on the page [${blazorErrors.length ? blazorErrors[0] : "none"}]`, blazorErrors.length === 0);

// put the saved theme back and the phone size
await page.goto(`${APP_ORIGIN}/design`);
await page.waitForTimeout(1500);
await page.click('[data-test="back-to-profile"]');
await page.waitForTimeout(1500);
await page.setViewportSize({ width: 390, height: 844 });
console.log(`${passed}/${total} passed`);
await browser.close();
process.exitCode = passed === total ? 0 : 1;
