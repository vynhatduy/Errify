using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.Logout;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.VerifyEmail;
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

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous();

        group.MapPost("/refresh", RefreshAsync)
            .AllowAnonymous();

        group.MapPost("/logout", LogoutAsync)
            .AllowAnonymous();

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
                result.Value.Email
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
            login.Email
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
            rotated.Email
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

    private sealed record RegisterHttpRequest(string Email, string Password);

    private sealed record VerifyEmailHttpRequest(string Email, string Token);

    private sealed record LoginHttpRequest(string Email, string Password);
}
