namespace Errify.Gamification.Contracts;

public interface IGamificationXpGateway
{
    Task<int> AwardXpAndTouchStreakAsync(
        Guid userId,
        int points,
        CancellationToken cancellationToken = default);
}
