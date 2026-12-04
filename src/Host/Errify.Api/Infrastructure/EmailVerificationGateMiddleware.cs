using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;

namespace Errify.Api.Infrastructure;

internal sealed class EmailVerificationGateMiddleware
{
    private readonly RequestDelegate _next;

    public EmailVerificationGateMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated == true &&
            !httpContext.User.IsInRole(UserRoles.Admin) &&
            !IsAllowedUnverifiedPath(httpContext.Request.Path) &&
            httpContext.User.TryGetUserId(out Guid userId))
        {
            IIdentitySettingsProvider? settingsProvider = httpContext.RequestServices.GetService<IIdentitySettingsProvider>();
            IIdentityRepository? identityRepository = httpContext.RequestServices.GetService<IIdentityRepository>();
            if (settingsProvider is not null && identityRepository is not null)
            {
                EffectiveIdentitySettings settings = await settingsProvider
                    .GetEffectiveSettingsAsync(httpContext.RequestAborted);

                if (settings.RequireEmailVerification)
                {
                    User? user = await identityRepository.FindByIdAsync(userId, httpContext.RequestAborted);
                    if (user is not null && !user.IsEmailVerified)
                    {
                        IResult problem = ProblemResultMapper.ToProblem(
                            IdentityErrors.EmailNotVerified,
                            StatusCodes.Status403Forbidden,
                            "Email Verification Required",
                            httpContext);
                        await problem.ExecuteAsync(httpContext);
                        return;
                    }
                }
            }
        }

        await _next(httpContext);
    }

    private static bool IsAllowedUnverifiedPath(PathString path)
    {
        return path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/v1/analytics/visits", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/metrics", StringComparison.OrdinalIgnoreCase);
    }
}
