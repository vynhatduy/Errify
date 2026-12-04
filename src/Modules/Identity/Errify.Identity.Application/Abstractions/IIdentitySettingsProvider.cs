using Errify.Identity.Application.Models;

namespace Errify.Identity.Application.Abstractions;

public interface IIdentitySettingsProvider
{
    Task<EffectiveIdentitySettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default);

    void Invalidate();
}

public interface IIdentitySecretProtector
{
    string Protect(string plaintext);

    string Unprotect(string protectedText);
}

public interface ISmtpEmailSender
{
    Task SendAsync(
        EffectiveIdentitySettings settings,
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default);

    Task SendTestEmailAsync(
        EffectiveIdentitySettings settings,
        string toEmail,
        CancellationToken cancellationToken = default);
}
