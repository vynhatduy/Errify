using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Components.Pages;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class VerifyEmailAndPasswordResetBunitTests
{
    [Fact]
    public void VerifyEmail_WhenNotSignedInAndQueryEmailProvided_ShouldNotRenderEmailInput()
    {
        using var ctx = CreateContext(out IErrifyApiClient _, isAuthenticated: false);

        NavigationManager nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/verify-email?email=pending@errify.vn");

        IRenderedComponent<VerifyEmail> cut = ctx.RenderComponent<VerifyEmail>();

        cut.FindAll("#verify-email-input").Should().BeEmpty();
        cut.FindAll("#verify-otp-input").Should().ContainSingle();
        cut.Markup.Should().Contain("pending@errify.vn");
    }

    [Fact]
    public void VerifyEmail_WhenNotSignedInAndNoEmail_ShouldNotRenderEmailInputAndDisableSubmit()
    {
        using var ctx = CreateContext(out IErrifyApiClient _, isAuthenticated: false);

        IRenderedComponent<VerifyEmail> cut = ctx.RenderComponent<VerifyEmail>();

        cut.FindAll("#verify-email-input").Should().BeEmpty();
        cut.Find("button.verify-submit").HasAttribute("disabled").Should().BeTrue();
        cut.Markup.Should().Contain("Chưa xác định được email cần xác thực");
    }

    [Fact]
    public void VerifyEmail_WhenSignedIn_ShouldNotRenderEmailInput()
    {
        using var ctx = CreateContext(out IErrifyApiClient _, isAuthenticated: true, email: "signedin@errify.vn");

        IRenderedComponent<VerifyEmail> cut = ctx.RenderComponent<VerifyEmail>();

        cut.FindAll("#verify-email-input").Should().BeEmpty();
        cut.Markup.Should().Contain("signedin@errify.vn");
    }

    [Fact]
    public void Login_ShouldRenderForgotPasswordLink()
    {
        using var ctx = CreateContext(out IErrifyApiClient _, isAuthenticated: false);

        IRenderedComponent<Login> cut = ctx.RenderComponent<Login>();

        cut.Find("a[href=\"/forgot-password\"]").TextContent.Should().Contain("Quên mật khẩu?");
    }

    [Fact]
    public async Task ForgotPassword_WhenSubmitted_ShouldCallApiAndShowFiveMinuteNotice()
    {
        using var ctx = CreateContext(out IErrifyApiClient apiClient, isAuthenticated: false);
        apiClient.ForgotPasswordAsync("user@errify.vn", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(200));

        IRenderedComponent<ForgotPassword> cut = ctx.RenderComponent<ForgotPassword>();

        cut.Find("#forgot-email").Change("user@errify.vn");
        await cut.Find("form").SubmitAsync();

        await apiClient.Received(1).ForgotPasswordAsync("user@errify.vn", Arg.Any<string?>(), Arg.Any<CancellationToken>());
        cut.Markup.Should().Contain("5 phút");
    }

    [Fact]
    public async Task ResetPassword_WhenTokenValid_ShouldAllowPasswordResetAndShowSuccess()
    {
        using var ctx = CreateContext(out IErrifyApiClient apiClient, isAuthenticated: false);
        apiClient.ValidateResetPasswordTokenAsync("valid-token", Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(200));
        apiClient.ResetPasswordAsync("valid-token", "NewStrongPass123", Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(200));

        NavigationManager nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/reset-password?token=valid-token");

        IRenderedComponent<ResetPassword> cut = ctx.RenderComponent<ResetPassword>();

        cut.Find("#reset-password").Change("NewStrongPass123");
        cut.Find("#reset-confirm").Change("NewStrongPass123");
        await cut.Find("form").SubmitAsync();

        await apiClient.Received(1).ResetPasswordAsync("valid-token", "NewStrongPass123", Arg.Any<CancellationToken>());
        cut.Markup.Should().Contain("Đặt lại mật khẩu thành công");
    }

    [Fact]
    public void ResetPassword_WhenTokenExpired_ShouldShowErrorAndForgotPasswordLink()
    {
        using var ctx = CreateContext(out IErrifyApiClient apiClient, isAuthenticated: false);
        apiClient.ValidateResetPasswordTokenAsync("expired-token", Arg.Any<CancellationToken>())
            .Returns(ApiResult.Failure(400, new ApiProblemDetails
            {
                Title = "Invalid Reset Token",
                Detail = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn (hiệu lực 5 phút)."
            }));

        NavigationManager nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/reset-password?token=expired-token");

        IRenderedComponent<ResetPassword> cut = ctx.RenderComponent<ResetPassword>();

        cut.FindAll("form").Should().BeEmpty();
        cut.Find("a[href=\"/forgot-password\"]").TextContent.Should().Contain("Yêu cầu liên kết mới");
    }

    private static TestContext CreateContext(
        out IErrifyApiClient apiClient,
        bool isAuthenticated,
        string email = "learner@errify.vn")
    {
        var ctx = new TestContext();
        apiClient = Substitute.For<IErrifyApiClient>();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        if (isAuthenticated)
        {
            var cookieStore = new AuthCookieStore();
            cookieStore.SeedTokens("test-access", "test-refresh");
            apiClient.GetAuthMeAsync(Arg.Any<CancellationToken>())
                .Returns(ApiResult<AuthUserResponse>.Success(
                    new AuthUserResponse(
                        Guid.NewGuid(),
                        email,
                        "Learner",
                        IsEmailVerified: false,
                        RequiresEmailVerification: true),
                    200));

            auth.SetAuthorized(email);
            auth.SetClaims(
                new Claim(ClaimTypes.Email, email),
                new Claim(CookieAuthenticationStateProvider.EmailVerifiedClaimType, "false"),
                new Claim(CookieAuthenticationStateProvider.RequiresEmailVerificationClaimType, "true"));

            ctx.Services.AddSingleton(apiClient);
            ctx.Services.AddSingleton(cookieStore);
            var cookieProvider = new CookieAuthenticationStateProvider(apiClient, cookieStore);
            ctx.Services.AddSingleton(cookieProvider);
            ctx.Services.AddSingleton<AuthenticationStateProvider>(cookieProvider);
            return ctx;
        }
        else
        {
            auth.SetNotAuthorized();
            ctx.Services.AddSingleton(apiClient);
            var cookieStore = new AuthCookieStore();
            var cookieProvider = new CookieAuthenticationStateProvider(apiClient, cookieStore);
            ctx.Services.AddSingleton(cookieStore);
            ctx.Services.AddSingleton(cookieProvider);
            ctx.Services.AddSingleton<AuthenticationStateProvider>(cookieProvider);
            return ctx;
        }
    }
}
