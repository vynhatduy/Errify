using Errify.Analytics.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Errify.Analytics.Infrastructure;

/// <summary>Dọn dữ liệu khách truy cập cũ hơn thời gian lưu giữ (mặc định 90 ngày), chạy mỗi 24 giờ.</summary>
public sealed class VisitorRetentionService : BackgroundService
{
    public const int RetentionDays = 90;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VisitorRetentionService> _logger;

    public VisitorRetentionService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<VisitorRetentionService> logger)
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
                IVisitorStatsRepository repository = scope.ServiceProvider.GetRequiredService<IVisitorStatsRepository>();
                DateOnly cutoff = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime).AddDays(-RetentionDays);
                int removed = await repository.PurgeBeforeAsync(cutoff, stoppingToken).ConfigureAwait(false);
                if (removed > 0)
                {
                    _logger.LogInformation("Purged {Count} visitor rows older than {Cutoff}.", removed, cutoff);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Visitor retention purge failed; will retry next cycle.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
