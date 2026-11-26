using Errify.Notifications.Application.Models;

namespace Errify.Notifications.Application.Abstractions;

public interface IRealTimeNotificationSender
{
    Task SendToUserAsync(
        Guid userId,
        NotificationDto notification,
        CancellationToken cancellationToken = default);
}
