using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Contracts;
using Errify.Gamification.Domain.Entities;

namespace Errify.Gamification.Infrastructure.Contracts;

public sealed class GamificationXpGateway : IGamificationXpGateway
{
    private readonly IGamificationProfileRepository _profileRepository;
    private readonly IGamificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public GamificationXpGateway(
        IGamificationProfileRepository profileRepository,
        IGamificationUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _profileRepository = profileRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<int> AwardXpAndTouchStreakAsync(
        Guid userId,
        int points,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || points <= 0)
        {
            return 0;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        GamificationProfile? profile = await _profileRepository
            .FindByUserIdAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            profile = GamificationProfile.Create(Guid.NewGuid(), userId, now);
            await _profileRepository.AddAsync(profile, cancellationToken).ConfigureAwait(false);
        }

        profile.AwardXp(points, now);
        profile.UpdateStreak(now);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return profile.TotalXp;
    }
}
