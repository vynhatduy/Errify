namespace Errify.Analytics.Application.Models;

public sealed record AccessTraceItemDto(
    Guid Id,
    Guid VisitorId,
    Guid? UserId,
    string? UserEmail,
    bool IsAuthenticated,
    string? IpAddress,
    string? UserAgent,
    string Browser,
    string OperatingSystem,
    string DeviceType,
    string Path,
    DateTimeOffset OccurredAtUtc);

public sealed record AccessTracePageDto(
    IReadOnlyList<AccessTraceItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize);
