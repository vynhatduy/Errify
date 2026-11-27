#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

for arg in "$@"; do
    case "$arg" in
        BUILD_IMAGES=*|PULL_IMAGES=*|BACKUP_BEFORE_MIGRATE=*|RUN_MIGRATIONS=*|ERRIFY_IMAGE_TAG=*|ERRIFY_API_IMAGE=*|ERRIFY_WEB_IMAGE=*|COMPOSE_FILE=*|ENV_FILE=*|DEPLOY_HEALTH_TIMEOUT_SECONDS=*|TUNNEL_MODE=*|FORCE_RESTART_TUNNEL=*|TUNNEL_TIMEOUT_SECONDS=*|PUBLIC_HEALTH_TIMEOUT_SECONDS=*)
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
FORCE_RESTART_TUNNEL="${FORCE_RESTART_TUNNEL:-0}"
TUNNEL_TIMEOUT_SECONDS="${TUNNEL_TIMEOUT_SECONDS:-60}"
PUBLIC_HEALTH_TIMEOUT_SECONDS="${PUBLIC_HEALTH_TIMEOUT_SECONDS:-90}"

OVERRIDE_IMAGE_TAG="${ERRIFY_IMAGE_TAG:-}"
OVERRIDE_API_IMAGE="${ERRIFY_API_IMAGE:-}"
OVERRIDE_WEB_IMAGE="${ERRIFY_WEB_IMAGE:-}"
OVERRIDE_TUNNEL_MODE="${TUNNEL_MODE:-}"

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

if [[ -n "$OVERRIDE_TUNNEL_MODE" ]]; then
    TUNNEL_MODE="$OVERRIDE_TUNNEL_MODE"
else
    tunnel_mode_from_env="$(grep -E '^[[:space:]]*TUNNEL_MODE=' "$ENV_FILE" | tail -n 1 | cut -d= -f2- | tr -d "\"'[:space:]" || true)"
    TUNNEL_MODE="${tunnel_mode_from_env:-0}"
fi

if [[ "$TUNNEL_MODE" == "1" ]]; then
    log "Tunnel demo mode enabled: starting Cloudflare Tunnel and updating $ENV_FILE..."
    chmod +x "$SCRIPT_DIR/scripts/start-cloudflare-tunnel.sh"
    "$SCRIPT_DIR/scripts/start-cloudflare-tunnel.sh" \
        "COMPOSE_FILE=$COMPOSE_FILE" \
        "ENV_FILE=$ENV_FILE" \
        "FORCE_RESTART_TUNNEL=$FORCE_RESTART_TUNNEL" \
        "TUNNEL_TIMEOUT_SECONDS=$TUNNEL_TIMEOUT_SECONDS"
fi

set -a
# shellcheck disable=SC1090
source "$ENV_FILE"
set +a

if [[ -n "$OVERRIDE_TUNNEL_MODE" ]]; then
    TUNNEL_MODE="$OVERRIDE_TUNNEL_MODE"
else
    TUNNEL_MODE="${TUNNEL_MODE:-0}"
fi
export TUNNEL_MODE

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
    if [[ "${TUNNEL_MODE:-0}" == "1" ]]; then
        docker compose -f "$COMPOSE_FILE" --env-file "$ENV_FILE" --profile tunnel "$@"
    else
        docker compose -f "$COMPOSE_FILE" --env-file "$ENV_FILE" "$@"
    fi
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

if [[ "$BACKUP_BEFORE_MIGRATE" == "1" ]]; then
    mkdir -p "$SCRIPT_DIR/backups"
    backup_path="$SCRIPT_DIR/backups/errify_$(date -u +%Y%m%dT%H%M%SZ).sql.gz"
    log "Creating pre-migration PostgreSQL backup at $backup_path..."
    compose exec -T postgres pg_dump -U "${POSTGRES_USER:-errify}" -d "${POSTGRES_DB:-errify}" | gzip -c > "$backup_path"
fi

