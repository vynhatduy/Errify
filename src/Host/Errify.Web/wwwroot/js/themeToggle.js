(function () {
    const STORAGE_KEY = "errify-theme";

    function getStoredTheme() {
        try {
            const value = window.localStorage.getItem(STORAGE_KEY);
            return value === "dark" || value === "light" ? value : null;
        } catch {
            return null;
        }
    }

    function applyTheme(theme) {
        const normalized = theme === "dark" ? "dark" : "light";
        document.documentElement.setAttribute("data-theme", normalized);
        try {
            window.localStorage.setItem(STORAGE_KEY, normalized);
        } catch {
            // Ignore storage errors in private browsing modes.
        }
        return normalized;
    }

    window.errifyTheme = {
        get: function () {
            const current = document.documentElement.getAttribute("data-theme");
            if (current === "dark" || current === "light") {
                return current;
            }
            return getStoredTheme() || "light";
        },
        set: function (theme) {
            return applyTheme(theme);
        },
        toggle: function () {
            const next = window.errifyTheme.get() === "dark" ? "light" : "dark";
            return applyTheme(next);
        }
    };
})();
