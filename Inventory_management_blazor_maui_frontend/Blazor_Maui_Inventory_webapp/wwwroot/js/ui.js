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
