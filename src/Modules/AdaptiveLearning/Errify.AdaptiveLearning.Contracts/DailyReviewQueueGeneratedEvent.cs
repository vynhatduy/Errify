using Errify.SharedKernel.Outbox;

namespace Errify.AdaptiveLearning.Contracts;

public sealed record DailyReviewQueueGeneratedEvent(
    Guid EventId,
    Guid QueueId,
    Guid UserId,
    DateOnly ReviewDate,
    int QuestionCount,
    DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
