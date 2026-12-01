using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Application.Commands.RecordVisit;
using Errify.Analytics.Application.Models;
using Errify.Analytics.Application.Queries.GetVisitorStats;
using Errify.Analytics.Domain.Entities;
using Errify.SharedKernel.Results;
using FluentAssertions;

namespace Errify.Tests.Unit.Analytics;

[Trait("Category", "Unit")]
public sealed class AnalyticsModuleTests
{
    [Fact]
    public async Task RecordVisit_ShouldRejectEmptyVisitorId()
    {
        var repo = new InMemoryVisitorStatsRepository();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var handler = new RecordVisitCommandHandler(repo, clock);

        Result result = await handler.HandleAsync(new RecordVisitCommand(Guid.Empty, false));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(AnalyticsErrors.InvalidVisitorId);
    }

    [Fact]
    public async Task RecordVisit_And_GetVisitorStats_ShouldDeduplicateDailyVisitorsAndFillMissingDays()
    {
        var repo = new InMemoryVisitorStatsRepository();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
        var recordHandler = new RecordVisitCommandHandler(repo, clock);
        var queryHandler = new GetVisitorStatsQueryHandler(repo, clock);

        Guid visitorA = Guid.NewGuid();
        Guid visitorB = Guid.NewGuid();

        await recordHandler.HandleAsync(new RecordVisitCommand(visitorA, false));
        await recordHandler.HandleAsync(new RecordVisitCommand(visitorA, true));
        await recordHandler.HandleAsync(new RecordVisitCommand(visitorB, false));

        clock.UtcNow = new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
        await recordHandler.HandleAsync(new RecordVisitCommand(visitorA, true));

        Result<VisitorStatsDto> statsResult = await queryHandler.HandleAsync(new GetVisitorStatsQuery(3));

        statsResult.IsSuccess.Should().BeTrue();
        VisitorStatsDto stats = statsResult.Value;
        stats.Days.Should().Be(3);
        stats.Daily.Should().HaveCount(3);
        stats.TodayVisitors.Should().Be(1);
        stats.TodayPageViews.Should().Be(1);
        stats.RangeVisitors.Should().Be(2);
        stats.RangePageViews.Should().Be(4);
        stats.RangeAuthenticatedVisitors.Should().Be(1);
        stats.Daily[0].Visitors.Should().Be(2);
        stats.Daily[0].PageViews.Should().Be(3);
        stats.Daily[1].Visitors.Should().Be(0);
        stats.Daily[2].Visitors.Should().Be(1);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public FixedTimeProvider(DateTimeOffset initial) => UtcNow = initial;
        public DateTimeOffset UtcNow { get; set; }
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class InMemoryVisitorStatsRepository : IVisitorStatsRepository
    {
        private readonly Dictionary<(DateOnly Day, Guid VisitorId), VisitorDaily> _rows = [];

        public Task RecordVisitAsync(
            DateOnly day,
            Guid visitorId,
            bool isAuthenticated,
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default)
        {
            if (_rows.TryGetValue((day, visitorId), out VisitorDaily? existing))
            {
                existing.RegisterPageView(isAuthenticated, nowUtc);
            }
            else
            {
                _rows[(day, visitorId)] = new VisitorDaily(day, visitorId, isAuthenticated, nowUtc);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DailyVisitorStatDto>> GetDailyAsync(
            DateOnly from,
            DateOnly to,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<DailyVisitorStatDto> result = _rows.Values
                .Where(x => x.Day >= from && x.Day <= to)
                .GroupBy(x => x.Day)
                .Select(g => new DailyVisitorStatDto(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.PageViews),
                    g.Count(x => x.IsAuthenticated)))
                .OrderBy(x => x.Day)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<VisitorRangeSummary> GetRangeSummaryAsync(
            DateOnly from,
            DateOnly to,
            CancellationToken cancellationToken = default)
        {
            List<VisitorDaily> slice = _rows.Values.Where(x => x.Day >= from && x.Day <= to).ToList();
            int unique = slice.Select(x => x.VisitorId).Distinct().Count();
            int auth = slice.Where(x => x.IsAuthenticated).Select(x => x.VisitorId).Distinct().Count();
            int pv = slice.Sum(x => x.PageViews);
            return Task.FromResult(new VisitorRangeSummary(unique, pv, auth));
        }

        public Task<int> PurgeBeforeAsync(DateOnly cutoffDay, CancellationToken cancellationToken = default)
        {
            List<(DateOnly, Guid)> toRemove = _rows.Keys.Where(k => k.Day < cutoffDay).ToList();
            foreach (var key in toRemove)
            {
                _rows.Remove(key);
            }

            return Task.FromResult(toRemove.Count);
        }
    }
}
