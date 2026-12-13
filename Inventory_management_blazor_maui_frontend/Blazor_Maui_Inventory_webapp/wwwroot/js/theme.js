// Phase 2 (Task 6): puts the profile's theme on the page.
//
// C# (ThemeService) works out the colours (ThemePalette.Build, once for light and once for dark) and calls
//     appTheme.apply(lightColours, darkColours, mode, reduceMotion)
// with two plain objects like { "color-bg": "#FFFAF7", ... }, the mode ("system", "light" or "dark") and true / false.
// This file then:
//   1. picks light or dark ("system" = whatever the phone / computer is set to, and it keeps following it if that changes);
//   2. writes the 31 colours onto <html> as CSS variables (they win over the starting values in css/tokens.css);
//   3. sets <html data-mode="light|dark"> and <html data-reduce-motion="true|false"> (tokens.css reads both);
//   4. when the colours change on screen, cross-fades the old look into the new one (the View Transitions API, plan P2-D9).
//      No fade the first time (nothing to fade from) or with reduce motion on.
window.appTheme = (function () {
    // What the last apply() was asked for, so a change of the computer's own light / dark setting can re-apply it
    var last = null;
    var systemDark = window.matchMedia("(prefers-color-scheme: dark)");
    var systemReduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    function pickDark(mode) {
        if (mode === "dark") return true;
        if (mode === "light") return false;
        return systemDark.matches;   // "system" (and anything unknown, the same as a new profile)
    }

    // The actual change, with no animation
    function writeToPage(colours, dark, reduceMotion) {
        var html = document.documentElement;
        for (var name in colours) {
            html.style.setProperty("--" + name, colours[name]);
        }
        html.setAttribute("data-mode", dark ? "dark" : "light");
        html.setAttribute("data-reduce-motion", reduceMotion ? "true" : "false");
    }

    function apply(lightColours, darkColours, mode, reduceMotion) {
        var firstTime = last === null;
        var wasDark = firstTime ? null : document.documentElement.getAttribute("data-mode") === "dark";
        var wasColours = firstTime ? null : (wasDark ? last.darkColours : last.lightColours);

        last = { lightColours: lightColours, darkColours: darkColours, mode: mode, reduceMotion: reduceMotion };
        var dark = pickDark(mode);
        var colours = dark ? darkColours : lightColours;

        // Fade only when something you can SEE changes: light <-> dark, or a different brand colour
        var looksDifferent = !firstTime && (dark !== wasDark || colours["color-accent"] !== wasColours["color-accent"]);
        var canFade = typeof document.startViewTransition === "function";
        var motionOff = reduceMotion || systemReduceMotion.matches;

        if (looksDifferent && canFade && !motionOff) {
            document.startViewTransition(function () {
                writeToPage(colours, dark, reduceMotion);
            });
        } else {
            writeToPage(colours, dark, reduceMotion);
        }
    }

    // The computer / phone switched light <-> dark: only matters while the profile says "system"
    systemDark.addEventListener("change", function () {
        if (last !== null && last.mode === "system") {
            apply(last.lightColours, last.darkColours, last.mode, last.reduceMotion);
        }
    });

    return { apply: apply };
})();
