import { DurableObject, WorkerEntrypoint, exports as workerExports } from "cloudflare:workers";

interface WorkerLoopbackExports {
  ApiGateway(): Fetcher;
}

export interface Env {
  API_CONTAINER: DurableObjectNamespace<ErrifyApiContainer>;
  WEB_CONTAINER: DurableObjectNamespace<ErrifyWebContainer>;

  APP_DOMAIN: string;
  API_DOMAIN: string;
  ASPNETCORE_ENVIRONMENT?: string;

  JWT_ISSUER?: string;
  JWT_AUDIENCE?: string;
  JWT_ACCESS_TOKEN_MINUTES?: string;
  JWT_REFRESH_TOKEN_DAYS?: string;
  JWT_COOKIE_DOMAIN?: string;
  JWT_SIGNING_KEY: string;

  CORS_ALLOWED_ORIGINS?: string;

  POSTGRES_CONNECTION_STRING: string;
  DATABASE_DEFAULT_MAX_POOL_SIZE?: string;
  DATABASE_DEFAULT_COMMAND_TIMEOUT_SECONDS?: string;
  DATABASE_SSL_MODE?: string;

  REDIS_ENABLED?: string;
  REDIS_CONNECTION_STRING?: string;

  AI_USE_REAL_AI?: string;
  AI_PROVIDER?: string;
  AI_BASE_URL?: string;
  AI_MODEL?: string;
  AI_API_KEY?: string;
  AI_ENCRYPTION_KEY?: string;

  ADMIN_BOOTSTRAP_EMAIL?: string;
  ADMIN_BOOTSTRAP_PASSWORD?: string;
  ADMIN_AUTO_PROMOTE_FIRST_USER?: string;

  R2_ACCOUNT_ID: string;
  R2_ACCESS_KEY_ID: string;
  R2_SECRET_ACCESS_KEY: string;
  R2_BUCKET_NAME: string;
  R2_KEY_PREFIX?: string;
  R2_PUBLIC_URL?: string;
  R2_DATAPROTECTION_PREFIX?: string;

  SEQ_SERVER_URL?: string;
  SEQ_API_KEY?: string;
  OTLP_TRACES_ENDPOINT?: string;

  CONTAINER_INACTIVITY_TIMEOUT_MS?: string;
}

const SINGLETON_NAME = "primary";
const CONTAINER_HTTP_PORT = 8080;
const DEFAULT_INACTIVITY_TIMEOUT_MS = 15 * 60 * 1000;
const HEALTH_WAIT_TIMEOUT_MS = 30_000;
const HEALTH_POLL_INTERVAL_MS = 250;

function resolveInactivityTimeoutMs(raw?: string): number {
  const parsed = raw ? Number.parseInt(raw, 10) : Number.NaN;
  return Number.isFinite(parsed) && parsed >= 60_000
    ? parsed
    : DEFAULT_INACTIVITY_TIMEOUT_MS;
}

function compactEnv(entries: Record<string, string | undefined>): Record<string, string> {
  const result: Record<string, string> = {};
  for (const [key, value] of Object.entries(entries)) {
    if (value !== undefined && value !== "") {
      result[key] = value;
    }
  }

  return result;
}

