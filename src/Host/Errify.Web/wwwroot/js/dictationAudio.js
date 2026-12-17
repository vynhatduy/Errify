window.errifyDictationAudio = {
    setRate: function (element, rate) {
        if (!element) {
            return;
        }
        const safeRate = (rate === 0.5 || rate === 0.75 || rate === 1) ? rate : 1;
        element.defaultPlaybackRate = safeRate;
        element.playbackRate = safeRate;
    },
    play: async function (element, rate) {
        if (!element || element.error || element.networkState === 3) {
            throw new Error("Audio source unavailable");
        }
        this.setRate(element, rate);
        await element.play();
    },
    reloadAndPlay: async function (element, baseUrl, rate) {
        if (!element || !baseUrl) {
            throw new Error("Audio source unavailable");
        }
        const sep = baseUrl.includes("?") ? "&" : "?";
        const freshUrl = `${baseUrl}${sep}retry=${Date.now()}`;
        element.pause();
        element.src = freshUrl;
        element.load();
        this.setRate(element, rate);
        await element.play();
    },
    checkError: function (element) {
        if (!element) {
            return false;
        }
        return Boolean(element.error || element.networkState === 3);
    },
    pause: function (element) {
        if (!element) {
            return;
        }
        element.pause();
    },
    replay: async function (element, rate) {
        if (!element || element.error || element.networkState === 3) {
            throw new Error("Audio source unavailable");
        }
        element.currentTime = 0;
        this.setRate(element, rate);
        await element.play();
    },
    reset: function (element) {
        if (!element) {
            return;
        }
        element.pause();
        element.currentTime = 0;
    }
};
