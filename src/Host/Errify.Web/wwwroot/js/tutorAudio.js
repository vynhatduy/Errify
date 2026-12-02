window.errifyAudio = {
    play: async function (element, url) {
        if (!element) {
            return;
        }

        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }

        if (url && element.getAttribute("src") !== url) {
            element.src = url;
            element.load();
        }

        if (element.readyState >= 1) {
            try {
                element.currentTime = 0;
            } catch (_) {
                // Ignore seek errors before media metadata is ready.
            }
        }

        await element.play();
    },
    playDataUrl: async function (element, dataUrl) {
        if (!element || !dataUrl) {
            return;
        }

        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }

        element.pause();
        element.src = dataUrl;
        element.load();
        await element.play();
    },
    speakFallback: function (text, lang) {
        if (!text || typeof window.speechSynthesis === "undefined" || typeof SpeechSynthesisUtterance === "undefined") {
            return false;
        }

        try {
            window.speechSynthesis.cancel();
            const utterance = new SpeechSynthesisUtterance(text);
            utterance.lang = lang || "en-US";
            utterance.rate = 0.95;
            window.speechSynthesis.speak(utterance);
            return true;
        } catch (_) {
            return false;
        }
    },
    stop: function (element) {
        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }

        if (!element) {
            return;
        }

        element.pause();
        if (element.readyState >= 1) {
            try {
                element.currentTime = 0;
            } catch (_) {
                // Ignore seek errors when element has no loaded source.
            }
        }
    }
};
