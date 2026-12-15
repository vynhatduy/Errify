using System.Text.Json;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Refreshes expired or soon-to-expire HttpOnly access tokens once per HTTP GET page navigation
/// before Blazor SSR prerendering runs, and bridges HttpOnly cookies into Blazor's
/// InteractiveServer circuit via ServerSideCookieBridge.
/// </summary>
public sealed class AuthSessionRefreshMiddleware
{
    private static readonly TimeSpan RefreshWindow = TimeSpan.FromSeconds(30);

    private readonly RequestDelegate _next;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthSessionRefreshMiddleware> _logger;

    public AuthSessionRefreshMiddleware(
        RequestDelegate next,
        TimeProvider timeProvider,
        ILogger<AuthSessionRefreshMiddleware> logger)
    {
        _next = next;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IHttpClientFactory httpClientFactory,
        IHostEnvironment hostEnvironment)
    {
        if (ShouldAttemptRefresh(context, _timeProvider.GetUtcNow()))
        {
            try
            {
                HttpClient client = httpClientFactory.CreateClient(BffAuthEndpoints.BackendHttpClientName);
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
                BffAuthEndpoints.AttachIncomingAuthCookies(request, context);
                BffAuthEndpoints.AttachClientMetadataHeaders(request, context);

                using HttpResponseMessage response = await client
                    .SendAsync(request, context.RequestAborted)
                    .ConfigureAwait(false);

                Dictionary<string, string> refreshed =
                    BffAuthEndpoints.ForwardManagedSetCookies(response, context, hostEnvironment);

                if (response.IsSuccessStatusCode && refreshed.Count > 0)
                {
                    context.Items[AuthCookieStore.RefreshedCookiesItemKey] = refreshed;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogDebug(ex, "Skipped background cookie refresh during page request for {Path}.", context.Request.Path);
            }
        }

        await _next(context).ConfigureAwait(false);
    }

    public static bool ShouldAttemptRefresh(HttpContext context, DateTimeOffset nowUtc)
    {
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            return false;
        }

        PathString path = context.Request.Path;
        if (path.StartsWithSegments("/_blazor", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWithSegments("/_framework", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWithSegments("/bff", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWithSegments("/js", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWithSegments("/css", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWithSegments("/bootstrap", StringComparison.OrdinalIgnoreCase) ||
            Path.HasExtension(path.Value))
        {
            return false;
        }

        if (!context.Request.Cookies.TryGetValue(AuthCookieStore.RefreshTokenCookieName, out string? refreshToken) ||
            string.IsNullOrWhiteSpace(refreshToken))
        {
            return false;
        }

        if (!context.Request.Cookies.TryGetValue(AuthCookieStore.AccessTokenCookieName, out string? accessToken) ||
            string.IsNullOrWhiteSpace(accessToken))
        {
            return true;
        }

        return IsJwtExpiringSoon(accessToken, nowUtc, RefreshWindow);
    }

    public static bool IsJwtExpiringSoon(string jwt, DateTimeOffset nowUtc, TimeSpan threshold)
    {
        try
        {
            string[] parts = jwt.Split('.');
            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[1]))
            {
                return true;
            }

            string payloadBase64 = parts[1]
                .Replace('-', '+')
                .Replace('_', '/');
            switch (payloadBase64.Length % 4)
            {
                case 2:
                    payloadBase64 += "==";
                    break;
                case 3:
                    payloadBase64 += "=";
                    break;
            }

            byte[] payloadBytes = Convert.FromBase64String(payloadBase64);
            using JsonDocument doc = JsonDocument.Parse(payloadBytes);
            if (!doc.RootElement.TryGetProperty("exp", out JsonElement expElement) ||
                !expElement.TryGetInt64(out long expUnixSeconds))
            {
                return true;
            }

            DateTimeOffset expiresAt = DateTimeOffset.FromUnixTimeSeconds(expUnixSeconds);
            return expiresAt <= nowUtc.Add(threshold);
        }
        catch
        {
            return true;
        }
    }
}
