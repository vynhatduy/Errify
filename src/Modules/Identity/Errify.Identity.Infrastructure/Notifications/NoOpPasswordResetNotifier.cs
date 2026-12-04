using Errify.Identity.Application.Abstractions;

namespace Errify.Identity.Infrastructure.Notifications;

public sealed class NoOpPasswordResetNotifier : IPasswordResetNotifier
{
    public Task NotifyAsync(
        Guid userId,
        string email,
        string resetUrl,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
