using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;
using Errify.UserProfile.Domain.Enums;

namespace Errify.UserProfile.Domain.Entities;

public sealed class UserFeedback : AggregateRoot
{
    private UserFeedback()
    {
    }

    private UserFeedback(
        Guid id,
        Guid userId,
        string userDisplayName,
        string userEmail,
        FeedbackCategory category,
        string title,
        string content,
        DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        UserDisplayName = userDisplayName;
        UserEmail = userEmail;
        Category = category;
        Title = title;
        Content = content;
        Status = FeedbackStatus.New;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public string UserDisplayName { get; private set; } = string.Empty;

    public string UserEmail { get; private set; } = string.Empty;

    public FeedbackCategory Category { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public FeedbackStatus Status { get; private set; }

    public string? AdminReply { get; private set; }

    public Guid? HandledByAdminId { get; private set; }

    public DateTimeOffset? HandledAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static UserFeedback Create(
        Guid id,
        Guid userId,
        string userDisplayName,
        string userEmail,
        FeedbackCategory category,
        string title,
        string content,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("UserFeedback.InvalidId", "Feedback Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("UserFeedback.InvalidUserId", "User Id cannot be empty.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new DomainException("UserFeedback.InvalidCategory", "Loại góp ý không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("UserFeedback.EmptyTitle", "Tiêu đề góp ý không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("UserFeedback.EmptyContent", "Nội dung góp ý không được để trống.");
        }

        string trimmedTitle = title.Trim();
        string trimmedContent = content.Trim();

        if (trimmedTitle.Length > 200)
        {
            throw new DomainException("UserFeedback.TitleTooLong", "Tiêu đề góp ý tối đa 200 ký tự.");
        }

        if (trimmedContent.Length > 4000)
        {
            throw new DomainException("UserFeedback.ContentTooLong", "Nội dung góp ý tối đa 4000 ký tự.");
        }

        string cleanDisplayName = string.IsNullOrWhiteSpace(userDisplayName)
            ? "Thành viên Errify"
            : userDisplayName.Trim();
        if (cleanDisplayName.Length > 150)
        {
            cleanDisplayName = cleanDisplayName[..150];
        }

        string cleanEmail = string.IsNullOrWhiteSpace(userEmail) ? string.Empty : userEmail.Trim();
        if (cleanEmail.Length > 256)
        {
            cleanEmail = cleanEmail[..256];
        }

        return new UserFeedback(
            id,
            userId,
            cleanDisplayName,
            cleanEmail,
            category,
            trimmedTitle,
            trimmedContent,
            now);
    }

    public void UpdateResolution(
        FeedbackStatus status,
        string? adminReply,
        Guid adminUserId,
        DateTimeOffset now)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainException("UserFeedback.InvalidStatus", "Trạng thái xử lý góp ý không hợp lệ.");
        }

        if (adminUserId == Guid.Empty)
        {
            throw new DomainException("UserFeedback.InvalidAdminId", "Admin Id cannot be empty.");
        }

        string? trimmedReply = string.IsNullOrWhiteSpace(adminReply) ? null : adminReply.Trim();
        if (trimmedReply is { Length: > 2000 })
        {
            throw new DomainException("UserFeedback.ReplyTooLong", "Phản hồi của quản trị viên tối đa 2000 ký tự.");
        }

        Status = status;
        AdminReply = trimmedReply;
        HandledByAdminId = adminUserId;
        HandledAtUtc = now;
        UpdatedAtUtc = now;
    }
}
