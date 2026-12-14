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
