using System.Text.Json;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class IdempotentNotificationHandler<TNotification> : INotificationHandler<TNotification>
    where TNotification : INotification
{
    private readonly INotificationHandler<TNotification> _innerHandler;
    private readonly IInboxStore _inboxStore;
    private readonly TimeProvider _timeProvider;

    public IdempotentNotificationHandler(
        INotificationHandler<TNotification> innerHandler,
        IInboxStore inboxStore,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(innerHandler);
        ArgumentNullException.ThrowIfNull(inboxStore);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _innerHandler = innerHandler;
        _inboxStore = inboxStore;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(TNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        (Guid messageId, DateTimeOffset occurredOnUtc) = ExtractMetadata(notification);
        Type innerType = _innerHandler.GetType();
        string handlerName = innerType.FullName ?? innerType.Name;

        Type notificationType = notification.GetType();
        string typeName = notificationType.AssemblyQualifiedName
            ?? notificationType.FullName
            ?? notificationType.Name;
        string content = JsonSerializer.Serialize(notification, notificationType);

        var claim = new InboxMessage(
            Guid.NewGuid(),
            messageId,
            handlerName,
            typeName,
            content,
            occurredOnUtc);

        if (!await _inboxStore.TryClaimAsync(claim, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await _innerHandler.HandleAsync(notification, cancellationToken).ConfigureAwait(false);
            await _inboxStore.MarkProcessedAsync(messageId, handlerName, _timeProvider.GetUtcNow(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            await _inboxStore.ReleaseClaimAsync(messageId, handlerName, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static (Guid MessageId, DateTimeOffset OccurredOnUtc) ExtractMetadata(TNotification notification)
    {
        return notification switch
        {
            DomainEvent domainEvent => (domainEvent.EventId, domainEvent.OccurredOnUtc),
            IIntegrationEvent integrationEvent => (integrationEvent.EventId, integrationEvent.OccurredOnUtc),
            _ => throw new InvalidOperationException(
                $"Notification '{notification.GetType().FullName}' must derive from DomainEvent or implement IIntegrationEvent to support Inbox idempotency.")
        };
    }
}