function buildApiEnv(env: Env): Record<string, string> {
  const appDomain = env.APP_DOMAIN || "errify.io.vn";
  return compactEnv({
    ASPNETCORE_ENVIRONMENT: env.ASPNETCORE_ENVIRONMENT || "Production",
    ASPNETCORE_HTTP_PORTS: String(CONTAINER_HTTP_PORT),
    ASPNETCORE_FORWARDEDHEADERS_ENABLED: "true",
    DOTNET_SYSTEM_NET_DISABLEIPV6: "1",

    ConnectionStrings__Postgres: env.POSTGRES_CONNECTION_STRING,
    Database__DefaultMaxPoolSize: env.DATABASE_DEFAULT_MAX_POOL_SIZE || "15",
    Database__DefaultCommandTimeoutSeconds: env.DATABASE_DEFAULT_COMMAND_TIMEOUT_SECONDS || "15",
    Database__SslMode: env.DATABASE_SSL_MODE || "Require",

    Redis__Enabled: env.REDIS_ENABLED || "false",
    ConnectionStrings__Redis: env.REDIS_CONNECTION_STRING,

    Jwt__Issuer: env.JWT_ISSUER || "Errify.Prod",
    Jwt__Audience: env.JWT_AUDIENCE || "Errify.Clients",
    Jwt__SigningKey: env.JWT_SIGNING_KEY,
    Jwt__AccessTokenMinutes: env.JWT_ACCESS_TOKEN_MINUTES || "15",
    Jwt__RefreshTokenDays: env.JWT_REFRESH_TOKEN_DAYS || "7",
    Jwt__CookieDomain: env.JWT_COOKIE_DOMAIN,

    Cors__AllowedOrigins: env.CORS_ALLOWED_ORIGINS,

    AiOptions__UseRealAi: env.AI_USE_REAL_AI || "false",
    AiOptions__Provider: env.AI_PROVIDER || "OpenAI",
    AiOptions__BaseUrl: env.AI_BASE_URL || "https://api.openai.com/v1/",
    AiOptions__Model: env.AI_MODEL || "gpt-4o-mini",
    AiOptions__ApiKey: env.AI_API_KEY,
    AiOptions__EncryptionKey: env.AI_ENCRYPTION_KEY,

    AdminBootstrap__Email: env.ADMIN_BOOTSTRAP_EMAIL,
    AdminBootstrap__Password: env.ADMIN_BOOTSTRAP_PASSWORD,
    AdminBootstrap__AutoPromoteFirstUser: env.ADMIN_AUTO_PROMOTE_FIRST_USER || "false",

    Email__WebBaseUrl: `https://${appDomain}`,

    R2_ACCOUNT_ID: env.R2_ACCOUNT_ID,
    R2_ACCESS_KEY_ID: env.R2_ACCESS_KEY_ID,
    R2_SECRET_ACCESS_KEY: env.R2_SECRET_ACCESS_KEY,
    R2_BUCKET_NAME: env.R2_BUCKET_NAME,
    R2_KEY_PREFIX: env.R2_KEY_PREFIX,
    R2_PUBLIC_URL: env.R2_PUBLIC_URL,

    Observability__ServiceName: "Errify.Api",
    Observability__SeqServerUrl: env.SEQ_SERVER_URL,
    Observability__SeqApiKey: env.SEQ_API_KEY,
    Observability__OtlpTracesEndpoint: env.OTLP_TRACES_ENDPOINT,
  });
}

function buildWebEnv(env: Env): Record<string, string> {
  return compactEnv({
    ASPNETCORE_ENVIRONMENT: env.ASPNETCORE_ENVIRONMENT || "Production",
    ASPNETCORE_HTTP_PORTS: String(CONTAINER_HTTP_PORT),
    ASPNETCORE_FORWARDEDHEADERS_ENABLED: "true",
    DOTNET_SYSTEM_NET_DISABLEIPV6: "1",

    // Routed internally via container.interceptOutboundHttp("api.internal", ApiGateway).
    ApiSettings__BaseUrl: "http://api.internal",

    R2_ACCOUNT_ID: env.R2_ACCOUNT_ID,
    R2_ACCESS_KEY_ID: env.R2_ACCESS_KEY_ID,
    R2_SECRET_ACCESS_KEY: env.R2_SECRET_ACCESS_KEY,
    R2_BUCKET_NAME: env.R2_BUCKET_NAME,
    R2_DATAPROTECTION_PREFIX: env.R2_DATAPROTECTION_PREFIX || "dataprotection/errify-web",
  });
}

async function sleep(ms: number): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, ms));
}

async function waitForContainerReady(port: Fetcher, healthPath: string): Promise<void> {
  const deadline = Date.now() + HEALTH_WAIT_TIMEOUT_MS;
  while (Date.now() < deadline) {
    try {
      const response = await port.fetch(`http://localhost:${CONTAINER_HTTP_PORT}${healthPath}`, {
        method: "GET",
        headers: { Host: "localhost" },
      });
      if (response.ok) {
        return;
      }
    } catch {
      // Container process is still starting up.
    }

    await sleep(HEALTH_POLL_INTERVAL_MS);
  }

  throw new Error(`Container did not become ready on ${healthPath} within ${HEALTH_WAIT_TIMEOUT_MS}ms.`);
}

export class ApiGateway extends WorkerEntrypoint<Env> {
  async fetch(request: Request): Promise<Response> {
    const stub = this.env.API_CONTAINER.get(this.env.API_CONTAINER.idFromName(SINGLETON_NAME));
    return stub.fetch(request);
  }
}

export class ErrifyApiContainer extends DurableObject<Env> {
  private readyPromise: Promise<Fetcher> | null = null;

