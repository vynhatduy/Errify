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
    },
    downloadBase64: function (fileName, base64Data, contentType) {
        try {
            const binaryString = atob(base64Data);
            const len = binaryString.length;
            const bytes = new Uint8Array(len);
            for (let i = 0; i < len; i++) {
                bytes[i] = binaryString.charCodeAt(i);
            }
            const blob = new Blob([bytes], { type: contentType || "application/zip" });
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement("a");
            anchor.href = url;
            anchor.download = fileName || "errify-sample.zip";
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
