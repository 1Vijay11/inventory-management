// Phase 2 Task 12 review: uicheck --dark / --reduce-motion must leave the app exactly as it found it, whatever the theme
// was before (light, dark, or following the computer). Run with the Debug app open: node t_uicheck_restore.mjs
import { chromium } from "playwright-core";
import { execFileSync } from "node:child_process";

const browser = await chromium.connectOverCDP("http://127.0.0.1:9222");
const page = browser.contexts()[0].pages()[0];
// the chosen theme right now, as the design page's switches show it: which mode (light / dark / follow the computer), reduce
// motion, and the brand colour. (Not the resolved light/dark: "follow the computer" can read differently per connection.)
const themeNow = () => page.evaluate(() => {
  const parts = [];
  for (const button of document.querySelectorAll('[data-test^="mode-"], [data-test="reduce-motion"]')) {
    parts.push(`${button.dataset.test}=${button.getAttribute("aria-pressed")}`);
  }
  const brand = document.querySelector('.ds-swatch-button[aria-pressed="true"]');
  parts.push(`brand=${brand ? brand.title : "custom"}`);
  return parts.join(" ");
});

await page.goto("https://0.0.0.1/design");
await page.waitForTimeout(1500);
await page.click('[data-test="back-to-profile"]');   // start from the saved profile (what the app shows when not previewing)
await page.waitForTimeout(2000);   // reading the saved profile takes a moment
const before = await themeNow();

let passed = 0;
const runs = [["--dark"], ["--reduce-motion"], ["--dark", "--reduce-motion"]];
for (const flags of runs) {
  try {
    execFileSync(process.execPath, ["uicheck.mjs", "design", "--within", ".ds-page", ...flags], { stdio: "ignore" });
  } catch (error) {
    // a failed check exits 1 (only the theme afterwards matters here); anything else means uicheck didn't run at all
    if (error.status !== 1) throw error;
  }
  await page.waitForTimeout(2000);   // uicheck leaves the app on /design; give "Back to my theme" time to finish
  const after = await themeNow();
  const same = after === before;
  if (same) passed++;
  console.log(`${same ? "PASS" : "FAIL"} uicheck ${flags.join(" ")} leaves the theme as it was [before: ${before.slice(0, 60)}] [after: ${after.slice(0, 60)}]`);
}
await browser.close();
console.log(`${passed}/${runs.length} passed`);
process.exitCode = passed === runs.length ? 0 : 1;
