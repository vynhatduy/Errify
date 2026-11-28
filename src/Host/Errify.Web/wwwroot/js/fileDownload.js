window.errifyFile = {
    downloadText: function (fileName, content, contentType) {
        try {
            const blob = new Blob([content], { type: contentType || "application/json;charset=utf-8" });
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement("a");
            anchor.href = url;
            anchor.download = fileName || "errify-export.json";
            document.body.appendChild(anchor);
            anchor.click();
            document.body.removeChild(anchor);
            setTimeout(function () {
                URL.revokeObjectURL(url);
            }, 1000);
            return true;
        } catch (err) {
            return false;
        }
    }
};
