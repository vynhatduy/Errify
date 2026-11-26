using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Gamification.Domain.Entities;

public sealed class GamificationProfile : AggregateRoot
{
    public const int XpPerCorrectAnswer = 10;

    private GamificationProfile()
    {
    }

    private GamificationProfile(Guid id, Guid userId, DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        TotalXp = 0;
        CurrentStreak = 0;
        HighestStreak = 0;
        LastActiveDateUtc = null;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public int TotalXp { get; private set; }

    public int CurrentStreak { get; private set; }

    public int HighestStreak { get; private set; }

    public DateTimeOffset? LastActiveDateUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static GamificationProfile Create(Guid id, Guid userId, DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidProfileId", "GamificationProfile Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidUserId", "User Id cannot be empty.");
        }

        return new GamificationProfile(id, userId, now);
    }

    public void AwardXp(int points, DateTimeOffset now)
    {
        if (points < 0)
        {
            throw new DomainException("Gamification.InvalidXpAmount", "XP points cannot be negative.");
        }

        TotalXp += points;
        UpdatedAtUtc = now;
    }

    public void UpdateStreak(DateTimeOffset now)
    {
        if (LastActiveDateUtc is null)
        {
            CurrentStreak = 1;
            HighestStreak = Math.Max(HighestStreak, 1);
            LastActiveDateUtc = now;
            UpdatedAtUtc = now;
            return;
        }

        int currentDayNumber = DateOnly.FromDateTime(now.UtcDateTime).DayNumber;
        int lastDayNumber = DateOnly.FromDateTime(LastActiveDateUtc.Value.UtcDateTime).DayNumber;
        int dayDelta = currentDayNumber - lastDayNumber;

        if (dayDelta < 0)
        {
            return;
        }

        if (dayDelta == 0)
        {
            if (now > LastActiveDateUtc.Value)
            {
                LastActiveDateUtc = now;
            }

            UpdatedAtUtc = now;
            return;
        }

        CurrentStreak = dayDelta == 1 ? CurrentStreak + 1 : 1;
        HighestStreak = Math.Max(HighestStreak, CurrentStreak);
        LastActiveDateUtc = now;
        UpdatedAtUtc = now;
    }
}
