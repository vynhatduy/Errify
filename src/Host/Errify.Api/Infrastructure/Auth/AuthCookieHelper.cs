using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Errify.SharedKernel.ClientMetadata;

namespace Errify.Api.Infrastructure.Auth;

internal static class AuthCookieNames
{
    public const string AccessToken = "errify_access_token";
    public const string RefreshToken = "errify_refresh_token";
}

internal static class AuthCookieHelper
{
    public static void AppendAuthCookies(
        HttpResponse response,
        string accessToken,
        DateTimeOffset accessExpiresAtUtc,
        string refreshToken,
        DateTimeOffset refreshExpiresAtUtc,
        string? cookieDomain = null)
    {
        response.Cookies.Append(
            AuthCookieNames.AccessToken,
            accessToken,
            CreateCookieOptions(accessExpiresAtUtc, cookieDomain));

        response.Cookies.Append(
            AuthCookieNames.RefreshToken,
            refreshToken,
            CreateCookieOptions(refreshExpiresAtUtc, cookieDomain));
    }

    public static void DeleteAuthCookies(HttpResponse response, string? cookieDomain = null)
    {
        CookieOptions options = CreateCookieOptions(expires: null, cookieDomain);
        response.Cookies.Delete(AuthCookieNames.AccessToken, options);
        response.Cookies.Delete(AuthCookieNames.RefreshToken, options);
    }

    private static CookieOptions CreateCookieOptions(DateTimeOffset? expires, string? cookieDomain)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expires
        };

        if (!string.IsNullOrWhiteSpace(cookieDomain))
        {
            options.Domain = cookieDomain.Trim();
        }

        return options;
    }
}

internal static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal principal, out Guid userId)
    {
        string? rawId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(rawId, out userId);
    }

    public static bool TryGetSessionId(this ClaimsPrincipal principal, out Guid sessionId)
    {
        string? rawSid = principal.FindFirstValue(JwtRegisteredClaimNames.Sid)
            ?? principal.FindFirstValue(ClaimTypes.Sid);

        return Guid.TryParse(rawSid, out sessionId) && sessionId != Guid.Empty;
    }

    public static string GetEmail(this ClaimsPrincipal principal)
    {
        return principal.FindFirstValue(JwtRegisteredClaimNames.Email)
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? string.Empty;
    }

    public static string GetDisplayName(this ClaimsPrincipal principal)
    {
        string? name = principal.FindFirstValue(JwtRegisteredClaimNames.Name)
            ?? principal.FindFirstValue(ClaimTypes.Name)
            ?? principal.FindFirstValue("display_name");

        if (!string.IsNullOrWhiteSpace(name))
        {
            return name.Trim();
        }

        string email = principal.GetEmail();
        if (!string.IsNullOrWhiteSpace(email))
        {
            int atIndex = email.IndexOf('@');
            return atIndex > 0 ? email[..atIndex] : email;
        }

        return "Thành viên Errify";
    }
}

internal static class ClientRequestMetadataResolver
{
    public static (string? IpAddress, string? UserAgent) Resolve(HttpContext httpContext)
    {
        string? remoteIp = httpContext.Connection.RemoteIpAddress?.ToString();
        string? ip = UserAgentParser.NormalizeIpAddress(remoteIp);
        string? ua = UserAgentParser.NormalizeUserAgent(httpContext.Request.Headers.UserAgent.ToString());
        return (ip, ua);
    }
}
