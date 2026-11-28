using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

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
        DateTimeOffset refreshExpiresAtUtc)
    {
        response.Cookies.Append(
            AuthCookieNames.AccessToken,
            accessToken,
            CreateCookieOptions(accessExpiresAtUtc));

        response.Cookies.Append(
            AuthCookieNames.RefreshToken,
            refreshToken,
            CreateCookieOptions(refreshExpiresAtUtc));
    }

    public static void DeleteAuthCookies(HttpResponse response)
    {
        CookieOptions options = CreateCookieOptions(expires: null);
        response.Cookies.Delete(AuthCookieNames.AccessToken, options);
        response.Cookies.Delete(AuthCookieNames.RefreshToken, options);
    }

    private static CookieOptions CreateCookieOptions(DateTimeOffset? expires)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expires
        };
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
