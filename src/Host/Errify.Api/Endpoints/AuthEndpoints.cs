using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.ChangeMyPassword;
using Errify.Identity.Application.Commands.ForgotPassword;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.Logout;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.ResendEmailOtp;
using Errify.Identity.Application.Commands.ResetPassword;
using Errify.Identity.Application.Commands.RevokeOtherSessions;
using Errify.Identity.Application.Commands.RevokeSession;
using Errify.Identity.Application.Commands.UpdateMyAccount;
using Errify.Identity.Application.Commands.VerifyEmail;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Queries.GetCurrentAuthUser;
using Errify.Identity.Application.Queries.GetUserSessions;
using Errify.Identity.Application.Queries.ValidatePasswordResetToken;
using Errify.Identity.Infrastructure.Security;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Microsoft.Extensions.Options;

namespace Errify.Api.Endpoints;

internal static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login_policy";
    public const string GlobalAuthConcurrencyPolicy = "global_auth_concurrency";
    public const string AuthStrictRateLimitPolicy = "auth-strict";
    public const string AuthOtpRateLimitPolicy = "auth-otp";

    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/auth")
            .WithTags("Auth");

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimitPolicy)
            .WithMetadata(new AuthConcurrencyRateLimitMetadata(GlobalAuthConcurrencyPolicy));

        group.MapPost("/verify-email", VerifyEmailAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthOtpRateLimitPolicy);

        group.MapPost("/resend-otp", ResendOtpAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthOtpRateLimitPolicy);

        group.MapGet("/verification-policy", GetVerificationPolicyAsync)
            .AllowAnonymous();

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimitPolicy)
            .WithMetadata(new AuthConcurrencyRateLimitMetadata(GlobalAuthConcurrencyPolicy));

        group.MapPost("/refresh", RefreshAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthStrictRateLimitPolicy);

        group.MapPost("/logout", LogoutAsync)
            .AllowAnonymous();

        group.MapGet("/me", GetMeAsync)
            .RequireAuthorization();

        group.MapGet("/account", GetAccountAsync)
            .RequireAuthorization();

        group.MapPatch("/account", UpdateAccountAsync)
            .RequireAuthorization();

        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization()
            .RequireRateLimiting(AuthStrictRateLimitPolicy);

        group.MapGet("/sessions", GetMySessionsAsync)
            .RequireAuthorization();

        group.MapDelete("/sessions/{sessionId:guid}", RevokeMySessionAsync)
            .RequireAuthorization();

        group.MapPost("/sessions/revoke-others", RevokeOtherSessionsAsync)
            .RequireAuthorization();

        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthOtpRateLimitPolicy);

        group.MapGet("/reset-password/validate", ValidateResetPasswordTokenAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthStrictRateLimitPolicy);

        group.MapPost("/reset-password", ResetPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AuthStrictRateLimitPolicy);

        return group;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<RegisterResponse> result = await dispatcher
            .SendAsync(new RegisterCommand(request.Email, request.Password), cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.EmailAlreadyExists
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status422UnprocessableEntity;
            string title = statusCode == StatusCodes.Status409Conflict ? "Conflict" : "Validation Failed";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Created(
            "/api/v1/users/me",
            new
            {
                result.Value.UserId,
                result.Value.Email,
                result.Value.RequiresEmailVerification
            });
    }

    private static async Task<IResult> VerifyEmailAsync(
        VerifyEmailHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher
            .SendAsync(new VerifyEmailCommand(request.Email, request.Token), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == IdentityErrors.ConcurrencyConflict)
            {
                return ProblemResultMapper.ToProblem(
                    result.Error,
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    httpContext);
            }

            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status400BadRequest,
                "Verification Failed",
                httpContext);
        }

        return Results.Ok(new { Verified = true });
    }

    private static async Task<IResult> ResendOtpAsync(
        ResendOtpHttpRequest? request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string email = request?.Email ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) && httpContext.User.TryGetUserId(out Guid userId))
        {
            Result<CurrentAuthUserResponse> current = await dispatcher
                .SendAsync(new GetCurrentAuthUserQuery(userId), cancellationToken);
            if (current.IsSuccess)
            {
                email = current.Value.Email;
            }
        }

        Result result = await dispatcher
            .SendAsync(new ResendEmailOtpCommand(email), cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.OtpCooldownActive
                ? StatusCodes.Status429TooManyRequests
                : result.Error == IdentityErrors.SmtpNotConfigured
                    ? StatusCodes.Status503ServiceUnavailable
                    : StatusCodes.Status400BadRequest;
            string title = result.Error == IdentityErrors.OtpCooldownActive
                ? "Too Many Requests"
                : "Resend OTP Failed";
            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(new { Sent = true });
    }

    private static async Task<IResult> GetVerificationPolicyAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        IIdentitySettingsProvider? settingsProvider = httpContext.RequestServices.GetService<IIdentitySettingsProvider>();
        if (settingsProvider is null)
        {
            return Results.Ok(new { RequireEmailVerification = false });
        }

        EffectiveIdentitySettings settings = await settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken);

        return Results.Ok(new { settings.RequireEmailVerification });
    }

    private static async Task<IResult> LoginAsync(
        LoginHttpRequest request,
        IDispatcher dispatcher,
        IOptions<JwtOptions> jwtOptions,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        (string? clientIp, string? userAgent) = ClientRequestMetadataResolver.Resolve(httpContext);
        Result<LoginResponse> result = await dispatcher
            .SendAsync(new LoginCommand(request.Email, request.Password, clientIp, userAgent), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == IdentityErrors.ConcurrencyConflict)
            {
                return ProblemResultMapper.ToProblem(
                    result.Error,
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    httpContext);
            }

            int statusCode = result.Error == IdentityErrors.AccountLockedOut
                ? StatusCodes.Status423Locked
                : StatusCodes.Status401Unauthorized;
            string title = statusCode == StatusCodes.Status423Locked ? "Account Locked" : "Unauthorized";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        LoginResponse login = result.Value;
        AuthCookieHelper.AppendAuthCookies(
            httpContext.Response,
            login.AccessToken,
            login.AccessTokenExpiresAtUtc,
            login.RefreshToken,
            login.RefreshTokenExpiresAtUtc,
            jwtOptions.Value.CookieDomain);

        return Results.Ok(new
        {
            login.UserId,
            login.Email,
            login.Role,
            login.IsEmailVerified,
            login.RequiresEmailVerification
        });
    }

    private static async Task<IResult> RefreshAsync(
        IDispatcher dispatcher,
        IOptions<JwtOptions> jwtOptions,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out string? rawRefreshToken);
        (string? clientIp, string? userAgent) = ClientRequestMetadataResolver.Resolve(httpContext);

        Result<RefreshTokenResponse> result = await dispatcher
            .SendAsync(new RefreshTokenCommand(rawRefreshToken ?? string.Empty, clientIp, userAgent), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == IdentityErrors.ConcurrencyConflict)
            {
                return ProblemResultMapper.ToProblem(
                    result.Error,
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    httpContext);
            }

            AuthCookieHelper.DeleteAuthCookies(httpContext.Response, jwtOptions.Value.CookieDomain);
            int statusCode = result.Error == IdentityErrors.AccountLockedOut
                ? StatusCodes.Status423Locked
                : StatusCodes.Status401Unauthorized;
            string title = statusCode == StatusCodes.Status423Locked ? "Account Locked" : "Unauthorized";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        RefreshTokenResponse rotated = result.Value;
        AuthCookieHelper.AppendAuthCookies(
            httpContext.Response,
            rotated.AccessToken,
            rotated.AccessTokenExpiresAtUtc,
            rotated.RefreshToken,
            rotated.RefreshTokenExpiresAtUtc,
            jwtOptions.Value.CookieDomain);

        return Results.Ok(new
        {
            rotated.UserId,
            rotated.Email,
            rotated.Role
        });
    }

    private static async Task<IResult> LogoutAsync(
        IDispatcher dispatcher,
        IOptions<JwtOptions> jwtOptions,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out string? rawRefreshToken);
        await dispatcher.SendAsync(new LogoutCommand(rawRefreshToken), cancellationToken);

        AuthCookieHelper.DeleteAuthCookies(httpContext.Response, jwtOptions.Value.CookieDomain);
        return Results.NoContent();
    }

    private static async Task<IResult> GetMeAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<CurrentAuthUserResponse> result = await dispatcher
            .SendAsync(new GetCurrentAuthUserQuery(userId), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status401Unauthorized, "Unauthorized", httpContext)
            : Results.Ok(new
            {
                result.Value.UserId,
                result.Value.Email,
                result.Value.Role,
                result.Value.DisplayName,
                result.Value.Bio,
                result.Value.PhoneNumber,
                result.Value.IsEmailVerified,
                result.Value.CreatedAtUtc,
                result.Value.RequiresEmailVerification
            });
    }

    private static async Task<IResult> GetAccountAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<CurrentAuthUserResponse> result = await dispatcher
            .SendAsync(new GetCurrentAuthUserQuery(userId), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(new UserAccountInfoDto(
                result.Value.UserId,
                result.Value.Email,
                result.Value.DisplayName,
                result.Value.Bio,
                result.Value.PhoneNumber,
                result.Value.Role,
                result.Value.IsEmailVerified,
                result.Value.CreatedAtUtc));
    }

    private static async Task<IResult> UpdateAccountAsync(
        UpdateAccountHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<UserAccountInfoDto> result = await dispatcher.SendAsync(
            new UpdateMyAccountCommand(userId, request.DisplayName, request.Bio, request.PhoneNumber),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.UserNotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status422UnprocessableEntity;
            string title = statusCode == StatusCodes.Status404NotFound ? "Not Found" : "Validation Failed";
            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result result = await dispatcher.SendAsync(
            new ChangeMyPasswordCommand(userId, request.CurrentPassword, request.NewPassword),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.UserNotFound
                ? StatusCodes.Status404NotFound
                : result.Error == IdentityErrors.CurrentPasswordIncorrect
                    ? StatusCodes.Status400BadRequest
                    : StatusCodes.Status422UnprocessableEntity;
            string title = statusCode switch
            {
                StatusCodes.Status404NotFound => "Not Found",
                StatusCodes.Status400BadRequest => "Invalid Password",
                _ => "Validation Failed"
            };

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(new { Changed = true });
    }

    private static async Task<IResult> ForgotPasswordAsync(
        ForgotPasswordHttpRequest request,
        IDispatcher dispatcher,
        IOptions<EmailOptions> emailOptions,
        IHostEnvironment hostEnvironment,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string? resetBaseUrl = ResolveResetBaseUrl(
            emailOptions.Value.WebBaseUrl,
            hostEnvironment.IsDevelopment(),
            httpContext.Request);
        if (string.IsNullOrWhiteSpace(resetBaseUrl))
        {
            return ProblemResultMapper.ToProblem(
                IdentityErrors.SmtpNotConfigured,
                StatusCodes.Status503ServiceUnavailable,
                "Password Reset Unavailable",
                httpContext);
        }

        Result result = await dispatcher.SendAsync(
            new ForgotPasswordCommand(request.Email, resetBaseUrl),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.PasswordResetCooldownActive
                ? StatusCodes.Status429TooManyRequests
                : result.Error == IdentityErrors.SmtpNotConfigured
                    ? StatusCodes.Status503ServiceUnavailable
                    : StatusCodes.Status400BadRequest;
            string title = result.Error == IdentityErrors.PasswordResetCooldownActive
                ? "Too Many Requests"
                : "Forgot Password Failed";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(new { Sent = true });
    }

    private static async Task<IResult> ValidateResetPasswordTokenAsync(
        string? token,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new ValidatePasswordResetTokenQuery(token ?? string.Empty),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status400BadRequest,
                "Invalid Reset Token",
                httpContext);
        }

        return Results.Ok(new { Valid = true });
    }

    private static async Task<IResult> ResetPasswordAsync(
        ResetPasswordHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new ResetPasswordCommand(request.Token, request.NewPassword),
            cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == IdentityErrors.ConcurrencyConflict)
            {
                return ProblemResultMapper.ToProblem(
                    result.Error,
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    httpContext);
            }

            int statusCode = result.Error == IdentityErrors.InvalidPassword
                ? StatusCodes.Status422UnprocessableEntity
                : StatusCodes.Status400BadRequest;
            string title = statusCode == StatusCodes.Status422UnprocessableEntity
                ? "Validation Failed"
                : "Reset Password Failed";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.Ok(new { Reset = true });
    }

    private static async Task<IResult> GetMySessionsAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Guid? currentSessionId = httpContext.User.TryGetSessionId(out Guid sid) ? sid : null;
        Result<IReadOnlyList<UserSessionDto>> result = await dispatcher
            .SendAsync(new GetUserSessionsQuery(userId, currentSessionId), cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> RevokeMySessionAsync(
        Guid sessionId,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Guid? currentSessionId = httpContext.User.TryGetSessionId(out Guid sid) ? sid : null;
        Result result = await dispatcher.SendAsync(
            new RevokeSessionCommand(userId, sessionId, currentSessionId, AllowRevokeCurrent: false, Reason: "Signed out by user"),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.SessionNotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            string title = statusCode == StatusCodes.Status404NotFound ? "Session Not Found" : "Invalid Session Action";
            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> RevokeOtherSessionsAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        if (!httpContext.User.TryGetSessionId(out Guid currentSessionId))
        {
            return ProblemResultMapper.ToProblem(
                IdentityErrors.CurrentSessionRequired,
                StatusCodes.Status400BadRequest,
                "Current Session Required",
                httpContext);
        }

        Result<RevokeSessionsResponse> result = await dispatcher.SendAsync(
            new RevokeOtherSessionsCommand(userId, currentSessionId),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Revoke Sessions Failed", httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static string? ResolveResetBaseUrl(
        string? configuredBaseUrl,
        bool isDevelopment,
        HttpRequest httpRequest)
    {
        if (TryNormalizeAuthority(configuredBaseUrl, out string? configured))
        {
            return configured;
        }

        if (isDevelopment &&
            string.Equals(httpRequest.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return $"{httpRequest.Scheme}://{httpRequest.Host}";
        }

        return null;
    }

    private static bool TryNormalizeAuthority(string? rawUrl, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? authority)
    {
        authority = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return false;
        }

        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        authority = uri.GetLeftPart(UriPartial.Authority);
        return true;
    }

    private sealed record RegisterHttpRequest(string Email, string Password);

    private sealed record VerifyEmailHttpRequest(string Email, string Token);

    private sealed record ResendOtpHttpRequest(string? Email);

    private sealed record LoginHttpRequest(string Email, string Password);

    private sealed record UpdateAccountHttpRequest(string? DisplayName, string? Bio, string? PhoneNumber);

    private sealed record ChangePasswordHttpRequest(string CurrentPassword, string NewPassword);

    private sealed record ForgotPasswordHttpRequest(string Email);

    private sealed record ResetPasswordHttpRequest(string Token, string NewPassword);
}
