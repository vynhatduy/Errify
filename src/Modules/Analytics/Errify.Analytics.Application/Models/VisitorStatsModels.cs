namespace Errify.Analytics.Application.Models;

public sealed record DailyVisitorStatDto(
    DateOnly Day,
    int Visitors,
    int PageViews,
    int AuthenticatedVisitors);

public sealed record VisitorRangeSummary(
    int UniqueVisitors,
    int PageViews,
    int AuthenticatedVisitors);

public sealed record VisitorStatsDto(
    int Days,
    int TodayVisitors,
    int TodayPageViews,
    int Last7DaysVisitors,
    int RangeVisitors,
    int RangePageViews,
    int RangeAuthenticatedVisitors,
    IReadOnlyList<DailyVisitorStatDto> Daily);
