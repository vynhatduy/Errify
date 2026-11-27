#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$REPO_ROOT"

for arg in "$@"; do
    case "$arg" in
        COMPOSE_FILE=*|ENV_FILE=*|TUNNEL_TIMEOUT_SECONDS=*|FORCE_RESTART_TUNNEL=*|TUNNEL_URL_FILE=*|APPLY_TUNNEL_URL=*)
            key="${arg%%=*}"
            val="${arg#*=}"
            printf -v "$key" '%s' "$val"
            ;;
        *)
            echo "[tunnel ERROR] Unsupported argument '$arg'. Expected KEY=VALUE." >&2
            exit 1
            ;;
    esac
done

COMPOSE_FILE="${COMPOSE_FILE:-docker-compose.prod.yml}"
ENV_FILE="${ENV_FILE:-.env.prod}"
TUNNEL_TIMEOUT_SECONDS="${TUNNEL_TIMEOUT_SECONDS:-60}"
FORCE_RESTART_TUNNEL="${FORCE_RESTART_TUNNEL:-0}"
TUNNEL_URL_FILE="${TUNNEL_URL_FILE:-.tunnel-url}"
APPLY_TUNNEL_URL="${APPLY_TUNNEL_URL:-}"
TUNNEL_CONTAINER_NAME="errify-cloudflared"

log() {
    echo "[tunnel $(date -u +%Y-%m-%dT%H:%M:%SZ)] $*"
}

die() {
    echo "[tunnel ERROR] $*" >&2
    exit 1
}

if [[ ! -f "$COMPOSE_FILE" ]]; then
    die "Compose file '$COMPOSE_FILE' not found."
fi

if [[ ! -f "$ENV_FILE" ]]; then
    die "Environment file '$ENV_FILE' not found. Copy .env.prod.example to $ENV_FILE first."
fi

update_env_file_domains() {
    local env_path="$1"
    local tunnel_host="$2"
    local tunnel_url="$3"

    if command -v python3 >/dev/null 2>&1; then
        python3 - "$env_path" "$tunnel_host" "$tunnel_url" <<'PY'
import os
import sys
from pathlib import Path

env_path = Path(sys.argv[1])
tunnel_host = sys.argv[2]
tunnel_url = sys.argv[3]

updates = {
    "APP_DOMAIN": tunnel_host,
    "API_DOMAIN": tunnel_host,
    "TUNNEL_PUBLIC_URL": tunnel_url,
}

original_mode = env_path.stat().st_mode & 0o777
lines = env_path.read_text(encoding="utf-8").splitlines(keepends=True)
seen = set()
new_lines = []

for line in lines:
    stripped = line.lstrip()
    matched = False
    if stripped and not stripped.startswith("#") and "=" in line:
        key = line.split("=", 1)[0].strip()
        if key in updates:
            line_ending = "\r\n" if line.endswith("\r\n") else ("\n" if line.endswith("\n") else "")
            new_lines.append(f"{key}={updates[key]}{line_ending}")
            seen.add(key)
            matched = True
    if not matched:
        new_lines.append(line)

if new_lines and not new_lines[-1].endswith(("\n", "\r\n")):
    new_lines[-1] = new_lines[-1] + "\n"

for key, val in updates.items():
    if key not in seen:
        new_lines.append(f"{key}={val}\n")

tmp_path = env_path.with_name(f".{env_path.name}.tmp.{os.getpid()}")
tmp_path.write_text("".join(new_lines), encoding="utf-8")
os.chmod(tmp_path, original_mode)
os.replace(tmp_path, env_path)
PY
    else
        local tmp_file
        tmp_file="$(mktemp)"
        ENV_APP_DOMAIN="$tunnel_host" \
        ENV_API_DOMAIN="$tunnel_host" \
        ENV_TUNNEL_PUBLIC_URL="$tunnel_url" \
        awk '
            BEGIN {
                seen_app = 0; seen_api = 0; seen_url = 0;
            }
            /^[[:space:]]*APP_DOMAIN=/ {
                print "APP_DOMAIN=" ENVIRON["ENV_APP_DOMAIN"];
                seen_app = 1; next;
            }
            /^[[:space:]]*API_DOMAIN=/ {
                print "API_DOMAIN=" ENVIRON["ENV_API_DOMAIN"];
                seen_api = 1; next;
            }
            /^[[:space:]]*TUNNEL_PUBLIC_URL=/ {
                print "TUNNEL_PUBLIC_URL=" ENVIRON["ENV_TUNNEL_PUBLIC_URL"];
                seen_url = 1; next;
            }
            { print }
            END {
                if (!seen_app) print "APP_DOMAIN=" ENVIRON["ENV_APP_DOMAIN"];
                if (!seen_api) print "API_DOMAIN=" ENVIRON["ENV_API_DOMAIN"];
                if (!seen_url) print "TUNNEL_PUBLIC_URL=" ENVIRON["ENV_TUNNEL_PUBLIC_URL"];
            }
        ' "$env_path" > "$tmp_file"
        chmod --reference="$env_path" "$tmp_file" 2>/dev/null || chmod 600 "$tmp_file"
        mv "$tmp_file" "$env_path"
    fi
}

