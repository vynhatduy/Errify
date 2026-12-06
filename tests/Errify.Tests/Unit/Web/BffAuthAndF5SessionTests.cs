using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class BffAuthAndF5SessionTests
{
    [Fact]
    public async Task CookieAuthenticationStateProvider_SimulatingF5WithHttpContextCookie_ShouldPreserveUserAndAdminRole()
    {
        var userId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Cookie = "errify_access_token=jwt-fresh; errify_refresh_token=ref-fresh";

        IHttpContextAccessor httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(httpContext);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAuthMeAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<AuthUserResponse>.Success(
                new AuthUserResponse(userId, "admin@errify.vn", "Admin"),
                200));

        // Fresh circuit store & provider (simulates full browser F5 / Ctrl+F5 reload)
        var storeAfterReload = new AuthCookieStore();
        var providerAfterReload = new CookieAuthenticationStateProvider(apiClient, storeAfterReload, httpContextAccessor);

        AuthenticationState state = await providerAfterReload.GetAuthenticationStateAsync();

        state.User.Identity.Should().NotBeNull();
        state.User.Identity!.IsAuthenticated.Should().BeTrue();
        state.User.Identity.Name.Should().Be("admin@errify.vn");
        state.User.IsInRole("Admin").Should().BeTrue();
        state.User.FindFirst(ClaimTypes.Role)?.Value.Should().Be("Admin");
        storeAfterReload.HasAnyAuthCookie.Should().BeTrue();
    }

    [Fact]
    public void AuthCookieStore_ShouldPrioritizeRefreshedCookiesFromHttpContextItems()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Cookie = "errify_access_token=stale-jwt; errify_refresh_token=stale-refresh";
        httpContext.Items[AuthCookieStore.RefreshedCookiesItemKey] = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [AuthCookieStore.AccessTokenCookieName] = "new-jwt",
            [AuthCookieStore.RefreshTokenCookieName] = "new-refresh"
        };

        IHttpContextAccessor accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var store = new AuthCookieStore();
        store.SeedFromHttpContext(accessor);

        string? header = store.BuildCookieHeader();
        header.Should().Contain("errify_access_token=new-jwt");
        header.Should().Contain("errify_refresh_token=new-refresh");
        header.Should().NotContain("stale-jwt");
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    public void ForwardManagedSetCookies_ShouldPreserveSecureInProdOrHttps_AndAllowHttpOnlyInLocalDev(
        bool isDevelopment,
        bool isHttps,
        bool expectSecureAttribute)
    {
        var backendResponse = new HttpResponseMessage(HttpStatusCode.OK);
        backendResponse.Headers.TryAddWithoutValidation(
            "Set-Cookie",
            "errify_access_token=jwt-123; path=/; secure; samesite=strict; httponly");

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = isHttps ? "https" : "http";

        IHostEnvironment hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(isDevelopment ? Environments.Development : Environments.Production);

        Dictionary<string, string> captured = BffAuthEndpoints.ForwardManagedSetCookies(
            backendResponse,
            httpContext,
            hostEnv);

        captured.Should().ContainKey(AuthCookieStore.AccessTokenCookieName).WhoseValue.Should().Be("jwt-123");
        string setCookie = httpContext.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=strict");

        if (expectSecureAttribute)
        {
            setCookie.Should().Contain("secure");
        }
        else
        {
            setCookie.Should().NotContain("secure");
        }
    }

    [Fact]
    public void AuthSessionRefreshMiddleware_IsJwtExpiringSoon_ShouldDetectExpiringVsFreshTokens()
    {
        DateTimeOffset now = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        string soonJwt = BuildFakeJwt(now.AddSeconds(10));
        string freshJwt = BuildFakeJwt(now.AddMinutes(10));

        AuthSessionRefreshMiddleware.IsJwtExpiringSoon(soonJwt, now, TimeSpan.FromSeconds(30)).Should().BeTrue();
        AuthSessionRefreshMiddleware.IsJwtExpiringSoon(freshJwt, now, TimeSpan.FromSeconds(30)).Should().BeFalse();
    }

    [Fact]
    public async Task CookieAuthenticationStateProvider_InInteractiveCircuitWithNullHttpContext_ShouldResolveViaHostBridge()
    {
        var userId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var bridge = new ServerSideCookieBridge(memoryCache);
        string bridgeId = bridge.Store("jwt-circuit-ok", "refresh-circuit-ok");

        var bridgePrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ServerSideCookieBridge.BridgeIdClaimType, bridgeId)],
            "ErrifyCookieBridge"));

        IHttpContextAccessor nullHttpContextAccessor = Substitute.For<IHttpContextAccessor>();
        nullHttpContextAccessor.HttpContext.Returns((HttpContext?)null);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAuthMeAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<AuthUserResponse>.Success(
                new AuthUserResponse(userId, "admin@errify.vn", "Admin"),
                200));

        var circuitStore = new AuthCookieStore();
        var provider = new CookieAuthenticationStateProvider(
            apiClient,
            circuitStore,
            nullHttpContextAccessor,
            bridge);

        ((IHostEnvironmentAuthenticationStateProvider)provider)
            .SetAuthenticationState(Task.FromResult(new AuthenticationState(bridgePrincipal)));

        AuthenticationState circuitState = await provider.GetAuthenticationStateAsync();

        circuitState.User.Identity.Should().NotBeNull();
        circuitState.User.Identity!.IsAuthenticated.Should().BeTrue();
        circuitState.User.Identity.Name.Should().Be("admin@errify.vn");
        circuitState.User.IsInRole("Admin").Should().BeTrue();
        circuitStore.BuildCookieHeader().Should().Contain("errify_access_token=jwt-circuit-ok");
    }

    [Fact]
    public async Task WebHostCookieAuthenticationHandler_ShouldRedirectWhenNoCookies_AndAuthenticateWithRoleAndBridgeWhenPresent()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var bridge = new ServerSideCookieBridge(memoryCache);
        IOptionsMonitor<AuthenticationSchemeOptions> optionsMonitor = Substitute.For<IOptionsMonitor<AuthenticationSchemeOptions>>();
        optionsMonitor.Get(WebHostCookieAuthenticationHandler.SchemeName).Returns(new AuthenticationSchemeOptions());
        optionsMonitor.CurrentValue.Returns(new AuthenticationSchemeOptions());

        var scheme = new AuthenticationScheme(
            WebHostCookieAuthenticationHandler.SchemeName,
            displayName: null,
            typeof(WebHostCookieAuthenticationHandler));

        // 1. Anonymous context -> NoResult & Challenge redirects to /login
        IWebHostTokenVerifier tokenVerifier = Substitute.For<IWebHostTokenVerifier>();
        var anonContext = new DefaultHttpContext();
        var anonHandler = new WebHostCookieAuthenticationHandler(
            optionsMonitor,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            bridge,
            tokenVerifier);
        await anonHandler.InitializeAsync(scheme, anonContext);

        AuthenticateResult anonResult = await anonHandler.AuthenticateAsync();
        anonResult.Succeeded.Should().BeFalse();

        await anonHandler.ChallengeAsync(null);
        anonContext.Response.StatusCode.Should().Be(302);
        anonContext.Response.Headers.Location.ToString().Should().Be("/login");

        // 2. Forged unsigned Admin cookie -> rejected when backend verifier returns null
        string header = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\"}"));
        string payload = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            sub = "dddddddd-dddd-dddd-dddd-dddddddddddd",
            role = "Admin",
            exp = 2000000000L
        })));
        string forgedJwt = $"{header}.{payload}.forged-sig";

        tokenVerifier.VerifyAccessTokenAsync(forgedJwt, "ref-forged", Arg.Any<CancellationToken>())
            .Returns((VerifiedHostUser?)null);

        var forgedContext = new DefaultHttpContext();
        forgedContext.Request.Headers.Cookie = $"errify_access_token={forgedJwt}; errify_refresh_token=ref-forged";

        var forgedHandler = new WebHostCookieAuthenticationHandler(
            optionsMonitor,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            bridge,
            tokenVerifier);
        await forgedHandler.InitializeAsync(scheme, forgedContext);

        AuthenticateResult forgedResult = await forgedHandler.AuthenticateAsync();
        forgedResult.Succeeded.Should().BeFalse();

        // 3. Verified Admin cookie -> Success with BridgeId + Admin Role from verifier
        string jwt = $"{header}.{payload}.verified-sig";
        var adminUserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        tokenVerifier.VerifyAccessTokenAsync(jwt, "ref-admin", Arg.Any<CancellationToken>())
            .Returns(new VerifiedHostUser(adminUserId, "admin@errify.vn", "Admin"));

        var adminContext = new DefaultHttpContext();
        adminContext.Request.Headers.Cookie = $"errify_access_token={jwt}; errify_refresh_token=ref-admin";

        var adminHandler = new WebHostCookieAuthenticationHandler(
            optionsMonitor,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            bridge,
            tokenVerifier);
        await adminHandler.InitializeAsync(scheme, adminContext);

        AuthenticateResult adminResult = await adminHandler.AuthenticateAsync();
        adminResult.Succeeded.Should().BeTrue();
        adminResult.Principal.Should().NotBeNull();
        adminResult.Principal!.IsInRole("Admin").Should().BeTrue();

        string? bridgeId = adminResult.Principal.FindFirstValue(ServerSideCookieBridge.BridgeIdClaimType);
        bridge.TryGet(bridgeId, out string? access, out string? refresh).Should().BeTrue();
        access.Should().Be(jwt);
        refresh.Should().Be("ref-admin");
    }

    private static string BuildFakeJwt(DateTimeOffset exp)
    {
        string header = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\"}"));
        string payload = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { exp = exp.ToUnixTimeSeconds() })));
        return $"{header}.{payload}.sig";
    }

    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
