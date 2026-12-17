(function () {
    const blobUrlMap = new WeakMap();
    const fetchControllerMap = new WeakMap();
    const fetchedUrlCache = new Map();
    const MAX_CACHE_ENTRIES = 24;

    function getCachedBlobUrl(url) {
        if (!fetchedUrlCache.has(url)) {
            return null;
        }
        const value = fetchedUrlCache.get(url);
        // Refresh LRU order
        fetchedUrlCache.delete(url);
        fetchedUrlCache.set(url, value);
        return value;
    }

    function setCachedBlobUrl(url, blobUrl) {
        if (fetchedUrlCache.has(url)) {
            return;
        }
        if (fetchedUrlCache.size >= MAX_CACHE_ENTRIES) {
            const oldestKey = fetchedUrlCache.keys().next().value;
            const oldestUrl = fetchedUrlCache.get(oldestKey);
            fetchedUrlCache.delete(oldestKey);
            if (oldestUrl) {
                URL.revokeObjectURL(oldestUrl);
            }
        }
        fetchedUrlCache.set(url, blobUrl);
    }

    function abortPendingFetch(element) {
        if (!element) {
            return;
        }
        const existing = fetchControllerMap.get(element);
        if (existing) {
            existing.abort();
            fetchControllerMap.delete(element);
        }
    }

    function pauseOtherAudioElements(currentElement) {
        try {
            const audios = document.querySelectorAll("audio");
            for (const audio of audios) {
                if (audio !== currentElement && !audio.paused) {
                    audio.pause();
                }
            }
        } catch (_) {
            // Ignore DOM query errors.
        }
    }

    function sanitizeSpeechText(text) {
        if (!text) {
            return "";
        }

        return String(text)
            .replace(/[\[\(]\s*_{2,}\s*[\]\)]|_{2,}/g, " ")
            .replace(/\s{2,}/g, " ")
            .replace(/\s+([,.;:!?])/g, "$1")
            .trim();
    }

    function revokeBlobUrl(element) {
        if (!element) {
            return;
        }

        const previousUrl = blobUrlMap.get(element);
        if (previousUrl) {
            URL.revokeObjectURL(previousUrl);
            blobUrlMap.delete(element);
        }
    }

    function base64ToBlobUrl(base64, contentType) {
        const binaryString = window.atob(base64);
        const length = binaryString.length;
        const bytes = new Uint8Array(length);
        for (let i = 0; i < length; i++) {
            bytes[i] = binaryString.charCodeAt(i);
        }

        const blob = new Blob([bytes], { type: contentType || "audio/mpeg" });
        return URL.createObjectURL(blob);
    }

    function mapPlaybackError(err, fallbackMessage) {
        const errorName = err && err.name ? String(err.name) : "";
        if (errorName === "NotAllowedError") {
            return {
                ok: false,
                reason: "autoplay-blocked",
                message: "Trình duyệt chặn tự động phát âm thanh. Hãy bấm trực tiếp nút Play trên thanh phát hoặc nút Phát lại."
            };
        }

        const detail = err && err.message ? String(err.message) : fallbackMessage;
        return {
            ok: false,
            reason: "playback-failed",
            message: detail
        };
    }

    window.errifyAudio = {
        play: async function (element, url) {
            if (!element) {
                return;
            }

            abortPendingFetch(element);
            pauseOtherAudioElements(element);

            if (window.speechSynthesis) {
                window.speechSynthesis.cancel();
            }

            if (!url) {
                await element.play();
                return;
            }

            let blobUrl = getCachedBlobUrl(url);
            if (!blobUrl) {
                const controller = new AbortController();
                fetchControllerMap.set(element, controller);

                let response;
                try {
                    response = await fetch(url, {
                        method: "GET",
                        credentials: "same-origin",
                        signal: controller.signal
                    });
                } finally {
                    if (fetchControllerMap.get(element) === controller) {
                        fetchControllerMap.delete(element);
                    }
                }

                if (!response.ok) {
                    throw new Error(`HTTP ${response.status}: Không thể tải âm thanh từ máy chủ.`);
                }

                const blob = await response.blob();
                if (!blob || blob.size === 0) {
                    throw new Error("Tệp âm thanh trả về bị trống.");
                }

                blobUrl = URL.createObjectURL(blob);
                setCachedBlobUrl(url, blobUrl);
            }

            if (element.src !== blobUrl || element.error !== null || element.readyState === 0) {
                element.pause();
                element.src = blobUrl;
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
        loadBase64: async function (element, base64, contentType, autoPlay) {
            if (!element || !base64) {
                return {
                    ok: false,
                    reason: "invalid-input",
                    message: "Không có dữ liệu âm thanh để phát."
                };
            }

            if (window.speechSynthesis) {
                window.speechSynthesis.cancel();
            }

            try {
                element.pause();
                revokeBlobUrl(element);

                const blobUrl = base64ToBlobUrl(base64, contentType);
                blobUrlMap.set(element, blobUrl);
                element.src = blobUrl;
                element.load();

                if (autoPlay === false) {
                    return { ok: true, reason: null, message: null };
                }

                await element.play();
                return { ok: true, reason: null, message: null };
            } catch (err) {
                return mapPlaybackError(err, "Trình duyệt không thể giải mã hoặc phát tệp âm thanh này.");
            }
        },
        replay: async function (element) {
            if (!element) {
                return {
                    ok: false,
                    reason: "invalid-input",
                    message: "Không tìm thấy trình phát âm thanh."
                };
            }

            if (window.speechSynthesis) {
                window.speechSynthesis.cancel();
            }

            try {
                if (element.readyState >= 1) {
                    try {
                        element.currentTime = 0;
                    } catch (_) {
                        // Ignore seek errors before media metadata is ready.
                    }
                }

                await element.play();
                return { ok: true, reason: null, message: null };
            } catch (err) {
                return mapPlaybackError(err, "Không thể phát lại âm thanh.");
            }
        },
        playDataUrl: async function (element, dataUrl) {
            if (!element || !dataUrl) {
                return;
            }

            const match = /^data:([^;,]+);base64,(.+)$/i.exec(String(dataUrl));
            if (match) {
                const result = await this.loadBase64(element, match[2], match[1], true);
                if (!result.ok && result.reason !== "autoplay-blocked") {
                    throw new Error(result.message || "Không thể phát âm thanh.");
                }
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
        speakFallback: async function (text, lang) {
            const cleanedText = sanitizeSpeechText(text);
            if (!cleanedText || typeof window.speechSynthesis === "undefined" || typeof SpeechSynthesisUtterance === "undefined") {
                return false;
            }

            try {
                window.speechSynthesis.cancel();
                // Chromium can drop an utterance queued synchronously right after cancel().
                await new Promise(resolve => setTimeout(resolve, 40));

                const utterance = new SpeechSynthesisUtterance(cleanedText);
                utterance.lang = lang || "en-US";
                utterance.rate = 0.95;

                const voices = window.speechSynthesis.getVoices ? window.speechSynthesis.getVoices() : [];
                const targetPrefix = (lang || "en-US").split("-")[0].toLowerCase();
                const matchedVoice = voices.find(v => v.lang && v.lang.toLowerCase().startsWith(targetPrefix));
                if (matchedVoice) {
                    utterance.voice = matchedVoice;
                }

                window.speechSynthesis.resume();
                window.speechSynthesis.speak(utterance);
                return true;
            } catch (_) {
                return false;
            }
        },
        stop: function (element) {
            abortPendingFetch(element);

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
        },
        release: function (element) {
            this.stop(element);
            if (element) {
                revokeBlobUrl(element);
                element.removeAttribute("src");
                element.load();
            }
        }
    };
})();
