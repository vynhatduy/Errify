using Errify.SharedKernel.Messaging;

namespace Errify.SharedKernel.Outbox;

public interface IIntegrationEvent : INotification
{
    Guid EventId { get; }

    DateTimeOffset OccurredOnUtc { get; }
}
