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

        string? cookieHeader = _cookieStore.BuildCookieHeader();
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

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookies))
        {
            _cookieStore.ApplySetCookieHeaders(setCookies);
        }

        return response;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _disposeInnerHandler)
        {
            base.Dispose(disposing);
        }
    }
}
