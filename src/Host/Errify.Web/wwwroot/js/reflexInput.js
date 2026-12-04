window.errifyReflex = {
    getValue: function (element) {
        if (!element) {
            return "";
        }
        return typeof element.value === "string" ? element.value : "";
    },
    clearAndFocus: function (element) {
        if (!element) {
            return;
        }
        element.value = "";
        if (typeof element.focus === "function") {
            element.focus();
        }
    }
};
