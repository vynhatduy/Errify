using Errify.SharedKernel.Outbox;

namespace Errify.Learning.Contracts;

public sealed record QuestionFailedIntegrationEvent(
    Guid EventId,
    Guid SessionId,
    Guid UserId,
    Guid QuestionId,
    Guid SubmittedAnswerOptionId,
    IReadOnlyList<string> ErrorPatternCodes,
    DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
