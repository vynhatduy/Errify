using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Gamification.Application.Commands.ReviewUserCard;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Queries.GetCardCatalog;
using Errify.Gamification.Application.Queries.GetCardDetail;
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
        group.MapPost("/cards/{cardId:guid}/review", ReviewMyCardAsync);

        RouteGroupBuilder publicCardsGroup = endpoints.MapGroup("/api/v1/gamification/cards")
            .WithTags("Gamification Cards")
            .AllowAnonymous();

        publicCardsGroup.MapGet("/", GetCardsCatalogOrCollectionAsync);
        publicCardsGroup.MapGet("/{cardId:guid}", GetCardDetailAsync);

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

    private static async Task<IResult> ReviewMyCardAsync(
        Guid cardId,
        ReviewUserCardHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<CardDetailDto> result = await dispatcher.SendAsync(
            new ReviewUserCardCommand(userId, cardId, request.Remembered),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status404NotFound,
                "Card Review Failed",
                httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetCardsCatalogOrCollectionAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (httpContext.User.TryGetUserId(out Guid userId))
        {
            Result<MyCardsCollectionDto> ownedResult = await dispatcher.SendAsync(
                new GetMyCardsQuery(userId),
                cancellationToken);

            return Results.Ok(ownedResult.Value);
        }

        Result<MyCardsCollectionDto> catalogResult = await dispatcher.SendAsync(
            new GetCardCatalogQuery(),
            cancellationToken);

        return Results.Ok(catalogResult.Value);
    }

    private static async Task<IResult> GetCardDetailAsync(
        Guid cardId,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? userId = httpContext.User.TryGetUserId(out Guid parsedUserId) ? parsedUserId : null;

        Result<CardDetailDto> result = await dispatcher.SendAsync(
            new GetCardDetailQuery(cardId, userId),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status404NotFound,
                "Card Not Found",
                httpContext);
        }

        return Results.Ok(result.Value);
    }

    private sealed record ReviewUserCardHttpRequest(bool Remembered);
}
