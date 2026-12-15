using System.Net.Http.Json;
using Errify.Web.Services.Auth;

namespace Errify.Web.Services.Analytics;

/// <summary>Ghi nhận lượt truy cập trang HTML bằng cookie errify_vid kèm IP, thiết bị và tài khoản (nếu đã đăng nhập), gửi nền về API.</summary>
internal sealed class VisitTrackingMiddleware
{
    public const string VisitorCookieName = "errify_vid";

    private static readonly string[] ExcludedPrefixes =
    [
        "/_blazor",
        "/_framework",
        "/api",
        "/bff",
        "/admin",
        "/health",
        "/error",
        "/favicon"
    ];

    private static readonly string[] BotTokens =
    [
        "bot",
        "crawler",
        "spider",
        "headless",
        "curl/",
        "wget/"
    ];

    private readonly RequestDelegate _next;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VisitTrackingMiddleware> _logger;

    public VisitTrackingMiddleware(
        RequestDelegate next,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        ILogger<VisitTrackingMiddleware> logger)
    {
        _next = next;
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (ShouldTrack(context))
        {
            Guid visitorId = GetOrAssignVisitorId(context);
            bool isAuthenticated = context.User.Identity?.IsAuthenticated == true;
            string? clientIp = context.Connection.RemoteIpAddress?.ToString();
            string userAgent = context.Request.Headers.UserAgent.ToString();
            string path = context.Request.Path.Value ?? "/";
            context.Request.Cookies.TryGetValue(AuthCookieStore.AccessTokenCookieName, out string? accessTokenCookie);
            _ = SendVisitInBackgroundAsync(visitorId, isAuthenticated, path, clientIp, userAgent, accessTokenCookie);
        }

        await _next(context);
    }

    private static bool ShouldTrack(HttpContext context)
    {
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            return false;
        }

        string path = context.Request.Path.Value ?? string.Empty;
        if (path.Contains('.', StringComparison.Ordinal))
        {
            return false;
        }

        foreach (string prefix in ExcludedPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        string accept = context.Request.Headers.Accept.ToString();
        if (!string.IsNullOrEmpty(accept) &&
            !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase) &&
            !accept.Contains("*/*", StringComparison.Ordinal))
        {
            return false;
        }

        string userAgent = context.Request.Headers.UserAgent.ToString();
        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            foreach (string token in BotTokens)
            {
                if (userAgent.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private Guid GetOrAssignVisitorId(HttpContext context)
    {
        if (context.Request.Cookies.TryGetValue(VisitorCookieName, out string? existing) &&
            Guid.TryParse(existing, out Guid parsed) &&
            parsed != Guid.Empty)
        {
            return parsed;
        }

        Guid created = Guid.NewGuid();
        context.Response.Cookies.Append(
            VisitorCookieName,
            created.ToString("D"),
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps,
                IsEssential = true,
                Expires = _timeProvider.GetUtcNow().AddYears(1)
            });

        return created;
    }

    private async Task SendVisitInBackgroundAsync(
        Guid visitorId,
        bool isAuthenticated,
        string path,
        string? clientIp,
        string userAgent,
        string? accessTokenCookie)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            HttpClient client = _httpClientFactory.CreateClient(BffAuthEndpoints.BackendHttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/analytics/visits")
            {
                Content = JsonContent.Create(new
                {
                    VisitorId = visitorId,
                    IsAuthenticated = isAuthenticated,
                    Path = path
                })
            };

            if (!string.IsNullOrWhiteSpace(clientIp))
            {
                request.Headers.TryAddWithoutValidation("X-Forwarded-For", clientIp);
            }

            if (!string.IsNullOrWhiteSpace(userAgent))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            }

            if (!string.IsNullOrWhiteSpace(accessTokenCookie))
            {
                request.Headers.TryAddWithoutValidation(
                    "Cookie",
                    $"{AuthCookieStore.AccessTokenCookieName}={accessTokenCookie}");
            }

            using HttpResponseMessage response = await client
                .SendAsync(request, cts.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Non-fatal failure while recording page visit.");
        }
    }
}
