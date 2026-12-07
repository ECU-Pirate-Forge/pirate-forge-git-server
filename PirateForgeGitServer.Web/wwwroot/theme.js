// Applies the user's color theme (light, dark, or high-contrast).
//
// The picker offers four choices:
//   - "system" (Match device, the default): follow the operating system's
//     dark-mode and high-contrast settings, and update live when they change.
//   - "light", "dark", "high-contrast": lock to that theme, whatever the
//     device settings are, until the user chooses "Match device" again.
//
// This script is loaded in <head> so the theme is applied before the page is
// drawn (no flash of the wrong colors). Most pages are static server-rendered
// pages, so the picker is driven here in plain JavaScript rather than by
// Blazor. The choice is saved in localStorage for this browser.
(function () {
    "use strict";

    var storageKey = "pirateforge-theme";
    var themes = ["light", "dark", "high-contrast"];
    var systemChoice = "system";

    var contrastQuery = window.matchMedia
        ? window.matchMedia("(prefers-contrast: more)")
        : null;
    var forcedColorsQuery = window.matchMedia
        ? window.matchMedia("(forced-colors: active)")
        : null;
    var darkQuery = window.matchMedia
        ? window.matchMedia("(prefers-color-scheme: dark)")
        : null;

    // The user's choice: "system" or one of the themes.
    function readChoice() {
        try {
            var saved = window.localStorage.getItem(storageKey);
            return themes.indexOf(saved) >= 0 ? saved : systemChoice;
        } catch (error) {
            return systemChoice;
        }
    }

    function saveChoice(choice) {
        try {
            window.localStorage.setItem(storageKey, choice);
        } catch (error) {
            // Storage can be unavailable (for example in some private modes).
            // The theme still applies for the current page.
        }
    }

    function deviceTheme() {
        if ((contrastQuery && contrastQuery.matches)
            || (forcedColorsQuery && forcedColorsQuery.matches)) {
            return "high-contrast";
        }

        if (darkQuery && darkQuery.matches) {
            return "dark";
        }

        return "light";
    }

    // The theme to show for a choice.
    function resolveTheme(choice) {
        return choice === systemChoice ? deviceTheme() : choice;
    }

    function syncPickers(choice) {
        var pickers = document.querySelectorAll("select[data-theme-picker]");
        for (var index = 0; index < pickers.length; index++) {
            if (pickers[index].value !== choice) {
                pickers[index].value = choice;
            }
        }
    }

    function applyChoice(choice) {
        var theme = resolveTheme(choice);
        var root = document.documentElement;
        if (root.getAttribute("data-theme") !== theme) {
            root.setAttribute("data-theme", theme);
        }

        syncPickers(choice);
    }

    function syncWithSavedChoice() {
        applyChoice(readChoice());
    }

    // Apply immediately, before the page body is drawn.
    syncWithSavedChoice();

    // One delegated listener works for every page, including pages swapped in
    // by Blazor enhanced navigation.
    document.addEventListener("change", function (event) {
        var target = event.target;
        if (!target
            || target.tagName !== "SELECT"
            || !target.hasAttribute("data-theme-picker")) {
            return;
        }

        var choice = target.value;
        if (choice !== systemChoice && themes.indexOf(choice) < 0) {
            return;
        }

        saveChoice(choice);
        applyChoice(choice);
    });

    // While on "Match device", follow device setting changes live.
    function onDeviceSettingChanged() {
        if (readChoice() === systemChoice) {
            applyChoice(systemChoice);
        }
    }

    [contrastQuery, forcedColorsQuery, darkQuery].forEach(function (query) {
        if (!query) {
            return;
        }

        if (typeof query.addEventListener === "function") {
            query.addEventListener("change", onDeviceSettingChanged);
        } else if (typeof query.addListener === "function") {
            query.addListener(onDeviceSettingChanged);
        }
    });

    document.addEventListener("DOMContentLoaded", function () {
        syncWithSavedChoice();

        if (window.Blazor && typeof window.Blazor.addEventListener === "function") {
            window.Blazor.addEventListener("enhancedload", syncWithSavedChoice);
        }
    });

    // If page updates ever remove or change the theme attribute, put it back.
    if (window.MutationObserver) {
        new MutationObserver(function () {
            var wanted = resolveTheme(readChoice());
            if (document.documentElement.getAttribute("data-theme") !== wanted) {
                applyChoice(readChoice());
            }
        }).observe(document.documentElement, {
            attributes: true,
            attributeFilter: ["data-theme"],
        });
    }
})();
