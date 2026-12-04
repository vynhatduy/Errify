using System.Net;
using System.Net.Mail;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Microsoft.Extensions.Logging;

namespace Errify.Identity.Infrastructure.Notifications;

internal sealed class SmtpEmailVerificationNotifier : IEmailVerificationNotifier, ISmtpEmailSender
{
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly ILogger<SmtpEmailVerificationNotifier> _logger;

    public SmtpEmailVerificationNotifier(
        IIdentitySettingsProvider settingsProvider,
        ILogger<SmtpEmailVerificationNotifier> logger)
    {
        _settingsProvider = settingsProvider;
        _logger = logger;
    }

    public async Task NotifyAsync(
        Guid userId,
        string email,
        string verificationToken,
        CancellationToken cancellationToken = default)
    {
        EffectiveIdentitySettings settings = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!settings.IsSmtpConfigured)
        {
            _logger.LogWarning(
                "SMTP is not configured; skipped sending email verification OTP for user {UserId}.",
                userId);
            return;
        }

        string htmlBody = EmailTemplateBuilder.BuildOtpVerificationHtml(email, verificationToken);

        string plainTextBody =
            $"Ma OTP xac thuc tai khoan Errify cua ban la: {verificationToken}. Ma co hieu luc trong 15 phut.";

        try
        {
            await SendAsync(
                settings,
                email,
                "[Errify] Mã OTP xác thực tài khoản",
                htmlBody,
                plainTextBody,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send OTP verification email to user {UserId}.", userId);
        }
    }

    public async Task SendAsync(
        EffectiveIdentitySettings settings,
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(settings.SmtpFromEmail, settings.SmtpFromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };

        message.To.Add(new MailAddress(toEmail));
        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(plainTextBody, null, "text/plain"));

        using var client = new SmtpClient(settings.SmtpHost, settings.SmtpPort)
        {
            EnableSsl = settings.SmtpUseSsl,
            Timeout = 15_000
        };

        if (!string.IsNullOrWhiteSpace(settings.SmtpUsername))
        {
            client.UseDefaultCredentials = false;
            client.Credentials = new NetworkCredential(settings.SmtpUsername, settings.SmtpPassword);
        }

        await client.SendMailAsync(message, cancellationToken).ConfigureAwait(false);
    }
}
