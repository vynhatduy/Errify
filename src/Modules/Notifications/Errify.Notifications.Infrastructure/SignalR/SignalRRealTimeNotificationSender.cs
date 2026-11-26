using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Application.Models;
using Microsoft.AspNetCore.SignalR;

namespace Errify.Notifications.Infrastructure.SignalR;

internal sealed class SignalRRealTimeNotificationSender : IRealTimeNotificationSender
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public SignalRRealTimeNotificationSender(IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task SendToUserAsync(
        Guid userId,
        NotificationDto notification,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return _hubContext.Clients
            .User(userId.ToString())
            .SendAsync(NotificationHub.ReceiveNotificationMethod, notification, cancellationToken);
    }
}
