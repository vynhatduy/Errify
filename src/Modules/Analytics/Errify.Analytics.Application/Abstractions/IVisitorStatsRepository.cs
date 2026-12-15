using Errify.Analytics.Application.Models;
using Errify.Analytics.Domain.Entities;

namespace Errify.Analytics.Application.Abstractions;

public interface IVisitorStatsRepository
{
    Task RecordVisitAsync(
        DateOnly day,
        Guid visitorId,
        bool isAuthenticated,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task AddAccessTraceAsync(
        AccessTraceLog trace,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IReadOnlyList<DailyVisitorStatDto>> GetDailyAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    Task<VisitorRangeSummary> GetRangeSummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<AccessTraceItemDto> Items, int TotalCount)> GetAccessTracesAsync(
        string? search,
        string? ipAddress,
        bool? authenticatedOnly,
        DateTimeOffset fromUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<(IReadOnlyList<AccessTraceItemDto>, int)>(([], 0));

    Task<int> PurgeBeforeAsync(DateOnly cutoffDay, CancellationToken cancellationToken = default);
}
