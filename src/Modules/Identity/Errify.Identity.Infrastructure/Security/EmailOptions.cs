namespace Errify.Identity.Infrastructure.Security;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool RequireEmailVerification { get; set; }

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    public bool SmtpUseSsl { get; set; } = true;

    public string SmtpUsername { get; set; } = string.Empty;

    public string SmtpPassword { get; set; } = string.Empty;

    public string SmtpFromEmail { get; set; } = string.Empty;

    public string SmtpFromName { get; set; } = "Errify";

    public string WebBaseUrl { get; set; } = string.Empty;
}
