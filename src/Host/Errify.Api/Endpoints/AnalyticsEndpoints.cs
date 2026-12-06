using Errify.Analytics.Application.Commands.RecordVisit;
using Errify.Analytics.Application.Models;
using Errify.Analytics.Application.Queries.GetVisitorStats;
using Errify.Api.Infrastructure;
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

        return endpoints;
    }

    private static async Task<IResult> RecordVisitAsync(
        RecordVisitHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        bool isAuthenticated = httpContext.User.Identity?.IsAuthenticated == true;
        Result result = await dispatcher.SendAsync(
            new RecordVisitCommand(request.VisitorId, isAuthenticated),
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

    private sealed record RecordVisitHttpRequest(Guid VisitorId, bool IsAuthenticated = false);
}
