using Errify.Notifications.Domain.Enums;

namespace Errify.Notifications.Application.Abstractions;

public interface IEmailNotificationSender
{
    Task SendNotificationEmailAsync(
        Guid userId,
        string title,
        string message,
        NotificationType type,
        string? actionPath = null,
        string? actionText = null,
        CancellationToken cancellationToken = default);
}
