using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Notifications.Contracts.Email;
using Microsoft.Extensions.Logging;

namespace Errify.Identity.Infrastructure.Notifications;

internal sealed class SmtpPasswordResetNotifier : IPasswordResetNotifier
{
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly ISmtpEmailSender _smtpEmailSender;
    private readonly ILogger<SmtpPasswordResetNotifier> _logger;

    public SmtpPasswordResetNotifier(
        IIdentitySettingsProvider settingsProvider,
        ISmtpEmailSender smtpEmailSender,
        ILogger<SmtpPasswordResetNotifier> logger)
    {
        _settingsProvider = settingsProvider;
        _smtpEmailSender = smtpEmailSender;
        _logger = logger;
    }

    public async Task NotifyAsync(
        Guid userId,
        string email,
        string resetUrl,
        CancellationToken cancellationToken = default)
    {
        EffectiveIdentitySettings settings = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!settings.IsSmtpConfigured)
        {
            _logger.LogWarning(
                "SMTP is not configured; skipped sending password reset link for user {UserId}.",
                userId);
            return;
        }

        ErrifyRenderedEmail rendered = EmailTemplateBuilder.BuildPasswordReset(email, resetUrl);

        try
        {
            await _smtpEmailSender.SendAsync(
                settings,
                email,
                rendered.Subject,
                rendered.HtmlBody,
                rendered.PlainTextBody,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password reset email to user {UserId}.", userId);
        }
    }
}
