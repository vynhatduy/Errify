using Errify.Notifications.Domain.Entities;

namespace Errify.Notifications.Application.Abstractions;

public interface INotificationRepository
{
    Task AddAsync(NotificationRecord record, CancellationToken cancellationToken = default);

    Task<NotificationRecord?> FindByIdForUserAsync(
        Guid notificationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationRecord>> GetByUserIdAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default);
}
