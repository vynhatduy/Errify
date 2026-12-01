using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Analytics.Application.Queries.GetVisitorStats;

public sealed record GetVisitorStatsQuery(int Days = 30) : IRequest<Result<VisitorStatsDto>>;

public sealed class GetVisitorStatsQueryHandler : IRequestHandler<GetVisitorStatsQuery, Result<VisitorStatsDto>>
{
    public const int MaxDays = 90;

    private readonly IVisitorStatsRepository _repository;
    private readonly TimeProvider _timeProvider;

    public GetVisitorStatsQueryHandler(IVisitorStatsRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result<VisitorStatsDto>> HandleAsync(
        GetVisitorStatsQuery request,
        CancellationToken cancellationToken = default)
    {
        int days = Math.Clamp(request.Days, 1, MaxDays);
        DateOnly today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        DateOnly from = today.AddDays(-(days - 1));
        DateOnly weekFrom = today.AddDays(-6);

        IReadOnlyList<DailyVisitorStatDto> raw = await _repository
            .GetDailyAsync(from, today, cancellationToken)
            .ConfigureAwait(false);
        VisitorRangeSummary range = await _repository
            .GetRangeSummaryAsync(from, today, cancellationToken)
            .ConfigureAwait(false);
        VisitorRangeSummary week = await _repository
            .GetRangeSummaryAsync(weekFrom, today, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<DateOnly, DailyVisitorStatDto> byDay = raw.ToDictionary(static x => x.Day);
        var daily = new List<DailyVisitorStatDto>(days);
        for (int i = 0; i < days; i++)
        {
            DateOnly day = from.AddDays(i);
            daily.Add(byDay.TryGetValue(day, out DailyVisitorStatDto? found)
                ? found
                : new DailyVisitorStatDto(day, 0, 0, 0));
        }

        DailyVisitorStatDto todayStat = daily[^1];

        return Result.Success(new VisitorStatsDto(
            days,
            todayStat.Visitors,
            todayStat.PageViews,
            week.UniqueVisitors,
            range.UniqueVisitors,
            range.PageViews,
            range.AuthenticatedVisitors,
            daily));
    }
}
