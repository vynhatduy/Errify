using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Gamification.Application.Queries.GetCardCatalog;

public sealed record GetCardCatalogQuery() : IRequest<Result<MyCardsCollectionDto>>;

public sealed class GetCardCatalogQueryHandler : IRequestHandler<GetCardCatalogQuery, Result<MyCardsCollectionDto>>
{
    private readonly ICardAwardService _cardAwardService;

    public GetCardCatalogQueryHandler(ICardAwardService cardAwardService)
    {
        _cardAwardService = cardAwardService;
    }

    public async Task<Result<MyCardsCollectionDto>> HandleAsync(
        GetCardCatalogQuery request,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CardDefinition> definitions = await _cardAwardService
            .EnsureCatalogSyncedAsync(cancellationToken)
            .ConfigureAwait(false);

        List<UserCardItemDto> items = definitions
            .OrderBy(static d => d.Category)
            .ThenBy(static d => d.Rarity)
            .ThenBy(static d => d.UnlockThreshold)
            .ThenBy(static d => d.Title, StringComparer.Ordinal)
            .Select(static d => new UserCardItemDto(
                d.Id,
                d.Code,
                d.Title,
                d.Description,
                d.Category,
                d.Rarity,
                d.IconKey,
                IsOwned: false,
                Quantity: 0,
                AwardedAtUtc: null,
                LastAwardedAtUtc: null,
                RecipientNumber: null,
                TotalIssuedCount: d.IssuedCount,
                UnlockHint: d.UnlockHint,
                RelatedErrorPatternCode: d.RelatedErrorPatternCode,
                KnowledgeSummary: d.KnowledgeSummary,
                ExampleIncorrect: d.ExampleIncorrect,
                ExampleCorrect: d.ExampleCorrect,
                StudyTipVi: d.StudyTipVi))
            .ToList();

        return Result.Success(new MyCardsCollectionDto(0, items.Count, items));
    }
}
