using System.Net;
using System.Net.Mail;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Infrastructure.Security;
using Errify.Notifications.Contracts.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.Identity.Infrastructure.Notifications;

internal sealed class SmtpEmailVerificationNotifier : IEmailVerificationNotifier, ISmtpEmailSender
{
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly IOptions<EmailOptions> _emailOptions;
    private readonly ILogger<SmtpEmailVerificationNotifier> _logger;

    public SmtpEmailVerificationNotifier(
        IIdentitySettingsProvider settingsProvider,
        IOptions<EmailOptions> emailOptions,
        ILogger<SmtpEmailVerificationNotifier> logger)
    {
        _settingsProvider = settingsProvider;
        _emailOptions = emailOptions;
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

        string? verifyUrl = ResolveVerifyEmailUrl(_emailOptions.Value.WebBaseUrl);
        ErrifyRenderedEmail rendered = EmailTemplateBuilder.BuildOtpVerification(
            email,
            verificationToken,
            verifyUrl);

        try
        {
            await SendAsync(
                settings,
                email,
                rendered.Subject,
                rendered.HtmlBody,
                rendered.PlainTextBody,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send OTP verification email to user {UserId}.", userId);
        }
    }

    public Task SendTestEmailAsync(
        EffectiveIdentitySettings settings,
        string toEmail,
        CancellationToken cancellationToken = default)
    {
        ErrifyRenderedEmail rendered = EmailTemplateBuilder.BuildSmtpTest(toEmail);
        return SendAsync(
            settings,
            toEmail,
            rendered.Subject,
            rendered.HtmlBody,
            rendered.PlainTextBody,
            cancellationToken);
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

    private static string? ResolveVerifyEmailUrl(string? webBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(webBaseUrl))
        {
            return null;
        }

        return $"{webBaseUrl.TrimEnd('/')}/verify-email";
    }
}
