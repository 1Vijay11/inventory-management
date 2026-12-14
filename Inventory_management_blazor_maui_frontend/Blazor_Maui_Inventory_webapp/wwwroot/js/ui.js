// Phase 2 (Task 10): small helpers the shared components (Components/UI) need and Blazor can't do by itself.
window.appUi = {
    // Scroll the page just enough that the whole element is on screen (a dropdown panel opening near the bottom).
    // "nearest" = don't move at all if it already fits. No smooth scroll: the panel is already growing, one motion is enough.
    showWhole: function (element) {
        if (element && element.scrollIntoView) {
            element.scrollIntoView({ block: "nearest", inline: "nearest" });
        }
    }
};

// Phase 2 (Task 11): a sheet or dialog keeps the keyboard inside it while it's open, and gives the focus back after.
// keepFocusInside: remember where the focus was, focus the first button inside, and make Tab / Shift+Tab go round
// inside the panel instead of leaving it. letFocusGo: stop that, and put the focus back where it was.
window.appUi.focusablesIn = function (panel) {
    var all = panel.querySelectorAll('button, [href], input, select, textarea, [tabindex]:not([tabindex="-1"])');
    var usable = [];
    for (var i = 0; i < all.length; i++) {
        if (!all[i].disabled && all[i].offsetParent !== null) {
            usable.push(all[i]);
        }
    }
    return usable;
};

window.appUi.keepFocusInside = function (panel) {
    if (!panel) return;
    panel.appUiReturnTo = document.activeElement;
    panel.appUiOnKey = function (e) {
        if (e.key !== "Tab") return;
        var items = window.appUi.focusablesIn(panel);
        if (items.length === 0) {
            e.preventDefault();
            return;
        }
        var first = items[0];
        var last = items[items.length - 1];
        if (e.shiftKey && (document.activeElement === first || document.activeElement === panel)) {
            e.preventDefault();
            last.focus();
        } else if (!e.shiftKey && document.activeElement === last) {
            e.preventDefault();
            first.focus();
        }
    };
    panel.addEventListener("keydown", panel.appUiOnKey);
    document.documentElement.classList.add("ui-has-sheet");   // toasts move up so they don't cover the sheet's buttons
    var items = window.appUi.focusablesIn(panel);
    if (items.length > 0) {
        items[0].focus();
    } else {
        panel.focus();
    }
};

window.appUi.letFocusGo = function (panel) {
    // first, even if the panel is already gone (its page closed): toasts go back down
    document.documentElement.classList.remove("ui-has-sheet");
    if (!panel) return;
    if (panel.appUiOnKey) {
        panel.removeEventListener("keydown", panel.appUiOnKey);
        panel.appUiOnKey = null;
    }
    var back = panel.appUiReturnTo;
    panel.appUiReturnTo = null;
    if (back && back.focus && document.contains(back)) {
        back.focus();
    }
};

// Phase 2 (Task 13): elastic scrolling for Windows (DS-12). iPhones bounce and Android phones stretch by themselves; Windows
// stops dead. Here: scrolling on past the top (or the bottom) pulls the page a little (at most 24 px, harder the further it
// goes), and when the wheel stops it springs back. Not with reduce motion (the app's switch or the computer's), not while a
// sheet or the phone menu is open, and not when the wheel is over something that scrolls by itself (a table, a list) or
// floats above the page (a dialog, a menu's tap-catcher: those would move with the page).
// Called by MainLayout on Windows; only the first call does anything (MainLayout is made again after each sign-in).
window.appUi.startElasticScroll = function () {
    if (window.appUi.elasticOn) return;
    window.appUi.elasticOn = true;

    var pull = 0;            // how far the page is pulled now (px; + = down, at the top)
    var springTimer = null;

    function pageBox() {
        return document.querySelector(".app-page");
    }

    function springBack() {
        var page = pageBox();
        pull = 0;
        if (!page) return;
        page.style.transition = "transform var(--dur-page) var(--ease-spring)";
        page.style.transform = "";
    }

    // true = leave the page still: the wheel is over something that scrolls by itself, or that floats above the page
    function scrollsByItself(element) {
        while (element && element !== document.body) {
            var look = getComputedStyle(element);
            if (look.position === "fixed") return true;
            var canScroll = (look.overflowY === "auto" || look.overflowY === "scroll") && element.scrollHeight > element.clientHeight;
            if (canScroll) return true;
            element = element.parentElement;
        }
        return false;
    }

    window.addEventListener("wheel", function (e) {
        // the cheap checks first: this runs on every wheel turn
        if (e.deltaY === 0 || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;   // sideways (a table on a touchpad)
        var html = document.documentElement;
        var atTop = window.scrollY <= 0;
        var atBottom = window.innerHeight + window.scrollY >= html.scrollHeight - 1;
        var goingUp = e.deltaY < 0;
        if (!(atTop && goingUp) && !(atBottom && !goingUp)) return;

        if (html.getAttribute("data-reduce-motion") === "true") return;
        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
        if (html.classList.contains("ui-has-sheet")) return;
        if (scrollsByItself(e.target)) return;

        var page = pageBox();
        if (!page) return;
        // each step pulls less the further it already is (like a rubber band), never past 24 px
        var room = 24 - Math.abs(pull);
        var step = Math.min(Math.abs(e.deltaY) * 0.12, room * 0.5);
        if (goingUp) pull = pull + step;
        else pull = pull - step;
        page.style.transition = "none";
        page.style.transform = "translateY(" + pull + "px)";

        clearTimeout(springTimer);
        springTimer = setTimeout(springBack, 120);   // the wheel stopped: let go
    }, { passive: true });
};
