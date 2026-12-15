using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Application.Models;
using Errify.Analytics.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Analytics.Infrastructure.Persistence;

public sealed class VisitorStatsRepository : IVisitorStatsRepository
{
    private readonly AnalyticsDbContext _dbContext;

    public VisitorStatsRepository(AnalyticsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task RecordVisitAsync(
        DateOnly day,
        Guid visitorId,
        bool isAuthenticated,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset utc = nowUtc.ToUniversalTime();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $@"INSERT INTO analytics.visitor_daily (day, visitor_id, page_views, is_authenticated, first_seen_utc, last_seen_utc)
VALUES ({day}, {visitorId}, 1, {isAuthenticated}, {utc}, {utc})
ON CONFLICT (day, visitor_id) DO UPDATE SET
    page_views = analytics.visitor_daily.page_views + 1,
    is_authenticated = analytics.visitor_daily.is_authenticated OR EXCLUDED.is_authenticated,
    last_seen_utc = EXCLUDED.last_seen_utc",
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DailyVisitorStatDto>> GetDailyAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.VisitorDaily
            .AsNoTracking()
            .Where(x => x.Day >= from && x.Day <= to)
            .GroupBy(static x => x.Day)
            .Select(static g => new
            {
                Day = g.Key,
                Visitors = g.Count(),
                PageViews = g.Sum(static x => x.PageViews),
                AuthenticatedVisitors = g.Sum(static x => x.IsAuthenticated ? 1 : 0)
            })
            .OrderBy(static x => x.Day)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .Select(static x => new DailyVisitorStatDto(
                x.Day,
                x.Visitors,
                x.PageViews,
                x.AuthenticatedVisitors))
            .ToList();
    }

    public async Task<VisitorRangeSummary> GetRangeSummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Domain.Entities.VisitorDaily> query = _dbContext.VisitorDaily
            .AsNoTracking()
            .Where(x => x.Day >= from && x.Day <= to);

        int unique = await query.Select(static x => x.VisitorId).Distinct()
            .CountAsync(cancellationToken).ConfigureAwait(false);
        int authenticated = await query.Where(static x => x.IsAuthenticated)
            .Select(static x => x.VisitorId).Distinct()
            .CountAsync(cancellationToken).ConfigureAwait(false);
        int pageViews = await query.SumAsync(static x => (int?)x.PageViews, cancellationToken)
            .ConfigureAwait(false) ?? 0;

        return new VisitorRangeSummary(unique, pageViews, authenticated);
    }

    public async Task AddAccessTraceAsync(
        AccessTraceLog trace,
        CancellationToken cancellationToken = default)
    {
        _dbContext.AccessTraceLogs.Add(trace);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<AccessTraceItemDto> Items, int TotalCount)> GetAccessTracesAsync(
        string? search,
        string? ipAddress,
        bool? authenticatedOnly,
        DateTimeOffset fromUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<AccessTraceLog> query = _dbContext.AccessTraceLogs
            .AsNoTracking()
            .Where(x => x.OccurredAtUtc >= fromUtc);

        if (authenticatedOnly.HasValue)
        {
            bool isAuth = authenticatedOnly.Value;
            query = query.Where(x => x.IsAuthenticated == isAuth);
        }

        if (!string.IsNullOrWhiteSpace(ipAddress))
        {
            string trimmedIp = ipAddress.Trim();
            query = query.Where(x => x.IpAddress != null && x.IpAddress.Contains(trimmedIp));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = search.Trim().ToLowerInvariant();
            query = query.Where(x =>
                (x.UserEmail != null && x.UserEmail.ToLower().Contains(pattern)) ||
                (x.IpAddress != null && x.IpAddress.ToLower().Contains(pattern)) ||
                x.Path.ToLower().Contains(pattern) ||
                x.Browser.ToLower().Contains(pattern) ||
                x.OperatingSystem.ToLower().Contains(pattern));
        }

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<AccessTraceItemDto> items = await query
            .OrderByDescending(static x => x.OccurredAtUtc)
            .ThenByDescending(static x => x.Id)
            .Skip(skip)
            .Take(take)
            .Select(static x => new AccessTraceItemDto(
                x.Id,
                x.VisitorId,
                x.UserId,
                x.UserEmail,
                x.IsAuthenticated,
                x.IpAddress,
                x.UserAgent,
                x.Browser,
                x.OperatingSystem,
                x.DeviceType,
                x.Path,
                x.OccurredAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount);
    }

    public async Task<int> PurgeBeforeAsync(DateOnly cutoffDay, CancellationToken cancellationToken = default)
    {
        DateTimeOffset cutoffUtc = new DateTimeOffset(cutoffDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        int removedDaily = await _dbContext.VisitorDaily
            .Where(x => x.Day < cutoffDay)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int removedTraces = await _dbContext.AccessTraceLogs
            .Where(x => x.OccurredAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return removedDaily + removedTraces;
    }
}
