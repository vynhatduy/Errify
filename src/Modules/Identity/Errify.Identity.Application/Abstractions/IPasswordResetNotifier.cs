namespace Errify.Identity.Application.Abstractions;

public interface IPasswordResetNotifier
{
    Task NotifyAsync(
        Guid userId,
        string email,
        string resetUrl,
        CancellationToken cancellationToken = default);
}
