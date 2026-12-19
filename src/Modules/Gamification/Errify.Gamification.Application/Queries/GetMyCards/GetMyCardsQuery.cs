using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Gamification.Application.Queries.GetMyCards;

public sealed record GetMyCardsQuery(Guid UserId) : IRequest<Result<MyCardsCollectionDto>>;

public sealed class GetMyCardsQueryHandler : IRequestHandler<GetMyCardsQuery, Result<MyCardsCollectionDto>>
{
    private readonly IGamificationProfileRepository _profileRepository;
    private readonly ICardRepository _cardRepository;
    private readonly ICardAwardService _cardAwardService;
    private readonly TimeProvider _timeProvider;

    public GetMyCardsQueryHandler(
        IGamificationProfileRepository profileRepository,
        ICardRepository cardRepository,
        ICardAwardService cardAwardService,
        TimeProvider? timeProvider = null)
    {
        _profileRepository = profileRepository;
        _cardRepository = cardRepository;
        _cardAwardService = cardAwardService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<Result<MyCardsCollectionDto>> HandleAsync(
        GetMyCardsQuery request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Success(new MyCardsCollectionDto(0, 0, []));
        }

        GamificationProfile? profile = await _profileRepository
            .FindByUserIdAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        await _cardAwardService
            .EvaluateAndAwardAsync(request.UserId, profile, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<CardDefinition> definitions = await _cardRepository
            .GetAllDefinitionsAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<UserCard> userCards = await _cardRepository
            .GetUserCardsAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, UserCard> ownedByCardId = userCards.ToDictionary(static c => c.CardDefinitionId);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        List<UserCardItemDto> items = definitions
            .OrderBy(static d => d.Category)
            .ThenBy(static d => d.Rarity)
            .ThenBy(static d => d.UnlockThreshold)
            .ThenBy(static d => d.Title, StringComparer.Ordinal)
            .Select(d =>
            {
                bool isOwned = ownedByCardId.TryGetValue(d.Id, out UserCard? owned);
                bool isKnowledgeCard = !string.IsNullOrWhiteSpace(d.RelatedErrorPatternCode);
                bool isDue = isOwned && isKnowledgeCard && owned!.IsDueForReview(now);
                return new UserCardItemDto(
                    d.Id,
                    d.Code,
                    d.Title,
                    d.Description,
                    d.Category,
                    d.Rarity,
                    d.IconKey,
                    isOwned,
                    isOwned ? Math.Max(1, owned!.Quantity) : 0,
                    owned?.AwardedAtUtc,
                    owned?.LastAwardedAtUtc,
                    owned?.RecipientNumber,
                    d.IssuedCount,
                    d.UnlockHint,
                    d.RelatedErrorPatternCode,
                    d.KnowledgeSummary,
                    d.ExampleIncorrect,
                    d.ExampleCorrect,
                    d.StudyTipVi,
                    owned?.NextReviewAtUtc,
                    owned?.ReviewIntervalDays ?? 0,
                    owned?.ReviewCount ?? 0,
                    owned?.LastReviewedAtUtc,
                    isDue,
                    owned?.LastRemembered);
            })
            .ToList();

        int ownedCount = items.Count(static i => i.IsOwned);
        int dueCount = items.Count(static i => i.IsDue);
        return Result.Success(new MyCardsCollectionDto(ownedCount, items.Count, items, dueCount));
    }
}
