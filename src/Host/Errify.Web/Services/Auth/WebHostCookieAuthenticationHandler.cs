using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Errify.Web.Services.Auth;

public sealed class WebHostCookieAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ErrifyHttpCookie";

    private readonly ServerSideCookieBridge _cookieBridge;
    private readonly IWebHostTokenVerifier _tokenVerifier;

    public WebHostCookieAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ServerSideCookieBridge cookieBridge,
        IWebHostTokenVerifier tokenVerifier)
        : base(options, logger, encoder)
    {
        _cookieBridge = cookieBridge;
        _tokenVerifier = tokenVerifier;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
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

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return AuthenticateResult.NoResult();
        }

        VerifiedHostUser? verifiedUser = await _tokenVerifier
            .VerifyAccessTokenAsync(accessToken, refreshToken, Context.RequestAborted)
            .ConfigureAwait(false);
        if (verifiedUser is null)
        {
            return AuthenticateResult.Fail("Invalid or expired authentication cookie.");
        }

        string bridgeId = _cookieBridge.Store(accessToken, refreshToken);
        string userId = verifiedUser.UserId.ToString();

        var claims = new List<Claim>
        {
            new(ServerSideCookieBridge.BridgeIdClaimType, bridgeId),
            new(ClaimTypes.NameIdentifier, userId),
            new("sub", userId),
            new(ClaimTypes.Role, string.IsNullOrWhiteSpace(verifiedUser.Role) ? "Learner" : verifiedUser.Role)
        };

        if (!string.IsNullOrWhiteSpace(verifiedUser.Email))
        {
            claims.Add(new Claim(ClaimTypes.Name, verifiedUser.Email));
            claims.Add(new Claim(ClaimTypes.Email, verifiedUser.Email));
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticationType: SchemeName,
            nameType: ClaimTypes.Name,
            roleType: ClaimTypes.Role);

        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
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
}
