using Errify.Web.Models;

namespace Errify.Web.Services.Notifications;

public interface INotificationHubClient : IAsyncDisposable
{
    event Action<NotificationViewModel>? OnNotificationReceived;

    bool IsConnected { get; }

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
