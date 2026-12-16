// The four checks uicheck.mjs runs. Each function runs INSIDE the app's page (Playwright's page.evaluate copies it there),
// so it can only use what a web page has (document, window, getComputedStyle), not Node. Each returns a list of problems;
// an empty list means the check passed. They live in their own file so t_review_fixes.mjs can test them directly.

// check 1: everything you can tap is at least 44 × 44 px (rule 3)
// A tick box or radio button counts as its <label> when it sits INSIDE one (the whole row is the target).
// Known gaps (first version): a <label for=...> beside the box isn't counted, off-screen things (a closed slide-in menu) are
// still measured, and a tap area made bigger with an invisible ::before isn't seen.
// within (optional): a CSS selector; only things inside it are checked (uicheck --within). Missing = the whole page.
export function findSmallTargets(within) {
  const problems = [];
  let root = document;
  if (within) {
    root = document.querySelector(within);
    if (!root) return [`nothing on the page matches --within "${within}"`];
  }
  const things = root.querySelectorAll("button, a[href], [role=button], input, select, textarea");
  for (const thing of things) {
    if (thing.type === "hidden") continue;
    let target = thing;
    if ((thing.type === "checkbox" || thing.type === "radio") && thing.closest("label")) target = thing.closest("label");
    const box = target.getBoundingClientRect();
    if (box.width === 0 || box.height === 0) continue;                  // not shown right now
    if (getComputedStyle(target).visibility === "hidden") continue;
    if (box.width < 44 || box.height < 44) {
      const text = (target.innerText || target.value || target.getAttribute("aria-label") || target.tagName).trim().slice(0, 30);
      problems.push(`${target.tagName.toLowerCase()} "${text}" is ${Math.round(box.width)} × ${Math.round(box.height)}`);
    }
  }
  return problems;
}

// check 2: the page never scrolls sideways (rule 7: only a table may, inside its own box)
export function findSidewaysScroll() {
  // clientWidth is the part you can see. window.innerWidth also counts the vertical scrollbar, so a box set to 100vw
  // (wider than the visible page by exactly the scrollbar) would slip through if we compared with that.
  const extra = document.documentElement.scrollWidth - document.documentElement.clientWidth;
  return extra > 0 ? [`the page is ${extra} px wider than the screen`] : [];
}

// check 3: no emoji used as icons or decoration (rule 11)
export function findEmoji() {
  const problems = [];
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    // ©, ® and ™ count as "pictographic" in Unicode, but they're ordinary text signs, not emoji
    const text = walker.currentNode.textContent.replace(/[©®™]/g, "");
    if (/\p{Extended_Pictographic}/u.test(text)) problems.push(`"${text.trim().slice(0, 40)}"`);
  }
  return problems;
}

// check 4: no spinners, skeletons instead (rule 10)
// One look, 1.5 s after the page opened: a spinner that only shows while loading is gone by then. That's why the plan runs
// uicheck on the /design page, where every loading state is shown all the time.
export function findSpinners() {
  const problems = [];
  for (const element of document.querySelectorAll("*")) {
    const animation = getComputedStyle(element).animationName || "";
    const classes = typeof element.className === "string" ? element.className : "";
    if (animation.includes("spin") || /spinner/i.test(classes)) problems.push(`${element.tagName.toLowerCase()}.${classes.split(" ")[0]}`);
  }
  return problems;
}

// P3-2 Step 6 (B-45): the screen behind the page must be the theme's page colour (--color-bg). In dark mode a white <body>
// behind a dark page leaves light headings on white. To compare, a throwaway box is painted with --color-bg and its colour
// read back, so both colours come out in the same "rgb(...)" form.
export function findWrongPageBackground() {
  const sample = document.createElement("div");
  sample.style.backgroundColor = "var(--color-bg)";
  document.body.appendChild(sample);
  const wanted = getComputedStyle(sample).backgroundColor;
  sample.remove();
  const actual = getComputedStyle(document.body).backgroundColor;
  if (actual === wanted) return [];
  return [`the screen behind the page is ${actual}, but the theme's page colour is ${wanted}`];
}
