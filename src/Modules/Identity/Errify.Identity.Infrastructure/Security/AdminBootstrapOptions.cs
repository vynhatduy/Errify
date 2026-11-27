namespace Errify.Identity.Infrastructure.Security;

public sealed class AdminBootstrapOptions
{
    public const string SectionName = "AdminBootstrap";

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public bool AutoPromoteFirstUser { get; set; }
}
