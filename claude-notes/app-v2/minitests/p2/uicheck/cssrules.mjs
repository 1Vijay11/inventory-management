// Phase 2: rules every shared component's CSS must keep. No app needed:   node cssrules.mjs
//   1. never-again 2: no raw colours in Components/UI/*.razor.css, Components/Products/*.razor.css or wwwroot/css/ui.css (#hex, rgb(, rgba(, hsl(, hsla().
//      Colours come from tokens.css, so they follow the brand and dark mode.
//   2. No entrance animation that "fills both" ways (or forwards): a finished animation that keeps holding its last frame
//      beats every later rule (a toast's leave fade, a card's press) and turns its element into a box that traps menus and
//      sheets inside it. Use "backwards" (holds the FIRST frame during a delay, lets go at the end).
// Exit code: 0 all passed, 1 a rule was broken.

import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

const APP = "../../../../../Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp";
const files = [];
// P3-4: the product form's pieces (Components/Products) follow the same rules
for (const folder of ["Components/UI", "Components/Products"]) {
  for (const name of readdirSync(join(APP, folder))) {
    if (name.endsWith(".razor.css")) files.push(join(APP, folder, name));
  }
}
files.push(join(APP, "wwwroot/css/ui.css"));

const rawColours = [];
const holdingAnimations = [];
for (const file of files) {
  const lines = readFileSync(file, "utf8").split(/\r?\n/);
  lines.forEach((line, index) => {
    const code = line.replace(/\/\*.*?\*\//g, "");   // comments may mention colours
    const where = `${file.split(/[\\/]/).pop()}:${index + 1}`;
    if (/#[0-9a-fA-F]{3,8}\b|\b(rgba?|hsla?)\(/.test(code)) rawColours.push(`${where}  ${code.trim()}`);
    if (/\banimation\s*:/.test(code) && /\b(both|forwards)\b/.test(code)) holdingAnimations.push(`${where}  ${code.trim()}`);
  });
}

let failed = 0;
function report(name, problems) {
  console.log(`${problems.length === 0 ? "PASS" : "FAIL"} ${name} (${problems.length})`);
  for (const problem of problems) console.log(`     - ${problem}`);
  if (problems.length > 0) failed++;
}
report(`no raw colours in ${files.length} component CSS files`, rawColours);
report("no entrance animation keeps holding its last frame (fill both / forwards)", holdingAnimations);
process.exitCode = failed === 0 ? 0 : 1;
