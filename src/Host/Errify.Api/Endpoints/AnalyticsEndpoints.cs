using Errify.Analytics.Application.Commands.RecordVisit;
using Errify.Analytics.Application.Models;
using Errify.Analytics.Application.Queries.GetAccessTraces;
using Errify.Analytics.Application.Queries.GetVisitorStats;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application.Queries.GetCurrentAuthUser;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AnalyticsEndpoints
{
    public const string VisitRateLimitPolicy = "analytics-visits";

    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/analytics/visits", RecordVisitAsync)
            .WithTags("Analytics")
            .AllowAnonymous()
            .RequireRateLimiting(VisitRateLimitPolicy);

        endpoints.MapGet("/api/v1/admin/analytics/visitors", GetVisitorStatsAsync)
            .WithTags("Admin Analytics")
            .RequireAuthorization("AdminOnly");

        endpoints.MapGet("/api/v1/admin/analytics/traces", GetAccessTracesAsync)
            .WithTags("Admin Analytics")
            .RequireAuthorization("AdminOnly");

        return endpoints;
    }

    private static async Task<IResult> RecordVisitAsync(
        RecordVisitHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        bool isAuthenticated = httpContext.User.Identity?.IsAuthenticated == true;
        Guid? userId = isAuthenticated && httpContext.User.TryGetUserId(out Guid parsedUserId)
            ? parsedUserId
            : null;

        string? userEmail = null;
        if (userId.HasValue)
        {
            string claimEmail = httpContext.User.GetEmail();
            if (!string.IsNullOrWhiteSpace(claimEmail))
            {
                userEmail = claimEmail;
            }
            else
            {
                Result<CurrentAuthUserResponse> current = await dispatcher
                    .SendAsync(new GetCurrentAuthUserQuery(userId.Value), cancellationToken);
                if (current.IsSuccess)
                {
                    userEmail = current.Value.Email;
                }
            }
        }

        (string? clientIp, string? userAgent) = ClientRequestMetadataResolver.Resolve(httpContext);

        Result result = await dispatcher.SendAsync(
            new RecordVisitCommand(
                request.VisitorId,
                isAuthenticated,
                userId,
                userEmail,
                clientIp,
                userAgent,
                request.Path),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Invalid Visit", httpContext)
            : Results.NoContent();
    }

    private static async Task<IResult> GetVisitorStatsAsync(
        int? days,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<VisitorStatsDto> result = await dispatcher.SendAsync(
            new GetVisitorStatsQuery(days ?? 30),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetAccessTracesAsync(
        string? search,
        string? ip,
        bool? authenticatedOnly,
        int? days,
        int? page,
        int? pageSize,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AccessTracePageDto> result = await dispatcher.SendAsync(
            new GetAccessTracesQuery(
                search,
                ip,
                authenticatedOnly,
                days ?? 30,
                page ?? 1,
                pageSize ?? 25),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private sealed record RecordVisitHttpRequest(
        Guid VisitorId,
        bool IsAuthenticated = false,
        string? Path = null);
}
