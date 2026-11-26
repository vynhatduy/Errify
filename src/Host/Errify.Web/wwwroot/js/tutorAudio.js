window.errifyAudio = {
    play: async function (element) {
        if (!element) {
            return;
        }
        element.currentTime = 0;
        await element.play();
    },
    stop: function (element) {
        if (!element) {
            return;
        }
        element.pause();
        element.currentTime = 0;
    }
};
