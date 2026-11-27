window.errifyAuth = (() => {
    async function postJson(url, payload) {
        const response = await fetch(url, {
            method: "POST",
            credentials: "same-origin",
            headers: {
                "Content-Type": "application/json"
            },
            body: payload ? JSON.stringify(payload) : null
        });

        const rawText = await response.text();
        let data = null;
        if (rawText) {
            try {
                data = JSON.parse(rawText);
            } catch {
                data = null;
            }
        }

        if (response.ok) {
            return {
                ok: true,
                statusCode: response.status,
                user: data,
                problem: null
            };
        }

        return {
            ok: false,
            statusCode: response.status,
            user: null,
            problem: data ?? {
                title: `Lỗi HTTP ${response.status}`,
                status: response.status,
                detail: rawText || "Yêu cầu xác thực thất bại."
            }
        };
    }

    return {
        login(email, password) {
            return postJson("/bff/auth/login", { email, password });
        },
        refresh() {
            return postJson("/bff/auth/refresh", null);
        },
        logout() {
            return postJson("/bff/auth/logout", null);
        }
    };
})();
