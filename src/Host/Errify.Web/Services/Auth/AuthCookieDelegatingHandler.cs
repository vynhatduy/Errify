using System.Net;
using Microsoft.AspNetCore.Http;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Forwards HttpOnly auth cookies to the Backend API (including internal HTTP container links),
/// captures Set-Cookie headers returned by Auth endpoints, and automatically refreshes expired
/// access tokens once on 401 Unauthorized responses before retrying the original request.
/// </summary>
public sealed class AuthCookieDelegatingHandler : DelegatingHandler
{
    private const string RefreshPath = "/api/v1/auth/refresh";

    private readonly AuthCookieStore _cookieStore;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly bool _disposeInnerHandler;

    public AuthCookieDelegatingHandler(
        AuthCookieStore cookieStore,
        IHttpContextAccessor? httpContextAccessor = null,
        bool disposeInnerHandler = true)
    {
        _cookieStore = cookieStore;
        _httpContextAccessor = httpContextAccessor;
        _disposeInnerHandler = disposeInnerHandler;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        _cookieStore.SeedFromHttpContext(_httpContextAccessor);

        string? initialCookieHeader = _cookieStore.BuildCookieHeader();
        AttachCookiesAndGuestId(request, initialCookieHeader);

        // Buffer content upfront only when the request may be retried on 401.
        bool canAttemptRefresh = ShouldAttemptAutoRefresh(request) && _cookieStore.HasRefreshToken;
        BufferedContent? bufferedContent = canAttemptRefresh
            ? await BufferedContent.CreateAsync(request.Content, cancellationToken).ConfigureAwait(false)
            : null;

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        ApplyResponseSetCookies(response);

        if (response.StatusCode != HttpStatusCode.Unauthorized || !canAttemptRefresh)
        {
            return response;
        }

        bool refreshed = await TryRefreshSessionAsync(request.RequestUri, initialCookieHeader, cancellationToken)
            .ConfigureAwait(false);

        if (!refreshed)
        {
            return response;
        }

        response.Dispose();

        using HttpRequestMessage retryRequest = CloneRequest(request, bufferedContent);
        AttachCookiesAndGuestId(retryRequest, _cookieStore.BuildCookieHeader());

        HttpResponseMessage retryResponse = await base.SendAsync(retryRequest, cancellationToken).ConfigureAwait(false);
        ApplyResponseSetCookies(retryResponse);
        return retryResponse;
    }

    private async Task<bool> TryRefreshSessionAsync(
        Uri? originalUri,
        string? cookieHeaderBeforeFailure,
        CancellationToken cancellationToken)
    {
        await _cookieStore.RefreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Another concurrent request may already have refreshed the tokens while we waited.
            string? currentCookieHeader = _cookieStore.BuildCookieHeader();
            if (!string.IsNullOrWhiteSpace(currentCookieHeader) &&
                !string.Equals(currentCookieHeader, cookieHeaderBeforeFailure, StringComparison.Ordinal))
            {
                return true;
            }

            if (!_cookieStore.HasRefreshToken)
            {
                return false;
            }

            Uri refreshUri = originalUri is { IsAbsoluteUri: true }
                ? new Uri(originalUri, RefreshPath)
                : new Uri(RefreshPath, UriKind.Relative);

            using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, refreshUri);
            AttachCookiesAndGuestId(refreshRequest, currentCookieHeader);

            using HttpResponseMessage refreshResponse = await base
                .SendAsync(refreshRequest, cancellationToken)
                .ConfigureAwait(false);
            ApplyResponseSetCookies(refreshResponse);

            return refreshResponse.IsSuccessStatusCode;
        }
        finally
        {
            _cookieStore.RefreshLock.Release();
        }
    }

    private void AttachCookiesAndGuestId(HttpRequestMessage request, string? cookieHeader)
    {
        if (!string.IsNullOrWhiteSpace(cookieHeader))
        {
            request.Headers.Remove("Cookie");
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        }

        if (!string.IsNullOrWhiteSpace(_cookieStore.GuestVisitorId))
        {
            request.Headers.Remove("X-Errify-Guest-Id");
            request.Headers.TryAddWithoutValidation("X-Errify-Guest-Id", _cookieStore.GuestVisitorId);
        }
    }

    private void ApplyResponseSetCookies(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookies))
        {
            _cookieStore.ApplySetCookieHeaders(setCookies);
        }
    }

    private static bool ShouldAttemptAutoRefresh(HttpRequestMessage request)
    {
        string? path = request.RequestUri is { IsAbsoluteUri: true }
            ? request.RequestUri.AbsolutePath
            : request.RequestUri?.OriginalString;

        if (string.IsNullOrWhiteSpace(path))
        {
            return true;
        }

        return !path.StartsWith("/api/v1/auth/refresh", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/v1/auth/register", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/v1/auth/forgot-password", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/v1/auth/reset-password", StringComparison.OrdinalIgnoreCase);
    }

    private static HttpRequestMessage CloneRequest(HttpRequestMessage source, BufferedContent? bufferedContent)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri)
        {
            Version = source.Version,
            VersionPolicy = source.VersionPolicy
        };

        foreach (KeyValuePair<string, IEnumerable<string>> header in source.Headers)
        {
            if (string.Equals(header.Key, "Cookie", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (bufferedContent is not null)
        {
            var content = new ByteArrayContent(bufferedContent.Bytes);
            foreach (KeyValuePair<string, IEnumerable<string>> header in bufferedContent.Headers)
            {
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            clone.Content = content;
        }

        return clone;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _disposeInnerHandler)
        {
            base.Dispose(disposing);
        }
    }

    private sealed record BufferedContent(
        byte[] Bytes,
        IReadOnlyList<KeyValuePair<string, IEnumerable<string>>> Headers)
    {
        public static async Task<BufferedContent?> CreateAsync(
            HttpContent? content,
            CancellationToken cancellationToken)
        {
            if (content is null)
            {
                return null;
            }

            byte[] bytes = await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var headers = content.Headers
                .Select(static h => new KeyValuePair<string, IEnumerable<string>>(h.Key, [.. h.Value]))
                .ToArray();

            return new BufferedContent(bytes, headers);
        }
    }
}
