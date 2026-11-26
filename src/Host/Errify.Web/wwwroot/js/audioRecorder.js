window.errifyRecorder = (function () {
    const sessions = new Map();

    function cleanupSession(recorderId) {
        const session = sessions.get(recorderId);
        if (!session) {
            return;
        }

        try {
            if (session.recorder && session.recorder.state !== "inactive") {
                session.recorder.stop();
            }
        } catch {
            // Ignore errors while tearing down an already inactive recorder.
        }

        if (session.stream) {
            session.stream.getTracks().forEach(track => {
                try {
                    track.stop();
                } catch {
                    // Ignore track stop errors during disposal.
                }
            });
        }

        if (session.chunks) {
            session.chunks.length = 0;
        }

        sessions.delete(recorderId);
    }

    return {
        isSupported: function () {
            return !!(window.MediaRecorder && navigator.mediaDevices && navigator.mediaDevices.getUserMedia);
        },

        start: async function (recorderId) {
            cleanupSession(recorderId);

            if (!this.isSupported()) {
                throw new Error("UnsupportedBrowser: MediaRecorder is not available.");
            }

            const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
            const preferredMime = MediaRecorder.isTypeSupported("audio/webm;codecs=opus")
                ? "audio/webm;codecs=opus"
                : (MediaRecorder.isTypeSupported("audio/webm") ? "audio/webm" : "");

            const recorder = preferredMime
                ? new MediaRecorder(stream, { mimeType: preferredMime })
                : new MediaRecorder(stream);

            const chunks = [];
            recorder.ondataavailable = (event) => {
                if (event.data && event.data.size > 0) {
                    chunks.push(event.data);
                }
            };

            sessions.set(recorderId, { recorder, stream, chunks });
            recorder.start(50);
            return true;
        },

        hasAnyChunks: function () {
            for (const session of sessions.values()) {
                if (session.chunks && session.chunks.length > 0) {
                    return true;
                }
            }
            return false;
        },

        stop: function (recorderId) {
            const session = sessions.get(recorderId);
            if (!session) {
                return null;
            }

            return new Promise((resolve) => {
                const { recorder, chunks } = session;

                const finalize = async () => {
                    const mimeType = recorder.mimeType || "audio/webm";
                    const blob = new Blob(chunks, { type: mimeType });
                    const buffer = await blob.arrayBuffer();
                    const data = new Uint8Array(buffer);
                    const extension = mimeType.includes("ogg")
                        ? "ogg"
                        : (mimeType.includes("mp4") || mimeType.includes("m4a") ? "m4a" : "webm");

                    cleanupSession(recorderId);
                    resolve({
                        data: data,
                        mimeType: mimeType,
                        fileName: `recording.${extension}`
                    });
                };

                if (recorder.state === "inactive") {
                    finalize();
                    return;
                }

                recorder.onstop = () => {
                    finalize();
                };
                recorder.stop();
            });
        },

        dispose: function (recorderId) {
            cleanupSession(recorderId);
        }
    };
})();
