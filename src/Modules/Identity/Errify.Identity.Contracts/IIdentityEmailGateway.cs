namespace Errify.Identity.Contracts;

public sealed record UserEmailContact(
    Guid UserId,
    string Email,
    string DisplayName);

public interface IIdentityEmailGateway
{
    Task<UserEmailContact?> GetUserEmailContactAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task SendEmailAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default);
}