  private async ensureReady(): Promise<Fetcher> {
    const container = this.ctx.container;
    if (!container) {
      throw new Error("Cloudflare Container runtime is not bound to ErrifyApiContainer.");
    }

    if (container.running && this.readyPromise) {
      return this.readyPromise;
    }

    this.readyPromise = (async () => {
      await container.setInactivityTimeout(
        resolveInactivityTimeoutMs(this.env.CONTAINER_INACTIVITY_TIMEOUT_MS),
      );

      if (!container.running) {
        container.start({
          enableInternet: true,
          env: buildApiEnv(this.env),
        });
      }

      const port = container.getTcpPort(CONTAINER_HTTP_PORT);
      await waitForContainerReady(port, "/health");
      return port;
    })();

    try {
      return await this.readyPromise;
    } catch (error) {
      this.readyPromise = null;
      throw error;
    }
  }

  async fetch(request: Request): Promise<Response> {
    const port = await this.ensureReady();
    return port.fetch(request);
  }
}

export class ErrifyWebContainer extends DurableObject<Env> {
  private readyPromise: Promise<Fetcher> | null = null;

  private async ensureReady(): Promise<Fetcher> {
    const container = this.ctx.container;
    if (!container) {
      throw new Error("Cloudflare Container runtime is not bound to ErrifyWebContainer.");
    }

    if (container.running && this.readyPromise) {
      return this.readyPromise;
    }

    this.readyPromise = (async () => {
      await container.setInactivityTimeout(
        resolveInactivityTimeoutMs(this.env.CONTAINER_INACTIVITY_TIMEOUT_MS),
      );

      if (!container.running) {
        const loopback = workerExports as unknown as WorkerLoopbackExports;
        await container.interceptOutboundHttp("api.internal", loopback.ApiGateway());
        container.start({
          enableInternet: true,
          env: buildWebEnv(this.env),
        });
      }

      const port = container.getTcpPort(CONTAINER_HTTP_PORT);
      await waitForContainerReady(port, "/");
      return port;
    })();

    try {
      return await this.readyPromise;
    } catch (error) {
      this.readyPromise = null;
      throw error;
    }
  }

  async fetch(request: Request): Promise<Response> {
    const port = await this.ensureReady();
    return port.fetch(request);
  }
}

function parseAllowedOrigins(raw?: string): Set<string> {
  const origins = new Set<string>();
  if (!raw) {
    return origins;
  }

  for (const part of raw.split(",")) {
    const trimmed = part.trim().replace(/\/+$/, "");
    if (trimmed && trimmed !== "*") {
      origins.add(trimmed);
    }
  }

  return origins;
}

function isWebSocketUpgrade(request: Request): boolean {
  return request.headers.get("Upgrade")?.toLowerCase() === "websocket";
}

function isApiPath(pathname: string): boolean {
  return (
    pathname === "/health" ||
    pathname === "/api" ||
    pathname.startsWith("/api/") ||
    pathname === "/hubs" ||
    pathname.startsWith("/hubs/")
  );
}

function isBlockedMetricsPath(pathname: string): boolean {
  const lower = pathname.toLowerCase();
  return lower === "/metrics" || lower.startsWith("/metrics/");
}

function buildForwardedRequest(request: Request): Request {
  const url = new URL(request.url);
  const headers = new Headers(request.headers);

  // Overwrite X-Forwarded-For from CF-Connecting-IP so clients cannot spoof source IP.
  const cfConnectingIp = request.headers.get("CF-Connecting-IP");
  if (cfConnectingIp && cfConnectingIp.trim() !== "") {
    headers.set("X-Forwarded-For", cfConnectingIp.trim());
  }

  headers.set("X-Forwarded-Proto", "https");
  headers.set("X-Forwarded-Host", url.host);

  return new Request(request, { headers });
}

function applyCorsHeaders(headers: Headers, origin: string | null, allowedOrigins: Set<string>): void {
  if (!origin) {
    return;
  }

  const normalizedOrigin = origin.replace(/\/+$/, "");
  if (!allowedOrigins.has(normalizedOrigin)) {
    return;
  }

  headers.set("Access-Control-Allow-Origin", normalizedOrigin);
  headers.set("Access-Control-Allow-Credentials", "true");
  headers.append("Vary", "Origin");
}

