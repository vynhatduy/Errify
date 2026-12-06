#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

for arg in "$@"; do
    case "$arg" in
        BUILD_IMAGES=*|PULL_IMAGES=*|BACKUP_BEFORE_MIGRATE=*|RUN_MIGRATIONS=*|ERRIFY_IMAGE_TAG=*|ERRIFY_API_IMAGE=*|ERRIFY_WEB_IMAGE=*|COMPOSE_FILE=*|ENV_FILE=*|DEPLOY_HEALTH_TIMEOUT_SECONDS=*|VERIFY_PUBLIC_HEALTH=*|PUBLIC_HEALTH_TIMEOUT_SECONDS=*)
            key="${arg%%=*}"
            val="${arg#*=}"
            printf -v "$key" '%s' "$val"
            export "$key"
            ;;
        *)
            echo "[deploy ERROR] Unsupported argument '$arg'. Expected KEY=VALUE." >&2
            exit 1
            ;;
    esac
done

COMPOSE_FILE="${COMPOSE_FILE:-docker-compose.prod.yml}"
ENV_FILE="${ENV_FILE:-.env.prod}"
PULL_IMAGES="${PULL_IMAGES:-1}"
BUILD_IMAGES="${BUILD_IMAGES:-0}"
BACKUP_BEFORE_MIGRATE="${BACKUP_BEFORE_MIGRATE:-1}"
RUN_MIGRATIONS="${RUN_MIGRATIONS:-1}"
HEALTH_TIMEOUT_SECONDS="${DEPLOY_HEALTH_TIMEOUT_SECONDS:-180}"
VERIFY_PUBLIC_HEALTH="${VERIFY_PUBLIC_HEALTH:-1}"
PUBLIC_HEALTH_TIMEOUT_SECONDS="${PUBLIC_HEALTH_TIMEOUT_SECONDS:-90}"

OVERRIDE_IMAGE_TAG="${ERRIFY_IMAGE_TAG:-}"
OVERRIDE_API_IMAGE="${ERRIFY_API_IMAGE:-}"
OVERRIDE_WEB_IMAGE="${ERRIFY_WEB_IMAGE:-}"

log() {
    echo "[deploy $(date -u +%Y-%m-%dT%H:%M:%SZ)] $*"
}

die() {
    echo "[deploy ERROR] $*" >&2
    exit 1
}

apply_image_tag() {
    local image_ref="$1"
    local new_tag="$2"
    local last_segment="${image_ref##*/}"
    if [[ "$last_segment" == *:* ]]; then
        printf '%s:%s' "${image_ref%:*}" "$new_tag"
    else
        printf '%s:%s' "$image_ref" "$new_tag"
    fi
}

if [[ ! -f "$COMPOSE_FILE" ]]; then
    die "Compose file '$COMPOSE_FILE' not found."
fi

if [[ ! -f "$ENV_FILE" ]]; then
    die "Environment file '$ENV_FILE' not found. Copy .env.prod.example to $ENV_FILE first."
fi

