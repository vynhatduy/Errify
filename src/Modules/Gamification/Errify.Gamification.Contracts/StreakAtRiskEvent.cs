using Errify.SharedKernel.Outbox;

namespace Errify.Gamification.Contracts;

public sealed record StreakAtRiskEvent(
    Guid EventId,
    Guid UserId,
    int CurrentStreak,
    DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
