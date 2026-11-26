namespace Errify.Web.Models;

public sealed record GamificationProfileViewModel(
    Guid UserId,
    int TotalXp,
    int CurrentStreak,
    int HighestStreak,
    DateTimeOffset? LastActiveDateUtc);
