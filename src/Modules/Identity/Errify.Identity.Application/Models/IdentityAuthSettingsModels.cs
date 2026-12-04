namespace Errify.Identity.Application.Models;

public sealed record EffectiveIdentitySettings(
    bool RequireEmailVerification,
    string SmtpHost,
    int SmtpPort,
    bool SmtpUseSsl,
    string SmtpUsername,
    string SmtpPassword,
    string SmtpFromEmail,
    string SmtpFromName)
{
    public bool IsSmtpConfigured =>
        !string.IsNullOrWhiteSpace(SmtpHost) &&
        !string.IsNullOrWhiteSpace(SmtpFromEmail);
}

public sealed record AdminAuthSettingsDto(
    bool RequireEmailVerification,
    string SmtpHost,
    int SmtpPort,
    bool SmtpUseSsl,
    string SmtpUsername,
    bool HasSmtpPassword,
    string? MaskedSmtpPassword,
    string SmtpFromEmail,
    string SmtpFromName,
    bool IsSmtpConfigured,
    DateTimeOffset? UpdatedAtUtc);
