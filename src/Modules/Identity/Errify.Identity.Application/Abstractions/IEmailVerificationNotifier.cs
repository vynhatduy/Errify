namespace Errify.Identity.Application.Abstractions;

public interface IEmailVerificationNotifier
{
    Task NotifyAsync(
        Guid userId,
        string email,
        string verificationToken,
        CancellationToken cancellationToken = default);
}
