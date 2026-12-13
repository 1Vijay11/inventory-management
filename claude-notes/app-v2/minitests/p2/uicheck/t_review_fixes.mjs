// Tests for the 3 "Important" findings from the DS-tools review (2026-12-13). The Debug app must be running and signed in.
// Run from this folder:   node t_review_fixes.mjs
//   T1  run from ANOTHER folder (the repo root): the screenshot still lands in this folder's git-ignored shots/
//   T2  a 100vw-wide box on a page with a vertical scrollbar: the sideways-scroll check must catch it
//   T3  a page that redirects (/login goes to /home when signed in): uicheck must refuse, not report on the wrong page

import { chromium } from "playwright-core";
import { spawnSync } from "node:child_process";
import { existsSync, rmSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { findSidewaysScroll } from "./checks.mjs";

const here = fileURLToPath(new URL("./", import.meta.url));
const repoRoot = fileURLToPath(new URL("../../../../../", import.meta.url));
const script = here + "uicheck.mjs";

let passed = 0;
let total = 0;
function check(name, ok, detail) {
  total++;
  if (ok) passed++;
  console.log(`${ok ? "PASS" : "FAIL"} ${name}${ok ? "" : "  (" + detail + ")"}`);
}

// ── T1 ──
const goodShot = here + "shots/home-390.png";
const badShots = repoRoot + "shots";
rmSync(goodShot, { force: true });
const t1 = spawnSync(process.execPath, [script, "home"], { cwd: repoRoot, encoding: "utf8" });
const strayFolder = existsSync(badShots);
check("T1 screenshot saved next to the script", existsSync(goodShot) && !strayFolder,
      `in uicheck/shots: ${existsSync(goodShot)}, stray repo-root shots/: ${strayFolder}`);
if (strayFolder) rmSync(badShots, { recursive: true, force: true });   // clean up so it can't be committed

// ── T2 ──
const browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
const page = browser.contexts()[0].pages()[0];
await page.setViewportSize({ width: 390, height: 844 });
await page.goto(new URL(page.url()).origin + "/home");
await page.waitForTimeout(1500);
await page.evaluate(() => {
  // a tall box makes sure there's a vertical scrollbar; the 100vw box is then wider than the visible page by the scrollbar
  const tall = document.createElement("div");
  tall.style.height = "3000px";
  const wide = document.createElement("div");
  wide.style.width = "100vw";
  wide.style.height = "1px";
  document.body.append(tall, wide);
});
const sideways = await page.evaluate(findSidewaysScroll);
check("T2 a 100vw box next to a scrollbar is caught", sideways.length === 1, `problems: ${JSON.stringify(sideways)}`);
await page.goto(new URL(page.url()).origin + "/home");   // reload: removes the two test boxes
await browser.close();

// ── T3 ──
const t3 = spawnSync(process.execPath, [script, "login"], { cwd: here, encoding: "utf8" });
check("T3 a redirected page is refused", t3.status === 2 && /redirected/i.test(t3.stdout + t3.stderr),
      `exit ${t3.status}, said: ${(t3.stdout + t3.stderr).trim().split("\n").slice(-1)[0]}`);

console.log(`${passed}/${total} passed`);
process.exitCode = passed === total ? 0 : 1;
