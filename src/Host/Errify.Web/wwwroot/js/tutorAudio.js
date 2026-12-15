window.errifyAudio = {
    play: async function (element, url) {
        if (!element) {
            return;
        }

        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }

        const currentSrc = element.getAttribute("src") || "";
        const needsReload = Boolean(url) && (
            currentSrc !== url ||
            element.error !== null ||
            element.networkState === HTMLMediaElement.NETWORK_NO_SOURCE ||
            element.readyState === 0
        );

        if (needsReload) {
            element.pause();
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
    probeAudioUrl: async function (url) {
        if (!url) {
            return null;
        }

        try {
            const response = await fetch(url, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store"
            });

            if (response.ok) {
                const contentType = response.headers.get("content-type") || "audio";
                return `Trình duyệt không thể phát luồng âm thanh (HTTP ${response.status}, ${contentType}).`;
            }

            let detail = "";
            const contentType = response.headers.get("content-type") || "";
            if (contentType.includes("json")) {
                try {
                    const data = await response.json();
                    detail = data.detail || data.title || data.message || "";
                } catch (_) {
                    // Ignore malformed JSON body.
                }
            } else {
                try {
                    detail = (await response.text()).trim().slice(0, 180);
                } catch (_) {
                    // Ignore unreadable response text.
                }
            }

            return detail
                ? `HTTP ${response.status}: ${detail}`
                : `HTTP ${response.status}: Không thể tải âm thanh từ máy chủ.`;
        } catch (_) {
            return null;
        }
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
