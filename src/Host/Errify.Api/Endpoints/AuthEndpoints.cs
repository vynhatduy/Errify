using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.ChangeMyPassword;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.Logout;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.ResendEmailOtp;
using Errify.Identity.Application.Commands.UpdateMyAccount;
using Errify.Identity.Application.Commands.VerifyEmail;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Queries.GetCurrentAuthUser;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/auth")
            .WithTags("Auth");

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous();

        group.MapPost("/verify-email", VerifyEmailAsync)
            .AllowAnonymous();

        group.MapPost("/resend-otp", ResendOtpAsync)
            .AllowAnonymous();

        group.MapGet("/verification-policy", GetVerificationPolicyAsync)
            .AllowAnonymous();

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous();

        group.MapPost("/refresh", RefreshAsync)
            .AllowAnonymous();

        group.MapPost("/logout", LogoutAsync)
            .AllowAnonymous();

        group.MapGet("/me", GetMeAsync)
            .RequireAuthorization();

        group.MapGet("/account", GetAccountAsync)
            .RequireAuthorization();

        group.MapPatch("/account", UpdateAccountAsync)
            .RequireAuthorization();

        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization();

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
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<LoginResponse> result = await dispatcher
            .SendAsync(new LoginCommand(request.Email, request.Password), cancellationToken);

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
            login.RefreshTokenExpiresAtUtc);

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
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out string? rawRefreshToken);

        Result<RefreshTokenResponse> result = await dispatcher
            .SendAsync(new RefreshTokenCommand(rawRefreshToken ?? string.Empty), cancellationToken);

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

            AuthCookieHelper.DeleteAuthCookies(httpContext.Response);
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
            rotated.RefreshTokenExpiresAtUtc);

        return Results.Ok(new
        {
            rotated.UserId,
            rotated.Email,
            rotated.Role
        });
    }

    private static async Task<IResult> LogoutAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Request.Cookies.TryGetValue(AuthCookieNames.RefreshToken, out string? rawRefreshToken);
        await dispatcher.SendAsync(new LogoutCommand(rawRefreshToken), cancellationToken);

        AuthCookieHelper.DeleteAuthCookies(httpContext.Response);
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

    private sealed record RegisterHttpRequest(string Email, string Password);

    private sealed record VerifyEmailHttpRequest(string Email, string Token);

    private sealed record ResendOtpHttpRequest(string? Email);

    private sealed record LoginHttpRequest(string Email, string Password);

    private sealed record UpdateAccountHttpRequest(string? DisplayName, string? Bio, string? PhoneNumber);

    private sealed record ChangePasswordHttpRequest(string CurrentPassword, string NewPassword);
}
