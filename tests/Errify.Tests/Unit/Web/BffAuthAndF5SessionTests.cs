using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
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
