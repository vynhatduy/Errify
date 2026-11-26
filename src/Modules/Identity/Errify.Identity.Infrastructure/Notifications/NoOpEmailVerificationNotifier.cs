using Errify.Identity.Application.Abstractions;

namespace Errify.Identity.Infrastructure.Notifications;

public sealed class NoOpEmailVerificationNotifier : IEmailVerificationNotifier
{
    public Task NotifyAsync(
        Guid userId,
        string email,
        string verificationToken,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
