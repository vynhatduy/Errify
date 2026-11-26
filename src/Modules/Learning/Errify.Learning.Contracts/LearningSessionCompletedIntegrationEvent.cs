using Errify.SharedKernel.Outbox;

namespace Errify.Learning.Contracts;

public sealed record LearningSessionCompletedIntegrationEvent(
    Guid EventId,
    Guid SessionId,
    Guid UserId,
    int Score,
    int TotalQuestions,
    DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