if [[ "$RUN_MIGRATIONS" == "1" ]]; then
    if [[ -n "${MIGRATION_COMMAND:-}" ]]; then
        log "Running custom database migration command..."
        eval "$MIGRATION_COMMAND"
    else
        log "Applying EF Core PostgreSQL migrations across all 9 schemas via transient SDK container..."
        postgres_conn="Host=postgres;Port=5432;Database=${POSTGRES_DB:-errify};Username=${POSTGRES_USER:-errify};Password=${POSTGRES_PASSWORD}"
        docker run --rm \
            --network errify-internal \
            -v "$SCRIPT_DIR:/src:ro" \
            -e "ConnectionStrings__Postgres=$postgres_conn" \
            -e "DOTNET_NOLOGO=true" \
            -e "DOTNET_CLI_TELEMETRY_OPTOUT=true" \
            mcr.microsoft.com/dotnet/sdk:8.0 \
            bash -lc 'set -euo pipefail
                cp -a /src /tmp/errify-mig
                cd /tmp/errify-mig
                dotnet tool install --global dotnet-ef --version 8.0.11 >/dev/null
                export PATH="$PATH:/root/.dotnet/tools"
                dotnet restore Errify.sln >/dev/null
                dotnet build src/Host/Errify.Api/Errify.Api.csproj -c Release --no-restore >/dev/null
                declare -A contexts=(
                    ["OutboxDbContext"]="src/Host/Errify.Api/Errify.Api.csproj"
                    ["IdentityDbContext"]="src/Modules/Identity/Errify.Identity.Infrastructure/Errify.Identity.Infrastructure.csproj"
                    ["UserProfileDbContext"]="src/Modules/UserProfile/Errify.UserProfile.Infrastructure/Errify.UserProfile.Infrastructure.csproj"
                    ["QuestionBankDbContext"]="src/Modules/QuestionBank/Errify.QuestionBank.Infrastructure/Errify.QuestionBank.Infrastructure.csproj"
                    ["LearningDbContext"]="src/Modules/Learning/Errify.Learning.Infrastructure/Errify.Learning.Infrastructure.csproj"
                    ["ErrorAnalysisDbContext"]="src/Modules/ErrorAnalysis/Errify.ErrorAnalysis.Infrastructure/Errify.ErrorAnalysis.Infrastructure.csproj"
                    ["AdaptiveLearningDbContext"]="src/Modules/AdaptiveLearning/Errify.AdaptiveLearning.Infrastructure/Errify.AdaptiveLearning.Infrastructure.csproj"
                    ["GamificationDbContext"]="src/Modules/Gamification/Errify.Gamification.Infrastructure/Errify.Gamification.Infrastructure.csproj"
                    ["NotificationDbContext"]="src/Modules/Notifications/Errify.Notifications.Infrastructure/Errify.Notifications.Infrastructure.csproj"
                )
                for ctx in OutboxDbContext IdentityDbContext UserProfileDbContext QuestionBankDbContext LearningDbContext ErrorAnalysisDbContext AdaptiveLearningDbContext GamificationDbContext NotificationDbContext; do
                    echo "[migrate] Updating $ctx..."
                    dotnet ef database update --context "$ctx" --project "${contexts[$ctx]}" --startup-project src/Host/Errify.Api/Errify.Api.csproj --no-build --configuration Release
                done'
    fi
fi

log "Deploying backend-api (minimal downtime)..."
compose up -d --no-deps backend-api
wait_for_service_healthy errify-api

log "Deploying frontend-blazor (minimal downtime)..."
compose up -d --no-deps frontend-blazor
wait_for_service_healthy errify-web

log "Ensuring traefik and prometheus are up and removing orphan containers..."
if [[ "${TUNNEL_MODE:-0}" == "1" ]]; then
    compose up -d --remove-orphans traefik prometheus cloudflared
else
    compose up -d --remove-orphans traefik prometheus
fi
wait_for_service_healthy errify-traefik

public_base_url="https://${APP_DOMAIN}"
if [[ "${TUNNEL_MODE:-0}" == "1" ]]; then
    public_base_url="${TUNNEL_PUBLIC_URL:-https://${APP_DOMAIN}}"
    if [[ "$public_base_url" != https://* ]]; then
        public_base_url="https://${public_base_url}"
    fi

    wait_for_public_http_200() {
        local target_url="$1"
        local label="$2"
        local deadline=$((SECONDS + PUBLIC_HEALTH_TIMEOUT_SECONDS))

        log "Checking public URL for '$label' at $target_url (timeout ${PUBLIC_HEALTH_TIMEOUT_SECONDS}s)..."
        while (( SECONDS < deadline )); do
            local status_code
            status_code="$(curl -fsS -o /dev/null -w "%{http_code}" --max-time 10 "$target_url" 2>/dev/null || echo "000")"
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
        die "Timed out waiting for public endpoint '$label' at $target_url to return HTTP 200."
    }

    wait_for_public_http_200 "${public_base_url}/health" "Errify API Health"
    wait_for_public_http_200 "${public_base_url}/" "Errify Blazor Web"
fi

log "Deployment completed successfully. Active production services:"
compose ps
echo "DEPLOY_HEALTH_URL=${public_base_url}/health"
echo "DEPLOY_WEB_URL=${public_base_url}"
