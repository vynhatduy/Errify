using Errify.Api.Infrastructure.Auth;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Queries.GetMyCards;
using Errify.Gamification.Application.Queries.GetMyGamificationProfile;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class GamificationEndpoints
{
    public static RouteGroupBuilder MapGamificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/gamification/me")
            .WithTags("Gamification")
            .RequireAuthorization();

        group.MapGet("/", GetMyGamificationAsync);
        group.MapGet("/cards", GetMyCardsAsync);

        return group;
    }

    private static async Task<IResult> GetMyGamificationAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<GamificationProfileDto> result = await dispatcher.SendAsync(
            new GetMyGamificationProfileQuery(userId),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetMyCardsAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<MyCardsCollectionDto> result = await dispatcher.SendAsync(
            new GetMyCardsQuery(userId),
            cancellationToken);

        return Results.Ok(result.Value);
    }
}
