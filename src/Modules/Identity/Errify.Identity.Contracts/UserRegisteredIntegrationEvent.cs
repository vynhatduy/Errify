using Errify.SharedKernel.Outbox;

namespace Errify.Identity.Contracts;

public sealed record UserRegisteredIntegrationEvent(
    Guid EventId,
    Guid UserId,
    DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
