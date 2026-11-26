using Errify.Web.Models;
using Errify.Web.Services.Auth;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Options;

namespace Errify.Web.Services.Notifications;

public sealed class NotificationHubClient : INotificationHubClient
{
    private const string HubPath = "/hubs/notifications";
    private const string ReceiveNotificationMethod = "ReceiveNotification";

    private readonly ApiSettings _apiSettings;
    private readonly AuthCookieStore _cookieStore;
    private readonly ILogger<NotificationHubClient> _logger;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    private HubConnection? _hubConnection;
    private IDisposable? _subscription;
    private bool _disposed;

    public NotificationHubClient(
        IOptions<ApiSettings> apiSettings,
        AuthCookieStore cookieStore,
        ILogger<NotificationHubClient> logger)
    {
        _apiSettings = apiSettings.Value;
        _cookieStore = cookieStore;
        _logger = logger;
    }

    public event Action<NotificationViewModel>? OnNotificationReceived;

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed || !_cookieStore.HasAnyAuthCookie)
        {
            _logger.LogDebug(
                "Skipping SignalR start (Disposed={Disposed}, HasAuthCookie={HasAuthCookie}).",
                _disposed,
                _cookieStore.HasAnyAuthCookie);
            return;
        }

        await _connectionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed || !_cookieStore.HasAnyAuthCookie)
            {
                return;
            }

            if (_hubConnection is null)
            {
                Uri hubUri = new(new Uri(_apiSettings.BaseUrl, UriKind.Absolute), HubPath);

                _hubConnection = new HubConnectionBuilder()
                    .WithUrl(hubUri, options =>
                    {
                        string? cookieHeader = _cookieStore.BuildCookieHeader();
                        if (!string.IsNullOrWhiteSpace(cookieHeader))
                        {
                            options.Headers["Cookie"] = cookieHeader;
                        }

                        options.HttpMessageHandlerFactory = handler =>
                        {
                            if (handler is HttpClientHandler httpClientHandler)
                            {
                                httpClientHandler.UseCookies = false;
                            }

                            return handler;
                        };
                    })
                    .WithAutomaticReconnect()
                    .Build();

                _hubConnection.Reconnecting += error =>
                {
                    _logger.LogWarning(error, "SignalR connection to {HubPath} is reconnecting.", HubPath);
                    return Task.CompletedTask;
                };

                _hubConnection.Reconnected += connectionId =>
                {
                    _logger.LogInformation("SignalR connection to {HubPath} reconnected (ConnectionId={ConnectionId}).", HubPath, connectionId);
                    return Task.CompletedTask;
                };

                _hubConnection.Closed += error =>
                {
                    if (error is not null)
                    {
                        _logger.LogWarning(error, "SignalR connection to {HubPath} closed with error.", HubPath);
                    }
                    else
                    {
                        _logger.LogDebug("SignalR connection to {HubPath} closed cleanly.", HubPath);
                    }

                    return Task.CompletedTask;
                };

                _subscription = _hubConnection.On<NotificationViewModel>(
                    ReceiveNotificationMethod,
                    notification =>
                    {
                        if (!_disposed && notification is not null)
                        {
                            _logger.LogInformation(
                                "SignalR received notification {NotificationId} ({Type}).",
                                notification.Id,
                                notification.Type);
                            OnNotificationReceived?.Invoke(notification);
                        }
                    });
            }

            if (_hubConnection.State == HubConnectionState.Disconnected)
            {
                await _hubConnection.StartAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation(
                    "SignalR connected to {HubPath} (State={State}, ConnectionId={ConnectionId}).",
                    HubPath,
                    _hubConnection.State,
                    _hubConnection.ConnectionId);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("SignalR start cancelled for {HubPath}.", HubPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not start SignalR connection to {HubPath}.", HubPath);
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        await _connectionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_hubConnection is not null &&
                _hubConnection.State != HubConnectionState.Disconnected)
            {
                await _hubConnection.StopAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Ignored error while stopping SignalR hub connection.");
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription?.Dispose();
        _subscription = null;

        if (_hubConnection is not null)
        {
            try
            {
                await _hubConnection.StopAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Ignored error while stopping SignalR connection during dispose.");
            }

            await _hubConnection.DisposeAsync().ConfigureAwait(false);
            _hubConnection = null;
        }

        _connectionLock.Dispose();
    }
}
