using Errify.Notifications.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Notifications.Domain.Entities;

public sealed class NotificationRecord : AggregateRoot
{
    public const int MaxTitleLength = 200;
    public const int MaxMessageLength = 1000;

    private NotificationRecord()
    {
    }

    private NotificationRecord(
        Guid id,
        Guid userId,
        string title,
        string message,
        NotificationType type,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        Title = title;
        Message = message;
        Type = type;
        IsRead = false;
        CreatedAtUtc = createdAtUtc;
        ReadAtUtc = null;
    }

    public Guid UserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public NotificationType Type { get; private set; }

    public bool IsRead { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ReadAtUtc { get; private set; }

    public static NotificationRecord Create(
        Guid id,
        Guid userId,
        string title,
        string message,
        NotificationType type,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Notifications.InvalidNotificationId", "Notification Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Notifications.InvalidUserId", "User Id cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Notifications.InvalidTitle", "Notification title cannot be empty.");
        }

        string trimmedTitle = title.Trim();
        if (trimmedTitle.Length > MaxTitleLength)
        {
            throw new DomainException(
                "Notifications.TitleTooLong",
                $"Notification title cannot exceed {MaxTitleLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new DomainException("Notifications.InvalidMessage", "Notification message cannot be empty.");
        }

        string trimmedMessage = message.Trim();
        if (trimmedMessage.Length > MaxMessageLength)
        {
            throw new DomainException(
                "Notifications.MessageTooLong",
                $"Notification message cannot exceed {MaxMessageLength} characters.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainException("Notifications.InvalidType", "Notification type is invalid.");
        }

        return new NotificationRecord(id, userId, trimmedTitle, trimmedMessage, type, createdAtUtc);
    }

    public void MarkAsRead(DateTimeOffset readAtUtc)
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAtUtc = readAtUtc;
    }
}
