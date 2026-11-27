using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Errify.Web.Services.Auth;

public sealed class WebHostCookieAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ErrifyHttpCookie";

    private readonly ServerSideCookieBridge _cookieBridge;

    public WebHostCookieAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ServerSideCookieBridge cookieBridge)
        : base(options, logger, encoder)
    {
        _cookieBridge = cookieBridge;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? accessToken = null;
        string? refreshToken = null;

        if (Context.Items.TryGetValue(AuthCookieStore.RefreshedCookiesItemKey, out object? refreshedObj) &&
            refreshedObj is IReadOnlyDictionary<string, string> refreshedCookies)
        {
            refreshedCookies.TryGetValue(AuthCookieStore.AccessTokenCookieName, out accessToken);
            refreshedCookies.TryGetValue(AuthCookieStore.RefreshTokenCookieName, out refreshToken);
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            Context.Request.Cookies.TryGetValue(AuthCookieStore.AccessTokenCookieName, out accessToken);
        }

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            Context.Request.Cookies.TryGetValue(AuthCookieStore.RefreshTokenCookieName, out refreshToken);
        }

        if (string.IsNullOrWhiteSpace(accessToken) && string.IsNullOrWhiteSpace(refreshToken))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        string bridgeId = _cookieBridge.Store(accessToken, refreshToken);
        (string? sub, string? role) = ExtractJwtMetadata(accessToken);

        var claims = new List<Claim>
        {
            new(ServerSideCookieBridge.BridgeIdClaimType, bridgeId),
            new(ClaimTypes.Role, string.IsNullOrWhiteSpace(role) ? "Learner" : role)
        };

        if (!string.IsNullOrWhiteSpace(sub))
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, sub));
            claims.Add(new Claim("sub", sub));
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticationType: SchemeName,
            nameType: ClaimTypes.Name,
            roleType: ClaimTypes.Role);

        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Redirect("/login");
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static (string? Sub, string? Role) ExtractJwtMetadata(string? jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
        {
            return (null, null);
        }

        try
        {
            string[] parts = jwt.Split('.');
            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[1]))
            {
                return (null, null);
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

            string? sub = doc.RootElement.TryGetProperty("sub", out JsonElement subEl) &&
                          subEl.ValueKind == JsonValueKind.String
                ? subEl.GetString()
                : null;

            string? role = doc.RootElement.TryGetProperty("role", out JsonElement roleEl) &&
                           roleEl.ValueKind == JsonValueKind.String
                ? roleEl.GetString()
                : null;

            return (sub, role);
        }
        catch
        {
            return (null, null);
        }
    }
}
