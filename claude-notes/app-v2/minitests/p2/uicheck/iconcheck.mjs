// Phase 2 Task 7: every icon name written in the app's .razor files has its SVG in wwwroot/icons/ (a typo would show an
// empty box, never a crash, so this check is what catches it). Also: every SVG there has the licence beside it.
// Looks at <Icon Name="..."> and the Icon="..." parameter of any component (Button, StatCard...), when the name is written out
// (a name worked out in code, like Icon="@name", can't be checked here).
// Run from this folder:   node iconcheck.mjs        Exit code: 0 all good, 1 a problem.

import { readdirSync, readFileSync, existsSync, statSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const appFolder = fileURLToPath(new URL("../../../../../Inventory_management_blazor_maui_frontend/Blazor_Maui_Inventory_webapp/", import.meta.url));
const iconsFolder = join(appFolder, "wwwroot", "icons");

// /design shows on purpose what an unknown name looks like
const MISSING_ON_PURPOSE = ["not-a-real-icon"];

function razorFiles(folder) {
  const found = [];
  for (const name of readdirSync(folder)) {
    if (name === "bin" || name === "obj") continue;
    const path = join(folder, name);
    if (statSync(path).isDirectory()) found.push(...razorFiles(path));
    else if (name.endsWith(".razor")) found.push(path);
  }
  return found;
}

const problems = [];
let used = 0;
const iconTag = /<Icon\b[^>]*?\bName="([^"@]+)"/g;
const iconParameter = /<[A-Z]\w*\b[^>]*?\bIcon="([^"@]+)"/g;   // any component with an Icon parameter
for (const file of razorFiles(join(appFolder, "Components"))) {
  const text = readFileSync(file, "utf8");
  for (const pattern of [iconTag, iconParameter]) {
    for (const match of text.matchAll(pattern)) {
      const name = match[1];
      if (MISSING_ON_PURPOSE.includes(name)) continue;
      used++;
      if (!existsSync(join(iconsFolder, `${name}.svg`))) problems.push(`${file.slice(appFolder.length)}: icon "${name}" has no wwwroot/icons/${name}.svg`);
    }
  }
}
if (!existsSync(join(iconsFolder, "LICENSE.txt"))) problems.push("wwwroot/icons/LICENSE.txt is missing (Lucide's ISC licence must ship with the icons)");

for (const problem of problems) console.log(`FAIL ${problem}`);
console.log(`${used} icon uses checked, ${problems.length} problem(s)`);
process.exitCode = problems.length === 0 && used > 0 ? 0 : 1;