while IFS= read -r raw_line || [[ -n "$raw_line" ]]; do
    line="${raw_line%$'\r'}"
    [[ -z "$line" || "$line" =~ ^[[:space:]]*# ]] && continue
    if [[ "$line" =~ ^[[:space:]]*(export[[:space:]]+)?([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
        env_key="${BASH_REMATCH[2]}"
        env_val="${BASH_REMATCH[3]}"
        if [[ "$env_val" =~ ^\"(.*)\"$ || "$env_val" =~ ^\'(.*)\'$ ]]; then
            env_val="${BASH_REMATCH[1]}"
        fi
        export "$env_key=$env_val"
    fi
done < "$ENV_FILE"

ERRIFY_API_IMAGE="${ERRIFY_API_IMAGE:-ghcr.io/vynhatduy/errify-api:latest}"
ERRIFY_WEB_IMAGE="${ERRIFY_WEB_IMAGE:-ghcr.io/vynhatduy/errify-web:latest}"

if [[ -n "$OVERRIDE_API_IMAGE" ]]; then
    ERRIFY_API_IMAGE="$OVERRIDE_API_IMAGE"
elif [[ -n "$OVERRIDE_IMAGE_TAG" ]]; then
    ERRIFY_API_IMAGE="$(apply_image_tag "$ERRIFY_API_IMAGE" "$OVERRIDE_IMAGE_TAG")"
fi

if [[ -n "$OVERRIDE_WEB_IMAGE" ]]; then
    ERRIFY_WEB_IMAGE="$OVERRIDE_WEB_IMAGE"
elif [[ -n "$OVERRIDE_IMAGE_TAG" ]]; then
    ERRIFY_WEB_IMAGE="$(apply_image_tag "$ERRIFY_WEB_IMAGE" "$OVERRIDE_IMAGE_TAG")"
fi

if [[ -n "$OVERRIDE_IMAGE_TAG" ]]; then
    ERRIFY_IMAGE_TAG="$OVERRIDE_IMAGE_TAG"
else
    ERRIFY_IMAGE_TAG="${ERRIFY_IMAGE_TAG:-}"
fi

export ERRIFY_API_IMAGE ERRIFY_WEB_IMAGE ERRIFY_IMAGE_TAG

required_vars=(
    ACME_EMAIL
    APP_DOMAIN
    API_DOMAIN
    SEQ_DOMAIN
    PROMETHEUS_DOMAIN
    CLOUDFLARE_TUNNEL_TOKEN
    POSTGRES_PASSWORD
    REDIS_PASSWORD
    JWT_SIGNING_KEY
    MONITORING_BASIC_AUTH
)

for var_name in "${required_vars[@]}"; do
    if [[ -z "${!var_name:-}" ]]; then
        die "Required environment variable '$var_name' is empty in $ENV_FILE."
    fi
done

if (( ${#JWT_SIGNING_KEY} < 32 )); then
    die "JWT_SIGNING_KEY must be at least 32 characters/bytes for Production."
fi

compose() {
    docker compose -f "$COMPOSE_FILE" --env-file "$ENV_FILE" "$@"
}

wait_for_service_healthy() {
    local container_name="$1"
    local deadline=$((SECONDS + HEALTH_TIMEOUT_SECONDS))

    log "Waiting for container '$container_name' to become healthy (timeout ${HEALTH_TIMEOUT_SECONDS}s)..."
    while (( SECONDS < deadline )); do
        local status
        status="$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}' "$container_name" 2>/dev/null || echo "missing")"
        if [[ "$status" == "healthy" ]]; then
            log "Container '$container_name' is healthy."
            return 0
        fi
        if [[ "$status" == "exited" || "$status" == "dead" ]]; then
            docker logs --tail=60 "$container_name" || true
            die "Container '$container_name' stopped unexpectedly (status: $status)."
        fi
        sleep 2
    done

    docker logs --tail=60 "$container_name" || true
    die "Timed out waiting for container '$container_name' to report healthy."
}

ensure_internal_dns_alias() {
    local service_name="$1"
    local container_name="$2"
    local check_health="${3:-0}"
    local net_ip=""
    local has_alias=""

    net_ip="$(docker inspect -f '{{with index .NetworkSettings.Networks "errify-internal"}}{{.IPAddress}}{{end}}' "$container_name" 2>/dev/null || true)"
    has_alias="$(docker inspect -f "{{with index .NetworkSettings.Networks \"errify-internal\"}}{{range .Aliases}}{{if eq . \"$service_name\"}}yes{{end}}{{end}}{{end}}" "$container_name" 2>/dev/null || true)"

    if [[ -z "$net_ip" || "$has_alias" != *"yes"* ]]; then
        log "WARNING: Container '$container_name' is missing errify-internal IP or DNS alias '$service_name' (ip='${net_ip:-none}', alias='${has_alias:-none}'). Recreating '$service_name'..."
        compose up -d --force-recreate --no-deps "$service_name"
        if [[ "$check_health" == "1" ]]; then
            wait_for_service_healthy "$container_name"
        fi
        net_ip="$(docker inspect -f '{{with index .NetworkSettings.Networks "errify-internal"}}{{.IPAddress}}{{end}}' "$container_name" 2>/dev/null || true)"
        has_alias="$(docker inspect -f "{{with index .NetworkSettings.Networks \"errify-internal\"}}{{range .Aliases}}{{if eq . \"$service_name\"}}yes{{end}}{{end}}{{end}}" "$container_name" 2>/dev/null || true)"
        if [[ -z "$net_ip" || "$has_alias" != *"yes"* ]]; then
            die "Failed to verify DNS alias '$service_name' for '$container_name' on network 'errify-internal'."
        fi
    fi

    log "Verified internal DNS alias '$service_name' -> '$container_name' (IP: $net_ip on errify-internal)."
}

log "Target images -> API: $ERRIFY_API_IMAGE | Web: $ERRIFY_WEB_IMAGE"

log "Validating production Compose configuration..."
compose config -q

if [[ "$PULL_IMAGES" == "1" ]]; then
    if [[ "$BUILD_IMAGES" == "1" ]]; then
        log "Pulling base/infrastructure images (local build mode enabled)..."
        compose pull --ignore-buildable
    else
        log "Pulling latest container images (including GHCR app images)..."
        compose pull
    fi
fi

if [[ "$BUILD_IMAGES" == "1" ]]; then
    log "Building application images locally..."
    compose build backend-api frontend-blazor
fi

log "Ensuring core infrastructure services (postgres, redis, seq) are running..."
compose up -d postgres redis seq
wait_for_service_healthy errify-postgres
wait_for_service_healthy errify-redis
ensure_internal_dns_alias postgres errify-postgres 1
ensure_internal_dns_alias redis errify-redis 1
ensure_internal_dns_alias seq errify-seq 0

if [[ "$BACKUP_BEFORE_MIGRATE" == "1" ]]; then
    mkdir -p "$SCRIPT_DIR/backups"
    chmod 700 "$SCRIPT_DIR/backups"
    backup_path="$SCRIPT_DIR/backups/errify_$(date -u +%Y%m%dT%H%M%SZ).sql.gz"
    log "Creating pre-migration PostgreSQL backup at $backup_path..."
    (
        umask 077
        compose exec -T postgres pg_dump -U "${POSTGRES_USER:-errify}" -d "${POSTGRES_DB:-errify}" | gzip -c > "$backup_path"
    )
    chmod 600 "$backup_path"
fi

if [[ "$RUN_MIGRATIONS" == "1" ]]; then
    if [[ -n "${MIGRATION_COMMAND:-}" ]]; then
        die "Custom MIGRATION_COMMAND execution via eval is disabled for security. Use built-in backend-api --migrate-only."
    else
        log "Applying EF Core PostgreSQL migrations across all 10 schemas via Compose service 'backend-api' ($ERRIFY_API_IMAGE --migrate-only)..."
        if ! compose run --rm --no-deps -T \
            -l traefik.enable=false \
            -e "Observability__SeqServerUrl=" \
            -e "Observability__OtlpTracesEndpoint=" \
            -e "DOTNET_SYSTEM_NET_DISABLEIPV6=1" \
            backend-api --migrate-only; then
            log "Migration failed. Safe Docker network diagnostics (no secrets):"
            docker inspect -f '{{.Name}} -> {{range $k, $v := .NetworkSettings.Networks}}[{{$k}}: ip={{$v.IPAddress}} aliases={{$v.Aliases}}] {{end}}' errify-postgres errify-redis errify-seq 2>/dev/null || true
            docker network inspect errify-internal --format 'network={{.Name}} internal={{.Internal}} containers={{range .Containers}}{{.Name}}({{.IPv4Address}}) {{end}}' 2>/dev/null || true
            exit 1
        fi
    fi
fi

log "Deploying backend-api (minimal downtime)..."
compose up -d --no-deps backend-api
wait_for_service_healthy errify-api

log "Deploying frontend-blazor (minimal downtime)..."
compose up -d --no-deps frontend-blazor
wait_for_service_healthy errify-web

log "Ensuring traefik, prometheus, and cloudflared are up and removing orphan containers..."
compose up -d --remove-orphans traefik prometheus cloudflared
wait_for_service_healthy errify-traefik

public_base_url="https://${APP_DOMAIN}"
if [[ "$VERIFY_PUBLIC_HEALTH" == "1" ]]; then
    wait_for_public_http_200() {
        local target_url="$1"
        local label="$2"
        local deadline=$((SECONDS + PUBLIC_HEALTH_TIMEOUT_SECONDS))
        local last_status="000"

        log "Checking public URL for '$label' at $target_url (timeout ${PUBLIC_HEALTH_TIMEOUT_SECONDS}s)..."
        while (( SECONDS < deadline )); do
            local status_code
            status_code="$(curl -sS -o /dev/null -w "%{http_code}" --max-time 10 "$target_url" 2>/dev/null || echo "000")"
            last_status="$status_code"
            if [[ "$status_code" == "200" ]]; then
                log "Public endpoint '$label' returned HTTP 200."
                return 0
            fi
            sleep 3
        done

        docker logs --tail=30 errify-cloudflared >&2 || true
        docker logs --tail=30 errify-traefik >&2 || true
        docker logs --tail=30 errify-api >&2 || true
        docker logs --tail=30 errify-web >&2 || true
        die "Timed out waiting for public endpoint '$label' at $target_url to return HTTP 200 (last HTTP status: ${last_status})."
    }

    wait_for_public_http_200 "${public_base_url}/health" "Errify API Health"
    wait_for_public_http_200 "${public_base_url}/" "Errify Blazor Web"
fi

log "Deployment completed successfully. Active production services:"
compose ps
echo "DEPLOY_HEALTH_URL=${public_base_url}/health"
echo "DEPLOY_WEB_URL=${public_base_url}"
