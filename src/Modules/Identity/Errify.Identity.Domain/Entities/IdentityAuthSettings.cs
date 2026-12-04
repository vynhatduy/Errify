using Errify.SharedKernel.Domain;

namespace Errify.Identity.Domain.Entities;

public sealed class IdentityAuthSettings : Entity
{
    public static readonly Guid SingletonId = new("11111111-1111-1111-1111-111111111111");

    private IdentityAuthSettings()
    {
    }

    public IdentityAuthSettings(
        bool requireEmailVerification,
        string smtpHost,
        int smtpPort,
        bool smtpUseSsl,
        string smtpUsername,
        string? smtpPasswordEncrypted,
        string smtpFromEmail,
        string smtpFromName,
        DateTimeOffset updatedAtUtc,
        Guid? updatedByUserId)
        : base(SingletonId)
    {
        Update(
            requireEmailVerification,
            smtpHost,
            smtpPort,
            smtpUseSsl,
            smtpUsername,
            smtpPasswordEncrypted,
            smtpFromEmail,
            smtpFromName,
            updatedAtUtc,
            updatedByUserId);
    }

    public bool RequireEmailVerification { get; private set; }

    public string SmtpHost { get; private set; } = string.Empty;

    public int SmtpPort { get; private set; } = 587;

    public bool SmtpUseSsl { get; private set; } = true;

    public string SmtpUsername { get; private set; } = string.Empty;

    public string? SmtpPasswordEncrypted { get; private set; }

    public string SmtpFromEmail { get; private set; } = string.Empty;

    public string SmtpFromName { get; private set; } = "Errify";

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public void Update(
        bool requireEmailVerification,
        string smtpHost,
        int smtpPort,
        bool smtpUseSsl,
        string smtpUsername,
        string? smtpPasswordEncrypted,
        string smtpFromEmail,
        string smtpFromName,
        DateTimeOffset updatedAtUtc,
        Guid? updatedByUserId)
    {
        RequireEmailVerification = requireEmailVerification;
        SmtpHost = (smtpHost ?? string.Empty).Trim();
        SmtpPort = smtpPort is > 0 and <= 65535 ? smtpPort : 587;
        SmtpUseSsl = smtpUseSsl;
        SmtpUsername = (smtpUsername ?? string.Empty).Trim();
        SmtpPasswordEncrypted = string.IsNullOrWhiteSpace(smtpPasswordEncrypted) ? null : smtpPasswordEncrypted.Trim();
        SmtpFromEmail = (smtpFromEmail ?? string.Empty).Trim();
        SmtpFromName = string.IsNullOrWhiteSpace(smtpFromName) ? "Errify" : smtpFromName.Trim();
        UpdatedAtUtc = updatedAtUtc;
        UpdatedByUserId = updatedByUserId;
    }
}
