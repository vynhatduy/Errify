using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Server-side circuit-scoped store for backend HttpOnly auth cookies.
/// Keeps JWT/refresh tokens completely out of browser JS, DOM, and Web Storage.
/// </summary>
public sealed class AuthCookieStore
{
    public const string AccessTokenCookieName = "errify_access_token";
    public const string RefreshTokenCookieName = "errify_refresh_token";
    public const string VisitorCookieName = "errify_vid";
    public const string RefreshedCookiesItemKey = "Errify.RefreshedAuthCookies";

    private readonly ConcurrentDictionary<string, string> _cookies = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private int _seededFromContext;
    private string? _guestVisitorId;

    public bool HasAnyAuthCookie => !_cookies.IsEmpty;

    public bool HasRefreshToken =>
        _cookies.TryGetValue(RefreshTokenCookieName, out string? refreshToken) &&
        !string.IsNullOrWhiteSpace(refreshToken);

    public SemaphoreSlim RefreshLock => _refreshLock;

    public string? GuestVisitorId => _guestVisitorId;

    public void SeedFromHttpContext(IHttpContextAccessor? httpContextAccessor)
    {
        HttpContext? httpContext = httpContextAccessor?.HttpContext;
        if (httpContext is null ||
            Interlocked.CompareExchange(ref _seededFromContext, 1, 0) != 0)
        {
            return;
        }

        if (httpContext.Items.TryGetValue(RefreshedCookiesItemKey, out object? refreshedObj) &&
            refreshedObj is IReadOnlyDictionary<string, string> refreshedCookies)
        {
            if (refreshedCookies.TryGetValue(AccessTokenCookieName, out string? refreshedAccess) &&
                !string.IsNullOrWhiteSpace(refreshedAccess))
            {
                _cookies[AccessTokenCookieName] = refreshedAccess;
            }

            if (refreshedCookies.TryGetValue(RefreshTokenCookieName, out string? refreshedRefresh) &&
                !string.IsNullOrWhiteSpace(refreshedRefresh))
            {
                _cookies[RefreshTokenCookieName] = refreshedRefresh;
            }
        }

        IRequestCookieCollection requestCookies = httpContext.Request.Cookies;
        if (!_cookies.ContainsKey(AccessTokenCookieName) &&
            requestCookies.TryGetValue(AccessTokenCookieName, out string? accessToken) &&
            !string.IsNullOrWhiteSpace(accessToken))
        {
            _cookies[AccessTokenCookieName] = accessToken;
        }

        if (!_cookies.ContainsKey(RefreshTokenCookieName) &&
            requestCookies.TryGetValue(RefreshTokenCookieName, out string? refreshToken) &&
            !string.IsNullOrWhiteSpace(refreshToken))
        {
            _cookies[RefreshTokenCookieName] = refreshToken;
        }

        if (requestCookies.TryGetValue(VisitorCookieName, out string? visitorId) &&
            !string.IsNullOrWhiteSpace(visitorId))
        {
            _guestVisitorId = visitorId.Trim();
        }
        else if (string.IsNullOrWhiteSpace(_guestVisitorId))
        {
            _guestVisitorId = Guid.NewGuid().ToString("N");
        }
    }

    public void SeedTokens(string? accessToken, string? refreshToken)
    {
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            _cookies.TryAdd(AccessTokenCookieName, accessToken);
        }

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            _cookies.TryAdd(RefreshTokenCookieName, refreshToken);
        }
    }

    public void ApplySetCookieHeaders(IEnumerable<string> setCookieHeaders)
    {
        ArgumentNullException.ThrowIfNull(setCookieHeaders);

        foreach (string header in setCookieHeaders)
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

            if (!IsManagedAuthCookie(name))
            {
                continue;
            }

            if (string.IsNullOrEmpty(value) || IsImmediateDeleteDirective(segments))
            {
                _cookies.TryRemove(name, out _);
            }
            else
            {
                _cookies[name] = value;
            }
        }
    }

    public string? BuildCookieHeader()
    {
        if (_cookies.IsEmpty)
        {
            return null;
        }

        return string.Join("; ", _cookies.Select(static kvp => $"{kvp.Key}={kvp.Value}"));
    }

    public void Clear()
    {
        _cookies.Clear();
    }

    private static bool IsManagedAuthCookie(string name)
    {
        return string.Equals(name, AccessTokenCookieName, StringComparison.Ordinal)
            || string.Equals(name, RefreshTokenCookieName, StringComparison.Ordinal);
    }

    private static bool IsImmediateDeleteDirective(string[] segments)
    {
        for (int i = 1; i < segments.Length; i++)
        {
            string directive = segments[i];
            if (directive.StartsWith("max-age=", StringComparison.OrdinalIgnoreCase))
            {
                string rawMaxAge = directive["max-age=".Length..].Trim();
                if (int.TryParse(rawMaxAge, out int maxAge) && maxAge <= 0)
                {
                    return true;
                }
            }
            else if (directive.StartsWith("expires=", StringComparison.OrdinalIgnoreCase) &&
                     directive.Contains("1970", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