function applySecurityHeaders(headers: Headers, target: "api" | "web"): void {
  headers.set("Strict-Transport-Security", "max-age=31536000; includeSubDomains; preload");
  headers.set("X-Frame-Options", "DENY");
  headers.set("X-Content-Type-Options", "nosniff");
  headers.delete("Server");
  headers.delete("X-Powered-By");

  if (target === "api") {
    headers.set("Referrer-Policy", "no-referrer");
    headers.set("Permissions-Policy", "microphone=(), camera=(), geolocation=()");
    headers.set("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
    return;
  }

  headers.set("Referrer-Policy", "strict-origin-when-cross-origin");
  headers.set("Permissions-Policy", "microphone=(self), camera=(), geolocation=()");
  headers.set(
    "Content-Security-Policy",
    [
      "default-src 'self'",
      "script-src 'self' 'unsafe-inline'",
      "style-src 'self' 'unsafe-inline'",
      "img-src 'self' data: blob:",
      "font-src 'self' data:",
      "connect-src 'self' wss: https:",
      "media-src 'self' blob:",
      "frame-ancestors 'none'",
      "base-uri 'self'",
      "form-action 'self'",
    ].join("; "),
  );
}

function handleCorsPreflight(request: Request, allowedOrigins: Set<string>): Response | null {
  if (request.method !== "OPTIONS") {
    return null;
  }

  const origin = request.headers.get("Origin");
  if (!origin || !allowedOrigins.has(origin.replace(/\/+$/, ""))) {
    return new Response(null, { status: 403 });
  }

  const headers = new Headers();
  applyCorsHeaders(headers, origin, allowedOrigins);
  headers.set("Access-Control-Allow-Methods", "GET, POST, PUT, PATCH, DELETE, OPTIONS");
  headers.set(
    "Access-Control-Allow-Headers",
    request.headers.get("Access-Control-Request-Headers") || "Content-Type, Authorization, X-Correlation-Id",
  );
  headers.set("Access-Control-Max-Age", "86400");
  return new Response(null, { status: 204, headers });
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    const host = url.hostname.toLowerCase();
    const appDomain = (env.APP_DOMAIN || "errify.io.vn").toLowerCase();
    const apiDomain = (env.API_DOMAIN || "api.errify.io.vn").toLowerCase();

    if (isBlockedMetricsPath(url.pathname)) {
      return new Response("Not Found", { status: 404 });
    }

    const isApiTarget = host === apiDomain || (host === appDomain && isApiPath(url.pathname));
    const allowedOrigins = parseAllowedOrigins(env.CORS_ALLOWED_ORIGINS);

    if (isApiTarget) {
      const preflight = handleCorsPreflight(request, allowedOrigins);
      if (preflight) {
        return preflight;
      }
    }

    const forwardedRequest = buildForwardedRequest(request);
    const stub = isApiTarget
      ? env.API_CONTAINER.get(env.API_CONTAINER.idFromName(SINGLETON_NAME))
      : env.WEB_CONTAINER.get(env.WEB_CONTAINER.idFromName(SINGLETON_NAME));

    const upstreamResponse = await stub.fetch(forwardedRequest);

    // Return WebSocket 101 upgrade responses completely untouched.
    if (isWebSocketUpgrade(request) || upstreamResponse.status === 101) {
      return upstreamResponse;
    }

    // Clone headers while preserving multiple Set-Cookie headers intact.
    const responseHeaders = new Headers(upstreamResponse.headers);
    const contentType = responseHeaders.get("Content-Type") || "";
    const isSse = contentType.toLowerCase().includes("text/event-stream");

    if (isSse) {
      responseHeaders.set("Cache-Control", "no-cache, no-transform");
      responseHeaders.set("X-Accel-Buffering", "no");
    }

    if (isApiTarget) {
      applyCorsHeaders(responseHeaders, request.headers.get("Origin"), allowedOrigins);
    }

    applySecurityHeaders(responseHeaders, isApiTarget ? "api" : "web");

    // Stream response.body directly without buffering (safe for SSE and audio ranges).
    return new Response(upstreamResponse.body, {
      status: upstreamResponse.status,
      statusText: upstreamResponse.statusText,
      headers: responseHeaders,
    });
  },

  async scheduled(_controller: ScheduledController, env: Env): Promise<void> {
    const apiStub = env.API_CONTAINER.get(env.API_CONTAINER.idFromName(SINGLETON_NAME));
    const webStub = env.WEB_CONTAINER.get(env.WEB_CONTAINER.idFromName(SINGLETON_NAME));

    await Promise.allSettled([
      apiStub.fetch(new Request(`https://${env.API_DOMAIN || "api.errify.io.vn"}/health`)),
      webStub.fetch(new Request(`https://${env.APP_DOMAIN || "errify.io.vn"}/`)),
    ]);
  },
} satisfies ExportedHandler<Env>;