if [[ -n "$APPLY_TUNNEL_URL" ]]; then
    if [[ ! "$APPLY_TUNNEL_URL" =~ ^https://[a-zA-Z0-9._-]+$ ]]; then
        die "Invalid APPLY_TUNNEL_URL format: '$APPLY_TUNNEL_URL'."
    fi
    tunnel_url="$APPLY_TUNNEL_URL"
else
    compose_tunnel() {
        docker compose -f "$COMPOSE_FILE" --env-file "$ENV_FILE" --profile tunnel "$@"
    }

    if [[ "$FORCE_RESTART_TUNNEL" == "1" ]]; then
        log "Recreating Cloudflare Tunnel container '$TUNNEL_CONTAINER_NAME' to obtain a fresh URL..."
        compose_tunnel rm -sf cloudflared >/dev/null 2>&1 || true
    fi

    log "Starting Cloudflare Quick Tunnel container '$TUNNEL_CONTAINER_NAME'..."
    compose_tunnel up -d cloudflared

    tunnel_url=""
    deadline=$((SECONDS + TUNNEL_TIMEOUT_SECONDS))
    log "Waiting up to ${TUNNEL_TIMEOUT_SECONDS}s for Cloudflare Tunnel URL..."

    while (( SECONDS < deadline )); do
        status="$(docker inspect -f '{{.State.Status}}' "$TUNNEL_CONTAINER_NAME" 2>/dev/null || echo "missing")"
        if [[ "$status" == "exited" || "$status" == "dead" ]]; then
            docker logs --tail=40 "$TUNNEL_CONTAINER_NAME" >&2 || true
            die "Cloudflare Tunnel container stopped unexpectedly (status: $status)."
        fi

        tunnel_url="$(docker logs "$TUNNEL_CONTAINER_NAME" 2>&1 | grep -Eo 'https://[a-zA-Z0-9-]+\.trycloudflare\.com' | tail -n 1 || true)"
        if [[ -n "$tunnel_url" ]]; then
            break
        fi
        sleep 1
    done

    if [[ -z "$tunnel_url" ]]; then
        docker logs --tail=40 "$TUNNEL_CONTAINER_NAME" >&2 || true
        die "Timed out waiting for Cloudflare Quick Tunnel URL."
    fi
fi

tunnel_host="${tunnel_url#https://}"
log "Cloudflare Tunnel active: $tunnel_url"
update_env_file_domains "$ENV_FILE" "$tunnel_host" "$tunnel_url"
printf '%s\n' "$tunnel_url" > "$TUNNEL_URL_FILE"
log "Updated APP_DOMAIN, API_DOMAIN, and TUNNEL_PUBLIC_URL in $ENV_FILE."
echo "TUNNEL_URL=$tunnel_url"
