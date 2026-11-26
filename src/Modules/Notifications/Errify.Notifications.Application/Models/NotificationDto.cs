using Errify.Notifications.Domain.Entities;
using Errify.Notifications.Domain.Enums;

namespace Errify.Notifications.Application.Models;

public sealed record NotificationDto(
    Guid Id,
    Guid UserId,
    string Title,
    string Message,
    NotificationType Type,
    bool IsRead,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

internal static class NotificationMappingExtensions
{
    public static NotificationDto ToDto(this NotificationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return new NotificationDto(
            record.Id,
            record.UserId,
            record.Title,
            record.Message,
            record.Type,
            record.IsRead,
            record.CreatedAtUtc,
            record.ReadAtUtc);
    }
}
