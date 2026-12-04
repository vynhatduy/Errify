namespace Errify.Notifications.Infrastructure.Email;

public sealed class NotificationEmailOptions
{
    public const string SectionName = "Email";

    public string WebBaseUrl { get; set; } = string.Empty;
}
