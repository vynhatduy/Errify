using Microsoft.AspNetCore.Http;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Forwards HttpOnly auth cookies to the Backend API (including internal HTTP container links)
/// and captures Set-Cookie headers returned by Auth endpoints.
/// </summary>
public sealed class AuthCookieDelegatingHandler : DelegatingHandler
{
    private readonly AuthCookieStore _cookieStore;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public AuthCookieDelegatingHandler(
        AuthCookieStore cookieStore,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _cookieStore = cookieStore;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        _cookieStore.SeedFromHttpContext(_httpContextAccessor);

        string? cookieHeader = _cookieStore.BuildCookieHeader();
        if (!string.IsNullOrWhiteSpace(cookieHeader))
        {
            request.Headers.Remove("Cookie");
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookies))
        {
            _cookieStore.ApplySetCookieHeaders(setCookies);
        }

        return response;
    }
}
