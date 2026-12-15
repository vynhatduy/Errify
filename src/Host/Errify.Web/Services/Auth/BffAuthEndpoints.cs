using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Errify.Web.Services.Auth;

public static class BffAuthEndpoints
{
    public const string BackendHttpClientName = "ErrifyBffBackend";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static IEndpointRouteBuilder MapBffAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/bff/auth")
            .AllowAnonymous();

        group.MapPost("/login", LoginAsync);
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/logout", LogoutAsync);

        return endpoints;
    }

    private static async Task<IResult> LoginAsync(
        LoginBffRequest request,
        IHttpClientFactory httpClientFactory,
        HttpContext httpContext,
        IHostEnvironment hostEnvironment,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(BackendHttpClientName);
        using var outgoing = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(
                new { Email = request.Email, Password = request.Password },
                options: JsonOptions)
        };
        AttachClientMetadataHeaders(outgoing, httpContext);

        using HttpResponseMessage response = await client
            .SendAsync(outgoing, cancellationToken)
            .ConfigureAwait(false);

        ForwardManagedSetCookies(response, httpContext, hostEnvironment);
        return await RelayJsonOrProblemAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IResult> RefreshAsync(
        IHttpClientFactory httpClientFactory,
        HttpContext httpContext,
        IHostEnvironment hostEnvironment,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(BackendHttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        AttachIncomingAuthCookies(request, httpContext);
        AttachClientMetadataHeaders(request, httpContext);

        using HttpResponseMessage response = await client
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        ForwardManagedSetCookies(response, httpContext, hostEnvironment);
        return await RelayJsonOrProblemAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IResult> LogoutAsync(
        IHttpClientFactory httpClientFactory,
        HttpContext httpContext,
        IHostEnvironment hostEnvironment,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(BackendHttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        AttachIncomingAuthCookies(request, httpContext);
        AttachClientMetadataHeaders(request, httpContext);

        using HttpResponseMessage response = await client
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        ForwardManagedSetCookies(response, httpContext, hostEnvironment);
        return response.IsSuccessStatusCode
            ? Results.NoContent()
            : await RelayJsonOrProblemAsync(response, cancellationToken).ConfigureAwait(false);
    }

    public static void AttachClientMetadataHeaders(HttpRequestMessage outgoingRequest, HttpContext httpContext)
    {
        string? remoteIp = httpContext.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            outgoingRequest.Headers.TryAddWithoutValidation("X-Forwarded-For", remoteIp);
        }

        string userAgent = httpContext.Request.Headers.UserAgent.ToString();
        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            outgoingRequest.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        }
    }

    public static void AttachIncomingAuthCookies(HttpRequestMessage outgoingRequest, HttpContext httpContext)
    {
        var pairs = new List<string>(2);
        if (httpContext.Request.Cookies.TryGetValue(AuthCookieStore.AccessTokenCookieName, out string? access) &&
            !string.IsNullOrWhiteSpace(access))
        {
            pairs.Add($"{AuthCookieStore.AccessTokenCookieName}={access}");
        }

        if (httpContext.Request.Cookies.TryGetValue(AuthCookieStore.RefreshTokenCookieName, out string? refresh) &&
            !string.IsNullOrWhiteSpace(refresh))
        {
            pairs.Add($"{AuthCookieStore.RefreshTokenCookieName}={refresh}");
        }

        if (pairs.Count > 0)
        {
            outgoingRequest.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", pairs));
        }
    }

    public static Dictionary<string, string> ForwardManagedSetCookies(
        HttpResponseMessage backendResponse,
        HttpContext httpContext,
        IHostEnvironment hostEnvironment)
    {
        var captured = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!backendResponse.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookies))
        {
            return captured;
        }

        bool allowInsecureInLocalDevHttp = hostEnvironment.IsDevelopment() && !httpContext.Request.IsHttps;

        foreach (string header in setCookies)
        {
            if (string.IsNullOrWhiteSpace(header))
            {
                continue;
            }

            string[] segments = header.Split(';', StringSplitOptions.TrimEntries);
            if (segments.Length == 0)
            {
                continue;
            }

            int equalsIndex = segments[0].IndexOf('=', StringComparison.Ordinal);
            if (equalsIndex <= 0)
            {
                continue;
            }

            string name = segments[0][..equalsIndex].Trim();
            string value = segments[0][(equalsIndex + 1)..].Trim();

            if (!string.Equals(name, AuthCookieStore.AccessTokenCookieName, StringComparison.Ordinal) &&
                !string.Equals(name, AuthCookieStore.RefreshTokenCookieName, StringComparison.Ordinal))
            {
                continue;
            }

            string normalizedHeader = allowInsecureInLocalDevHttp
                ? string.Join("; ", segments.Where(static s => !string.Equals(s, "secure", StringComparison.OrdinalIgnoreCase)))
                : header;

            httpContext.Response.Headers.Append("Set-Cookie", normalizedHeader);

            if (!string.IsNullOrEmpty(value))
            {
                captured[name] = value;
            }
        }

        return captured;
    }

    private static async Task<IResult> RelayJsonOrProblemAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        string contentType = response.Content.Headers.ContentType?.MediaType
            ?? (response.IsSuccessStatusCode ? "application/json" : "application/problem+json");

        return Results.Content(rawBody, contentType, statusCode: (int)response.StatusCode);
    }

    public sealed record LoginBffRequest(string Email, string Password);
}
