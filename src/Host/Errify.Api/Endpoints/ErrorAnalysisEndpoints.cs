using Errify.Api.Infrastructure.Auth;
using Errify.ErrorAnalysis.Application.Models;
using Errify.ErrorAnalysis.Application.Queries.GetMyErrorAnalysis;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class ErrorAnalysisEndpoints
{
    public static RouteGroupBuilder MapErrorAnalysisEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/error-analysis/me")
            .WithTags("Error Analysis")
            .RequireAuthorization();

        group.MapGet("/", GetMyErrorAnalysisAsync);

        return group;
    }

    private static async Task<IResult> GetMyErrorAnalysisAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<IReadOnlyList<UserErrorSummaryDto>> result = await dispatcher.SendAsync(
            new GetMyErrorAnalysisQuery(userId),
            cancellationToken);

        return Results.Ok(result.Value);
    }
}
