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

        string safeOtp = WebUtility.HtmlEncode(verificationToken);
        string htmlBody =
            $"""
            <div style="font-family:system-ui,-apple-system,sans-serif;max-width:520px;margin:0 auto;padding:24px;border:1px solid #e2e8f0;border-radius:12px;">
              <h2 style="margin:0 0 12px;color:#1e293b;">Xác thực email tài khoản Errify</h2>
              <p style="margin:0 0 16px;color:#475569;">Mã OTP xác thực của bạn là:</p>
              <div style="font-size:28px;font-weight:700;letter-spacing:6px;color:#4f46e5;background:#eef2ff;padding:14px 20px;border-radius:10px;text-align:center;">
                {safeOtp}
              </div>
              <p style="margin:16px 0 0;color:#64748b;font-size:13px;">Mã có hiệu lực trong 15 phút. Nếu bạn không yêu cầu thao tác này, vui lòng bỏ qua email.</p>
            </div>
            """;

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
