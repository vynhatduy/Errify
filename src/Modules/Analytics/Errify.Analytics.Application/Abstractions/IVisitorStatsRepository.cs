using Errify.Analytics.Application.Models;

namespace Errify.Analytics.Application.Abstractions;

public interface IVisitorStatsRepository
{
    Task RecordVisitAsync(
        DateOnly day,
        Guid visitorId,
        bool isAuthenticated,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DailyVisitorStatDto>> GetDailyAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    Task<VisitorRangeSummary> GetRangeSummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    Task<int> PurgeBeforeAsync(DateOnly cutoffDay, CancellationToken cancellationToken = default);
}
