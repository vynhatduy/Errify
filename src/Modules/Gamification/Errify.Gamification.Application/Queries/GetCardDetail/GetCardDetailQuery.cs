using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Gamification.Application.Queries.GetCardDetail;

public sealed record GetCardDetailQuery(Guid CardId, Guid? UserId) : IRequest<Result<CardDetailDto>>;

public sealed class GetCardDetailQueryHandler : IRequestHandler<GetCardDetailQuery, Result<CardDetailDto>>
{
    public static readonly Error CardNotFound = new("Gamification.CardNotFound", "Không tìm thấy thẻ yêu cầu.");

    private readonly ICardAwardService _cardAwardService;
    private readonly ICardRepository _cardRepository;
    private readonly TimeProvider _timeProvider;

    public GetCardDetailQueryHandler(
        ICardAwardService cardAwardService,
        ICardRepository cardRepository,
        TimeProvider? timeProvider = null)
    {
        _cardAwardService = cardAwardService;
        _cardRepository = cardRepository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<Result<CardDetailDto>> HandleAsync(
        GetCardDetailQuery request,
        CancellationToken cancellationToken = default)
    {
        if (request.CardId == Guid.Empty)
        {
            return Result.Failure<CardDetailDto>(CardNotFound);
        }

        IReadOnlyList<CardDefinition> definitions = await _cardAwardService
            .EnsureCatalogSyncedAsync(cancellationToken)
            .ConfigureAwait(false);

        CardDefinition? definition = definitions.FirstOrDefault(d => d.Id == request.CardId);
        if (definition is null)
        {
            return Result.Failure<CardDetailDto>(CardNotFound);
        }

        UserCard? owned = null;
        if (request.UserId.HasValue && request.UserId.Value != Guid.Empty)
        {
            IReadOnlyList<UserCard> userCards = await _cardRepository
                .GetUserCardsAsync(request.UserId.Value, cancellationToken)
                .ConfigureAwait(false);

            owned = userCards.FirstOrDefault(c => c.CardDefinitionId == definition.Id);
        }

        bool isOwned = owned is not null;
        DateTimeOffset now = _timeProvider.GetUtcNow();
        bool isDue = isOwned && !string.IsNullOrWhiteSpace(definition.RelatedErrorPatternCode) && owned!.IsDueForReview(now);
        return Result.Success(new CardDetailDto(
            definition.Id,
            definition.Code,
            definition.Title,
            definition.Description,
            definition.Category,
            definition.Rarity,
            definition.IconKey,
            isOwned,
            isOwned ? Math.Max(1, owned!.Quantity) : 0,
            owned?.AwardedAtUtc,
            owned?.LastAwardedAtUtc,
            owned?.RecipientNumber,
            definition.IssuedCount,
            definition.UnlockHint,
            definition.RelatedErrorPatternCode,
            definition.KnowledgeSummary,
            definition.ExampleIncorrect,
            definition.ExampleCorrect,
            definition.StudyTipVi,
            CanPracticeRelatedContent: !string.IsNullOrWhiteSpace(definition.RelatedErrorPatternCode),
            NextReviewAtUtc: owned?.NextReviewAtUtc,
            ReviewIntervalDays: owned?.ReviewIntervalDays ?? 0,
            ReviewCount: owned?.ReviewCount ?? 0,
            LastReviewedAtUtc: owned?.LastReviewedAtUtc,
            IsDue: isDue,
            LastRemembered: owned?.LastRemembered));
    }
}
