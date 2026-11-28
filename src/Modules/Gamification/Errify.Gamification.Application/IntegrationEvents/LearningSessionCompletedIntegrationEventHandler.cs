using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.Learning.Contracts;
using Errify.SharedKernel.Messaging;

namespace Errify.Gamification.Application.IntegrationEvents;

public sealed class LearningSessionCompletedIntegrationEventHandler
    : INotificationHandler<LearningSessionCompletedIntegrationEvent>
{
    private readonly IGamificationProfileRepository _repository;
    private readonly IGamificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ICardAwardService? _cardAwardService;

    public LearningSessionCompletedIntegrationEventHandler(
        IGamificationProfileRepository repository,
        IGamificationUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ICardAwardService? cardAwardService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _cardAwardService = cardAwardService;
    }

    public async Task HandleAsync(
        LearningSessionCompletedIntegrationEvent notification,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        int earnedXp = Math.Max(0, notification.Score) * GamificationProfile.XpPerCorrectAnswer;

        GamificationProfile? profile = await _repository
            .FindByUserIdAsync(notification.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            profile = GamificationProfile.Create(Guid.NewGuid(), notification.UserId, now);
            profile.AwardXp(earnedXp, now);
            profile.UpdateStreak(now);
            await _repository.AddAsync(profile, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            profile.AwardXp(earnedXp, now);
            profile.UpdateStreak(now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_cardAwardService is not null)
        {
            await _cardAwardService
                .EvaluateAndAwardAsync(notification.UserId, profile, cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
