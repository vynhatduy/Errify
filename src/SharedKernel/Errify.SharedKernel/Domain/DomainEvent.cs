using System.Text.Json.Serialization;
using Errify.SharedKernel.Messaging;

namespace Errify.SharedKernel.Domain;

public abstract record DomainEvent : INotification
{
    protected DomainEvent(DateTimeOffset occurredOnUtc)
        : this(Guid.NewGuid(), occurredOnUtc)
    {
    }

    protected DomainEvent(Guid eventId, DateTimeOffset occurredOnUtc)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId cannot be empty.", nameof(eventId));
        }

        EventId = eventId;
        OccurredOnUtc = occurredOnUtc;
    }

    protected DomainEvent(TimeProvider timeProvider)
        : this(Guid.NewGuid(), ValidateTimeProvider(timeProvider).GetUtcNow())
    {
    }

    protected DomainEvent(Guid eventId, TimeProvider timeProvider)
        : this(eventId, ValidateTimeProvider(timeProvider).GetUtcNow())
    {
    }

    [JsonInclude]
    public Guid EventId { get; private set; }

    [JsonInclude]
    public DateTimeOffset OccurredOnUtc { get; private set; }

    private static TimeProvider ValidateTimeProvider(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return timeProvider;
    }
}
