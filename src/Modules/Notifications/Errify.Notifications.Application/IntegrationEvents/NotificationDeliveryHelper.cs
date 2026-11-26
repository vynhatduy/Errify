using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Domain.Entities;
using Errify.Notifications.Domain.Enums;

namespace Errify.Notifications.Application.IntegrationEvents;

internal static class NotificationDeliveryHelper
{
    public static async Task PersistAndPushAsync(
        INotificationRepository repository,
        INotificationUnitOfWork unitOfWork,
        IRealTimeNotificationSender realTimeSender,
        TimeProvider timeProvider,
        Guid userId,
        string title,
        string message,
        NotificationType type,
        CancellationToken cancellationToken)
    {
        NotificationRecord record = NotificationRecord.Create(
            Guid.NewGuid(),
            userId,
            title,
            message,
            type,
            timeProvider.GetUtcNow());

        await repository.AddAsync(record, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await realTimeSender.SendToUserAsync(record.UserId, record.ToDto(), cancellationToken).ConfigureAwait(false);
    }
}
