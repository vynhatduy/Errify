using Errify.Identity.Contracts;
using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Contracts.Email;
using Errify.Notifications.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.Notifications.Infrastructure.Email;

public sealed class SmtpEmailNotificationSender : IEmailNotificationSender
{
    private readonly IIdentityEmailGateway _identityEmailGateway;
    private readonly IOptions<NotificationEmailOptions> _options;
    private readonly ILogger<SmtpEmailNotificationSender> _logger;

    public SmtpEmailNotificationSender(
        IIdentityEmailGateway identityEmailGateway,
        IOptions<NotificationEmailOptions> options,
        ILogger<SmtpEmailNotificationSender> logger)
    {
        _identityEmailGateway = identityEmailGateway;
        _options = options;
        _logger = logger;
    }

    public async Task SendNotificationEmailAsync(
        Guid userId,
        string title,
        string message,
        NotificationType type,
        string? actionPath = null,
        string? actionText = null,
        CancellationToken cancellationToken = default)
    {
        UserEmailContact? contact = await _identityEmailGateway
            .GetUserEmailContactAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (contact is null)
        {
            _logger.LogDebug("Skipped notification email for user {UserId} because contact was not found.", userId);
            return;
        }

        string? ctaUrl = ResolveActionUrl(_options.Value.WebBaseUrl, actionPath);
        string resolvedCtaText = string.IsNullOrWhiteSpace(actionText) ? "Vào học ngay" : actionText;
        (string noticeLabel, string noticeText) = ResolveNotice(type);

        var spec = new ErrifyEmailTemplateSpec(
            Subject: $"[Errify] {title}",
            Preheader: message,
            RecipientDisplayName: contact.DisplayName,
            Headline: title,
            Paragraphs:
            [
                new ErrifyEmailParagraph([new ErrifyEmailTextRun(message)])
            ],
            SecurityNoticeLabel: noticeLabel,
            SecurityNoticeText: noticeText,
            CtaText: string.IsNullOrWhiteSpace(ctaUrl) ? null : resolvedCtaText,
            CtaUrl: ctaUrl);

        ErrifyRenderedEmail rendered = ErrifyEmailLayoutBuilder.Render(spec);

        try
        {
            await _identityEmailGateway.SendEmailAsync(
                contact.Email,
                rendered.Subject,
                rendered.HtmlBody,
                rendered.PlainTextBody,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send notification email '{Title}' to user {UserId}.", title, userId);
        }
    }

    private static string? ResolveActionUrl(string? webBaseUrl, string? actionPath)
    {
        if (string.IsNullOrWhiteSpace(webBaseUrl))
        {
            return null;
        }

        string normalizedBase = webBaseUrl.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(actionPath))
        {
            return normalizedBase;
        }

        string normalizedPath = actionPath.StartsWith('/') ? actionPath : $"/{actionPath}";
        return $"{normalizedBase}{normalizedPath}";
    }

    private static (string Label, string Text) ResolveNotice(NotificationType type) => type switch
    {
        NotificationType.Gamification => (
            "Nhắc nhở chuỗi Streak:",
            "Chỉ cần hoàn thành 1 lượt luyện tập ngắn trong ngày để bảo toàn chuỗi học tập của bạn."),
        NotificationType.AdaptiveLearning => (
            "Gợi ý ôn tập:",
            "Ôn tập đúng chu kỳ giúp ghi nhớ sâu hơn các mẫu lỗi sai thường gặp."),
        _ => (
            "Thông báo hệ thống:",
            "Bạn nhận được thông báo này từ hệ thống học tập Errify.")
    };
}
