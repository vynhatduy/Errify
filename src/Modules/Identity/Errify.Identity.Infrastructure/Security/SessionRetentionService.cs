using Errify.Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Errify.Identity.Infrastructure.Security;

/// <summary>Dọn lịch sử phiên đăng nhập đã hết hạn hoặc bị thu hồi cũ hơn 90 ngày, chạy mỗi 24 giờ.</summary>
public sealed class SessionRetentionService : BackgroundService
{
    public const int RetentionDays = 90;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SessionRetentionService> _logger;

    public SessionRetentionService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<SessionRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
                IIdentityRepository repository = scope.ServiceProvider.GetRequiredService<IIdentityRepository>();
                DateTimeOffset cutoffUtc = _timeProvider.GetUtcNow().AddDays(-RetentionDays);
                int removed = await repository.PurgeOldSessionsAsync(cutoffUtc, stoppingToken).ConfigureAwait(false);
                if (removed > 0)
                {
                    _logger.LogInformation("Purged {Count} expired/revoked user sessions older than {Cutoff}.", removed, cutoffUtc);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "User session retention purge failed; will retry next cycle.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
