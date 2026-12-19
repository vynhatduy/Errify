using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Gamification.Application.Commands.ReviewUserCard;

public sealed record ReviewUserCardCommand(
    Guid UserId,
    Guid CardId,
    bool Remembered) : IRequest<Result<CardDetailDto>>;

public sealed class ReviewUserCardCommandHandler
    : IRequestHandler<ReviewUserCardCommand, Result<CardDetailDto>>
{
    public static readonly Error CardNotOwned = new(
        "Gamification.CardNotOwned",
        "Bạn chưa mở khóa thẻ này nên chưa thể đánh dấu ôn tập.");

    private readonly ICardRepository _cardRepository;
    private readonly ICardAwardService _cardAwardService;
    private readonly IGamificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ReviewUserCardCommandHandler(
        ICardRepository cardRepository,
        ICardAwardService cardAwardService,
        IGamificationUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _cardRepository = cardRepository;
        _cardAwardService = cardAwardService;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<CardDetailDto>> HandleAsync(
        ReviewUserCardCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty || request.CardId == Guid.Empty)
        {
            return Result.Failure<CardDetailDto>(CardNotOwned);
        }

        IReadOnlyList<CardDefinition> definitions = await _cardAwardService
            .EnsureCatalogSyncedAsync(cancellationToken)
            .ConfigureAwait(false);

        CardDefinition? definition = definitions.FirstOrDefault(d => d.Id == request.CardId);
        if (definition is null)
        {
            return Result.Failure<CardDetailDto>(CardNotOwned);
        }

        IReadOnlyList<UserCard> userCards = await _cardRepository
            .GetUserCardsAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        UserCard? owned = userCards.FirstOrDefault(c => c.CardDefinitionId == definition.Id);
        if (owned is null)
        {
            return Result.Failure<CardDetailDto>(CardNotOwned);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        owned.RecordReview(request.Remembered, now);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new CardDetailDto(
            definition.Id,
            definition.Code,
            definition.Title,
            definition.Description,
            definition.Category,
            definition.Rarity,
            definition.IconKey,
            IsOwned: true,
            Math.Max(1, owned.Quantity),
            owned.AwardedAtUtc,
            owned.LastAwardedAtUtc,
            owned.RecipientNumber,
            definition.IssuedCount,
            definition.UnlockHint,
            definition.RelatedErrorPatternCode,
            definition.KnowledgeSummary,
            definition.ExampleIncorrect,
            definition.ExampleCorrect,
            definition.StudyTipVi,
            CanPracticeRelatedContent: !string.IsNullOrWhiteSpace(definition.RelatedErrorPatternCode),
            NextReviewAtUtc: owned.NextReviewAtUtc,
            ReviewIntervalDays: owned.ReviewIntervalDays,
            ReviewCount: owned.ReviewCount,
            LastReviewedAtUtc: owned.LastReviewedAtUtc,
            IsDue: owned.IsDueForReview(now),
            LastRemembered: owned.LastRemembered));
    }
}
