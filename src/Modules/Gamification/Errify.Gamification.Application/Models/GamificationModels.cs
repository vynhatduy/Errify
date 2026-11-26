using Errify.Gamification.Domain.Entities;

namespace Errify.Gamification.Application.Models;

public sealed record GamificationProfileDto(
    Guid UserId,
    int TotalXp,
    int CurrentStreak,
    int HighestStreak,
    DateTimeOffset? LastActiveDateUtc);

internal static class GamificationMappings
{
    public static GamificationProfileDto ToDto(this GamificationProfile profile)
    {
        return new GamificationProfileDto(
            profile.UserId,
            profile.TotalXp,
            profile.CurrentStreak,
            profile.HighestStreak,
            profile.LastActiveDateUtc);
    }
}
