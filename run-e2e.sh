#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

API_HEALTH_URL="${ERRIFY_API_URL:-http://localhost:5000}/health"
WEB_HOME_URL="${ERRIFY_WEB_URL:-http://localhost:5001}/"
KEEP_CONTAINERS="${KEEP_CONTAINERS:-0}"
TIMEOUT_SECONDS="${E2E_STARTUP_TIMEOUT_SECONDS:-180}"

cleanup() {
    if [[ "$KEEP_CONTAINERS" != "1" ]]; then
        echo "[run-e2e] Tearing down Docker Compose stack..."
        docker compose down --remove-orphans || true
    fi
}
trap cleanup EXIT

wait_for_http_200() {
    local url="$1"
    local name="$2"
    local deadline=$((SECONDS + TIMEOUT_SECONDS))

    echo "[run-e2e] Waiting for $name at $url (timeout ${TIMEOUT_SECONDS}s)..."
    while (( SECONDS < deadline )); do
        local status_code
        status_code="$(curl -s -o /dev/null -w "%{http_code}" "$url" || true)"
        if [[ "$status_code" == "200" ]]; then
            echo "[run-e2e] $name is healthy (HTTP 200)."
            return 0
        fi
        sleep 2
    done

    echo "[run-e2e] ERROR: Timed out waiting for $name at $url." >&2
    docker compose logs --tail=80 || true
    return 1
}

echo "[run-e2e] Spinning up Postgres, Redis, Backend API, and Blazor Frontend..."
docker compose up -d --build

wait_for_http_200 "$API_HEALTH_URL" "Errify API"
wait_for_http_200 "$WEB_HOME_URL" "Errify Web"

echo "[run-e2e] Building E2E test project..."
dotnet build tests/Errify.Tests.E2E/Errify.Tests.E2E.csproj -c Release

PLAYWRIGHT_SCRIPT="tests/Errify.Tests.E2E/bin/Release/net8.0/playwright.sh"
if [[ -f "$PLAYWRIGHT_SCRIPT" ]]; then
    echo "[run-e2e] Ensuring Playwright Chromium browser is installed..."
    bash "$PLAYWRIGHT_SCRIPT" install chromium
fi

echo "[run-e2e] Running Playwright E2E test suite..."
dotnet test tests/Errify.Tests.E2E/Errify.Tests.E2E.csproj -c Release --no-build --blame-hang-timeout 120s --logger "console;verbosity=normal"
