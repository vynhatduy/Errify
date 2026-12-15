using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Analytics.Application.Queries.GetAccessTraces;

public sealed record GetAccessTracesQuery(
    string? Search = null,
    string? IpAddress = null,
    bool? AuthenticatedOnly = null,
    int Days = 30,
    int Page = 1,
    int PageSize = 25) : IRequest<Result<AccessTracePageDto>>;

public sealed class GetAccessTracesQueryHandler
    : IRequestHandler<GetAccessTracesQuery, Result<AccessTracePageDto>>
{
    private readonly IVisitorStatsRepository _repository;
    private readonly TimeProvider _timeProvider;

    public GetAccessTracesQueryHandler(IVisitorStatsRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AccessTracePageDto>> HandleAsync(
        GetAccessTracesQuery request,
        CancellationToken cancellationToken = default)
    {
        int clampedDays = Math.Clamp(request.Days, 1, 90);
        int page = Math.Max(1, request.Page);
        int pageSize = Math.Clamp(request.PageSize, 10, 100);
        int skip = (page - 1) * pageSize;

        DateTimeOffset fromUtc = _timeProvider.GetUtcNow().AddDays(-clampedDays);

        (IReadOnlyList<AccessTraceItemDto> items, int totalCount) = await _repository
            .GetAccessTracesAsync(
                request.Search,
                request.IpAddress,
                request.AuthenticatedOnly,
                fromUtc,
                skip,
                pageSize,
                cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new AccessTracePageDto(items, totalCount, page, pageSize));
    }
}
